using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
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
                var patches = panel?.TakePending() ?? new List<(string RoomId, string DeployId, DeployPartPatch Patch)>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                (string roomId, string deployId, _) = patches[patches.Count - 1];
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi đổi lại", "deploy.part");
                    RefreshPartPanel(panel, doc, settings, project);
                    return;
                }

                var warnings = new List<string>();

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
                            roomChanged |= DeployParts.Apply(room, patch);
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
                            // Ẩn / hiện ty treo, len, phào: thiết lập của bộ được bấm.
                            if (hide is bool h && deploy.HideHangers != h)
                            {
                                deploy.HideHangers = h;
                                own = true;
                            }

                            if (hideSkirting is bool s && deploy.HideSkirting != s)
                            {
                                deploy.HideSkirting = s;
                                own = true;
                            }

                            if (hideCornice is bool c && deploy.HideCornice != c)
                            {
                                deploy.HideCornice = c;
                                own = true;
                            }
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

        /// <summary>Nạp lại mini panel cấu kiện theo dữ liệu bản vẽ (sau khi áp / không áp được).</summary>
        private static void RefreshPartPanel(DeployPartPanelHost panel, Autodesk.AutoCAD.ApplicationServices.Document doc, ProjectSettings settings, ProjectModel project)
        {
            if (!panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
            {
                return;
            }

            Database db = doc.Database;
            DeployPartInfo? info = db.Run(tr => DeployPartReader.Info(tr, db, settings, project, panel.Kind, panel.RoomId, panel.DeployId));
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
                : wallTypeCode != null ? "Tường nền: kiểu " + wallTypeCode
                : "Đã cập nhật cấu kiện";
        }
    }
}
