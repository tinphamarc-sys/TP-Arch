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
        /// Quét lưới (V4 06/12 — spec free-drawing mục 6 "Quét lưới", trước là "Nét CAD → trục"): chọn line / arc / circle / polyline của lưới CAD có sẵn → Core gợi ý nhóm
        /// (<see cref="GridCurves.Import"/>) → bảng lưới mở sẵn các nhóm đề xuất → OK = một LƯỚI RIÊNG mới vẽ ĐÚNG chỗ các nét (V4-1 "mỗi lần vẽ / quét là một lưới riêng" —
        /// không đụng lưới chung / lưới khác). Vùng chọn có cả trục / bóng của một lưới đang có (người dùng 06/12) → nét mới NHẬP VÀO lưới đó (<see cref="AbsorbCurves"/>).
        /// Nét gốc chỉ xóa khi người dùng chọn.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridFromCurves, CommandFlags.UsePickSet)]
        public void GridFromCurves()
        {
            Run("quét lưới", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                (ObjectId[] Ids, List<Curve2> Curves)? picked = PickCurves(ed, db, useImplied: true, out List<ObjectId> touched);
                if (picked is null)
                {
                    return;
                }

                (ObjectId[] ids, List<Curve2> curves) = picked.Value;
                if (touched.Count > 0)
                {
                    // Quét qua cả lưới đã có + nét mới → nhập chung vào lưới đó (lưới được quét trúng nhiều trục / bóng nhất).
                    List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                    ObjectId host = touched.GroupBy(id => id).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(id => blocks.Any(b => b.Id == id));
                    if (!host.IsNull)
                    {
                        AbsorbCurves(doc, ed, service, settings, blocks, host, ids, curves);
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
                placed.System.CopyBubbles(current);
                string note = $"Từ {curves.Count} nét: {GridCurves.Describe(placed.System)}. Tool chỉ GỢI Ý — sửa / xóa từng dòng rồi OK. "
                    + "Nét không gộp được thành nhóm là trục cố định (X1, X2…); \"gốc\" = điểm gắn nhóm đầu tiên, lưới vẽ đúng chỗ các nét.";
                var dialog = new GridDialog(new GridDialogViewModel(placed.System, isEdit: false, settings.Grid, fromCurves: true, note: note));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                GridSystem scanned = dialog.Result;
                var warnings = new List<string>();
                CreateOwnGrid(doc, settings, new PlacedGrid(scanned.Clone(), placed.OriginX, placed.OriginY, placed.Angle), warnings);
                PrintWarnings(ed, warnings);
                ed.WriteMessage($"\nTP-Arch: đã quét lưới — {GridTable.Summary(scanned)} ({suggestions.Count} nhóm gợi ý), lưới riêng. Bấm một trục để sửa / lưu.");
                TPArch.UI.Feedback.Toasts.Success("Đã quét lưới — " + GridTable.Summary(scanned));
                service.RaiseChanged();
                OfferEraseCurves(ed, db, ids);
            });
        }

        /// <summary>
        /// Nhập nét CAD vào lưới <paramref name="host"/> (vùng quét có cả lưới đó — người dùng 06/12): nét song song một dãy → trục tiếp của dãy (tên đánh tiếp, trục cắt tự
        /// kéo dài ôm tới — <see cref="GridCurves.Absorb"/>), nét khác → nhóm mới. Lưới Riêng → chỉ lưới đó; Đồng bộ → lưới chung + mọi lưới Đồng bộ (<see cref="SaveGrid"/>).
        /// Không qua bảng (một bước UNDO).
        /// </summary>
        private static void AbsorbCurves(Document doc, Editor ed, Services.ProjectService service, ProjectSettings settings, List<(ObjectId Id, PlacedGrid Grid)> blocks,
            ObjectId host, ObjectId[] ids, List<Curve2> curves)
        {
            (ObjectId Id, PlacedGrid Grid) entry = blocks.First(b => b.Id == host);
            GridSystem source = entry.Grid.Source(service.GetEffective().Grid);
            GridCurveMerge merge = GridCurves.Absorb(source, entry.Grid, curves, settings.Grid);
            if (merge.Added == 0)
            {
                ed.WriteMessage($"\nTP-Arch: {curves.Count} nét đều trùng trục đã có — không thêm trục nào.");
                return;
            }

            SaveGrid(doc, ed, service, settings, blocks, entry.Id, merge.System);
            List<string> names = merge.System.Axes.Where(a => source.FindAxis(a.Id) is null).Select(a => a.Name).ToList();
            string what = names.Count > 0 ? "trục " + string.Join(", ", names) : $"{merge.Added} trục";
            string groups = merge.Added > merge.Extended ? $" ({merge.Added - merge.Extended} trục xiên / nhóm mới)" : string.Empty;
            ed.WriteMessage($"\nTP-Arch: đã nhập {what}{groups} vào lưới {(entry.Grid.Own ? "riêng" : "chung")}"
                + (merge.Skipped > 0 ? $"; bỏ {merge.Skipped} nét trùng trục đã có" : string.Empty) + ".");
            TPArch.UI.Feedback.Toasts.Success("Đã nhập " + what + " vào lưới");
            service.RaiseChanged();
            OfferEraseCurves(ed, doc.Database, ids);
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
        private static (ObjectId[] Ids, List<Curve2> Curves)? PickCurves(Editor ed, Database db, bool useImplied) => PickCurves(ed, db, useImplied, out _);

        /// <param name="touched">Block neo của các lưới có trục / bóng / neo nằm trong vùng chọn (mỗi đối tượng trúng một lần — đếm để chọn lưới trúng nhiều nhất).</param>
        private static (ObjectId[] Ids, List<Curve2> Curves)? PickCurves(Editor ed, Database db, bool useImplied, out List<ObjectId> touched)
        {
            touched = new List<ObjectId>();
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,ARC,CIRCLE,LWPOLYLINE,INSERT") });
            PromptSelectionResult picked = useImplied ? ed.SelectImplied() : null!;
            List<string> layers = RememberedScanLayers(db);
            if (!AskScanLayers(ed, db, layers)) // 13/12: bấm nét trục để chọn layer trước (Enter = quét; chưa chọn = mọi layer, như trước)
            {
                return null;
            }

            TPArch.UI.State.ToolState.SetString(ScanLayersKey, string.Join("\n", layers));
            if (!useImplied || picked.Status != PromptStatus.OK)
            {
                string scope = layers.Count > 0 ? $" — layer {GridScan.Describe(layers)}, cả trong block / xref" : string.Empty;
                var options = new PromptSelectionOptions { MessageForAdding = $"\nQuét chọn vùng lưới{scope}: " };
                picked = ed.GetSelection(options, filter);
            }

            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            // Nét trục / đường gãy của tool (Polyline từ 27/11) và nét mang dữ liệu tool không phải "nét CAD": không thành trục mới, không bị "xóa nét gốc".
            // Trục / bóng / neo lưới của tool trong vùng chọn → ghi lưới của nó (quét cả lưới cũ = nhập chung). Block khác bỏ qua.
            var hits = new List<ObjectId>();
            var nested = new List<Curve2>();
            int nestedSkipped = 0;
            Dictionary<ObjectId, List<IReadOnlyList<Vector2>>> regions = ScanRegions(picked.Value);
            ObjectId[] ids = db.Run(tr =>
            {
                var keep = new List<ObjectId>();
                foreach (ObjectId id in picked.Value.GetObjectIds())
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                    if (obj is Entity entity && (obj is BlockReference || GridAxisCarrier.Is(obj))
                        && GridAxisReader.AnchorOf(tr, entity) is (ObjectId anchor, PlacedGrid _, string _))
                    {
                        hits.Add(anchor);
                    }
                    else if (obj is BlockReference && GridReader.TryRead(tr, obj) != null)
                    {
                        hits.Add(id);
                    }
                    else if (obj is BlockReference reference)
                    {
                        if (layers.Count > 0)
                        {
                            // Xuyên block / xref (13/12) — chỉ phần chạm khung đã chọn bản chèn này.
                            List<IReadOnlyList<Vector2>> frame = regions.TryGetValue(id, out List<IReadOnlyList<Vector2>>? own) ? own : new List<IReadOnlyList<Vector2>>();
                            nestedSkipped += ReadNestedCurves(tr, reference, Matrix3d.Identity, reference.Layer, 0, layers, frame, nested);
                        }
                    }
                    else if (obj is Entity curve && GridScan.Accepts(layers, curve.Layer) && !IsToolCurve(tr, id))
                    {
                        keep.Add(id);
                    }
                }

                return keep.ToArray();
            });
            touched = hits;
            var skipped = new List<string>();
            List<Curve2> curves = db.Run(tr => ReadCurves(tr, ids, skipped));
            int bubbles = nested.RemoveAll(GridScan.IsBubble);
            curves.AddRange(nested);
            if (nestedSkipped > 0)
            {
                skipped.Add($"bỏ qua {nestedSkipped} nét trong block bị kéo giãn lệch (không đọc được đúng hình).");
            }

            if (nested.Count > 0 || bubbles > 0)
            {
                ed.WriteMessage($"\nTP-Arch: {nested.Count} nét trong block / xref" + (bubbles > 0 ? $" (bỏ {bubbles} vòng tròn bóng trục)" : string.Empty) + ".");
            }

            PrintWarnings(ed, skipped);
            if (curves.Count == 0)
            {
                ed.WriteMessage(layers.Count > 0
                    ? $"\nTP-Arch: không có nét nào trên layer {GridScan.Describe(layers)} trong vùng chọn (cần line / arc / circle / polyline nằm trên mặt phẳng XY)."
                    : "\nTP-Arch: không có nét nào dùng được làm trục (cần line / arc / circle / polyline nằm trên mặt phẳng XY).");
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
        /// <param name="covered">Cái tool vừa vẽ đè lên nét gốc — "lưới mới" / "trục cos mới" (Quét cao độ, 13/12).</param>
        private static void OfferEraseCurves(Editor ed, Database db, IReadOnlyCollection<ObjectId> ids, string covered = "lưới mới")
        {
            if (ids.Count == 0 || AskYesNo(ed, $"\nXóa các nét CAD gốc ({covered} đã nằm đè lên)?", defaultYes: false) != true)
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
        /// Kiểm tra lưới (<see cref="GridLint"/>): in danh sách lỗi / cảnh báo; gõ số → zoom tới chỗ đó. Từ mini panel lưới → lưới đang chọn (lưới riêng: lưới của nó); gõ tay →
        /// lưới chung trên lưới đầu tiên của không gian hiện tại.
        /// </summary>
        [CommandMethod(ProjectCommandNames.GridCheck)]
        public void GridCheck()
        {
            Run("kiểm tra lưới", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                long target = ProjectRuntime.AxisPanel?.TakeTarget() ?? 0;
                List<(ObjectId Id, PlacedGrid Grid)> all = db.Run(tr => GridReader.All(tr, db));
                PlacedGrid? chosen = all.Where(b => b.Id.Handle.Value == target).Select(b => b.Grid).FirstOrDefault();
                GridSystem grid = chosen?.Source(service.GetEffective().Grid) ?? service.GetEffective().Grid;
                string label = chosen?.Own == true ? "lưới riêng" : "lưới chung";
                List<GridIssue> issues = GridLint.Check(grid, GridLayout.Compute(grid, new GridLayoutOptions { Tolerances = settings.Grid }), settings.Grid);
                if (issues.Count == 0)
                {
                    ed.WriteMessage($"\nTP-Arch: {label} không có lỗi — {GridTable.Summary(grid)}.");
                    TPArch.UI.Feedback.Toasts.Success("Lưới không có lỗi");
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: {label} có {issues.Count(i => i.IsError)} lỗi, {issues.Count(i => !i.IsError)} cảnh báo:");
                for (int i = 0; i < issues.Count; i++)
                {
                    ed.WriteMessage($"\n  {i + 1}. {(issues[i].IsError ? "Lỗi" : "Cảnh báo")}: {issues[i].Message}");
                }

                ed.WriteMessage("\n  Sửa ở mini panel lưới (bấm một trục) › ▸ Nâng cao › Bảng đầy đủ.");
                TPArch.UI.Feedback.Toasts.Warning($"Lưới có {issues.Count} mục cần xem — dòng lệnh");
                PlacedGrid? placed = chosen ?? all.Select(b => b.Grid).FirstOrDefault();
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
                if (!ReadCurve(tr.GetObject(id, OpenMode.ForRead), curves))
                {
                    flat++;
                }
            }

            if (flat > 0)
            {
                skipped.Add($"bỏ qua {flat} đối tượng không dùng được (chỉ nhận line / arc / circle / polyline nằm trên mặt phẳng XY).");
            }

            return curves;
        }

        /// <summary>Một nét → đường (toạ độ thật) thêm vào <paramref name="curves"/>; loại khác / không nằm trên mặt XY → false. Polyline lật pháp tuyến (block soi gương) đọc theo toạ độ thật.</summary>
        private static bool ReadCurve(DBObject obj, List<Curve2> curves)
        {
            switch (obj)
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
                case Polyline polyline when Math.Abs(Math.Abs(polyline.Normal.Z) - 1) < 1e-9:
                {
                    // Pháp tuyến −Z (polyline trong block soi gương): toạ độ thật từ GetPoint3dAt, cung đổi chiều (bulge đổi dấu) khi nhìn từ +Z.
                    double flip = polyline.Normal.Z > 0 ? 1 : -1;
                    var points = new List<Vector2>();
                    var bulges = new List<double>();
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        Point3d p = polyline.GetPoint3dAt(i);
                        points.Add(new Vector2(p.X, p.Y));
                        bulges.Add(flip * polyline.GetBulgeAt(i));
                    }

                    curves.AddRange(GridCurves.FromPolyline(points, bulges, polyline.Closed));
                    break;
                }

                default:
                    return false;
            }

            return true;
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
