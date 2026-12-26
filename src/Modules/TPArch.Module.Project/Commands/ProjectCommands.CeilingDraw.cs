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
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// "Vẽ trần" (spec deploy-components "Vẽ nét trần" — người dùng 29/11): <c>TPA_CEILING_STEP / _CURTAIN / _LED</c>, nút gạt ở mặt cắt / mặt đứng → vẽ thẳng lên hình đó; ở mặt bằng = chọn mặt bằng (một lần), bật hiện nét trần, đặt layer
    /// hiện hành đúng kiểu rồi để người dùng vẽ bằng LỆNH CAD BẤT KỲ (REC, PLINE, LINE, ARC, CIRCLE…); bấm lại nút đang vẽ = thôi, trả layer cũ.
    /// <c>TPA_CEILING_APPLY</c> (✓) = đọc nét trần đã vẽ / sửa vào phòng + vẽ lại mặt cắt một lần.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string CeilingRaiseKey = "deploy.ceiling.raise";

        [CommandMethod(ProjectCommandNames.CeilingStep, CommandFlags.NoHistory)]
        public void CeilingStepCommand() => EnterCeilingDraw(CeilingEditSession.Zone);

        [CommandMethod(ProjectCommandNames.CeilingCurtain, CommandFlags.NoHistory)]
        public void CeilingCurtainCommand() => EnterCeilingDraw(CeilingEditSession.Curtain);

        [CommandMethod(ProjectCommandNames.CeilingLed, CommandFlags.NoHistory)]
        public void CeilingLedCommand() => EnterCeilingDraw(CeilingEditSession.Led);

        [CommandMethod(ProjectCommandNames.CeilingApply, CommandFlags.Redraw)]
        public void CeilingApplyCommand()
        {
            Run("cập nhật nét trần", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                string drawing = CeilingDrawSession.IsFor(doc) ? CeilingDrawSession.DeployId : string.Empty;
                RestoreCeilingLayer(doc);
                var warnings = new List<string>();
                var redrawn = new List<string>();
                int unread = 0;
                var timer = new RedrawTimer();
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    renderer.CacheModel(); // phòng / tường / xref đọc MỘT lần cho mọi bộ (16/12: "tìm phòng" từng mất 1,3 giây — đọc lại mô hình cho từng bộ)
                    List<(ObjectId Id, RoomDeploy Deploy)> all = ViewReader.RoomDeploys(tr, db);

                    // Phòng có nét trần chưa vào dữ liệu (vẽ mới / sửa / xóa) + phòng đang vẽ: chỉ vẽ lại bộ của các phòng đó.
                    var rooms = new HashSet<string>(StringComparer.Ordinal);
                    foreach ((ObjectId _, RoomDeploy deploy) in all)
                    {
                        if (deploy.Id == drawing || (renderer.ReadDeploySource(deploy) is RoomDeploySource source && renderer.AdoptFinishRuns(deploy, source, write: false)))
                        {
                            rooms.Add(deploy.RoomId);
                        }
                    }

                    timer.Step("timPhong");
                    foreach ((ObjectId id, RoomDeploy deploy) in all.Where(d => rooms.Contains(d.Deploy.RoomId)).OrderBy(d => d.Deploy.Id == drawing ? 0 : 1))
                    {
                        if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy))
                        {
                            redrawn.Add(deploy.Id);
                        }
                    }

                    timer.Step("veLai");
                    var left = new HashSet<ObjectId>();
                    foreach ((ObjectId _, RoomDeploy deploy) in ViewReader.RoomDeploys(tr, db).Where(d => redrawn.Contains(d.Deploy.Id)))
                    {
                        if (renderer.ReadDeploySource(deploy) is RoomDeploySource source)
                        {
                            left.UnionWith(renderer.UnreadCeilingLines(deploy, source));
                        }
                    }

                    unread = left.Count;
                    timer.Step("netConLai");
                    warnings.AddRange(renderer.Warnings.Distinct());
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                });

                timer.Step("ghi");
                DeploySheetSync.Sync(db, redrawn);
                timer.Step("khungTen");
                timer.Log("Cập nhật trần");
                CeilingDrawSession.End();
                CeilingUiState.SetPending(false);
                if (unread > 0)
                {
                    warnings.Add($"{unread} nét trần chưa nhận (chưa khép kín, hoặc nằm ngoài phòng) — vẫn còn trên mặt bằng");
                }

                string text = redrawn.Count > 0 ? "Đã cập nhật trần vào mặt cắt" : "Không có nét trần mới để cập nhật";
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

        /// <summary>Trả layer hiện hành trước khi vào chế độ vẽ trần (chỉ khi đang đặt layer ở bản vẽ này).</summary>
        private static void RestoreCeilingLayer(Document doc)
        {
            if (CeilingDrawSession.IsFor(doc) && CeilingDrawSession.Kind.Length > 0 && CeilingDrawSession.PreviousLayer.Length > 0)
            {
                try
                {
                    AcApp.SetSystemVariable("CLAYER", CeilingDrawSession.PreviousLayer);
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Warn("Không trả được layer cũ: " + ex.Message); // layer cũ đã bị xóa / đóng băng
                }
            }
        }

        private void EnterCeilingDraw(string kind)
        {
            // Đang chọn mặt cắt / mặt đứng → vẽ trần thẳng trên hình đó (module Cấu kiện, spec docs/specs/ui/draw-any-view.md mục 12); mặt bằng, hoặc vừa đổi về mặt bằng → nét trần của "Triển khai phòng".
            string shape = kind == CeilingEditSession.Zone ? SectionCeilingKinds.Step : kind == CeilingEditSession.Curtain ? SectionCeilingKinds.Curtain : SectionCeilingKinds.Led;
            if (ProjectRuntime.Host?.GetService<ISectionDrawer>()?.Draw(SectionCeilingKinds.Ceiling, shape) == true)
            {
                return;
            }

            Run("vẽ nét trần", (doc, ed, service) =>
            {
                if (CeilingDrawSession.IsFor(doc) && CeilingDrawSession.Kind == kind)
                {
                    RestoreCeilingLayer(doc); // bấm lại nút đang vẽ = thôi
                    CeilingDrawSession.StopLayer();
                    ed.WriteMessage("\nTP-Arch: thôi vẽ trần — đã trả layer cũ. Bấm ✓ Cập nhật để đưa nét đã vẽ vào mặt cắt.");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                if (!(PickCeilingPlan(doc, ed, db, settings, project) is (string deployId, string view)))
                {
                    return;
                }

                double raise = 0;
                if (kind == CeilingEditSession.Zone)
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

                var redrawn = new List<string>();
                var warnings = new List<string>();
                string role = kind == CeilingEditSession.Zone ? DeployLayers.CeilingStep : kind == CeilingEditSession.Curtain ? DeployLayers.CeilingCurtain : DeployLayers.CeilingLed;
                (string Layer, bool Shown, ObjectId Id)? ready = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    (ObjectId id, RoomDeploy deploy) = ViewReader.RoomDeploys(tr, db).FirstOrDefault(d => d.Deploy.Id == deployId);
                    Room? room = deploy is null ? null : renderer.ReadRoom(deploy.RoomId);
                    if (deploy is null || room is null)
                    {
                        return ((string, bool, ObjectId)?)null;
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
                    return (layer.Name, !layer.IsOff && !layer.IsFrozen, layerId);
                });

                DeploySheetSync.Sync(db, redrawn);
                if (!(ready is (string layerName, bool visible, ObjectId drawLayer)))
                {
                    string reason = warnings.Count > 0 ? warnings[0] : "Không đọc được bộ triển khai / phòng";
                    ed.WriteMessage("\nTP-Arch: " + reason + ".");
                    Toasts.Warning(reason, "deploy.ceiling");
                    return;
                }

                string current = (string)AcApp.GetSystemVariable("CLAYER");
                try
                {
                    AcApp.SetSystemVariable("CLAYER", layerName);
                }
                catch (System.Exception)
                {
                    Toasts.Warning($"Layer {layerName} đang đóng băng — làm tan layer rồi bấm lại", "deploy.ceiling");
                    return;
                }

                CeilingDrawSession.Start(doc, deployId, view, kind, raise, current, drawLayer);
                if (!visible)
                {
                    Toasts.Warning($"Layer {layerName} đang tắt — bật lên để thấy nét", "deploy.ceiling");
                }

                ed.WriteMessage(kind == CeilingEditSession.Led
                    ? "\nTP-Arch: đang vẽ KHE LED — vẽ phần hở từ mép gờ tới tường (REC, PL…) hoặc chỉ một nét mép gờ, xong bấm ✓ Cập nhật."
                    : $"\nTP-Arch: đang vẽ {(kind == CeilingEditSession.Zone ? "GIẬT CẤP" : "KHE RÈM")} — dùng lệnh vẽ bất kỳ (REC, PL, C…) thành hình khép kín, xong bấm ✓ Cập nhật.");
            });
        }

        /// <summary>Mặt bằng đang vẽ trần: giữ của phiên; bản vẽ chỉ một mặt bằng → mặt bằng đó; nhiều → bấm vào mặt bằng. null = hủy / không có.</summary>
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
                foreach ((ObjectId _, RoomDeploy deploy) in ViewReader.RoomDeploys(tr, db))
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
    }
}
