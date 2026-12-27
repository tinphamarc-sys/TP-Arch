using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Block nhóm (ADR-0022, spec room-deploy "Workflow v3", chặng B2): TPA_GROUP_PACK đóng mặt bằng một tầng (bấm vào mặt bằng) thành 3 block có tên
    /// (Tường / Hệ trục / Vật dụng, gốc 1-A); TPA_GROUP_UNPACK trả về đối tượng rời. Mỗi lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string GroupToast = "Block tầng";

        [CommandMethod(ProjectCommandNames.GroupPack)]
        public void GroupPackCommand()
        {
            Run("đóng block tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nBấm vào mặt bằng tầng cần đóng block"));
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d p = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                string? problem = null;
                GroupPackResult? result = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    var hit = renderer.GridAt(new TPArch.Core.Geometry.Vector2(p.X, p.Y));
                    if (hit is null)
                    {
                        problem = "chỗ bấm không thuộc mặt bằng nào có lưới trục";
                        return null;
                    }

                    // Tầng: khung mặt bằng của lưới này; không có khung → tầng đang vẽ.
                    long gridHandle = hit.Value.Id.Handle.Value;
                    string? levelId = ViewReader.All(tr, db).Plans.Select(x => x.View).FirstOrDefault(v => v.GridHandle == gridHandle)?.LevelId
                        ?? project.CurrentLevelId;
                    BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == levelId);
                    if (level is null)
                    {
                        problem = "chưa xác định được tầng của mặt bằng (tạo khung mặt bằng tầng hoặc chọn tầng đang vẽ)";
                        return null;
                    }

                    return GroupBlockPacker.Pack(tr, db, project, settings, hit.Value.Id, hit.Value.Grid, level);
                });

                if (problem != null)
                {
                    ed.WriteMessage($"\nTP-Arch: {problem}.");
                    TPArch.UI.Feedback.Toasts.Warning(problem!.StartsWith("chỗ bấm", System.StringComparison.Ordinal) ? "Không có lưới trục ở đó" : "Chưa rõ tầng của mặt bằng", GroupToast);
                    return;
                }

                if (result is null || result.Total == 0)
                {
                    ed.WriteMessage("\nTP-Arch: mặt bằng này không còn đối tượng rời nào để đóng block.");
                    TPArch.UI.Feedback.Toasts.Info("Không có đối tượng rời để đóng block", GroupToast);
                    return;
                }

                string names = string.Join(", ", result.Packed.Select(x => $"{x.Key} ({x.Value})"));
                ed.WriteMessage($"\nTP-Arch: đã đóng block tầng — {names}.");
                TPArch.UI.Feedback.Toasts.Success($"Đã đóng {result.Packed.Count} block tầng", GroupToast);
            });
        }

        /// <summary>
        /// Mở block tầng để sửa bằng tool (B3): bản chèn block nhóm đang chọn sẵn, hoặc bấm vào mặt bằng. Tường / trục / đồ về đối tượng rời (giữ mã) — dùng mọi công cụ
        /// như thường; trích đoạn hiện hình cũ tới khi Lưu.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GroupEdit, CommandFlags.UsePickSet)]
        public void GroupEditCommand()
        {
            Run("mở block tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                (string LevelId, long GridHandle)? target = null;
                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null)
                {
                    target = db.Run(tr => implied.Value.GetObjectIds()
                        .Select(id => tr.GetObject(id, OpenMode.ForRead) is BlockReference reference ? GroupBlockPacker.LevelOf(tr, reference.BlockTableRecord) : null)
                        .FirstOrDefault(x => x != null));
                    ed.SetImpliedSelection(new ObjectId[0]);
                }

                if (target is null)
                {
                    PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nBấm vào mặt bằng tầng cần mở để sửa"));
                    if (picked.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    Point3d p = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    target = db.Run(tr =>
                    {
                        var hit = new ViewRenderer(tr, db, settings, project).GridAt(new TPArch.Core.Geometry.Vector2(p.X, p.Y));
                        if (hit is null)
                        {
                            return null;
                        }

                        long grid = hit.Value.Id.Handle.Value;
                        List<GroupBlockData> onGrid = GroupBlockSpaces.Standing(tr, db).Select(d => d.Data).Where(d => d.GridHandle == grid).ToList();
                        string? planLevel = ViewReader.All(tr, db).Plans.Select(x => x.View).FirstOrDefault(v => v.GridHandle == grid)?.LevelId;
                        GroupBlockData? any = onGrid.FirstOrDefault(d => d.LevelId == planLevel) ?? onGrid.FirstOrDefault(d => d.LevelId == project.CurrentLevelId)
                            ?? onGrid.FirstOrDefault();
                        return any is null ? null : ((string, long)?)(any.LevelId, grid);
                    });
                }

                if (target is null)
                {
                    ed.WriteMessage("\nTP-Arch: chỗ chọn không có block tầng (Đóng block tầng trước).");
                    TPArch.UI.Feedback.Toasts.Warning("Không có block tầng ở đó", GroupToast);
                    return;
                }

                int count = db.Run(tr => GroupBlockPacker.OpenLevel(tr, db, target.Value.LevelId, target.Value.GridHandle));
                ProjectRuntime.GroupEdit?.RaiseChanged();
                if (count > 0)
                {
                    ed.Regen(); // trích đoạn lồng trong block khác vẽ lại theo bản chụp
                }
                if (count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: block tầng này đang mở sửa rồi — xong bấm Lưu.");
                    TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, "Block tầng đang sửa", GroupToast, "Lưu", ProjectCommandNames.GroupSave);
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: đã mở block tầng ({count} đối tượng) — sửa bằng tool như thường, xong bấm Lưu (TPA_GROUP_SAVE).");
                TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Success, "Đã mở block tầng", GroupToast, "Lưu", ProjectCommandNames.GroupSave);
            });
        }

        /// <summary>Lưu mọi tầng đang mở sửa: gom lại vào block (cả tường / cửa / đồ mới vẽ trong khung lưới), trích đoạn cập nhật.</summary>
        [CommandMethod(ProjectCommandNames.GroupSave)]
        public void GroupSaveCommand()
        {
            Run("lưu block tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var problems = new List<string>();
                int saved = db.Run(tr =>
                {
                    int levels = 0;
                    foreach (var editing in GroupBlockPacker.EditingLevels(tr, db))
                    {
                        if (GroupBlockPacker.SaveLevel(tr, db, project, settings, editing.LevelId, editing.GridHandle, out string? problem) is null)
                        {
                            problems.Add(editing.Location + ": " + problem);
                            continue;
                        }

                        levels++;
                    }

                    return levels;
                });

                ProjectRuntime.GroupEdit?.RaiseChanged();
                if (saved > 0)
                {
                    RefreshCopiesAfterSave(db, project, settings, problems);
                    ed.Regen();
                }

                foreach (string problem in problems)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa lưu được block tầng {problem} — vẫn đang sửa.");
                }

                if (saved == 0 && problems.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có block tầng nào đang mở sửa.");
                    TPArch.UI.Feedback.Toasts.Info("Không có block tầng đang sửa", GroupToast);
                    return;
                }

                if (problems.Count > 0)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Chưa lưu được " + problems.Count + " tầng — xem dòng lệnh", GroupToast);
                }

                if (saved > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã lưu {saved} tầng vào block — mọi trích đoạn cập nhật.");
                    TPArch.UI.Feedback.Toasts.Success("Đã lưu block tầng", GroupToast);
                }
            });
        }

        /// <summary>
        /// Sau Lưu: bản vẽ có trích đoạn / bản vẽ kịch bản (chép nét lúc ⟳) → ⟳ một lần để bản chép lấy block mới, không còn nét rời chép trong lúc đang sửa (trùng hình).
        /// </summary>
        private static void RefreshCopiesAfterSave(Database db, ProjectModel project, ProjectSettings settings, List<string> problems)
        {
            bool hasCopies = db.Run(tr =>
            {
                ViewSet set = ViewReader.All(tr, db);
                return set.Details.Count + set.Scenarios.Count > 0;
            });
            if (!hasCopies)
            {
                return;
            }

            var warnings = new List<string>();
            ViewUpdater.Prepare(db, project, warnings);
            db.Run(tr => ViewUpdater.UpdateAll(tr, db, project, settings, warnings));
            DeploySheetSync.Sync(db); // khung tên bộ triển khai đi theo hình (B6)
            problems.AddRange(warnings.Select(w => "cập nhật khung nhìn: " + w));
        }

        /// <summary>Khối Tường / Vật dụng đang đóng vừa bị dời, xoay, lật, phóng, dán lại hoặc nổ: đưa sửa đó vào nội dung, rồi mới tới lượt tường, cột, phòng, đồ đọc.</summary>
        [CommandMethod(ProjectCommandNames.GroupMoveAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void GroupMoveAutoCommand()
        {
            Database? active = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = active is null ? null : EditSync.TakeScope(active, ProjectCommandNames.GroupMoveAuto);
            if (scope is null)
            {
                return;
            }

            Run("dời nội dung khối tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                var messages = new List<string>();
                db.Run(tr => EditSync.Queue(tr, db, GroupBlockMoveSync.Settle(tr, db, scope, messages)));
                foreach (string message in messages)
                {
                    ed.WriteMessage($"\nTP-Arch: {message}.");
                }
            });
        }

        [CommandMethod(ProjectCommandNames.GroupUnpack)]
        public void GroupUnpackCommand()
        {
            Run("trả block tầng", (doc, ed, service) =>
            {
                Database db = doc.Database;
                var options = new PromptEntityOptions("\nChọn block tầng cần tách");
                options.SetRejectMessage("\nChỉ chọn block tầng (block nhóm).");
                options.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                int count = db.Run(tr =>
                {
                    var reference = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                    return GroupBlockPacker.Unpack(tr, db, reference.BlockTableRecord);
                });

                if (count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: đối tượng chọn không phải block tầng.");
                    TPArch.UI.Feedback.Toasts.Warning("Không phải block tầng", GroupToast);
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: đã tách {count} đối tượng khỏi block tầng.");
                TPArch.UI.Feedback.Toasts.Success($"Đã tách {count} đối tượng khỏi block tầng", GroupToast);
            });
        }
    }
}
