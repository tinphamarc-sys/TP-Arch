using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Settings;
using TPArch.UI.Feedback;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Trục đơn (người dùng 13/12, spec free-drawing "Trục đơn"): bấm điểm đầu → điểm cuối = MỘT trục tự do đúng hai điểm (bắt điểm / Ortho như LINE). Lặp tới Enter / Esc như
    /// LINE. Trục đầu bấm gần một lưới đang có → vào lưới đó (lưới Đồng bộ: lưới chung + mọi lưới Đồng bộ; Riêng: chỉ lưới đó); xa mọi lưới → lưới riêng mới. Các trục sau
    /// của cùng lệnh vào cùng lưới. Tên tự đánh tiếp (đứng = số, ngang = chữ) — sửa ở mini panel. Chạy trên bản vẽ trống (ADR-0025).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.GridSingle)]
        public void GridSingle()
        {
            Run("vẽ trục đơn", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var options = new GridLayoutOptions { Tolerances = settings.Grid };
                ObjectId host = ObjectId.Null;
                var names = new List<string>();
                bool opened = false;
                while (true)
                {
                    var first = new PromptPointOptions(names.Count == 0 ? "\nĐiểm đầu trục: " : "\nĐiểm đầu trục tiếp (Enter = xong): ") { AllowNone = true };
                    PromptPointResult start = ed.GetPoint(first);
                    if (start.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    PromptPointResult end = ed.GetPoint(new PromptPointOptions("\nĐiểm cuối: ") { UseBasePoint = true, BasePoint = start.Value });
                    if (end.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    Point3d a3 = start.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    Point3d b3 = end.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    var a = new Vector2(a3.X, a3.Y);
                    var b = new Vector2(b3.X, b3.Y);
                    if (a.DistanceTo(b) < TPArch.Core.Geometry.Tolerance.Length)
                    {
                        ed.WriteMessage("\nTP-Arch: hai điểm trùng nhau — bấm lại.");
                        continue;
                    }

                    if (!opened)
                    {
                        ProjectRuntime.GroupEdit?.OpenWorkingLevel(); // hệ trục tầng đang vẽ đã đóng block → tự mở (ADR-0022 B3) — chỉ khi đã bấm đủ hai điểm
                        opened = true;
                    }

                    List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                    if (host.IsNull || host.IsErased || blocks.All(x => x.Id != host))
                    {
                        double reach = blocks.Count == 0 ? 0 : 3 * blocks.Max(x => GridRenderer.BubbleRadius(settings, x.Grid)); // bấm cạnh đầu bóng vẫn vào lưới
                        int index = GridSingleAxis.Host(blocks.Select(x => x.Grid).ToList(), a, b, reach, settings.Grid);
                        host = index >= 0 ? blocks[index].Id : ObjectId.Null;
                    }

                    string? name = host.IsNull ? NewSingleGrid(doc, ed, service, settings, a, b, options, out host) : AddSingleAxis(doc, ed, service, settings, blocks, host, a, b, options);
                    if (name is null)
                    {
                        break;
                    }

                    names.Add(name);
                    ed.WriteMessage($"\nTP-Arch: đã vẽ trục \"{name}\".");
                }

                if (names.Count > 0)
                {
                    Toasts.Success(names.Count == 1 ? $"Đã vẽ trục {names[0]}" : $"Đã vẽ {names.Count} trục: {string.Join(", ", names)}", "grid.single");
                    ed.WriteMessage(" Bấm trục để sửa tên, bóng, tỷ lệ.");
                    service.RaiseChanged();
                }
            });
        }

        /// <summary>Trục đơn xa mọi lưới → lưới riêng mới chỉ có trục này (gốc = điểm đầu, phương theo UCS; đoạn thò / bóng như lưới chung). Trả tên trục; lỗi → null.</summary>
        private static string? NewSingleGrid(Autodesk.AutoCAD.ApplicationServices.Document doc, Editor ed, Services.ProjectService service, ProjectSettings settings,
            Vector2 a, Vector2 b, GridLayoutOptions options, out ObjectId host)
        {
            host = ObjectId.Null;
            var frame = new PlacedGrid(new GridSystem(), a.X, a.Y, UcsAngle(ed));
            GridSystem shared = service.GetEffective().Grid;
            var look = new GridSystem { Overhang = shared.Overhang };
            look.CopyBubbles(shared);
            GridTableResult result = GridSingleAxis.Add(look, frame.ToLocal(a), frame.ToLocal(b), options);
            if (!result.Ok)
            {
                ed.WriteMessage("\nTP-Arch: chưa vẽ được trục — " + string.Join(" ", result.Errors));
                return null;
            }

            var warnings = new List<string>();
            host = CreateOwnGrid(doc, settings, new PlacedGrid(result.System, frame.OriginX, frame.OriginY, frame.Angle), warnings);
            PrintWarnings(ed, warnings);
            return result.System.FindAxis(result.NewRowId)?.Name ?? string.Empty;
        }

        /// <summary>Thêm trục đơn vào lưới <paramref name="host"/> (toạ độ của lưới đó). Trả tên trục; lỗi → null.</summary>
        private static string? AddSingleAxis(Autodesk.AutoCAD.ApplicationServices.Document doc, Editor ed, Services.ProjectService service, ProjectSettings settings,
            List<(ObjectId Id, PlacedGrid Grid)> blocks, ObjectId host, Vector2 a, Vector2 b, GridLayoutOptions options)
        {
            (ObjectId Id, PlacedGrid Grid) entry = blocks.First(x => x.Id == host);
            GridSystem source = entry.Grid.Source(service.GetEffective().Grid);
            GridTableResult result = GridSingleAxis.Add(source, entry.Grid.ToLocal(a), entry.Grid.ToLocal(b), options);
            if (!result.Ok)
            {
                ed.WriteMessage("\nTP-Arch: chưa thêm được trục — " + string.Join(" ", result.Errors));
                return null;
            }

            SaveGrid(doc, ed, service, settings, blocks, entry.Id, result.System);
            PrintWarnings(ed, result.Messages);
            return result.System.FindAxis(result.NewRowId)?.Name ?? string.Empty;
        }
    }
}
