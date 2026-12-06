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
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using TPArch.UI.Grids;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Lưới độc lập (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-1 → V4-3): Vẽ lưới (bảng gọn → bấm điểm gốc), đặt một lưới đã lưu ★ (thẻ trên tab), ★ Lưu
    /// lưới đang chọn vào thư viện cá nhân. Mỗi lần vẽ / đặt là MỘT LƯỚI RIÊNG (<see cref="PlacedGrid.Own"/>) — không đụng lưới chung / lưới khác.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Mẫu ★ thẻ trên tab vừa bấm — lệnh <see cref="GridPlace"/> lấy một lần (gõ lệnh trần → hỏi tên mẫu).</summary>
        internal static string? PendingGridTemplate { get; set; }

        /// <summary>Lưới vừa lưu ★ — tab Trục &amp; Cos nghe để vẽ lại danh sách thẻ.</summary>
        internal static event System.Action? GridLibraryChanged;

        [CommandMethod(ProjectCommandNames.GridQuick)]
        public void GridQuick() => Run("vẽ lưới", QuickGrid);

        [CommandMethod(ProjectCommandNames.GridPlace)]
        public void GridPlace()
        {
            Run("đặt lưới đã lưu", (doc, ed, service) =>
            {
                PersonalGridLibrary library = FileGridTemplateStore.Default.Load();
                string? name = PendingGridTemplate;
                PendingGridTemplate = null;
                if (string.IsNullOrWhiteSpace(name))
                {
                    if (library.Templates.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: chưa có lưới đã lưu — bấm một trục, ★ Lưu trên mini panel lưới.");
                        return;
                    }

                    var ask = new PromptStringOptions($"\nTên lưới đã lưu <{library.Templates[0].Name}>: ") { AllowSpaces = true };
                    PromptResult typed = ed.GetString(ask);
                    if (typed.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    name = string.IsNullOrWhiteSpace(typed.StringResult) ? library.Templates[0].Name : typed.StringResult.Trim();
                }

                PersonalGridTemplate? template = library.Templates.FirstOrDefault(t => string.Equals(t.Name, name!.Trim(), System.StringComparison.OrdinalIgnoreCase));
                if (template is null)
                {
                    ed.WriteMessage($"\nTP-Arch: không có lưới đã lưu tên \"{name}\".");
                    return;
                }

                PlaceGrid(doc, ed, service, template.Grid.Clone(), template.Name);
            });
        }

        /// <summary>
        /// ★ Lưu (mini panel lưới): lưới đang chọn → thư viện cá nhân (%AppData%\TPArch\Grids) — tên gõ ở dòng lệnh, Enter = tên gợi ý; trùng tên = thay. Thẻ trên tab
        /// Trục &amp; Cos sắp theo tên (V4-3 — chỉ lưới người dùng LƯU mới thành thẻ).
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridSave)]
        public void GridSave()
        {
            Run("lưu lưới", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                if (blocks.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có lưới trục để lưu.");
                    return;
                }

                long target = ProjectRuntime.AxisPanel?.TakeTarget() ?? 0;
                PlacedGrid? grid = blocks.FirstOrDefault(b => b.Id.Handle.Value == target).Grid;
                if (grid is null)
                {
                    if (!(PickAxis(ed, blocks, settings, 2 * GridRenderer.BubbleRadius(settings), "\nChọn một trục của lưới cần lưu: ")
                        is (ObjectId _, PlacedGrid picked, string _, Point3d _)))
                    {
                        return;
                    }

                    grid = picked;
                }

                GridSystem system = grid.Source(service.GetEffective().Grid).Clone();
                PersonalGridLibrary library = FileGridTemplateStore.Default.Load();
                string suggestion = library.SuggestName(system);
                var ask = new PromptStringOptions($"\nTên lưới lưu <{suggestion}>: ") { AllowSpaces = true };
                PromptResult typed = ed.GetString(ask);
                if (typed.Status != PromptStatus.OK)
                {
                    return;
                }

                string name = string.IsNullOrWhiteSpace(typed.StringResult) ? suggestion : typed.StringResult.Trim();
                bool replace = library.Templates.Any(t => string.Equals(t.Name, name, System.StringComparison.OrdinalIgnoreCase));
                string? error = library.Save(name, system);
                if (error != null)
                {
                    ed.WriteMessage($"\nTP-Arch: {error}");
                    Toasts.Warning(error);
                    return;
                }

                FileGridTemplateStore.Default.Save(library);
                ed.WriteMessage($"\nTP-Arch: đã lưu lưới \"{name}\" — {GridTable.Summary(system)}{(replace ? " (thay lưới cùng tên)" : string.Empty)}.");
                Toasts.Success($"Đã lưu lưới \"{name}\"");
                GridLibraryChanged?.Invoke();
            });
        }

        /// <summary>Bảng vẽ lưới gọn → bấm điểm gốc → lưới riêng mới. Mẫu "Nhập số" lấy đoạn thò / bóng hai đầu của lưới chung (thiết lập đang dùng).</summary>
        private static void QuickGrid(Document doc, Editor ed, ProjectService service)
        {
            var viewModel = new GridQuickViewModel(FileGridTemplateStore.Default);
            var dialog = new GridQuickDialog(viewModel);
            if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
            {
                return;
            }

            GridSystem system = dialog.Result;
            if (!viewModel.FromTemplate)
            {
                GridSystem shared = service.GetEffective().Grid;
                system.Overhang = shared.Overhang;
                system.BubbleBothEnds = shared.BubbleBothEnds;
            }

            PlaceGrid(doc, ed, service, system, viewModel.FromTemplate ? viewModel.Template.Label : null);
        }

        /// <summary>Rê lưới theo con trỏ, bấm điểm gốc (giao trục đầu, phương theo UCS) → một lưới riêng mới; ESC = không vẽ.</summary>
        private static void PlaceGrid(Document doc, Editor ed, ProjectService service, GridSystem system, string? label)
        {
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            double angle = UcsAngle(ed);
            Point3d start = Point3d.Origin.TransformBy(ed.CurrentUserCoordinateSystem);
            var jig = new GridPlaceJig(system, settings.Grid, angle, start);
            PromptResult drag = ed.Drag(jig);
            if (drag.Status != PromptStatus.OK)
            {
                return;
            }

            ProjectRuntime.GroupEdit?.OpenWorkingLevel(); // lưới tầng đang vẽ đã đóng block → tự mở (ADR-0022 B3) — chỉ khi đã bấm điểm (Esc không mở)
            Point3d origin = jig.Origin;
            var warnings = new List<string>();
            CreateOwnGrid(doc, settings, new PlacedGrid(system, origin.X, origin.Y, angle), warnings);
            PrintWarnings(ed, warnings);
            string what = label is null ? GridTable.Summary(system) : $"{label} — {GridTable.Summary(system)}";
            ed.WriteMessage($"\nTP-Arch: đã vẽ lưới {what}. Bấm một trục để sửa, ★ Lưu, Đồng bộ | Riêng.");
            Toasts.Success("Đã vẽ lưới " + what);
            service.RaiseChanged();
        }
    }
}
