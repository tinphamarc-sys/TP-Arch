using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_PART — áp thay đổi từ mini panel cấu kiện trên mặt cắt triển khai (spec deploy-components C1c):
    /// <list type="bullet">
    /// <item>Sàn / trần / lớp sàn → dữ liệu PHÒNG (dịch vụ phòng của module Nội thất, ngoài giao dịch) → mọi hình của phòng vẽ lại (quy tắc bất biến 5).</item>
    /// <item>Ẩn / hiện ty treo → thiết lập của bộ triển khai được bấm.</item>
    /// <item>Kiểu tường nền đối tác → thiết lập nền đối tác (NOD) → mọi bộ nền đối tác vẽ lại.</item>
    /// </list>
    /// Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployPart, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployPartCommand()
        {
            Run("sửa cấu kiện triển khai", (doc, ed, service) =>
            {
                DeployPartPanelHost? panel = ProjectRuntime.PartPanel;
                var patches = panel?.TakePending() ?? new List<(string RoomId, string DeployId, string View, DeployPartPatch Patch)>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                (string roomId, string deployId, string view, _) = patches[patches.Count - 1];
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi đổi lại", "deploy.part");
                    RefreshPartPanel(panel, doc, settings, project);
                    return;
                }

                var warnings = new List<string>();

                // 0. Trần nâng cao: ngữ cảnh toạ độ phòng (mặt hoàn thiện, cửa, mặt bằng của bộ) + hỏi điểm (vẽ khe LED / bấm mặt tường đặt khe rèm) TRƯỚC mọi giao dịch.
                CeilingContext? ceiling = patches.Any(p => p.Patch.DrawLed == true || p.Patch.AddCurtain == true || p.Patch.AddZone == true)
                    ? db.Run(tr => ReadCeilingContext(tr, db, settings, project, deployId))
                    : null;
                foreach ((_, _, _, DeployPartPatch patch) in patches)
                {
                    if (patch.AddCurtain == true && ceiling != null && CeilingRules.WindowRuns(ceiling.Room.Points, ceiling.Openings).Count == 0)
                    {
                        patch.CurtainAt = PickWall(ed, ceiling); // phòng không có cửa sổ → bấm mặt tường (câu 4)
                        patch.AddCurtain = patch.CurtainAt != null ? true : (bool?)null;
                    }

                    if (patch.DrawLed == true)
                    {
                        patch.DrawLed = null;
                        patch.AddLed = ceiling is null ? null : DrawLed(ed, ceiling);
                    }
                }

                // 1. Dữ liệu phòng (sàn / trần / lớp sàn) — dịch vụ phòng tự mở giao dịch, vẽ lại tag; trước khi vẽ lại bộ.
                bool roomChanged = false;
                List<DeployPartPatch> roomPatches = patches.Where(p => p.RoomId == roomId && !DeployOnly(p.Patch)).Select(p => p.Patch).ToList();
                if (roomPatches.Count > 0)
                {
                    IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
                    Room? room = db.Run(tr => new ViewRenderer(tr, db, settings, project).ReadRoom(roomId));
                    if (rooms is null)
                    {
                        warnings.Add("Chưa có module Nội thất — không ghi được phòng.");
                    }
                    else if (room != null)
                    {
                        foreach (DeployPartPatch patch in roomPatches)
                        {
                            bool one = DeployParts.Apply(room, patch, ceiling?.Insets, ceiling?.Openings);
                            if (!one && patch.AddZone == true)
                            {
                                warnings.Add("Không còn chỗ giật cấp (vùng quá hẹp).");
                            }

                            if (!one && patch.AddCurtain == true)
                            {
                                warnings.Add("Không đặt được khe rèm.");
                            }

                            roomChanged |= one;
                        }

                        if (roomChanged && !rooms.SaveRoom(room, out string error))
                        {
                            warnings.Add("Không ghi được phòng: " + error);
                            roomChanged = false;
                        }
                    }
                }

                // 2. Thiết lập bộ (ty treo) / nền đối tác (kiểu tường) + vẽ lại các bộ liên quan.
                bool? hide = patches.Where(p => p.Patch.HideHangers != null).Select(p => p.Patch.HideHangers).LastOrDefault();
                bool? hideSkirting = patches.Where(p => p.Patch.HideSkirting != null).Select(p => p.Patch.HideSkirting).LastOrDefault();
                bool? hideCornice = patches.Where(p => p.Patch.HideCornice != null).Select(p => p.Patch.HideCornice).LastOrDefault();
                string? wallType = patches.Where(p => p.Patch.WallTypeId != null).Select(p => p.Patch.WallTypeId).LastOrDefault();
                var redrawn = new List<string>();
                string text = string.Empty;
                db.Run(tr =>
                {
                    bool partnerChanged = false;
                    if (wallType != null)
                    {
                        PartnerBaseSettings partner = PartnerBaseStore.Read(tr, db);
                        if (partner.WallTypeId != wallType)
                        {
                            partner.WallTypeId = wallType;
                            PartnerBaseStore.Write(tr, db, partner);
                            partnerChanged = true;
                        }
                    }

                    var renderer = new ViewRenderer(tr, db, settings, project);
                    foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
                    {
                        bool own = false;
                        if (deploy.Id == deployId)
                        {
                            // Ẩn / hiện ty treo, len, phào: riêng HÌNH được bấm (bật lại được ở panel viền hình).
                            own |= hide is bool h && deploy.SetPartHidden(view, RoomDeployRules.HangerPart, h);
                            own |= hideSkirting is bool s && DeployPartReader.SetFinishHidden(deploy, view, skirting: true, s);
                            own |= hideCornice is bool c && DeployPartReader.SetFinishHidden(deploy, view, skirting: false, c);
                        }

                        if (own || (roomChanged && deploy.RoomId == roomId) || (partnerChanged && deploy.PartnerBase))
                        {
                            if (renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy))
                            {
                                redrawn.Add(deploy.Id);
                            }
                        }
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                    text = PartText(patches.Select(p => p.Patch).ToList(), partnerChanged ? renderer.ReadWallTypes().FirstOrDefault(t => t.Id == wallType)?.Code : null);
                });

                if (redrawn.Count == 0 && warnings.Count == 0)
                {
                    RefreshPartPanel(panel, doc, settings, project);
                    return;
                }

                DeploySheetSync.Sync(db, redrawn);
                RefreshPartPanel(panel, doc, settings, project);
                ed.WriteMessage("\nTP-Arch: " + text + (redrawn.Count > 0 ? $" — vẽ lại {redrawn.Count} bộ triển khai." : "."));
                if (warnings.Count > 0)
                {
                    TPArch.UI.Feedback.Toasts.Warning(text + " — " + warnings[0], "deploy.part");
                }
                else
                {
                    TPArch.UI.Feedback.Toasts.Success(text, "deploy.part");
                }
            });
        }

        /// <summary>Ngữ cảnh toạ độ PHÒNG cho trần nâng cao: phòng (toạ độ thật), lùi mặt hoàn thiện từng cạnh CCW, cửa, và các mặt bằng đang vẽ của bộ (giấy → thật).</summary>
        private sealed class CeilingContext
        {
            public Room Room { get; set; } = null!;

            public Func<int, double> Insets { get; set; } = _ => 0;

            public List<RoomOpening> Openings { get; set; } = new List<RoomOpening>();

            public List<(string View, List<Vector2> Box, Func<Vector2, Vector2> ToWorld)> Plans { get; set; } = new List<(string, List<Vector2>, Func<Vector2, Vector2>)>();
        }

        private static CeilingContext? ReadCeilingContext(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, string deployId)
        {
            RoomDeploy? deploy = ViewReader.All(tr, db).RoomDeploys.Select(d => d.Deploy).FirstOrDefault(d => d.Id == deployId);
            var renderer = new ViewRenderer(tr, db, settings, project);
            if (deploy is null || !(renderer.ReadDeploySource(deploy) is RoomDeploySource source))
            {
                return null;
            }

            List<Vector2> ccw = FinishRuns.CounterClockwise(source.Room.Points);
            return new CeilingContext
            {
                Room = source.Room,
                Insets = RoomDeployRules.FinishInsets(source.Input, ccw.Select(source.ToModel).ToList()),
                Openings = source.Input.Openings.Select(o => o.Map(source.ToWorld)).ToList(),
                Plans = renderer.PlanMappings(deploy, source),
            };
        }

        /// <summary>Hình mặt bằng chứa điểm giấy (trong khung phòng của hình, nới 1 m × hệ số phóng).</summary>
        private static Func<Vector2, Vector2>? PlanAt(CeilingContext context, Vector2 sheet) =>
            context.Plans.Where(p => PolygonClip.Contains(p.Box, sheet)).Select(p => p.ToWorld).FirstOrDefault();

        /// <summary>Bấm mặt tường đặt khe rèm (phòng không có cửa sổ). Esc / bấm ngoài mặt bằng của bộ → null.</summary>
        private static Vector2? PickWall(Editor ed, CeilingContext context)
        {
            PromptPointResult result = ed.GetPoint(new PromptPointOptions("\nBấm mặt tường đặt khe rèm (trên mặt bằng của bộ): "));
            if (result.Status != PromptStatus.OK)
            {
                return null;
            }

            var sheet = new Vector2(result.Value.X, result.Value.Y);
            if (PlanAt(context, sheet) is Func<Vector2, Vector2> toWorld)
            {
                return toWorld(sheet);
            }

            ed.WriteMessage("\nTP-Arch: điểm không nằm trên mặt bằng của bộ triển khai này.");
            return null;
        }

        /// <summary>Vẽ khe LED (mép gờ, hoặc vòng quanh phần hở): bấm từng điểm trên MỘT mặt bằng của bộ (như PLINE), Enter / Space = xong, Esc = hủy. Trả toạ độ thật; null = hủy / chưa đủ 2 điểm.</summary>
        private static List<Vector2>? DrawLed(Editor ed, CeilingContext context)
        {
            PromptPointResult first = ed.GetPoint(new PromptPointOptions("\nĐiểm đầu mép gờ khe LED (trên mặt bằng của bộ): "));
            if (first.Status != PromptStatus.OK)
            {
                return null;
            }

            var start = new Vector2(first.Value.X, first.Value.Y);
            if (!(PlanAt(context, start) is Func<Vector2, Vector2> toWorld))
            {
                ed.WriteMessage("\nTP-Arch: điểm không nằm trên mặt bằng của bộ triển khai này.");
                return null;
            }

            var points = new List<Point3d> { first.Value };
            while (true)
            {
                var options = new PromptPointOptions("\nĐiểm tiếp (Enter = xong): ") { UseBasePoint = true, BasePoint = points[points.Count - 1], AllowNone = true };
                PromptPointResult next = ed.GetPoint(options);
                if (next.Status == PromptStatus.None)
                {
                    break;
                }

                if (next.Status != PromptStatus.OK)
                {
                    return null;
                }

                points.Add(next.Value);
            }

            return points.Count >= 2 ? points.Select(p => toWorld(new Vector2(p.X, p.Y))).ToList() : null;
        }

        /// <summary>Nạp lại mini panel cấu kiện theo dữ liệu bản vẽ (sau khi áp / không áp được).</summary>
        private static void RefreshPartPanel(DeployPartPanelHost panel, Autodesk.AutoCAD.ApplicationServices.Document doc, ProjectSettings settings, ProjectModel project)
        {
            if (!panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
            {
                return;
            }

            Database db = doc.Database;
            DeployPartInfo? info = db.Run(tr => DeployPartReader.Info(tr, db, settings, project, panel.Kind, panel.RoomId, panel.DeployId, panel.View));
            if (info != null)
            {
                panel.Refresh(info);
            }
        }

        /// <summary>Thay đổi chỉ thuộc bộ triển khai / nền đối tác (không ghi phòng).</summary>
        private static bool DeployOnly(DeployPartPatch patch) =>
            patch.HideHangers != null || patch.HideSkirting != null || patch.HideCornice != null || patch.WallTypeId != null;

        /// <summary>Câu báo ngắn theo thay đổi cuối.</summary>
        private static string PartText(List<DeployPartPatch> patches, string? wallTypeCode)
        {
            DeployPartPatch last = patches[patches.Count - 1];
            return last.SlabThickness is double slab ? $"Sàn dày {slab:0}"
                : last.CeilingHeight is double height ? $"Trần cao {height:0}"
                : last.CeilingType == DeployParts.CeilingNone ? "Bỏ trần"
                : last.CeilingType == DeployParts.CeilingGypsum ? "Trần thạch cao"
                : last.CeilingThickness is double thick ? $"Tấm trần dày {thick:0}"
                : last.HideHangers is bool hide ? (hide ? "Ẩn ty treo" : "Hiện ty treo")
                : last.HideSkirting is bool hideS ? (hideS ? "Ẩn len" : "Hiện len")
                : last.HideCornice is bool hideC ? (hideC ? "Ẩn phào" : "Hiện phào")
                : last.SkirtingHeight is double skirting ? (skirting > 0 ? $"Len cao {skirting:0}" : "Bỏ len")
                : last.CorniceHeight is double cornice ? (cornice > 0 ? $"Phào cao {cornice:0}" : "Bỏ phào")
                : last.FloorLayers != null ? "Đã đổi lớp sàn"
                : last.ResetRuns == true ? "Len / phào chạy đủ quanh phòng"
                : last.AddZone == true ? "Thêm giật cấp"
                : last.RemoveZone == true ? "Bỏ một cấp giật"
                : last.ZoneRaise is double raise ? $"Giật cấp {(raise > 0 ? "+" : string.Empty)}{raise:0}"
                : last.ZoneCove is bool cove ? (cove ? "Có hắt LED" : "Bỏ hắt LED")
                : last.AddCurtain == true ? "Thêm khe rèm"
                : last.RemoveCurtain == true ? "Bỏ khe rèm"
                : last.AddLed != null ? "Thêm khe LED"
                : last.ClearLed == true ? "Xóa khe LED"
                : last.CoveWidth != null || last.CoveLip != null ? "Đã đổi hắt LED"
                : last.CurtainWidth != null || last.CurtainDepth != null ? "Đã đổi khe rèm"
                : last.LedWidth != null || last.LedDepth != null ? "Đã đổi khe LED"
                : wallTypeCode != null ? "Tường nền: kiểu " + wallTypeCode
                : "Đã cập nhật cấu kiện";
        }
    }
}
