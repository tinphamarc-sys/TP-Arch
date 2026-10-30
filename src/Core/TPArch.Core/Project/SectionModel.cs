using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>Loại khung đứng: mặt cắt (cắt qua công trình) hoặc mặt đứng (nhìn từ ngoài, không cắt) — R5b.</summary>
    public static class SectionKinds
    {
        public const string Section = "section";

        public const string Elevation = "elevation";

        public static bool IsElevation(string? kind) => string.Equals(kind, Elevation, StringComparison.Ordinal);
    }

    /// <summary>Loại cấu kiện trong mặt cắt (chọn layer / thứ tự vẽ).</summary>
    public static class SolidKinds
    {
        public const string Wall = "wall";

        public const string Column = "column";

        public const string Beam = "beam";

        public const string Slab = "slab";

        /// <summary>Lớp trát / hoàn thiện tường (chặng M7).</summary>
        public const string Finish = "finish";

        /// <summary>Cánh cửa đi trong lỗ mở (chặng M7 / M8 — mặt đứng thấy cửa).</summary>
        public const string Door = "door";

        /// <summary>Kính cửa sổ trong lỗ mở.</summary>
        public const string Window = "window";

        /// <summary>Đồ nội thất (khai triển nội thất, chặng M8).</summary>
        public const string Furniture = "furniture";
    }

    /// <summary>Lỗ mở của một đoạn tường: A → B trên tim đoạn (mặt bằng), cao độ đáy / đỉnh tuyệt đối (mm).</summary>
    public sealed class SolidOpening
    {
        public SolidOpening(Vector2 a, Vector2 b, double bottom, double top)
        {
            A = a;
            B = b;
            Bottom = bottom;
            Top = top;
        }

        public Vector2 A { get; }

        public Vector2 B { get; }

        public double Bottom { get; }

        public double Top { get; }

        public SolidOpening Map(Func<Vector2, Vector2> map) => new SolidOpening(map(A), map(B), Bottom, Top);
    }

    /// <summary>
    /// Khối đứng của một cấu kiện: đường bao mặt bằng (đa giác) × cao độ đáy → đỉnh. Tường tách theo đoạn (mỗi đoạn một khối có lỗ mở),
    /// cột / dầm / sàn mỗi cái một khối. Mọi hình chiếu lên mặt phẳng cắt là hình chữ nhật thẳng góc → che khuất tính bằng khoảng 1D.
    /// </summary>
    public sealed class SectionSolid
    {
        public SectionSolid(string kind, IReadOnlyList<Vector2> footprint, double bottom, double top, IEnumerable<SolidOpening>? openings = null)
        {
            Kind = kind;
            Footprint = footprint?.ToList() ?? new List<Vector2>();
            Bottom = Math.Min(bottom, top);
            Top = Math.Max(bottom, top);
            Openings = openings?.ToList() ?? new List<SolidOpening>();
        }

        /// <summary>Khối dây cung của tường cong (G5): <paramref name="arc"/> = khóa của cung, <paramref name="sequence"/> = thứ tự dây cung trong cung.</summary>
        public SectionSolid(string kind, IReadOnlyList<Vector2> footprint, double bottom, double top, IEnumerable<SolidOpening>? openings, string arc, int sequence)
            : this(kind, footprint, bottom, top, openings)
        {
            Arc = arc ?? string.Empty;
            Sequence = sequence;
        }

        public string Kind { get; }

        /// <summary>
        /// Khóa cung (G5): các khối dây cung liền nhau của CÙNG một đoạn tường cong có cùng khóa — mặt đứng gộp lại thành một hình (không vạch ở
        /// chỗ nối dây cung), dim chi tiết bỏ qua. Rỗng = khối thường.
        /// </summary>
        public string Arc { get; } = string.Empty;

        /// <summary>Thứ tự dây cung trong cung (gộp chỉ các dây cung liền nhau).</summary>
        public int Sequence { get; }

        public bool Curved => Arc.Length > 0;

        public List<Vector2> Footprint { get; }

        public double Bottom { get; }

        public double Top { get; }

        public List<SolidOpening> Openings { get; }

        public Vector2 Centroid => Footprint.Count == 0
            ? Vector2.Zero
            : new Vector2(Footprint.Average(p => p.X), Footprint.Average(p => p.Y));

        /// <summary>Đổi toạ độ mặt bằng (vd. toàn cục → cục bộ lưới của tầng).</summary>
        /// <summary>Mã vật liệu (tường: vật liệu tường; bê tông; hoàn thiện…) — hatch mặt cắt / bề mặt theo vật liệu (chặng M7). Rỗng = theo loại.</summary>
        public string Material { get; private set; } = string.Empty;

        /// <summary>Tên hiển thị (ghi chú vật liệu trên khai triển, chặng M8).</summary>
        public string Label { get; private set; } = string.Empty;

        public SectionSolid WithMaterial(string? material, string? label = null)
        {
            Material = material ?? string.Empty;
            Label = label ?? Label;
            return this;
        }

        /// <summary>Đổi toạ độ mặt bằng (vd. toàn cục → cục bộ lưới của tầng).</summary>
        public SectionSolid Map(Func<Vector2, Vector2> map) =>
            new SectionSolid(Kind, Footprint.Select(map).ToList(), Bottom, Top, Openings.Select(o => o.Map(map)), Arc, Sequence)
                .WithMaterial(Material, Label);
    }

    /// <summary>Hình chữ nhật trên khung đứng (toạ độ khung: X dọc đường cắt, Y = cos mm).</summary>
    public sealed class SectionRect
    {
        public SectionRect(double x0, double x1, double y0, double y1, string kind = "", string material = "")
        {
            Material = material ?? string.Empty;
            X0 = Math.Min(x0, x1);
            X1 = Math.Max(x0, x1);
            Y0 = Math.Min(y0, y1);
            Y1 = Math.Max(y0, y1);
            Kind = kind ?? string.Empty;
        }

        public double X0 { get; }

        public double X1 { get; }

        public double Y0 { get; }

        public double Y1 { get; }

        public string Kind { get; }

        /// <summary>Mã vật liệu của khối sinh ra ô này (<see cref="SectionSolid.Material"/>).</summary>
        public string Material { get; }

        public double Width => X1 - X0;

        public double Height => Y1 - Y0;

        public IReadOnlyList<Vector2> Corners => new[]
        {
            new Vector2(X0, Y0), new Vector2(X1, Y0), new Vector2(X1, Y1), new Vector2(X0, Y1),
        };

        public IEnumerable<Segment2> Edges()
        {
            yield return new Segment2(new Vector2(X0, Y0), new Vector2(X1, Y0));
            yield return new Segment2(new Vector2(X1, Y0), new Vector2(X1, Y1));
            yield return new Segment2(new Vector2(X0, Y1), new Vector2(X1, Y1));
            yield return new Segment2(new Vector2(X0, Y0), new Vector2(X0, Y1));
        }
    }

    /// <summary>Kết quả: phần bị cắt (tô đặc + nét đậm) và nét nhìn thấy phía sau (nét mảnh, đã bỏ phần bị che).</summary>
    /// <summary>Một mặt nhìn thấy phía sau trên mặt đứng / khai triển: ô của khối + lỗ mở + độ sâu + nhãn (chặng M8).</summary>
    public sealed class SectionFace
    {
        public SectionFace(SectionRect rect, IEnumerable<SectionRect> holes, double depth, string label)
        {
            Rect = rect;
            Holes = holes?.ToList() ?? new List<SectionRect>();
            Depth = depth;
            Label = label ?? string.Empty;
        }

        public SectionRect Rect { get; }

        public List<SectionRect> Holes { get; }

        public double Depth { get; }

        public string Label { get; }
    }

    public sealed class SectionDrawing
    {
        public List<SectionRect> Cuts { get; } = new List<SectionRect>();

        /// <summary>Viền vùng cắt (đã bỏ phần nằm trong vùng cắt khác).</summary>
        public List<Segment2> CutOutline { get; } = new List<Segment2>();

        public List<Segment2> Beyond { get; } = new List<Segment2>();

        /// <summary>
        /// Mặt nhìn thấy phía sau (mỗi khối không bị cắt một ô, kèm vật liệu, loại, độ sâu, nhãn) — hatch bề mặt / ghi chú vật liệu ở mặt đứng và
        /// khai triển (chặng M8). Xếp từ xa → gần.
        /// </summary>
        public List<SectionFace> Faces { get; } = new List<SectionFace>();
    }

    /// <summary>
    /// Dựng mặt cắt / mặt đứng từ khối cấu kiện (thuần, test <c>SectionModelTests</c>, spec docs/specs/project/sections.md).
    /// Hệ quy chiếu: đường cắt start → end (cùng toạ độ với đường bao), station s = (p − start)·u, độ sâu d = (p − start)·n với n chỉ về
    /// PHÍA NHÌN. Khung: X = DrawingX(s) (lật khi nhìn phải), Y = cos.
    /// </summary>
    public static class SectionCutter
    {
        /// <summary>Dung sai che khuất / nối nét (mm).</summary>
        public const double Tol = 0.5;

        /// <summary>Lỗ mở chiếu lên mặt cắt hẹp hơn tỷ lệ này so với bề rộng thật → bỏ (tường gần vuông góc mặt cắt).</summary>
        public const double MinOpeningRatio = 0.3;

        private sealed class Item
        {
            public SectionRect Rect = null!;

            public double Depth;

            public List<SectionRect> Holes = new List<SectionRect>();

            public string Arc = string.Empty;

            public int Sequence;

            public string Label = string.Empty;
        }

        /// <summary>
        /// <paramref name="cut"/> = false (mặt đứng): không cắt gì, mọi khối phía nhìn là hình chiếu. Khối nằm hẳn sau lưng người nhìn
        /// (độ sâu lớn nhất ≤ 0) bị bỏ. Nét chỉ lấy trong đoạn 0 … chiều dài đường cắt.
        /// </summary>
        public static SectionDrawing Build(Vector2 start, Vector2 end, bool lookLeft, IEnumerable<SectionSolid> solids, bool cut = true) =>
            Build(start, end, lookLeft, solids, cut, double.PositiveInfinity);

        /// <param name="maxDepth">Giới hạn độ sâu nhìn (mm, chặng M7): khối có điểm gần nhất xa hơn thì bỏ.</param>
        public static SectionDrawing Build(Vector2 start, Vector2 end, bool lookLeft, IEnumerable<SectionSolid> solids, bool cut, double maxDepth)
        {
            var drawing = new SectionDrawing();
            double length = start.DistanceTo(end);
            if (length < 1 || solids is null)
            {
                return drawing;
            }

            Vector2 u = (end - start) / length;
            Vector2 n = lookLeft ? u.PerpendicularLeft() : -u.PerpendicularLeft();
            double X(double s) => SectionRules.DrawingX(s, length, lookLeft);
            double Station(Vector2 p) => (p - start).Dot(u);
            double Depth(Vector2 p) => (p - start).Dot(n);

            var items = new List<Item>();
            foreach (SectionSolid solid in solids)
            {
                if (solid.Footprint.Count < 3 || solid.Top - solid.Bottom < Tol)
                {
                    continue;
                }

                double[] depths = solid.Footprint.Select(Depth).ToArray();
                if (depths.Max() <= Tol)
                {
                    continue; // sau lưng người nhìn
                }

                if (depths.Min() > maxDepth)
                {
                    continue; // quá độ sâu nhìn
                }

                bool isCut = false;
                if (cut)
                {
                    foreach ((double s0, double s1) in CutIntervals(solid.Footprint, depths, solid.Footprint.Select(Station).ToArray()))
                    {
                        double a = Math.Max(0, s0);
                        double b = Math.Min(length, s1);
                        if (b - a < Tol)
                        {
                            continue;
                        }

                        isCut = true;
                        Vector2 mid = start + (u * ((a + b) / 2));
                        foreach ((double y0, double y1) in Subtract(solid.Bottom, solid.Top, OpeningsAt(solid, mid)))
                        {
                            drawing.Cuts.Add(new SectionRect(X(a), X(b), y0, y1, solid.Kind, solid.Material));
                        }
                    }
                }

                // Khối bị cắt: phần phía sau trùng chỗ phần cắt (tường, cột, dầm) — chỉ sàn còn dải phía sau đáng vẽ.
                if (isCut && solid.Kind != SolidKinds.Slab)
                {
                    continue;
                }

                double[] stations = solid.Footprint.Select(Station).ToArray();
                double lo = Math.Max(0, stations.Min());
                double hi = Math.Min(length, stations.Max());
                if (hi - lo < Tol)
                {
                    continue;
                }

                var item = new Item
                {
                    Rect = new SectionRect(X(lo), X(hi), solid.Bottom, solid.Top, solid.Kind, solid.Material),
                    Depth = Math.Max(0, depths.Min()),
                    Arc = solid.Arc,
                    Sequence = solid.Sequence,
                    Label = solid.Label,
                };
                foreach (SolidOpening opening in solid.Openings)
                {
                    double sa = Station(opening.A);
                    double sb = Station(opening.B);
                    if (Math.Abs(sa - sb) < MinOpeningRatio * opening.A.DistanceTo(opening.B))
                    {
                        continue;
                    }

                    double ha = Math.Max(lo, Math.Min(sa, sb));
                    double hb = Math.Min(hi, Math.Max(sa, sb));
                    double y0 = Math.Max(solid.Bottom, opening.Bottom);
                    double y1 = Math.Min(solid.Top, opening.Top);
                    if (hb - ha >= Tol && y1 - y0 >= Tol)
                    {
                        item.Holes.Add(new SectionRect(X(ha), X(hb), y0, y1));
                    }
                }

                // Dây cung liền trước của cùng cung (G5) → gộp thành một hình: không vạch đứng ở chỗ nối dây cung, lỗ mở trải nhiều dây cung liền lại.
                Item? previous = items.Count > 0 ? items[items.Count - 1] : null;
                if (previous != null && item.Arc.Length > 0 && previous.Arc == item.Arc && item.Sequence == previous.Sequence + 1)
                {
                    previous.Rect = new SectionRect(
                        Math.Min(previous.Rect.X0, item.Rect.X0), Math.Max(previous.Rect.X1, item.Rect.X1), previous.Rect.Y0, previous.Rect.Y1, previous.Rect.Kind,
                        previous.Rect.Material);
                    previous.Depth = Math.Min(previous.Depth, item.Depth);
                    previous.Sequence = item.Sequence;
                    previous.Holes = MergeHoles(previous.Holes.Concat(item.Holes));
                    continue;
                }

                items.Add(item);
            }

            // Viền vùng cắt: bỏ phần nằm TRONG (lòng) vùng cắt khác.
            for (int i = 0; i < drawing.Cuts.Count; i++)
            {
                SectionRect rect = drawing.Cuts[i];
                var others = drawing.Cuts.Where((r, j) => j != i).Select(r => Shrink(r, Tol)).ToList();
                foreach (Segment2 edge in rect.Edges())
                {
                    drawing.CutOutline.AddRange(Visible(edge, others));
                }
            }

            // Nét phía sau: bỏ phần bị vùng cắt hoặc khối gần hơn (kể cả cùng độ sâu — nối liền mạch hai đoạn tường thẳng hàng) che.
            List<SectionRect> cutCover = drawing.Cuts.Select(r => Grow(r, Tol)).ToList();
            var beyond = new List<Segment2>();
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                var cover = new List<SectionRect>(cutCover);
                for (int j = 0; j < items.Count; j++)
                {
                    if (j != i && items[j].Depth <= item.Depth + Tol)
                    {
                        cover.Add(Grow(items[j].Rect, Tol));
                    }
                }

                foreach (Segment2 edge in item.Rect.Edges().Concat(item.Holes.SelectMany(h => h.Edges())))
                {
                    beyond.AddRange(Visible(edge, cover));
                }
            }

            drawing.Beyond.AddRange(Merge(beyond));
            foreach (Item item in items.OrderByDescending(i => i.Depth))
            {
                drawing.Faces.Add(new SectionFace(item.Rect, item.Holes, item.Depth, item.Label));
            }

            List<Segment2> outline = Merge(drawing.CutOutline);
            drawing.CutOutline.Clear();
            drawing.CutOutline.AddRange(outline);
            return drawing;
        }

        /// <summary>Gộp các ô lỗ mở cùng cao độ chạm / chồng nhau theo phương ngang (lỗ mở trải nhiều dây cung — G5).</summary>
        private static List<SectionRect> MergeHoles(IEnumerable<SectionRect> holes)
        {
            var result = new List<SectionRect>();
            foreach (SectionRect h in holes.OrderBy(h => h.Y0).ThenBy(h => h.Y1).ThenBy(h => h.X0))
            {
                SectionRect? last = result.Count > 0 ? result[result.Count - 1] : null;
                if (last != null && Math.Abs(last.Y0 - h.Y0) <= Tol && Math.Abs(last.Y1 - h.Y1) <= Tol && h.X0 <= last.X1 + (2 * Tol))
                {
                    result[result.Count - 1] = new SectionRect(last.X0, Math.Max(last.X1, h.X1), last.Y0, last.Y1, last.Kind);
                }
                else
                {
                    result.Add(h);
                }
            }

            return result;
        }

        /// <summary>Đoạn station mà đường cắt (độ sâu 0) nằm TRONG đa giác: giao các cạnh đổi dấu độ sâu, sắp xếp, ghép cặp.</summary>
        public static List<(double S0, double S1)> CutIntervals(IReadOnlyList<Vector2> polygon, IReadOnlyList<double> depths, IReadOnlyList<double> stations)
        {
            var hits = new List<double>();
            int count = polygon.Count;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                double d1 = depths[i];
                double d2 = depths[j];
                if ((d1 < 0 && d2 >= 0) || (d2 < 0 && d1 >= 0))
                {
                    double t = d1 / (d1 - d2);
                    hits.Add(stations[i] + ((stations[j] - stations[i]) * t));
                }
            }

            hits.Sort();
            var result = new List<(double, double)>();
            for (int k = 0; k + 1 < hits.Count; k += 2)
            {
                result.Add((hits[k], hits[k + 1]));
            }

            return result;
        }

        /// <summary>Khoảng cao độ của các lỗ mở mà điểm <paramref name="point"/> (trên đường cắt) nằm trong bề rộng.</summary>
        private static IEnumerable<(double Lo, double Hi)> OpeningsAt(SectionSolid solid, Vector2 point)
        {
            foreach (SolidOpening opening in solid.Openings)
            {
                Vector2 ab = opening.B - opening.A;
                double len2 = ab.LengthSquared;
                if (len2 < 1e-6)
                {
                    continue;
                }

                double t = (point - opening.A).Dot(ab) / len2;
                if (t > 0 && t < 1)
                {
                    yield return (opening.Bottom, opening.Top);
                }
            }
        }

        /// <summary>[lo, hi] trừ các khoảng.</summary>
        public static List<(double Lo, double Hi)> Subtract(double lo, double hi, IEnumerable<(double Lo, double Hi)> holes)
        {
            var parts = new List<(double Lo, double Hi)> { (lo, hi) };
            foreach ((double a, double b) in holes.OrderBy(h => h.Lo))
            {
                var next = new List<(double, double)>();
                foreach ((double p, double q) in parts)
                {
                    if (b <= p || a >= q)
                    {
                        next.Add((p, q));
                        continue;
                    }

                    if (a - p >= Tol)
                    {
                        next.Add((p, a));
                    }

                    if (q - b >= Tol)
                    {
                        next.Add((b, q));
                    }
                }

                parts = next;
            }

            return parts;
        }

        /// <summary>Phần của cạnh (ngang / đứng) KHÔNG nằm trong các hình chữ nhật che (đóng, biên tính là che).</summary>
        public static List<Segment2> Visible(Segment2 edge, IReadOnlyList<SectionRect> covers)
        {
            bool horizontal = Math.Abs(edge.Start.Y - edge.End.Y) <= Math.Abs(edge.Start.X - edge.End.X);
            double fixedValue = horizontal ? edge.Start.Y : edge.Start.X;
            double a = horizontal ? Math.Min(edge.Start.X, edge.End.X) : Math.Min(edge.Start.Y, edge.End.Y);
            double b = horizontal ? Math.Max(edge.Start.X, edge.End.X) : Math.Max(edge.Start.Y, edge.End.Y);
            var hidden = new List<(double, double)>();
            foreach (SectionRect r in covers)
            {
                if (horizontal && fixedValue >= r.Y0 && fixedValue <= r.Y1)
                {
                    hidden.Add((r.X0, r.X1));
                }
                else if (!horizontal && fixedValue >= r.X0 && fixedValue <= r.X1)
                {
                    hidden.Add((r.Y0, r.Y1));
                }
            }

            return Subtract(a, b, hidden)
                .Select(p => horizontal
                    ? new Segment2(new Vector2(p.Lo, fixedValue), new Vector2(p.Hi, fixedValue))
                    : new Segment2(new Vector2(fixedValue, p.Lo), new Vector2(fixedValue, p.Hi)))
                .ToList();
        }

        /// <summary>Gộp các đoạn ngang / đứng cùng hàng chồng hoặc nối nhau (hở ≤ 2 × dung sai).</summary>
        public static List<Segment2> Merge(IEnumerable<Segment2> segments)
        {
            var result = new List<Segment2>();
            var groups = segments
                .Where(s => s.Length >= Tol)
                .Select(s =>
                {
                    bool horizontal = Math.Abs(s.Start.Y - s.End.Y) <= Math.Abs(s.Start.X - s.End.X);
                    double key = horizontal ? s.Start.Y : s.Start.X;
                    double lo = horizontal ? Math.Min(s.Start.X, s.End.X) : Math.Min(s.Start.Y, s.End.Y);
                    double hi = horizontal ? Math.Max(s.Start.X, s.End.X) : Math.Max(s.Start.Y, s.End.Y);
                    return (Horizontal: horizontal, Key: Math.Round(key / Tol) * Tol, Lo: lo, Hi: hi);
                })
                .GroupBy(s => (s.Horizontal, s.Key));
            foreach (var group in groups)
            {
                double? lo = null;
                double hi = 0;
                foreach (var part in group.OrderBy(x => x.Lo))
                {
                    if (lo is null)
                    {
                        lo = part.Lo;
                        hi = part.Hi;
                    }
                    else if (part.Lo <= hi + (2 * Tol))
                    {
                        hi = Math.Max(hi, part.Hi);
                    }
                    else
                    {
                        result.Add(Make(group.Key.Horizontal, group.Key.Key, lo.Value, hi));
                        lo = part.Lo;
                        hi = part.Hi;
                    }
                }

                if (lo != null)
                {
                    result.Add(Make(group.Key.Horizontal, group.Key.Key, lo.Value, hi));
                }
            }

            return result;
        }

        private static Segment2 Make(bool horizontal, double key, double lo, double hi) => horizontal
            ? new Segment2(new Vector2(lo, key), new Vector2(hi, key))
            : new Segment2(new Vector2(key, lo), new Vector2(key, hi));

        private static SectionRect Grow(SectionRect r, double by) => new SectionRect(r.X0 - by, r.X1 + by, r.Y0 - by, r.Y1 + by, r.Kind);

        private static SectionRect Shrink(SectionRect r, double by) => new SectionRect(r.X0 + by, r.X1 - by, r.Y0 + by, r.Y1 - by, r.Kind);
    }

    /// <summary>Khối đứng từ dữ liệu cấu kiện TP-Arch (toạ độ mặt bằng như trong bản vẽ).</summary>
    public static class SectionSolids
    {
        /// <summary>
        /// Tường: mỗi đoạn thẳng một khối (bốn góc mặt lõi trái / phải, đã vát góc nối), lỗ mở theo station dọc đường vẽ. Đoạn cung (G5): mỗi dây
        /// cung một khối mang khóa cung (<see cref="SectionSolid.Arc"/>).
        /// </summary>
        public static List<SectionSolid> FromWall(Wall wall)
        {
            var result = new List<SectionSolid>();
            if (wall is null || wall.Thickness <= 0 || wall.Height <= 0)
            {
                return result;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return result;
            }

            double t = wall.Thickness;
            double left = wall.LeftFaceOffset;
            double right = t - left;
            double miter = 4 * t;
            List<Vector2> leftEdge = Polyline2.Offset(path, wall.Closed, left, miter);
            List<Vector2> rightEdge = Polyline2.Offset(path, wall.Closed, -right, miter);
            var frame = new WallPathFrame(path, wall.Closed);
            double bottom = wall.BaseElevation;
            double top = wall.BaseElevation + wall.Height;
            int n = path.Count;
            List<int> sources = WallPath.SegmentSources(wall);
            var arcSegments = new HashSet<int>(WallPath.Arcs(wall).Select(a => a.Segment));
            bool hasArcs = arcSegments.Count > 0 && sources.Count == frame.Segments.Count;
            int sequence = 0;
            for (int k = 0; k < frame.Segments.Count; k++)
            {
                int k1 = (k + 1) % n;
                if (k1 >= leftEdge.Count || k1 >= rightEdge.Count)
                {
                    break;
                }

                Segment2 segment = frame.Segments[k];
                if (segment.IsDegenerate)
                {
                    continue;
                }

                double s0 = frame.SegmentStart(k);
                double s1 = s0 + segment.Length;
                Vector2 dir = segment.Direction;
                Vector2 axisShift = dir.PerpendicularLeft() * wall.CenterOffset;
                var openings = new List<SolidOpening>();
                foreach (WallOpening opening in wall.Openings ?? new List<WallOpening>())
                {
                    double a = Math.Max(s0, opening.Start);
                    double b = Math.Min(s1, opening.End);
                    if (b - a < SectionCutter.Tol || opening.Height <= 0)
                    {
                        continue;
                    }

                    double ob = bottom + Math.Max(0, opening.SillHeight);
                    openings.Add(new SolidOpening(
                        segment.Start + (dir * (a - s0)) + axisShift,
                        segment.Start + (dir * (b - s0)) + axisShift,
                        ob,
                        Math.Min(top, ob + opening.Height)));
                }

                var footprint = new List<Vector2> { rightEdge[k], rightEdge[k1], leftEdge[k1], leftEdge[k] };
                if (hasArcs && arcSegments.Contains(sources[k]))
                {
                    sequence = k > 0 && sources[k - 1] == sources[k] ? sequence + 1 : 0;
                    result.Add(new SectionSolid(SolidKinds.Wall, footprint, bottom, top, openings, $"{wall.Id}/{sources[k]}", sequence));
                    continue;
                }

                result.Add(new SectionSolid(SolidKinds.Wall, footprint, bottom, top, openings));
            }

            foreach (SectionSolid solid in result)
            {
                solid.WithMaterial(wall.MaterialId, "Tường " + Math.Round(wall.Thickness).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return result;
        }

        public static SectionSolid FromColumn(Column column) =>
            new SectionSolid(SolidKinds.Column, BeamRules.ColumnOutline(column), column.BaseElevation, column.BaseElevation + Math.Max(0, column.Height))
                .WithMaterial(Bim3d.MaterialLibrary.ConcreteId, "Cột BTCT");

        public static SectionSolid FromBeam(Beam beam) =>
            new SectionSolid(SolidKinds.Beam, BeamRules.Outline(beam), beam.TopElevation - Math.Max(0, beam.Depth), beam.TopElevation) // cong: dải cung (G5b)
                .WithMaterial(Bim3d.MaterialLibrary.ConcreteId, "Dầm BTCT");

        public static SectionSolid FromSlab(Slab slab) =>
            new SectionSolid(SolidKinds.Slab, slab.Points.ToList(), slab.TopElevation - Math.Max(0, slab.Thickness), slab.TopElevation)
                .WithMaterial(Bim3d.MaterialLibrary.ConcreteId, "Sàn BTCT");

        /// <summary>
        /// Lớp trát một bên của tường (chặng M7): tường "ảo" căn giữa, dày bằng lớp trát, áp sát mặt lõi trái / phải, cùng lỗ cửa — cùng cách cắt khúc
        /// với lõi. null = bên đó không trát.
        /// </summary>
        public static Wall? FinishBand(Wall wall, bool left)
        {
            WallFinish? finish = wall?.Finishes is null ? null : left ? wall.Finishes.Left : wall.Finishes.Right;
            if (wall is null || finish is null || !finish.IsApplied || finish.Thickness <= 0)
            {
                return null;
            }

            Wall band = WallStorage.Clone(wall);
            band.Thickness = finish.Thickness;
            band.Justification = WallJustification.Center;
            // Tường ảo căn giữa: mặt trái = ft/2 + AxisOffset. Trát trái: [mặt trái lõi, + ft]; trát phải: [mặt phải lõi − ft, mặt phải lõi].
            double leftFace = wall.LeftFaceOffset;
            band.AxisOffset = left ? leftFace + (finish.Thickness / 2) : leftFace - wall.Thickness - (finish.Thickness / 2);
            band.Height = finish.FullHeight || finish.Height <= 0 ? wall.Height : Math.Min(wall.Height, finish.Height);
            return band;
        }

        /// <summary>Khối lớp trát hai mặt của tường (kind <see cref="SolidKinds.Finish"/>, vật liệu vữa trát).</summary>
        public static List<SectionSolid> FromWallFinishes(Wall wall)
        {
            var result = new List<SectionSolid>();
            foreach (bool left in new[] { true, false })
            {
                Wall? band = FinishBand(wall, left);
                if (band is null)
                {
                    continue;
                }

                result.AddRange(FromWall(band).Select(s =>
                    new SectionSolid(SolidKinds.Finish, s.Footprint, s.Bottom, s.Top, s.Openings, s.Arc, s.Sequence)
                        .WithMaterial(Bim3d.MaterialLibrary.PlasterId, "Trát vữa")));
            }

            return result;
        }

        /// <summary>
        /// Cánh cửa / kính trong lỗ mở (chặng M7 / M8): tấm mỏng giữa tường từ bậu tới đầu cửa — mặt cắt thấy tấm bị cắt, mặt đứng / khai triển thấy
        /// hình cửa qua lỗ. Lỗ mở trống không có tấm.
        /// </summary>
        public static List<SectionSolid> FromOpenings(Wall wall)
        {
            var result = new List<SectionSolid>();
            List<Vector2> path = wall is null ? new List<Vector2>() : Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2 || wall!.Openings is null)
            {
                return result;
            }

            var frame = new WallPathFrame(path, wall.Closed);
            double top = wall.BaseElevation + wall.Height;
            foreach (WallOpening opening in wall.Openings)
            {
                string symbol = opening.Symbol ?? string.Empty;
                if (symbol == Settings.DoorSymbol.Hole || opening.Width <= 0 || opening.Height <= 0
                    || !frame.Locate(opening.Start, out int segment, out double t))
                {
                    continue;
                }

                bool window = symbol == Settings.DoorSymbol.Window || symbol == Settings.DoorSymbol.Glass;
                double thickness = window ? 10 : Math.Max(opening.Style?.LeafThickness ?? 40, 20);
                Vector2 u = frame.Direction(segment);
                Vector2 v = u.PerpendicularLeft();
                Vector2 a = frame.PointAt(segment, t, wall.CenterOffset);
                Vector2 b = a + (u * opening.Width);
                double z0 = wall.BaseElevation + Math.Max(0, opening.SillHeight);
                double z1 = Math.Min(top, z0 + opening.Height);
                var footprint = new List<Vector2> { a - (v * (thickness / 2)), b - (v * (thickness / 2)), b + (v * (thickness / 2)), a + (v * (thickness / 2)) };
                result.Add(new SectionSolid(window ? SolidKinds.Window : SolidKinds.Door, footprint, z0, z1)
                    .WithMaterial(window ? Bim3d.MaterialLibrary.GlassId : Bim3d.MaterialLibrary.DoorWoodId, (window ? "Cửa sổ " : "Cửa đi ") + opening.Name));
            }

            return result;
        }

        /// <summary>Khối đồ nội thất (chặng M8): hộp rộng × sâu tại vị trí / góc block, cao theo đồ, đặt trên sàn <paramref name="floor"/>.</summary>
        public static SectionSolid FromFurniture(Interior.Furniture furniture, Vector2 position, double rotation, double floor)
        {
            double w = Math.Max(furniture.Width, 50);
            double d = Math.Max(furniture.Depth, 50);
            var u = new Vector2(Math.Cos(rotation), Math.Sin(rotation));
            Vector2 v = u.PerpendicularLeft();
            var footprint = new List<Vector2>
            {
                position - (u * (w / 2)), position + (u * (w / 2)), position + (u * (w / 2)) + (v * d), position - (u * (w / 2)) + (v * d),
            };
            return new SectionSolid(SolidKinds.Furniture, footprint, floor, floor + furniture.EffectiveHeight)
                .WithMaterial(Bim3d.MaterialLibrary.FurnitureId, furniture.Name);
        }
    }
}
