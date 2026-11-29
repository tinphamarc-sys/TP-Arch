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
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.UI.Grids;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>Lưới trục v2 (spec grid-v2 mục Giao diện 5, 6 — G2): Nét CAD → trục, Kiểm tra lưới.</summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>
        /// Nét CAD → trục: chọn line / arc / circle / polyline → Core gợi ý nhóm (<see cref="GridCurves.Import"/>) → bảng lưới mở sẵn các nhóm đề xuất
        /// → OK = lưới chung mới + block lưới vẽ ĐÚNG chỗ các nét. Bản vẽ đã có lưới → hỏi [Thêm vào lưới / Thay lưới] (G8, mặc định Thêm:
        /// <see cref="GridCurves.Merge"/> — hệ trục mới thêm vào lưới chung, đặt trên chỗ đặt lưới gần nét nhất). Nét gốc chỉ xóa khi người dùng chọn.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridFromCurves, CommandFlags.UsePickSet)]
        public void GridFromCurves()
        {
            Run("dựng lưới từ nét CAD", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                (ObjectId[] Ids, List<Curve2> Curves)? picked = PickCurves(ed, db, useImplied: true);
                if (picked is null)
                {
                    return;
                }

                (ObjectId[] ids, List<Curve2> curves) = picked.Value;
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                if (blocks.Count > 0)
                {
                    var ask = new PromptKeywordOptions($"\nBản vẽ đã có {blocks.Count} lưới trục — hệ trục từ nét CAD") { AllowNone = true, AppendKeywordsToMessage = true };
                    ask.Keywords.AddKey("Add", "T", "Thêm vào lưới");
                    ask.Keywords.AddKey("Replace", "H", "Thay lưới");
                    ask.Keywords.Default = "Add";
                    PromptResult mode = ed.GetKeywords(ask);
                    if (mode.Status != PromptStatus.OK && mode.Status != PromptStatus.None)
                    {
                        return;
                    }

                    if (mode.Status == PromptStatus.None || mode.StringResult == "Add")
                    {
                        var used = new List<ObjectId>();
                        GridSystem? merged = MergeCurves(ed, settings, blocks, service.GetEffective().Grid, ids, curves, used, out string addNote, out string? select);
                        GridSystem? added = merged is null ? null : ShowGridDialog(ed, db, settings, blocks, merged, addNote, select, used);
                        if (added is null)
                        {
                            return;
                        }

                        SaveSharedGrid(doc, ed, service, settings, blocks, added, null);
                        ed.WriteMessage($"\nTP-Arch: đã thêm hệ trục từ nét CAD vào lưới chung — {GridTable.Summary(added)}.");
                        service.RaiseChanged();
                        OfferEraseCurves(ed, db, used);
                        return;
                    }
                }

                PlacedGrid? placed = GridCurves.Import(curves, settings.Grid, out List<GridSuggestion> suggestions);
                if (placed is null)
                {
                    return;
                }

                GridSystem current = service.GetEffective().Grid;
                placed.System.Overhang = current.Overhang;
                placed.System.BubbleBothEnds = current.BubbleBothEnds;
                string note = $"Từ {curves.Count} nét: {GridCurves.Describe(placed.System)}. Tool chỉ GỢI Ý — sửa / xóa từng dòng rồi OK. "
                    + "Nét không gộp được thành nhóm là trục cố định (X1, X2…); \"gốc\" = điểm gắn nhóm đầu tiên, lưới vẽ đúng chỗ các nét.";
                var dialog = new GridDialog(new GridDialogViewModel(placed.System, isEdit: false, settings.Grid, fromCurves: true, note: note));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                GridSystem shared = dialog.Result;
                SaveSharedGrid(doc, ed, service, settings, blocks, shared, new PlacedGrid(shared.Clone(), placed.OriginX, placed.OriginY, placed.Angle));
                ed.WriteMessage($"\nTP-Arch: đã dựng lưới chung từ nét CAD — {GridTable.Summary(shared)} ({suggestions.Count} nhóm gợi ý).");
                service.RaiseChanged();
                OfferEraseCurves(ed, db, ids);
            });
        }

        /// <summary>
        /// Bảng lưới sửa lưới chung ĐANG CÓ, kèm nút "＋ Thêm từ nét CAD…" (G8): bấm nút → bảng đóng, chọn nét → <see cref="MergeCurves"/> → bảng mở lại với
        /// phần đang sửa + hệ trục mới (dòng mới chọn sẵn). Trả về lưới khi OK; Hủy / ESC → null. Nét đã thêm gom vào <paramref name="picked"/>.
        /// </summary>
        private static GridSystem? ShowGridDialog(Editor ed, Database db, ProjectSettings settings, List<(ObjectId Id, PlacedGrid Grid)> blocks,
            GridSystem initial, string? note, string? select, List<ObjectId> picked)
        {
            GridSystem current = initial;
            while (true)
            {
                var dialog = new GridDialog(new GridDialogViewModel(current, isEdit: blocks.Count > 0, settings.Grid, note: note,
                    canPickCurves: blocks.Count > 0, selectId: select));
                bool? ok = AcApp.ShowModalWindow(dialog);
                if (dialog.PickCurvesRequested && dialog.Draft != null)
                {
                    current = dialog.Draft;
                    select = null;
                    note = "Không chọn nét nào — lưới giữ như lúc bấm \"＋ Thêm từ nét CAD…\".";
                    if (PickCurves(ed, db, useImplied: false) is (ObjectId[] ids, List<Curve2> curves)
                        && MergeCurves(ed, settings, blocks, current, ids, curves, picked, out string addNote, out string? added) is GridSystem merged)
                    {
                        current = merged;
                        note = addNote;
                        select = added;
                    }

                    continue;
                }

                return ok == true ? dialog.Result : null;
            }
        }

        /// <summary>
        /// Thêm hệ trục từ nét vào <paramref name="shared"/> (<see cref="GridCurves.Merge"/>) trên chỗ đặt lưới gần các nét nhất. Không thêm được trục nào
        /// (mọi nét trùng trục đã có) → báo, trả null. <paramref name="note"/> = dòng ghi chú đầu bảng; <paramref name="select"/> = dòng mới đầu tiên.
        /// </summary>
        private static GridSystem? MergeCurves(Editor ed, ProjectSettings settings, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem shared,
            ObjectId[] ids, List<Curve2> curves, List<ObjectId> picked, out string note, out string? select)
        {
            note = string.Empty;
            select = null;
            PlacedGrid placement = NearestPlacement(blocks, curves, settings.Grid);
            GridCurveMerge merge = GridCurves.Merge(shared, placement, curves, settings.Grid);
            if (merge.Added == 0)
            {
                ed.WriteMessage($"\nTP-Arch: {curves.Count} nét đều trùng trục đã có — không thêm trục nào.");
                return null;
            }

            picked.AddRange(ids);
            select = merge.NewIds.FirstOrDefault();
            GridSystem added = new GridSystem { Groups = merge.System.Groups.Skip(shared.Groups.Count).ToList(), Axes = merge.System.Axes.Skip(shared.Axes.Count).ToList() };
            note = $"Đã thêm {merge.Added} trục từ {curves.Count} nét ({GridCurves.Describe(added)}) vào CUỐI danh sách, nằm đúng chỗ nét"
                + (blocks.Count > 1 ? " trên lưới gần nét nhất" : string.Empty)
                + (merge.Skipped > 0 ? $"; bỏ {merge.Skipped} nét trùng trục đã có" : string.Empty)
                + ". Tên đánh tiếp tên đã có — sửa ở ô Tên nếu cần, rồi bấm nút xanh để lưu.";
            return merge.System;
        }

        /// <summary>Chỗ đặt lưới gần các nét nhất (tâm các nét → khung bao trục của từng chỗ đặt) — hệ trục mới tính theo gốc + góc của chỗ đặt này.</summary>
        private static PlacedGrid NearestPlacement(List<(ObjectId Id, PlacedGrid Grid)> blocks, List<Curve2> curves, GridTolerances tolerances)
        {
            if (blocks.Count == 1 || curves.Count == 0)
            {
                return blocks[0].Grid;
            }

            Vector2 center = curves.Select(c => c.PointAt(0.5)).Aggregate(new Vector2(0, 0), (a, b) => a + b) / curves.Count;
            double Distance(PlacedGrid grid)
            {
                List<Vector2> points = grid.Layout(0, tolerances).Axes.SelectMany(a => new[] { a.Curve.Start, a.Curve.End }).ToList();
                if (points.Count == 0)
                {
                    return grid.Origin.DistanceTo(center);
                }

                double dx = Math.Max(0, Math.Max(points.Min(p => p.X) - center.X, center.X - points.Max(p => p.X)));
                double dy = Math.Max(0, Math.Max(points.Min(p => p.Y) - center.Y, center.Y - points.Max(p => p.Y)));
                return Math.Sqrt((dx * dx) + (dy * dy));
            }

            return blocks.Select(b => b.Grid).OrderBy(Distance).First();
        }

        /// <summary>Chọn nét làm trục (dùng lựa chọn sẵn nếu <paramref name="useImplied"/>); không có nét dùng được / ESC → null.</summary>
        private static (ObjectId[] Ids, List<Curve2> Curves)? PickCurves(Editor ed, Database db, bool useImplied)
        {
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,ARC,CIRCLE,LWPOLYLINE") });
            PromptSelectionResult picked = useImplied ? ed.SelectImplied() : null!;
            if (!useImplied || picked.Status != PromptStatus.OK)
            {
                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn các nét làm trục (line / arc / circle / polyline): " };
                picked = ed.GetSelection(options, filter);
            }

            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            // Nét trục / đường gãy của tool (Polyline từ 27/11) và nét mang dữ liệu tool không phải "nét CAD": không thành trục mới, không bị "xóa nét gốc".
            ObjectId[] ids = db.Run(tr => picked.Value.GetObjectIds().Where(id => !IsToolCurve(tr, id)).ToArray());
            var skipped = new List<string>();
            List<Curve2> curves = db.Run(tr => ReadCurves(tr, ids, skipped));
            PrintWarnings(ed, skipped);
            if (curves.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: không có nét nào dùng được làm trục (cần line / arc / circle / polyline nằm trên mặt phẳng XY).");
                return null;
            }

            return (ids, curves);
        }

        private static bool IsToolCurve(Transaction tr, ObjectId id)
        {
            DBObject obj = tr.GetObject(id, OpenMode.ForRead);
            return GridAxisCarrier.Is(obj) || GridAxisCarrier.IsLeader(obj) || (!obj.ExtensionDictionary.IsNull && EnvelopeStore.Read(tr, obj) != null);
        }

        /// <summary>Hỏi xóa các nét CAD gốc đã thành trục (mặc định Không).</summary>
        private static void OfferEraseCurves(Editor ed, Database db, IReadOnlyCollection<ObjectId> ids)
        {
            if (ids.Count == 0 || AskYesNo(ed, "\nXóa các nét CAD gốc (lưới mới đã nằm đè lên)?", defaultYes: false) != true)
            {
                return;
            }

            int erased = db.Run(tr =>
            {
                int count = 0;
                foreach (ObjectId id in ids.Where(i => !i.IsErased).Distinct())
                {
                    tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                    count++;
                }

                return count;
            });
            ed.WriteMessage($"\nTP-Arch: đã xóa {erased} nét gốc (U để lấy lại).");
        }

        /// <summary>
        /// Kiểm tra lưới chung (<see cref="GridLint"/>): in danh sách lỗi / cảnh báo; gõ số → zoom tới chỗ đó trên lưới đầu tiên của không gian hiện tại.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridCheck)]
        public void GridCheck()
        {
            Run("kiểm tra lưới", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                GridSystem grid = service.GetEffective().Grid;
                List<GridIssue> issues = GridLint.Check(grid, GridLayout.Compute(grid, new GridLayoutOptions { Tolerances = settings.Grid }), settings.Grid);
                if (issues.Count == 0)
                {
                    ed.WriteMessage($"\nTP-Arch: lưới chung không có lỗi — {GridTable.Summary(grid)}.");
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: lưới chung có {issues.Count(i => i.IsError)} lỗi, {issues.Count(i => !i.IsError)} cảnh báo:");
                for (int i = 0; i < issues.Count; i++)
                {
                    ed.WriteMessage($"\n  {i + 1}. {(issues[i].IsError ? "Lỗi" : "Cảnh báo")}: {issues[i].Message}");
                }

                ed.WriteMessage("\n  Sửa ở bảng lưới (tab Trục & Cos › ⚙ Thiết lập lưới trục…).");
                PlacedGrid? placed = db.Run(tr => GridReader.All(tr, db)).Select(b => b.Grid).FirstOrDefault();
                if (placed is null || !issues.Any(i => i.Location.HasValue))
                {
                    return;
                }

                while (true)
                {
                    var options = new PromptIntegerOptions($"\nSố thứ tự để zoom tới (1–{issues.Count}, Enter = xong): ")
                    {
                        AllowNone = true, LowerLimit = 1, UpperLimit = issues.Count,
                    };
                    PromptIntegerResult choice = ed.GetInteger(options);
                    if (choice.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    GridIssue issue = issues[choice.Value - 1];
                    if (!issue.Location.HasValue)
                    {
                        ed.WriteMessage("\nMục này không có vị trí cụ thể.");
                        continue;
                    }

                    Vector2 at = placed.ToWorld(issue.Location.Value);
                    double half = Math.Max(settings.Grid.LintNodeTooClose * 30, 3000);
                    ZoomToBox(ed, new Vector2(at.X - half, at.Y - half), new Vector2(at.X + half, at.Y + half));
                }
            });
        }

        /// <summary>Nét được chọn → đường (toạ độ thật). Loại khác / nét không nằm trên mặt XY / polyline lật pháp tuyến → bỏ qua + ghi vào <paramref name="skipped"/>.</summary>
        private static List<Curve2> ReadCurves(Transaction tr, IEnumerable<ObjectId> ids, List<string> skipped)
        {
            var curves = new List<Curve2>();
            int flat = 0;
            foreach (ObjectId id in ids)
            {
                switch (tr.GetObject(id, OpenMode.ForRead))
                {
                    case Line line:
                        curves.Add(Curve2.Line(new Vector2(line.StartPoint.X, line.StartPoint.Y), new Vector2(line.EndPoint.X, line.EndPoint.Y)));
                        break;
                    case Arc arc when Math.Abs(Math.Abs(arc.Normal.Z) - 1) < 1e-9:
                    {
                        // Pháp tuyến −Z: cung đi cùng chiều kim đồng hồ từ điểm đầu → đổi thành ngược chiều từ điểm cuối.
                        Point3d from = arc.Normal.Z > 0 ? arc.StartPoint : arc.EndPoint;
                        double start = Math.Atan2(from.Y - arc.Center.Y, from.X - arc.Center.X);
                        curves.Add(Curve2.Arc(new Vector2(arc.Center.X, arc.Center.Y), arc.Radius, start, arc.TotalAngle));
                        break;
                    }

                    case Circle circle when Math.Abs(Math.Abs(circle.Normal.Z) - 1) < 1e-9:
                        curves.Add(Curve2.Arc(new Vector2(circle.Center.X, circle.Center.Y), circle.Radius, 0, 2 * Math.PI));
                        break;
                    case Polyline polyline when polyline.Normal.Z > 1 - 1e-9:
                    {
                        var points = new List<Vector2>();
                        var bulges = new List<double>();
                        for (int i = 0; i < polyline.NumberOfVertices; i++)
                        {
                            Point2d p = polyline.GetPoint2dAt(i);
                            points.Add(new Vector2(p.X, p.Y));
                            bulges.Add(polyline.GetBulgeAt(i));
                        }

                        curves.AddRange(GridCurves.FromPolyline(points, bulges, polyline.Closed));
                        break;
                    }

                    default:
                        flat++;
                        break;
                }
            }

            if (flat > 0)
            {
                skipped.Add($"bỏ qua {flat} đối tượng không dùng được (chỉ nhận line / arc / circle / polyline nằm trên mặt phẳng XY).");
            }

            return curves;
        }

        /// <summary>Zoom vừa khung bao (toàn cục), giữ tỷ lệ khung nhìn hiện tại.</summary>
        private static void ZoomToBox(Editor ed, Vector2 min, Vector2 max)
        {
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                Matrix3d dcsToWcs = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                    * Matrix3d.Displacement(view.Target - Point3d.Origin)
                    * Matrix3d.PlaneToWorld(view.ViewDirection);
                var extents = new Extents3d(new Point3d(min.X, min.Y, 0), new Point3d(min.X, min.Y, 0));
                extents.AddPoint(new Point3d(max.X, max.Y, 0));
                extents.AddPoint(new Point3d(max.X, min.Y, 0));
                extents.AddPoint(new Point3d(min.X, max.Y, 0));
                extents.TransformBy(dcsToWcs.Inverse());
                double width = extents.MaxPoint.X - extents.MinPoint.X;
                double height = extents.MaxPoint.Y - extents.MinPoint.Y;
                double ratio = view.Height > 0 ? view.Width / view.Height : 1.6;
                if (width / Math.Max(height, 1e-9) > ratio)
                {
                    height = width / ratio;
                }
                else
                {
                    width = height * ratio;
                }

                view.CenterPoint = new Point2d((extents.MinPoint.X + extents.MaxPoint.X) / 2, (extents.MinPoint.Y + extents.MaxPoint.Y) / 2);
                view.Width = width;
                view.Height = height;
                ed.SetCurrentView(view);
            }
        }
    }
}
