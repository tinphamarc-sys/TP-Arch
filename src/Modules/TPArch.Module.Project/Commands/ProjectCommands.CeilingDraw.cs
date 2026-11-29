using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// "Vẽ trần" (spec deploy-components "Vẽ nét trần bằng PLINE" — người dùng chốt 5 câu 29/11): <c>TPA_CEILING_STEP / _CURTAIN / _LED</c> = chọn mặt bằng (một lần cho cả phiên),
    /// bật hiện nét trần, đặt layer hiện hành đúng kiểu, gọi PLINE GỐC của AutoCAD, xong trả layer cũ; <c>TPA_CEILING_APPLY</c> (✓) = đọc nét vào phòng + vẽ lại mặt cắt một lần.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string CeilingRaiseKey = "deploy.ceiling.raise";

        private enum CeilingDrawKind
        {
            Step,
            Curtain,
            Led,
        }

        [CommandMethod(ProjectCommandNames.CeilingStep, CommandFlags.NoHistory)]
        public void CeilingStepCommand() => DrawCeiling(CeilingDrawKind.Step);

        [CommandMethod(ProjectCommandNames.CeilingCurtain, CommandFlags.NoHistory)]
        public void CeilingCurtainCommand() => DrawCeiling(CeilingDrawKind.Curtain);

        [CommandMethod(ProjectCommandNames.CeilingLed, CommandFlags.NoHistory)]
        public void CeilingLedCommand() => DrawCeiling(CeilingDrawKind.Led);

        [CommandMethod(ProjectCommandNames.CeilingApply, CommandFlags.Redraw)]
        public void CeilingApplyCommand()
        {
            Run("cập nhật nét trần", (doc, ed, service) =>
            {
                if (!CeilingDrawSession.IsFor(doc))
                {
                    ed.WriteMessage("\nTP-Arch: chưa vẽ nét trần nào (bấm Giật cấp / Khe rèm / Khe LED trước).");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                string deployId = CeilingDrawSession.DeployId;
                var warnings = new List<string>();
                var redrawn = new List<string>();
                int unread = 0;
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    string roomId = ViewReader.All(tr, db).RoomDeploys.Where(d => d.Deploy.Id == deployId).Select(d => d.Deploy.RoomId).FirstOrDefault() ?? string.Empty;
                    // Bộ đang vẽ trước (đọc nét vào phòng), rồi mọi bộ khác của phòng.
                    foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys.Where(d => d.Deploy.RoomId == roomId).OrderBy(d => d.Deploy.Id == deployId ? 0 : 1))
                    {
                        if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy))
                        {
                            redrawn.Add(deploy.Id);
                        }
                    }

                    RoomDeploy? drawn = ViewReader.All(tr, db).RoomDeploys.Select(d => d.Deploy).FirstOrDefault(d => d.Id == deployId);
                    if (drawn != null && renderer.ReadDeploySource(drawn) is RoomDeploySource source)
                    {
                        unread = renderer.UnreadCeilingLines(drawn, source, CeilingDrawSession.View);
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                });

                DeploySheetSync.Sync(db, redrawn);
                CeilingDrawSession.End();
                if (unread > 0)
                {
                    warnings.Add($"{unread} nét trần chưa nhận (chưa khép kín, hoặc nằm ngoài phòng) — vẫn còn trên mặt bằng");
                }

                string text = redrawn.Count > 0 ? "Đã cập nhật trần vào mặt cắt" : "Chưa vẽ lại được bộ";
                ed.WriteMessage("\nTP-Arch: " + text + (warnings.Count > 0 ? " — " + warnings[0] : "."));
                if (warnings.Count > 0)
                {
                    Toasts.Warning(text + " — " + warnings[0], "deploy.ceiling");
                }
                else
                {
                    Toasts.Success(text, "deploy.ceiling");
                }
            });
        }

        private void DrawCeiling(CeilingDrawKind kind)
        {
            Run("vẽ nét trần", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                if (!(PickCeilingPlan(doc, ed, db, settings, project) is (string deployId, string view)))
                {
                    return;
                }

                double raise = 0;
                if (kind == CeilingDrawKind.Step)
                {
                    double last = ToolState.GetNumber(CeilingRaiseKey, CeilingRules.DefaultRaise);
                    var options = new PromptDoubleOptions($"\nCao giật cấp (mm, âm = hạ) <{last:+0.#;-0.#;0}>: ") { AllowNone = true, AllowZero = false, AllowNegative = true };
                    PromptDoubleResult answer = ed.GetDouble(options);
                    if (answer.Status != PromptStatus.OK && answer.Status != PromptStatus.None)
                    {
                        return;
                    }

                    raise = answer.Status == PromptStatus.None ? last : answer.Value;
                    ToolState.SetNumber(CeilingRaiseKey, raise);
                }

                CeilingDrawSession.Start(doc, deployId, view);
                var redrawn = new List<string>();
                var warnings = new List<string>();
                string role = kind == CeilingDrawKind.Step ? DeployLayers.CeilingStep : kind == CeilingDrawKind.Curtain ? DeployLayers.CeilingCurtain : DeployLayers.CeilingLed;
                (string Layer, bool Shown)? ready = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    (ObjectId id, RoomDeploy deploy) = ViewReader.All(tr, db).RoomDeploys.FirstOrDefault(d => d.Deploy.Id == deployId);
                    Room? room = deploy is null ? null : renderer.ReadRoom(deploy.RoomId);
                    if (deploy is null || room is null)
                    {
                        return ((string, bool)?)null;
                    }

                    if (room.NoCeiling)
                    {
                        warnings.Add("Phòng đang không trần — bật lại ở panel Trần");
                        return null;
                    }

                    // Mặt bằng đang ẩn nét trần → bật; phòng đã có phần trần → vẽ lại một lần để thấy nét cũ (và đọc lại không coi nét cũ là đã xóa).
                    bool ceilingPlan = DeploySheetContent.IsCeilingPlan(tr, db, view);
                    if (!RoomDeployRules.CeilingLinesShown(deploy, view, ceilingPlan))
                    {
                        deploy.SetPartHidden(view, RoomDeployRules.CeilingLinePart, !ceilingPlan);
                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                        if (!CeilingRules.HasFeatures(room))
                        {
                            EnvelopeStore.Write(tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
                        }
                        else if (renderer.UpdateRoomDeploy(reference, deploy))
                        {
                            redrawn.Add(deploy.Id);
                        }
                    }

                    ObjectId layerId = renderer.CeilingLayer(role);
                    var layer = (LayerTableRecord)tr.GetObject(layerId, OpenMode.ForRead);
                    return (layer.Name, !layer.IsOff && !layer.IsFrozen);
                });

                DeploySheetSync.Sync(db, redrawn);
                if (!(ready is (string layerName, bool visible)))
                {
                    CeilingDrawSession.End();
                    string reason = warnings.Count > 0 ? warnings[0] : "Không đọc được bộ triển khai / phòng";
                    ed.WriteMessage("\nTP-Arch: " + reason + ".");
                    Toasts.Warning(reason, "deploy.ceiling");
                    return;
                }

                if (!visible)
                {
                    Toasts.Warning($"Layer {layerName} đang tắt / đóng băng — bật lên để thấy nét", "deploy.ceiling");
                }

                StartPline(doc, kind, layerName, raise);
            });
        }

        /// <summary>Mặt bằng đang vẽ trần: giữ của phiên; bản vẽ chỉ một bộ → bộ đó; nhiều bộ → bấm vào mặt bằng. null = hủy / không có bộ.</summary>
        private static (string DeployId, string View)? PickCeilingPlan(Document doc, Editor ed, Database db, ProjectSettings settings, ProjectModel project)
        {
            if (CeilingDrawSession.IsFor(doc))
            {
                return (CeilingDrawSession.DeployId, CeilingDrawSession.View);
            }

            var plans = db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                var list = new List<(string DeployId, string View, List<Vector2> Box)>();
                foreach ((ObjectId _, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
                {
                    if (renderer.ReadDeploySource(deploy) is RoomDeploySource source)
                    {
                        list.AddRange(renderer.PlanMappings(deploy, source).Select(p => (deploy.Id, p.View, p.Box)));
                    }
                }

                return list;
            });

            if (plans.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: chưa có mặt bằng phòng nào (Triển khai phòng trước).");
                Toasts.Warning("Chưa có mặt bằng phòng — Triển khai phòng trước", "deploy.ceiling");
                return null;
            }

            if (plans.Count == 1)
            {
                return (plans[0].DeployId, plans[0].View);
            }

            PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nBấm vào mặt bằng phòng cần vẽ trần: "));
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            Point3d world = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            var at = new Vector2(world.X, world.Y);
            foreach (var plan in plans)
            {
                if (PolygonClip.Contains(plan.Box, at))
                {
                    return (plan.DeployId, plan.View);
                }
            }

            ed.WriteMessage("\nTP-Arch: điểm không nằm trên mặt bằng phòng nào.");
            return null;
        }

        /// <summary>Đặt layer hiện hành, gọi PLINE gốc của AutoCAD; PLINE xong / hủy → trả layer cũ, nhớ cao cho nét vừa vẽ, nhắc nét giật cấp / khe rèm chưa khép.</summary>
        private static void StartPline(Document doc, CeilingDrawKind kind, string layerName, double raise)
        {
            object previous = AcApp.GetSystemVariable("CLAYER");
            AcApp.SetSystemVariable("CLAYER", layerName);
            var added = new List<ObjectId>();
            void OnAppended(object sender, ObjectEventArgs e)
            {
                if (e.DBObject is Curve)
                {
                    added.Add(e.DBObject.ObjectId);
                }
            }

            void Finish(object sender, CommandEventArgs e)
            {
                if (!string.Equals(e.GlobalCommandName?.TrimStart('_', '.'), "PLINE", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                doc.CommandEnded -= Finish;
                doc.CommandCancelled -= Finish;
                doc.CommandFailed -= Finish;
                doc.Database.ObjectAppended -= OnAppended;
                try
                {
                    AcApp.SetSystemVariable("CLAYER", previous);
                    AfterPline(doc, kind, added, raise);
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Lỗi sau khi vẽ nét trần.", ex);
                }
            }

            doc.Database.ObjectAppended += OnAppended;
            doc.CommandEnded += Finish;
            doc.CommandCancelled += Finish;
            doc.CommandFailed += Finish;
            doc.Editor.WriteMessage(kind == CeilingDrawKind.Led
                ? "\nTP-Arch: vẽ đường tim khe LED, Enter = xong. Vẽ xong bấm ✓ Cập nhật."
                : "\nTP-Arch: vẽ vùng KHÉP KÍN (gõ C để khép). Vẽ xong bấm ✓ Cập nhật.");
            doc.SendStringToExecute("_.PLINE ", true, false, false);
        }

        private static void AfterPline(Document doc, CeilingDrawKind kind, List<ObjectId> added, double raise)
        {
            bool open = doc.ReadOnly(tr =>
            {
                bool any = false;
                foreach (ObjectId id in added.Where(i => !i.IsErased))
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Polyline polyline)
                    {
                        bool closed = polyline.Closed || (polyline.NumberOfVertices > 2 && polyline.GetPoint2dAt(0).GetDistanceTo(polyline.GetPoint2dAt(polyline.NumberOfVertices - 1)) < 1e-6);
                        any |= !closed;
                        if (kind == CeilingDrawKind.Step)
                        {
                            CeilingDrawSession.Remember(id, raise);
                        }
                    }
                }

                return any;
            });

            if (open && kind != CeilingDrawKind.Led)
            {
                const string message = "Nét chưa khép kín — chọn nét rồi PEDIT → C (hoặc vẽ lại, gõ C)";
                doc.Editor.WriteMessage("\nTP-Arch: " + message + ".");
                Toasts.Warning(message, "deploy.ceiling");
            }
        }
    }
}
