using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Nét CAD → đường cho Nét CAD → trục (<c>TPA_GRID_FROM_CURVES</c>, G2): polyline tách thành từng đoạn thẳng / cung.</summary>
    public static class GridCurves
    {
        /// <summary>
        /// Nét → lưới đặt tại chỗ (toạ độ thật giữ nguyên): nhóm theo <see cref="GridSuggest"/>, nét không gộp được = trục lẻ cố định. Gốc lưới =
        /// điểm gắn nhóm đầu (song song: điểm trên trục đầu; quạt / cung: tâm), góc 0. Không có nét → null.
        /// </summary>
        public static PlacedGrid? Import(IReadOnlyList<Curve2> curves, GridTolerances? tolerances, out List<GridSuggestion> suggestions)
        {
            suggestions = new List<GridSuggestion>();
            if (curves is null || curves.Count == 0)
            {
                return null;
            }

            suggestions = GridSuggest.Suggest(curves, tolerances);
            GridSystem world = GridSuggest.ToSystem(curves, suggestions);
            Vector2 origin = suggestions.Count > 0 ? suggestions[0].Anchor : curves[0].Start;
            PlacedGrid placed = PlacedGrid.FromWorld(world, origin, 0);
            placed.System.Overhang = world.Overhang;
            return placed;
        }

        /// <summary>
        /// Thêm hệ trục từ nét CAD vào lưới chung ĐANG CÓ (G8): nét trùng một trục đã có (cùng phương, cách ≤ <see cref="GridTolerances.LintNearCoincident"/>;
        /// cung cùng tâm + bán kính) bỏ qua; nét còn lại gợi ý nhóm như <see cref="Import"/>, đổi về toạ độ của chỗ đặt <paramref name="placement"/> (lưới
        /// mới nằm đúng chỗ nét trên chỗ đặt đó), thêm vào cuối danh sách. Nhóm mới chỉ kéo dài tới nhau (không cắt nhóm cũ). Tên nối tiếp tên đã có (số
        /// tiếp số lớn nhất, chữ tiếp chữ lớn nhất, trục lẻ "X…" chưa dùng). Lưới chung truyền vào không đổi.
        /// </summary>
        public static GridCurveMerge Merge(GridSystem shared, PlacedGrid placement, IReadOnlyList<Curve2> curves, GridTolerances? tolerances)
        {
            if (shared is null)
            {
                throw new ArgumentNullException(nameof(shared));
            }

            if (placement is null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            var result = new GridCurveMerge(shared.Clone());
            List<Curve2> existing = placement.With(shared).Layout(0, tol).Axes.Select(a => a.Curve).ToList();
            var fresh = new List<Curve2>();
            foreach (Curve2 curve in curves ?? Array.Empty<Curve2>())
            {
                if (existing.Any(e => Covers(e, curve, tol)) || fresh.Any(f => Covers(f, curve, tol)))
                {
                    result.Skipped++;
                }
                else
                {
                    fresh.Add(curve);
                }
            }

            if (fresh.Count == 0)
            {
                return result;
            }

            result.Suggestions.AddRange(GridSuggest.Suggest(fresh, tol));
            GridSystem local = PlacedGrid.FromWorld(GridSuggest.ToSystem(fresh, result.Suggestions), placement.Origin, placement.Angle).System;
            GridSystem merged = result.System;
            foreach (GridGroup group in local.Groups)
            {
                merged.Groups.Add(group);
                result.NewIds.Add(group.Id);
            }

            foreach (GridAxisDef axis in local.Axes)
            {
                axis.Name = NextName(merged, axis.Name);
                merged.Axes.Add(axis);
                result.Added++;
                if (string.IsNullOrEmpty(axis.Group))
                {
                    result.NewIds.Add(axis.Id);
                }
            }

            return result;
        }

        /// <summary>
        /// Thứ tự nhập nét vào lưới (13/12): nét thẳng gom theo phương (làm tròn 1°, toạ độ của lưới), trong mỗi phương theo vị trí — nét gần đứng trái → phải, nét gần ngang dưới →
        /// trên — để nhiều nét cùng dãy nối tiếp tên (7, 8, 9) thay vì chen giữa nhau thành trục phụ; cung đi sau, giữ thứ tự cũ.
        /// </summary>
        public static List<Curve2> InOrder(IEnumerable<Curve2> curves, PlacedGrid placement)
        {
            if (placement is null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            return (curves ?? Array.Empty<Curve2>()).Where(c => c != null).Select((c, i) =>
            {
                if (c.IsArc)
                {
                    return (Curve: c, Arc: 1, Bucket: 0.0, Key: (double)i);
                }

                Vector2 a = placement.ToLocal(c.Start), b = placement.ToLocal(c.End), mid = (a + b) / 2;
                double angle = Math.Atan2(b.Y - a.Y, b.X - a.X);
                angle = ((angle % Math.PI) + Math.PI) % Math.PI; // [0, π)
                double bucket = Math.Round(Angles.ToDegrees(angle)) % 180;
                bool upright = Math.Abs(b.Y - a.Y) >= Math.Abs(b.X - a.X);
                return (Curve: c, Arc: 0, Bucket: bucket, Key: upright ? mid.X : mid.Y);
            }).OrderBy(x => x.Arc).ThenBy(x => x.Bucket).ThenBy(x => x.Key).Select(x => x.Curve).ToList();
        }

        /// <summary>
        /// Quét lưới có cả lưới cũ + nét mới (người dùng 06/12: "quét qua cả hệ đã có và 3 nét mới kia thì … nhập chung vào hệ lưới bên cạnh, các trục tự đánh thêm
        /// số, trục ngang kéo dài ra ôm luôn"): nét thẳng SONG SONG một nhóm song song của <paramref name="system"/> thành trục MỚI CỦA NHÓM ĐÓ (nối sau trục cuối → tên tiếp
        /// "E → F", trước trục đầu → tên tiếp + dời điểm gắn, giữa hai trục → trục phụ "B → Ba") — nhóm cắt nó tự kéo dài tới (độ dài tự động); nét trùng trục đã có bỏ qua;
        /// nét còn lại (xiên, cung) → nhóm mới như <see cref="Merge"/>. Lưới truyền vào không đổi.
        /// </summary>
        public static GridCurveMerge Absorb(GridSystem system, PlacedGrid placement, IReadOnlyList<Curve2> curves, GridTolerances? tolerances)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (placement is null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            double near = Math.Max(tol.LintNearCoincident, Tolerance.Length);
            double sinParallel = Math.Sin(Angles.ToRadians(Math.Max(tol.ParallelDegrees, 0.01)));
            GridSystem work = system.Clone();
            var leftover = new List<Curve2>();
            var extendedIds = new List<string>();
            int skipped = 0;
            foreach (Curve2 curve in InOrder(curves ?? Array.Empty<Curve2>(), placement)) // theo vị trí, không theo thứ tự chọn (13/12: quét xref nhiều nét → 7, 8, 9 chứ không 6a, 6aa)
            {
                List<Curve2> existing = placement.With(work).Layout(0, tol).Axes.Select(a => a.Curve).ToList();
                if (existing.Any(e => Covers(e, curve, tol)))
                {
                    skipped++;
                    continue;
                }

                if (curve.IsArc || leftover.Any(f => Covers(f, curve, tol)))
                {
                    leftover.Add(curve);
                    continue;
                }

                Vector2 a = placement.ToLocal(curve.Start);
                Vector2 b = placement.ToLocal(curve.End);
                Vector2 d = (b - a).Normalized();
                GridLayoutResult local = new PlacedGrid(work, 0, 0, 0).Layout(0, tol);
                (GridGroup Group, double Offset, double Gap)? best = null;
                foreach (GridGroup group in work.Groups.Where(g => g.Kind == GridGroupKind.Parallel))
                {
                    List<GridAxisDef> members = work.AxesOf(group.Id).ToList();
                    if (members.Count == 0 || !(local.Axis(members[0].Id) is LaidOutAxis first))
                    {
                        continue;
                    }

                    Vector2 u = Angles.Direction(group.Angle);
                    Vector2 n = Normal(group);
                    if (Math.Abs(u.Cross(d)) > sinParallel)
                    {
                        continue;
                    }

                    double offset = n.Dot(a - first.Curve.Start);
                    if (Math.Abs(n.Dot(b - first.Curve.Start) - offset) > near)
                    {
                        continue; // hai đầu nét không cùng khoảng (xiên nhẹ quá dung sai khoảng)
                    }

                    List<double> positions = Positions(group, members.Count);
                    double gap = Math.Max(0, Math.Max(positions[0] - offset, offset - positions[positions.Count - 1])); // ngoài dãy bao xa (0 = nằm trong dãy)
                    if (best is null || gap < best.Value.Gap)
                    {
                        best = (group, offset, gap);
                    }
                }

                if (best is null)
                {
                    leftover.Add(curve);
                    continue;
                }

                extendedIds.Add(InsertParallel(work, best.Value.Group, best.Value.Offset, near));
            }

            GridCurveMerge result;
            if (leftover.Count > 0)
            {
                result = Merge(work, placement, leftover, tol);
                result.Skipped += skipped;
                List<GridGroup> before = system.Groups.Where(g => g.Kind == GridGroupKind.Parallel && system.AxesOf(g.Id).Count > 0)
                    .Select(g => result.System.FindGroup(g.Id)).Where(g => g != null).Select(g => g!).ToList();
                foreach (GridAxisDef lone in result.NewIds.Select(id => result.System.FindAxis(id)).Where(a => a?.Line is List<double> l && l.Count == 4 && a.Group is null).ToList()!)
                {
                    // Một nét thẳng lẻ → nhóm song song một trục (để kéo dài / gióng bóng / đặt tên như nhóm xiên).
                    List<double> line = lone!.Line!;
                    var single = new GridGroup
                    {
                        KindText = GridGroup.ParallelKind,
                        Anchor = GridAnchor.AtPoint(line[0], line[1]),
                        Angle = Math.Atan2(line[3] - line[1], line[2] - line[0]),
                    };
                    result.System.Groups.Add(single);
                    lone.Line = null;
                    lone.Group = single.Id;
                    result.NewIds[result.NewIds.IndexOf(lone.Id)] = single.Id;
                }

                foreach (GridGroup group in result.NewIds.Select(id => result.System.FindGroup(id)).Where(g => g != null && g.Kind == GridGroupKind.Parallel).ToList()!)
                {
                    FitNewGroup(result.System, group!, before);
                }
            }
            else
            {
                result = new GridCurveMerge(work) { Skipped = skipped };
            }

            result.Added += extendedIds.Count;
            result.Extended = extendedIds.Count;
            result.NewIds.InsertRange(0, extendedIds);
            return result;
        }

        /// <summary>
        /// Nhóm nét xiên mới nhập vào lưới (người dùng 06/12: "tự động nhận biết trục xiên đang ở vị trí nào để có bóng trục chuẩn, và kéo lưới ôm chuẩn"): cùng khối với các
        /// nhóm CẮT nó (lệch ≥ 45° — <see cref="GridGroup.Crosses"/>: trục xiên kéo dài qua các trục đó, các trục đó kéo dài ôm tới trục xiên); đoạn thò chia sin góc cắt để bóng
        /// thẳng hàng bóng các trục vuông góc; tên theo dãy gần cùng phương nhất (A–E → F, G, H theo chiều tăng tên của dãy đó).
        /// </summary>
        private static void FitNewGroup(GridSystem system, GridGroup group, IReadOnlyList<GridGroup> existing)
        {
            Vector2 u = Angles.Direction(group.Angle);
            GridGroup? reference = null;
            double bestCos = Math.Cos(Math.PI / 4);
            var crossing = new List<(GridGroup Group, double Sin)>();
            foreach (GridGroup other in existing)
            {
                Vector2 v = Angles.Direction(other.Angle);
                double cos = Math.Abs(u.Dot(v));
                if (cos >= bestCos)
                {
                    reference = other;
                    bestCos = cos;
                }
                else
                {
                    crossing.Add((other, Math.Abs(u.Cross(v))));
                }
            }

            foreach ((GridGroup other, double _) in crossing.Where(c => !group.Crosses.Contains(c.Group.Id)))
            {
                group.Crosses.Add(other.Id);
            }

            List<GridAxisDef> axes = system.AxesOf(group.Id).ToList();
            if (crossing.Count > 0)
            {
                double sin = crossing.Max(c => c.Sin);
                if (sin > 0.1 && sin < 1 - 1e-9)
                {
                    double over = system.Overhang / sin; // khoảng vuông góc từ trục cắt tới đầu trục = đoạn thò chung → bóng thẳng hàng
                    foreach (GridAxisDef axis in axes)
                    {
                        axis.StartOverhang = over;
                        axis.EndOverhang = over;
                    }
                }
            }

            if (reference is null)
            {
                return;
            }

            string last = system.AxesOf(reference.Id).Last().Name.Trim();
            bool letters = GridNameSequence.LetterIndex(last) != null;
            bool numbers = long.TryParse(last, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _);
            if (!letters && !numbers)
            {
                return;
            }

            Vector2 n = Normal(reference);
            GridLayoutResult local = new PlacedGrid(system, 0, 0, 0).Layout(0, null);
            List<GridAxisDef> ordered = axes.OrderBy(a => local.Axis(a.Id) is LaidOutAxis laid ? n.Dot(laid.Curve.PointAt(0.5)) : 0).ToList();
            foreach (GridAxisDef axis in ordered)
            {
                axis.Name = string.Empty;
            }

            foreach (GridAxisDef axis in ordered)
            {
                axis.Name = letters ? GridNameSequence.NextLetter(system) : GridNameSequence.NextNumber(system);
            }
        }

        private static Vector2 Normal(GridGroup group)
        {
            Vector2 u = Angles.Direction(group.Angle);
            return group.StacksRight ? new Vector2(u.Y, -u.X) : u.PerpendicularLeft();
        }

        /// <summary>Khoảng của từng trục nhóm song song tính từ trục đầu (cộng dồn khoảng; thiếu khoảng = 0).</summary>
        private static List<double> Positions(GridGroup group, int count)
        {
            var positions = new List<double> { 0 };
            for (int i = 1; i < count; i++)
            {
                positions.Add(positions[i - 1] + (i - 1 < group.Spacings.Count ? group.Spacings[i - 1] : 0));
            }

            return positions;
        }

        /// <summary>Thêm một trục vào nhóm song song ở khoảng <paramref name="offset"/> (tính từ trục đầu); trả mã trục mới.</summary>
        private static string InsertParallel(GridSystem system, GridGroup group, double offset, double near)
        {
            List<GridAxisDef> members = system.AxesOf(group.Id).ToList();
            List<double> positions = Positions(group, members.Count);
            while (group.Spacings.Count < members.Count - 1)
            {
                group.Spacings.Add(0);
            }

            if (group.Spacings.Count > members.Count - 1)
            {
                group.Spacings.RemoveRange(members.Count - 1, group.Spacings.Count - (members.Count - 1));
            }

            var axis = new GridAxisDef { Group = group.Id };
            if (offset > positions[positions.Count - 1])
            {
                GridAxisDef last = members[members.Count - 1];
                axis.Name = NextInSequence(system, last.Name);
                group.Spacings.Add(offset - positions[positions.Count - 1]);
                system.Axes.Insert(system.Axes.IndexOf(last) + 1, axis);
            }
            else if (offset < positions[0])
            {
                // Trước trục đầu: trục đầu phải đi qua điểm gắn → dời điểm gắn; nhóm cùng điểm gắn cũ ghi vào Crosses để vẫn kéo dài tới nhau.
                GridAnchor? old = group.Anchor;
                var siblings = system.Groups.Where(h => h.Id != group.Id && old != null && old.SameAs(h.Anchor)).Select(h => h.Id).ToList();
                Vector2 start = old?.Point is List<double> p && p.Count == 2
                    ? new Vector2(p[0], p[1])
                    : new PlacedGrid(system, 0, 0, 0).Layout(0, null).Axis(members[0].Id)?.Curve.Start ?? new Vector2(0, 0);
                Vector2 moved = start + (Normal(group) * offset);
                group.Anchor = GridAnchor.AtPoint(moved.X, moved.Y);
                foreach (string sibling in siblings.Where(id => !group.Crosses.Contains(id)))
                {
                    group.Crosses.Add(sibling);
                }

                axis.Name = NextInSequence(system, members[0].Name);
                group.Spacings.Insert(0, -offset);
                system.Axes.Insert(system.Axes.IndexOf(members[0]), axis);
            }
            else
            {
                int i = 0;
                while (i < positions.Count - 2 && offset > positions[i + 1])
                {
                    i++;
                }

                axis.Name = GridNameSequence.SubName(system, members[i].Name);
                double span = group.Spacings[i];
                group.Spacings[i] = offset - positions[i];
                group.Spacings.Insert(i + 1, span - group.Spacings[i]);
                system.Axes.Insert(system.Axes.IndexOf(members[i]) + 1, axis);
            }

            return axis.Id;
        }

        /// <summary>Tên trục nối dãy: dãy chữ → chữ tiếp chưa dùng, dãy số → số tiếp chưa dùng, còn lại → tên kế (không trùng).</summary>
        private static string NextInSequence(GridSystem system, string neighbour)
        {
            string name = (neighbour ?? string.Empty).Trim();
            if (long.TryParse(name, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                return GridNameSequence.NextNumber(system);
            }

            if (GridNameSequence.LetterIndex(name) != null)
            {
                return GridNameSequence.NextLetter(system);
            }

            var used = new HashSet<string>(system.Axes.Select(a => a.Name.Trim()), StringComparer.OrdinalIgnoreCase);
            string next = GridNameSequence.Next(name);
            for (int k = 0; k < 100 && used.Contains(next); k++)
            {
                next = GridNameSequence.Next(next);
            }

            return next;
        }

        /// <summary>Tên cho trục mới thêm vào <paramref name="system"/>: số → số tiếp theo, chữ → chữ tiếp theo, còn lại → "X&lt;n&gt;" chưa dùng.</summary>
        private static string NextName(GridSystem system, string suggested)
        {
            string name = (suggested ?? string.Empty).Trim();
            if (long.TryParse(name, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                return GridNameSequence.NextNumber(system);
            }

            if (GridNameSequence.LetterIndex(name) != null)
            {
                return GridNameSequence.NextLetter(system);
            }

            var used = new HashSet<string>(system.Axes.Select(a => a.Name.Trim()), StringComparer.OrdinalIgnoreCase);
            for (int k = 1; ; k++)
            {
                string free = "X" + k.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!used.Contains(free))
                {
                    return free;
                }
            }
        }

        /// <summary>Nét <paramref name="curve"/> nằm trên trục <paramref name="axis"/> (đường thẳng: cùng phương + hai đầu sát đường; cung: cùng tâm + bán kính).</summary>
        public static bool Covers(Curve2 axis, Curve2 curve, GridTolerances? tolerances = null)
        {
            if (axis is null || curve is null || axis.IsArc != curve.IsArc)
            {
                return false;
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            double near = Math.Max(tol.LintNearCoincident, Tolerance.Length);
            if (axis.IsArc)
            {
                return axis.Center.DistanceTo(curve.Center) <= near && Math.Abs(axis.Radius - curve.Radius) <= near;
            }

            Vector2 u = axis.End - axis.Start;
            double length = u.Length;
            if (length < Tolerance.Length)
            {
                return false;
            }

            u = u / length;
            double Off(Vector2 p) => Math.Abs(u.Cross(p - axis.Start));
            return Off(curve.Start) <= near && Off(curve.End) <= near;
        }

        /// <summary>Mô tả ngắn kết quả nhập ("2 nhóm song song, 1 quạt, 3 trục lẻ").</summary>
        public static string Describe(GridSystem system)
        {
            var parts = new List<string>();
            int parallel = system.Groups.Count(g => g.Kind == GridGroupKind.Parallel);
            int radial = system.Groups.Count(g => g.Kind == GridGroupKind.Radial);
            int arcs = system.Groups.Count(g => g.Kind == GridGroupKind.Concentric);
            int free = system.Axes.Count(a => string.IsNullOrEmpty(a.Group));
            if (parallel > 0)
            {
                parts.Add($"{parallel} nhóm song song");
            }

            if (radial > 0)
            {
                parts.Add($"{radial} nhóm quạt");
            }

            if (arcs > 0)
            {
                parts.Add($"{arcs} nhóm cung");
            }

            if (free > 0)
            {
                parts.Add($"{free} trục lẻ");
            }

            return parts.Count == 0 ? "không có trục" : string.Join(", ", parts);
        }

        /// <summary>
        /// Các đoạn của polyline: đỉnh <paramref name="points"/>, độ phồng <paramref name="bulges"/> (bulge = tan(góc ở tâm / 4), dương = ngược chiều kim
        /// đồng hồ) tại đỉnh đầu của mỗi đoạn; đoạn quá ngắn bỏ qua.
        /// </summary>
        public static List<Curve2> FromPolyline(IReadOnlyList<Vector2> points, IReadOnlyList<double>? bulges, bool closed)
        {
            if (points is null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            var result = new List<Curve2>();
            int segments = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < segments; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                if (a.DistanceTo(b) < Tolerance.Length)
                {
                    continue;
                }

                double bulge = bulges != null && i < bulges.Count ? bulges[i] : 0;
                result.Add(Math.Abs(bulge) < 1e-9 ? Curve2.Line(a, b) : FromBulge(a, b, bulge));
            }

            return result;
        }

        /// <summary>Cung từ <paramref name="a"/> tới <paramref name="b"/> theo bulge (Curve2 luôn quét ngược chiều kim đồng hồ).</summary>
        public static Curve2 FromBulge(Vector2 a, Vector2 b, double bulge)
        {
            double theta = 4 * Math.Atan(Math.Abs(bulge));
            double chord = a.DistanceTo(b);
            double radius = chord / (2 * Math.Sin(theta / 2));
            Vector2 from = bulge > 0 ? a : b;
            Vector2 to = bulge > 0 ? b : a;

            // Tâm nằm bên trái dây from → to (quét ngược chiều kim đồng hồ), cách trung điểm r·cos(θ/2) (θ > π → sang phải).
            Vector2 mid = (from + to) * 0.5;
            Vector2 u = (to - from) / chord;
            double h = radius * Math.Cos(theta / 2);
            Vector2 center = mid + (u.PerpendicularLeft() * h);
            double start = Math.Atan2(from.Y - center.Y, from.X - center.X);
            return Curve2.Arc(center, radius, start, theta);
        }
    }

    /// <summary>Kết quả <see cref="GridCurves.Merge"/>: lưới chung sau khi thêm + số trục thêm / nét bỏ qua + mã dòng mới (nhóm, trục lẻ).</summary>
    public sealed class GridCurveMerge
    {
        public GridCurveMerge(GridSystem system)
        {
            System = system ?? throw new ArgumentNullException(nameof(system));
        }

        public GridSystem System { get; }

        public List<GridSuggestion> Suggestions { get; } = new List<GridSuggestion>();

        /// <summary>Số trục nối vào nhóm song song đã có (<see cref="GridCurves.Absorb"/>) — đã tính trong <see cref="Added"/>.</summary>
        public int Extended { get; internal set; }

        /// <summary>Số trục thêm vào lưới chung.</summary>
        public int Added { get; internal set; }

        /// <summary>Số nét bỏ qua vì trùng trục đã có / trùng nét khác.</summary>
        public int Skipped { get; internal set; }

        /// <summary>Mã các dòng mới của bảng lưới (nhóm mới + trục lẻ mới), theo thứ tự thêm.</summary>
        public List<string> NewIds { get; } = new List<string>();
    }
}
