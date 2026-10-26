using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.Grids;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Project.Commands.ProjectCommands))]

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Lệnh của module Công trình (spec docs/specs/project/README.md). Ghi khung công trình vào NOD bản vẽ — một transaction / lệnh,
    /// UNDO được. Tab chỉ gửi lệnh, không ghi trực tiếp (rule wpf-mvvm).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Lưu bản nháp trên tab Công trình (tầng / cao độ, thông tin chung, tầng đang vẽ) vào bản vẽ.</summary>
        [CommandMethod(ProjectCommandNames.Save)]
        public void Save()
        {
            Run("lưu khung công trình", (doc, ed, service) =>
            {
                // Không có bản nháp (gõ lệnh tay) → lưu khung đang dùng (vd. tạo từ cao độ ở Cài đặt) vào bản vẽ.
                ProjectModel project = service.Pending ?? service.GetCurrent();
                IReadOnlyList<string> errors = ProjectRules.Validate(project);
                if (errors.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa lưu được khung công trình:");
                    foreach (string error in errors)
                    {
                        ed.WriteMessage("\n  - " + error);
                    }

                    return;
                }

                WriteAndRefresh(doc, ed, project);
                service.Pending = null;
                ed.WriteMessage(
                    $"\nTP-Arch: đã lưu khung công trình — {project.Levels.Count} tầng, đang vẽ \"{project.CurrentLevel?.Name}\".");
                service.RaiseChanged();
            });
        }

        /// <summary>
        /// Bảng "Thiết lập tầng &amp; cao độ" giữa màn hình → OK ghi tầng / cao dầm / tầng đang vẽ vào khung công trình đã lưu
        /// (phần thông tin chung đang sửa dở trên tab không bị ghi kèm, chỉ nhận tầng mới).
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelsForm)]
        public void LevelsForm()
        {
            Run("thiết lập tầng & cao độ", (doc, ed, service) =>
            {
                var dialog = new LevelsDialog(new LevelsDialogViewModel(service.GetEffective()));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                ProjectModel result = dialog.Result;
                ProjectModel stored = service.GetCurrent();
                ApplyLevels(stored, result);
                if (service.Pending != null)
                {
                    ApplyLevels(service.Pending, result);
                }

                WriteAndRefresh(doc, ed, stored);
                ed.WriteMessage(
                    $"\nTP-Arch: đã lưu {result.Levels.Count} tầng, đang vẽ \"{result.CurrentLevel?.Name}\"."
                    + " Tường đã vẽ: bấm \"⟳ Cập nhật tất cả\" (tab Công trình) để tính lại cao độ theo tầng.");
                service.SetWorkingLevel(result.CurrentLevelId); // báo tab + Shop Tường nạp lại
            });
        }

        /// <summary>
        /// Form lưới trục CHUNG của công trình: sửa lưới → lưu vào khung công trình → cập nhật MỌI block lưới trong không gian
        /// hiện tại (mỗi block giữ điểm gốc + góc riêng: mặt bằng tầng, trích đoạn...). Chưa có block nào → chọn điểm gốc để vẽ.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridForm)]
        public void GridForm()
        {
            Run("vẽ lưới trục", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));

                ProjectModel effective = service.GetEffective();
                if (!(GridMigration.ToAxisGrid(effective.Grid) is AxisGrid initial))
                {
                    // G1b: bảng lưới vẫn là bảng dọc × ngang; lưới chung có nhóm xiên / quạt / trục lẻ sửa bằng bảng lưới v2 (G2).
                    ed.WriteMessage("\nTP-Arch: lưới chung có nhóm xiên / quạt / trục lẻ — bảng lưới hiện chỉ sửa được lưới dọc × ngang (bảng lưới v2: chặng G2).");
                    return;
                }

                var dialog = new GridDialog(new GridDialogViewModel(initial, isEdit: blocks.Count > 0));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                AxisGrid edited = dialog.Result;
                PlacedGrid? fresh = null;
                if (blocks.Count == 0)
                {
                    PromptPointResult origin = ed.GetPoint("\nĐiểm gốc lưới (giao trục đầu tiên dọc × ngang): ");
                    if (origin.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                    Point3d o = origin.Value.TransformBy(ucs);
                    Vector3d x = Vector3d.XAxis.TransformBy(ucs);
                    fresh = new PlacedGrid(PlacedGrid.FromAxisGrid(edited).System, o.X, o.Y, Math.Atan2(x.Y, x.X));
                }

                // Lưới chung lưu không kèm vị trí (vị trí là của từng block) — lưới v2, mã trục tất định theo vị trí (G1b).
                GridSystem shared = PlacedGrid.FromAxisGrid(edited).System;

                // Ghi vào khung đã LƯU (không kéo theo phần tầng đang sửa dở trên tab); bản nháp nhận lưới mới luôn.
                ProjectModel stored = service.GetCurrent();
                stored.Grid = shared.Clone();
                if (service.Pending != null)
                {
                    service.Pending.Grid = shared.Clone();
                }

                var gridWarnings = new List<string>();
                db.Run(tr =>
                {
                    var renderer = new GridRenderer(tr, db, settings);
                    if (fresh != null)
                    {
                        renderer.Create(fresh);
                    }

                    GridSync.UpdateBlocks(tr, db, renderer, blocks, shared, gridWarnings);
                });

                PrintWarnings(ed, gridWarnings);
                WriteAndRefresh(doc, ed, stored); // tên bản vẽ dưới lưới dời theo lưới mới

                ed.WriteMessage(
                    $"\nTP-Arch: lưới chung {edited.Vertical.Count} trục dọc × {edited.Horizontal.Count} trục ngang — "
                    + (fresh != null ? "đã vẽ tại điểm gốc." : $"đã cập nhật {blocks.Count} lưới trong bản vẽ.")
                    + " Bấm \"Áp tường\" (tab Shop Tường) rồi chọn lưới để dựng tường.");
                service.RaiseChanged();
            });
        }

        /// <summary>
        /// Đổi đoạn thò của lưới chung (mọi block lưới + khung mặt bằng vẽ lại) — dùng khi dim tự động cần bóng trục sát dim.
        /// <paramref name="change"/> sửa đoạn thò trên lưới chung (gọi cho cả bản nháp nếu có). Cùng lệnh với dim → một lần U trả lại cả hai.
        /// </summary>
        private static void SetGridOverhangs(Document doc, Editor ed, ProjectService service, Action<AxisGrid> change)
        {
            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel stored = service.GetCurrent();
            if (!(GridMigration.ToAxisGrid(stored.Grid) is AxisGrid v1))
            {
                ed.WriteMessage("\nTP-Arch: lưới chung có nhóm xiên / quạt / trục lẻ — chưa tự chỉnh đoạn thò cho dim (chặng G2).");
                return;
            }

            change(v1);
            GridSystem shared = GridMigration.FromAxisGrid(v1);
            stored.Grid = shared.Clone();
            if (service.Pending != null && GridMigration.ToAxisGrid(service.Pending.Grid) is AxisGrid draft)
            {
                change(draft);
                service.Pending.Grid = GridMigration.FromAxisGrid(draft);
            }

            var gridWarnings = new List<string>();
            db.Run(tr =>
            {
                var renderer = new GridRenderer(tr, db, settings);
                GridSync.UpdateBlocks(tr, db, renderer, GridReader.All(tr, db), shared, gridWarnings);
            });

            PrintWarnings(ed, gridWarnings);

            WriteAndRefresh(doc, ed, stored);
            service.RaiseChanged();
        }

        /// <summary>Ghi khung công trình + vẽ lại mọi khung mặt bằng / ký hiệu cos trong MỘT transaction.</summary>
        private static void WriteAndRefresh(Document doc, Editor ed, ProjectModel project)
        {
            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var warnings = new List<string>();
            ViewUpdater.Prepare(db, project, warnings);
            (int plans, int marks) = db.Run(tr =>
            {
                ProjectService.Write(tr, db, project);
                return ViewUpdater.UpdateAll(tr, db, project, settings, warnings);
            });

            if (plans + marks > 0)
            {
                ed.WriteMessage($"\nTP-Arch: đã cập nhật {plans} khung nhìn (mặt bằng / trích đoạn), {marks} ký hiệu cos.");
            }

            PrintWarnings(ed, warnings);
        }

        private static void PrintWarnings(Editor ed, IEnumerable<string> warnings)
        {
            foreach (string warning in warnings.Distinct())
            {
                ed.WriteMessage("\n  - " + warning);
            }
        }

        private static void ApplyLevels(ProjectModel target, ProjectModel source)
        {
            target.Levels = source.Levels.Select(l => l.Clone()).ToList();
            target.DefaultBeamDepth = source.DefaultBeamDepth;
            target.CurrentLevelId = source.CurrentLevelId;
        }

        private static void Run(string action, Action<Document, Editor, ProjectService> body)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            ProjectService? service = ProjectRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                body(doc, ed, service);
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
            }
        }
    }
}
