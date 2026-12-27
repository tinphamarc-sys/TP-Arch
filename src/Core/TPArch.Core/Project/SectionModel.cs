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

        /// <summary>Id cửa trong tường (<c>WallOpening.Id</c>) — mặt cắt phòng vẽ khung / kính / cánh theo loại cửa (25/11). Rỗng = không rõ.</summary>
        public string Id { get; set; } = string.Empty;

        public SolidOpening Map(Func<Vector2, Vector2> map) => new SolidOpening(map(A), map(B), Bottom, Top) { Id = Id };
    }

    /// <summary>
    /// Hốc tường trong một khối tường (spec walls/niche.md — mặt cắt / mặt đứng công trình, 18/12 lượt 6): lòng hốc trên mặt bằng (đa giác, cạnh đầu → cuối khép ở miệng) × bậu → đỉnh,
    /// hướng vào tường từ miệng. Đường cắt qua hốc → phần cắt lõm đúng sâu + nét thấy mặt bên hốc; mặt đứng / tường thấy quay miệng về người nhìn → khung hốc.
    /// </summary>
    public sealed class SolidNiche
    {
        public SolidNiche(IReadOnlyList<Vector2> footprint, double bottom, double top, Vector2 inward, bool through)
        {
            Footprint = footprint?.ToList() ?? new List<Vector2>();
            Bottom = Math.Min(bottom, top);
            Top = Math.Max(bottom, top);
            Inward = inward.Length > 1e-9 ? inward.Normalized() : inward;
            Through = through;
        }

        public List<Vector2> Footprint { get; }

        public double Bottom { get; }

        public double Top { get; }

        /// <summary>Hướng từ miệng hốc vào trong tường (đơn vị).</summary>
        public Vector2 Inward { get; }

        /// <summary>Hốc xuyên (thấy từ cả hai phía).</summary>
        public bool Through { get; }

        /// <summary>Id hốc (nguồn nét).</summary>
        public string Id { get; set; } = string.Empty;

        public SolidNiche Map(Func<Vector2, Vector2> map)
        {
            Vector2 origin = Footprint.Count > 0 ? Footprint[0] : Vector2.Zero;
            return new SolidNiche(Footprint.Select(map).ToList(), Bottom, Top, map(origin + Inward) - map(origin), Through) { Id = Id };
        }

        public SolidNiche Raise(double dz) => new SolidNiche(Footprint, Bottom + dz, Top + dz, Inward, Through) { Id = Id };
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

        /// <summary>Hốc tường của khối (chỉ khối tường dựng bằng <see cref="SectionSolids.FromWallWithNiches"/>).</summary>
        public List<SolidNiche> Niches { get; } = new List<SolidNiche>();

        /// <summary>Loại cấu kiện nguồn (wall / column / beam / slab) — để bản vẽ triển khai gắn thẻ nguồn (TK6). Rỗng = không rõ.</summary>
        public string SourceKind { get; set; } = string.Empty;

        /// <summary>Mã cấu kiện nguồn (Id dữ liệu BIM).</summary>
        public string SourceId { get; set; } = string.Empty;

        public Vector2 Centroid => Footprint.Count == 0
            ? Vector2.Zero
            : new Vector2(Footprint.Average(p => p.X), Footprint.Average(p => p.Y));

        /// <summary>Đổi toạ độ mặt bằng (vd. toàn cục → cục bộ lưới của tầng).</summary>
        public SectionSolid Map(Func<Vector2, Vector2> map)
        {
            var mapped = new SectionSolid(Kind, Footprint.Select(map).ToList(), Bottom, Top, Openings.Select(o => o.Map(map)), Arc, Sequence)
            {
                SourceKind = SourceKind,
                SourceId = SourceId,
            };
            mapped.Niches.AddRange(Niches.Select(n => n.Map(map)));
            return mapped;
        }

        /// <summary>Nâng cả khối (và lỗ mở) lên <paramref name="dz"/> mm — cấu kiện tự do trên mặt bằng quét có cos (V6).</summary>
        public SectionSolid Raise(double dz)
        {
            if (Math.Abs(dz) < Tolerance.Length)
            {
                return this;
            }

            var raised = new SectionSolid(Kind, Footprint, Bottom + dz, Top + dz, Openings.Select(o => new SolidOpening(o.A, o.B, o.Bottom + dz, o.Top + dz) { Id = o.Id }), Arc, Sequence)
            {
                SourceKind = SourceKind,
                SourceId = SourceId,
            };
            raised.Niches.AddRange(Niches.Select(n => n.Raise(dz)));
            return raised;
        }

        /// <summary>Gắn nguồn (trả chính nó).</summary>
        public SectionSolid From(string kind, string? id)
        {
            SourceKind = kind ?? string.Empty;
            SourceId = id ?? string.Empty;
            return this;
        }
    }

    /// <summary>Hình chữ nhật trên khung đứng (toạ độ khung: X dọc đường cắt, Y = cos mm).</summary>
    public sealed class SectionRect
    {
        public SectionRect(double x0, double x1, double y0, double y1, string kind = "")
        {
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

        /// <summary>Mã cấu kiện nguồn (TK6) — rỗng nếu không rõ.</summary>
        public string SourceId { get; set; } = string.Empty;

        /// <summary>
        /// Nhóm phần cắt của CÙNG một khoảng cắt bị hốc chia ra (đường cắt qua hốc): cạnh hai phần cùng nhóm áp vào nhau là cạnh trong → viền cắt bỏ (một hình liền, lõm ở hốc).
        /// Rỗng = không nhóm.
        /// </summary>
        public string Group { get; set; } = string.Empty;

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
    public sealed class SectionDrawing
    {
        public List<SectionRect> Cuts { get; } = new List<SectionRect>();

        /// <summary>Viền vùng cắt (đã bỏ phần nằm trong vùng cắt khác).</summary>
        public List<Segment2> CutOutline { get; } = new List<Segment2>();

        public List<Segment2> Beyond { get; } = new List<Segment2>();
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

            /// <summary>Khối chỉ để CHE (tường trước cột — 04/12), không vẽ nét.</summary>
            public bool Occluder;

            /// <summary>Khoảng trạm (dọc đường cắt) của khối.</summary>
            public double S0, S1;

            /// <summary>Vật che: đỉnh chân khối (trạm, độ sâu) — độ sâu che tính RIÊNG trong khoảng trạm của khối bị che (<see cref="DepthIn"/>).</summary>
            public List<(double S, double D)>? Profile;
        }

        /// <summary>
        /// Độ sâu gần nhất của đa giác (trạm, độ sâu) trong dải trạm [s0, s1]; không chạm dải → vô cực. Tường dài xiên (ABC 04/12, 17 m lệch 1,13°): đầu gần của tường nằm trước mặt cột
        /// vài trăm mm, nếu lấy độ sâu gần nhất của CẢ tường thì cột nhô khỏi mặt tường ở đầu xa bị coi là khuất ("cột mb lòi ra khỏi tường mà mặt cắt không thấy").
        /// </summary>
        private static double DepthIn(IReadOnlyList<(double S, double D)> polygon, double s0, double s1)
        {
            double best = double.PositiveInfinity;
            int n = polygon.Count;
            for (int i = 0; i < n; i++)
            {
                (double sa, double da) = polygon[i];
                (double sb, double db) = polygon[(i + 1) % n];
                if (Math.Max(sa, sb) < s0 || Math.Min(sa, sb) > s1)
                {
                    continue;
                }

                if (Math.Abs(sb - sa) < 1e-9)
                {
                    best = Math.Min(best, Math.Min(da, db));
                    continue;
                }

                double DepthAt(double s) => da + ((db - da) * (s - sa) / (sb - sa));
                double from = Math.Max(Math.Min(sa, sb), s0), to = Math.Min(Math.Max(sa, sb), s1);
                best = Math.Min(best, Math.Min(DepthAt(from), DepthAt(to)));
            }

            return best;
        }

        /// <summary>
        /// <paramref name="cut"/> = false (mặt đứng): không cắt gì, mọi khối phía nhìn là hình chiếu. Khối nằm hẳn sau lưng người nhìn
        /// (độ sâu lớn nhất ≤ 0) bị bỏ. Nét chỉ lấy trong đoạn 0 … chiều dài đường cắt. <paramref name="maxDepth"/>: khối có điểm GẦN nhất sâu hơn bị bỏ
        /// (mặt đứng nội thất — TK2: không thấy phòng sau tường). <paramref name="occluders"/>: khối chỉ để CHE nét phía sau (phần cắt + hình chiếu), không vẽ — vd. tường che cột nằm
        /// sau tường (người dùng 04/12: "mặt bằng cột nằm sau tường nhưng mặt cắt lại thấy nét cột").
        /// </summary>
        /// <param name="open">Hình dừng giữa nhà thì để hở: hai mép hình không có nét đứng, trừ chỗ cấu kiện thật sự kết thúc ở đó.</param>
        public static SectionDrawing Build(Vector2 start, Vector2 end, bool lookLeft, IEnumerable<SectionSolid> solids, bool cut = true,
            double maxDepth = double.PositiveInfinity, IEnumerable<SectionSolid>? occluders = null, bool open = false)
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
            var ends = new List<(double X, double Y0, double Y1)>(); // mép thật của cấu kiện nằm đúng mép hình
            void End(double s, double y0, double y1)
            {
                if (open && (Math.Abs(s) <= Tol || Math.Abs(s - length) <= Tol))
                {
                    ends.Add((X(s), y0, y1));
                }
            }

            var items = new List<Item>();
            var occluderCuts = new List<SectionRect>();
            var notches = new List<SectionRect>(); // mặt bên hốc sau đường cắt (nét thấy ở miệng hốc)
            var hidden = new HashSet<SectionSolid>(occluders ?? Enumerable.Empty<SectionSolid>());
            int solidIndex = 0;
            foreach (SectionSolid solid in solids.Concat(hidden))
            {
                solidIndex++;
                if (solid.Footprint.Count < 3 || solid.Top - solid.Bottom < Tol)
                {
                    continue;
                }

                bool occluder = hidden.Contains(solid);

                double[] depths = solid.Footprint.Select(Depth).ToArray();
                if (depths.Max() <= Tol || depths.Min() > maxDepth)
                {
                    continue; // sau lưng người nhìn / quá xa
                }

                bool isCut = false;
                if (cut)
                {
                    int interval = 0;
                    foreach ((double s0, double s1) in CutIntervals(solid.Footprint, depths, solid.Footprint.Select(Station).ToArray()))
                    {
                        double a = Math.Max(0, s0);
                        double b = Math.Min(length, s1);
                        if (b - a < Tol)
                        {
                            continue;
                        }

                        isCut = true;
                        interval++;
                        End(s0, solid.Bottom, solid.Top);
                        End(s1, solid.Bottom, solid.Top);
                        if (!occluder && solid.Niches.Count > 0 && NicheCuts(solid, a, b, Station, Depth) is { Count: > 0 } hits)
                        {
                            // Đường cắt qua hốc (spec walls/niche.md, 18/12 lượt 6): phần cắt lõm đúng sâu từ bậu tới đỉnh — chia khoảng cắt theo mép hốc, cùng nhóm để viền cắt liền một hình.
                            string group = solidIndex + "/" + interval;
                            List<double> marks = new[] { a, b }.Concat(hits.SelectMany(h => new[] { h.A, h.B })).OrderBy(x => x).ToList();
                            for (int m = 0; m + 1 < marks.Count; m++)
                            {
                                double m0 = marks[m], m1 = marks[m + 1];
                                if (m1 - m0 < Tol)
                                {
                                    continue;
                                }

                                Vector2 at = start + (u * ((m0 + m1) / 2));
                                IEnumerable<(double Lo, double Hi)> holes = OpeningsAt(solid, at)
                                    .Concat(hits.Where(h => h.A <= m0 + Tol && h.B >= m1 - Tol).Select(h => (h.Niche.Bottom, h.Niche.Top)));
                                foreach ((double y0, double y1) in Subtract(solid.Bottom, solid.Top, holes))
                                {
                                    drawing.Cuts.Add(new SectionRect(X(m0), X(m1), y0, y1, solid.Kind) { SourceId = solid.SourceId, Group = group });
                                }
                            }

                            foreach ((double ha, double hb, SolidNiche niche) in hits)
                            {
                                double ny0 = Math.Max(solid.Bottom, niche.Bottom), ny1 = Math.Min(solid.Top, niche.Top);
                                if (ny1 - ny0 >= Tol)
                                {
                                    notches.Add(new SectionRect(X(ha), X(hb), ny0, ny1, SolidKinds.Wall) { SourceId = niche.Id });
                                }
                            }

                            continue;
                        }

                        Vector2 mid = start + (u * ((a + b) / 2));
                        foreach ((double y0, double y1) in Subtract(solid.Bottom, solid.Top, OpeningsAt(solid, mid)))
                        {
                            (occluder ? occluderCuts : drawing.Cuts).Add(new SectionRect(X(a), X(b), y0, y1, solid.Kind) { SourceId = solid.SourceId });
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

                End(stations.Min(), solid.Bottom, solid.Top);
                End(stations.Max(), solid.Bottom, solid.Top);

                var item = new Item
                {
                    Rect = new SectionRect(X(lo), X(hi), solid.Bottom, solid.Top, solid.Kind),
                    Depth = Math.Max(0, depths.Min()),
                    Arc = solid.Arc,
                    Sequence = solid.Sequence,
                    Occluder = occluder,
                    S0 = lo,
                    S1 = hi,
                    Profile = occluder ? solid.Footprint.Select(p => (Station(p), Depth(p))).ToList() : null,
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
                        End(sa, y0, y1);
                        End(sb, y0, y1);
                    }
                }

                foreach (SolidNiche niche in solid.Niches)
                {
                    // Hốc quay miệng về người nhìn (mặt đứng / tường thấy): khung hốc = nét thấy như ô cửa (spec walls/niche.md).
                    if (!niche.Through && niche.Inward.Dot(n) <= 0)
                    {
                        continue;
                    }

                    double[] ns = niche.Footprint.Select(Station).ToArray();
                    double ha = Math.Max(lo, ns.Min());
                    double hb = Math.Min(hi, ns.Max());
                    double y0 = Math.Max(solid.Bottom, niche.Bottom);
                    double y1 = Math.Min(solid.Top, niche.Top);
                    if (ns.Length >= 3 && hb - ha >= Tol && y1 - y0 >= Tol)
                    {
                        item.Holes.Add(new SectionRect(X(ha), X(hb), y0, y1));
                        End(ns.Min(), y0, y1);
                        End(ns.Max(), y0, y1);
                    }
                }

                if (occluder)
                {
                    items.Add(item); // chỉ che: không gộp dây cung, lỗ mở không xét
                    continue;
                }

                // Dây cung liền trước của cùng cung (G5) → gộp thành một hình: không vạch đứng ở chỗ nối dây cung, lỗ mở trải nhiều dây cung liền lại.
                Item? previous = items.Count > 0 ? items[items.Count - 1] : null;
                if (previous != null && item.Arc.Length > 0 && previous.Arc == item.Arc && item.Sequence == previous.Sequence + 1)
                {
                    previous.Rect = new SectionRect(
                        Math.Min(previous.Rect.X0, item.Rect.X0), Math.Max(previous.Rect.X1, item.Rect.X1), previous.Rect.Y0, previous.Rect.Y1, previous.Rect.Kind);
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
                    foreach (Segment2 part in Exposed(rect, edge, drawing.Cuts))
                    {
                        drawing.CutOutline.AddRange(Visible(part, others));
                    }
                }
            }

            // Nét phía sau: bỏ phần bị vùng cắt hoặc khối gần hơn (kể cả cùng độ sâu — nối liền mạch hai đoạn tường thẳng hàng) che.
            List<SectionRect> cutCover = drawing.Cuts.Concat(occluderCuts).Select(r => Grow(r, Tol)).ToList();
            var beyond = new List<Segment2>();
            foreach (SectionRect notch in notches)
            {
                // Mặt bên hốc sau đường cắt: chỉ còn nét ở miệng hốc (các cạnh khác trùng viền cắt lõm); mặt bên che mọi thứ phía sau nó.
                foreach (Segment2 edge in notch.Edges())
                {
                    beyond.AddRange(Visible(edge, cutCover));
                }
            }

            cutCover.AddRange(notches.Select(r => Grow(r, Tol)));
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item.Occluder)
                {
                    continue;
                }

                var cover = new List<SectionRect>(cutCover);
                var flush = new List<SectionRect>(); // cùng mặt với khối này
                for (int j = 0; j < items.Count; j++)
                {
                    double depth = items[j].Profile is { } profile ? DepthIn(profile, item.S0, item.S1) : items[j].Depth;
                    if (j == i || depth > item.Depth + Tolerance.Draft)
                    {
                        continue;
                    }

                    if (items[j].Occluder || depth < item.Depth - Tolerance.Draft)
                    {
                        cover.Add(Grow(items[j].Rect, Tol));
                    }
                    else
                    {
                        flush.Add(items[j].Rect); // mặt lệch ≤ 4 mm (bắt điểm không chuẩn) = cùng mặt → liền mạch (16/12)
                    }
                }

                foreach ((Segment2 edge, int outward) in Outward(item.Rect, 1).Concat(item.Holes.SelectMany(h => Outward(h, -1))))
                {
                    beyond.AddRange(Visible(edge, cover.Concat(flush.Where(r => Continues(r, edge, outward)).Select(r => Grow(r, Tol))).ToList()));
                }
            }

            drawing.Beyond.AddRange(Merge(open ? WithoutCropEdges(beyond, ends, length) : beyond));
            List<Segment2> outline = Merge(open ? WithoutCropEdges(drawing.CutOutline, ends, length) : drawing.CutOutline);
            drawing.CutOutline.Clear();
            drawing.CutOutline.AddRange(outline);
            return drawing;
        }

        /// <summary>Bỏ nét đứng nằm ở hai mép hình (x = 0, x = <paramref name="length"/>), chỉ để phần trùng mép thật của cấu kiện (<paramref name="ends"/>).</summary>
        private static List<Segment2> WithoutCropEdges(IEnumerable<Segment2> lines, IReadOnlyCollection<(double X, double Y0, double Y1)> ends, double length)
        {
            const double Near = 2 * Tol;
            var kept = new List<Segment2>();
            foreach (Segment2 line in lines)
            {
                double x = line.Start.X, lo = Math.Min(line.Start.Y, line.End.Y), hi = Math.Max(line.Start.Y, line.End.Y);
                if (Math.Abs(line.End.X - x) > Tol || (Math.Abs(x) > Near && Math.Abs(x - length) > Near))
                {
                    kept.Add(line);
                    continue;
                }

                List<(double, double)> gaps = Subtract(lo, hi, ends.Where(e => Math.Abs(e.X - x) <= Near).Select(e => (e.Y0, e.Y1)));
                kept.AddRange(Subtract(lo, hi, gaps).Select(p => new Segment2(new Vector2(x, p.Lo), new Vector2(x, p.Hi))));
            }

            return kept;
        }

        /// <summary>
        /// Đường mặt đất của mặt đứng: ngang chân công trình, chìa ra mỗi bên <paramref name="overhang"/>. Nét chân tường nằm trùng đường này thì bỏ khỏi hình (AGENTS mục 30: không
        /// vẽ hai nét trùng nhau). Hình trống → null.
        /// </summary>
        public static Segment2? Ground(SectionDrawing drawing, double overhang)
        {
            if (drawing is null || drawing.Beyond.Count == 0)
            {
                return null;
            }

            double y = drawing.Beyond.Min(l => Math.Min(l.Start.Y, l.End.Y));
            double x0 = drawing.Beyond.Min(l => Math.Min(l.Start.X, l.End.X)) - overhang;
            double x1 = drawing.Beyond.Max(l => Math.Max(l.Start.X, l.End.X)) + overhang;
            drawing.Beyond.RemoveAll(l => Math.Abs(l.Start.Y - y) <= Tolerance.Draft && Math.Abs(l.End.Y - y) <= Tolerance.Draft);
            return new Segment2(new Vector2(x0, y), new Vector2(x1, y));
        }

        /// <summary>Khoảng trạm của các hốc trong khối mà đường cắt đi qua, kẹp trong khoảng cắt [<paramref name="a"/>, <paramref name="b"/>].</summary>
        private static List<(double A, double B, SolidNiche Niche)> NicheCuts(SectionSolid solid, double a, double b, Func<Vector2, double> station, Func<Vector2, double> depth)
        {
            var hits = new List<(double, double, SolidNiche)>();
            foreach (SolidNiche niche in solid.Niches.Where(x => x.Footprint.Count >= 3))
            {
                foreach ((double s0, double s1) in CutIntervals(niche.Footprint, niche.Footprint.Select(depth).ToArray(), niche.Footprint.Select(station).ToArray()))
                {
                    double na = Math.Max(a, s0), nb = Math.Min(b, s1);
                    if (nb - na >= Tol)
                    {
                        hits.Add((na, nb, niche));
                    }
                }
            }

            return hits;
        }

        /// <summary>Phần cạnh của một phần cắt KHÔNG áp vào phần cắt cùng nhóm (<see cref="SectionRect.Group"/>) — cạnh trong của hình lõm ở hốc bỏ đi.</summary>
        private static IEnumerable<Segment2> Exposed(SectionRect rect, Segment2 edge, IReadOnlyList<SectionRect> cuts)
        {
            if (rect.Group.Length == 0)
            {
                yield return edge;
                yield break;
            }

            bool horizontal = Math.Abs(edge.Start.Y - edge.End.Y) <= Math.Abs(edge.Start.X - edge.End.X);
            double fixedValue = horizontal ? edge.Start.Y : edge.Start.X;
            bool high = horizontal ? Math.Abs(fixedValue - rect.Y1) <= Tol : Math.Abs(fixedValue - rect.X1) <= Tol;
            var covered = new List<(double, double)>();
            foreach (SectionRect other in cuts)
            {
                if (ReferenceEquals(other, rect) || other.Group != rect.Group)
                {
                    continue;
                }

                if (horizontal && Math.Abs((high ? other.Y0 : other.Y1) - fixedValue) <= Tol)
                {
                    covered.Add((Math.Max(rect.X0, other.X0), Math.Min(rect.X1, other.X1)));
                }
                else if (!horizontal && Math.Abs((high ? other.X0 : other.X1) - fixedValue) <= Tol)
                {
                    covered.Add((Math.Max(rect.Y0, other.Y0), Math.Min(rect.Y1, other.Y1)));
                }
            }

            double lo = horizontal ? Math.Min(edge.Start.X, edge.End.X) : Math.Min(edge.Start.Y, edge.End.Y);
            double hi = horizontal ? Math.Max(edge.Start.X, edge.End.X) : Math.Max(edge.Start.Y, edge.End.Y);
            foreach ((double p0, double p1) in Subtract(lo, hi, covered.Where(c => c.Item2 - c.Item1 > 0)))
            {
                yield return horizontal
                    ? new Segment2(new Vector2(p0, fixedValue), new Vector2(p1, fixedValue))
                    : new Segment2(new Vector2(fixedValue, p0), new Vector2(fixedValue, p1));
            }
        }

        /// <summary>Bốn cạnh kèm phía ngoài của nó (+1 = phía X / Y lớn hơn); lỗ mở: "ngoài" là lòng lỗ (<paramref name="sign"/> = −1).</summary>
        private static IEnumerable<(Segment2 Edge, int Outward)> Outward(SectionRect rect, int sign)
        {
            yield return (new Segment2(new Vector2(rect.X0, rect.Y0), new Vector2(rect.X1, rect.Y0)), -sign);
            yield return (new Segment2(new Vector2(rect.X1, rect.Y0), new Vector2(rect.X1, rect.Y1)), sign);
            yield return (new Segment2(new Vector2(rect.X0, rect.Y1), new Vector2(rect.X1, rect.Y1)), sign);
            yield return (new Segment2(new Vector2(rect.X0, rect.Y0), new Vector2(rect.X0, rect.Y1)), -sign);
        }

        /// <summary>
        /// Khối cùng mặt <paramref name="other"/> nối tiếp ra phía ngoài cạnh này (mặt tường chạy liền → không vạch ở chỗ nối). Hai khối cùng kết thúc ở cạnh đó thì đấy là mép thật: hai tường
        /// gặp nhau ở góc nhà từng che lẫn nhau, mặt đứng mất nét hai góc (26/12).
        /// </summary>
        private static bool Continues(SectionRect other, Segment2 edge, int outward)
        {
            bool horizontal = Math.Abs(edge.Start.Y - edge.End.Y) <= Math.Abs(edge.Start.X - edge.End.X);
            double at = horizontal ? edge.Start.Y : edge.Start.X;
            double lo = horizontal ? other.Y0 : other.X0, hi = horizontal ? other.Y1 : other.X1;
            return outward > 0 ? lo <= at + Tol && hi > at + Tol : hi >= at - Tol && lo < at - Tol;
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

        /// <summary>Khoảng cao độ của các lỗ mở mà điểm <paramref name="point"/> (trên đường cắt) nằm trong bề rộng — mặt cắt hở tường ở cửa (cả mặt cắt phòng, 24/11).</summary>
        public static IEnumerable<(double Lo, double Hi)> OpeningsAt(SectionSolid solid, Vector2 point) => OpeningsHit(solid, point).Select(o => (o.Bottom, o.Top));

        /// <summary>Các lỗ mở mà điểm <paramref name="point"/> (trên đường cắt) nằm trong bề rộng — kèm Id cửa.</summary>
        public static IEnumerable<SolidOpening> OpeningsHit(SectionSolid solid, Vector2 point)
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
                    yield return opening;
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

        /// <summary>
        /// Gộp các đoạn ngang / đứng cùng hàng chồng hoặc nối nhau (hở ≤ 2 × dung sai). Cùng hàng = lệch ngang ≤ <see cref="Tolerance.Draft"/> (4 mm — 16/12: mặt bằng thật bắt điểm
        /// lệch vài mm → hai nét thấy song song sát nhau là MỘT nét); nét gộp nằm đúng hàng của đoạn dài nhất (không dời nét chuẩn theo nét lệch).
        /// </summary>
        public static List<Segment2> Merge(IEnumerable<Segment2> segments)
        {
            var result = new List<Segment2>();
            var parts = segments
                .Where(s => s.Length >= Tol)
                .Select(s =>
                {
                    bool horizontal = Math.Abs(s.Start.Y - s.End.Y) <= Math.Abs(s.Start.X - s.End.X);
                    double key = horizontal ? (s.Start.Y + s.End.Y) / 2 : (s.Start.X + s.End.X) / 2;
                    double lo = horizontal ? Math.Min(s.Start.X, s.End.X) : Math.Min(s.Start.Y, s.End.Y);
                    double hi = horizontal ? Math.Max(s.Start.X, s.End.X) : Math.Max(s.Start.Y, s.End.Y);
                    return (Horizontal: horizontal, Key: key, Lo: lo, Hi: hi);
                });
            foreach (var direction in parts.GroupBy(p => p.Horizontal))
            {
                // Cụm hàng: các khóa cách khóa đầu cụm ≤ 4 mm (không nối dây chuyền).
                var rows = new List<List<(bool Horizontal, double Key, double Lo, double Hi)>>();
                foreach (var part in direction.OrderBy(p => p.Key))
                {
                    if (rows.Count == 0 || part.Key - rows[rows.Count - 1][0].Key > Tolerance.Draft)
                    {
                        rows.Add(new List<(bool, double, double, double)>());
                    }

                    rows[rows.Count - 1].Add(part);
                }

                foreach (var row in rows)
                {
                    var run = new List<(bool Horizontal, double Key, double Lo, double Hi)>();
                    double hi = 0;
                    void Flush()
                    {
                        if (run.Count > 0)
                        {
                            var longest = run.OrderByDescending(p => p.Hi - p.Lo).First();
                            result.Add(Make(direction.Key, longest.Key, run.Min(p => p.Lo), run.Max(p => p.Hi)));
                            run.Clear();
                        }
                    }

                    foreach (var part in row.OrderBy(x => x.Lo))
                    {
                        if (run.Count > 0 && part.Lo > hi + (2 * Tol))
                        {
                            Flush();
                        }

                        hi = run.Count == 0 ? part.Hi : Math.Max(hi, part.Hi);
                        run.Add(part);
                    }

                    Flush();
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
        /// <summary>
        /// Khối đứng của tường TÍNH CẢ LỚP VỮA (trát) hai mặt — dùng cho dim: tường có vữa thì dim tới mặt vữa, không tới lõi (người dùng 24/11, AGENTS.md mục 30). Không trát →
        /// như <see cref="FromWall"/>.
        /// </summary>
        public static List<SectionSolid> FromWallFinished(Wall wall)
        {
            if (wall is null)
            {
                return new List<SectionSolid>();
            }

            var layout = new TPArch.Core.Walls.WallLayout(wall, useJoins: false);
            return FromWall(wall, layout.LeftFinish, -layout.RightFinish);
        }

        public static List<SectionSolid> FromWall(Wall wall) => FromWall(wall, wall?.LeftFaceOffset ?? 0, (wall?.Thickness ?? 0) - (wall?.LeftFaceOffset ?? 0));

        /// <summary>
        /// Như <see cref="FromWall(Wall)"/>, đầu tường kéo / cắt tới đúng chỗ nối như trên mặt bằng (bốn tường rời gặp nhau ở góc nhà vẫn kín góc — 26/12) + hốc đã gắn vào tường (<see cref="Wall.Niches"/> — <see cref="NicheRules.Attach"/>): mỗi hốc vào khối đoạn tường chứa miệng hốc (mặt cắt / mặt đứng
        /// công trình — spec walls/niche.md, 18/12 lượt 6).
        /// </summary>
        public static List<SectionSolid> FromWallWithNiches(Wall wall)
        {
            List<SectionSolid> solids = FromWall(wall, wall?.LeftFaceOffset ?? 0, (wall?.Thickness ?? 0) - (wall?.LeftFaceOffset ?? 0), joined: true);
            if (wall?.Niches is null || wall.Niches.Count == 0 || wall.IsFree || solids.Count == 0)
            {
                return solids;
            }

            TPArch.Core.Walls.WallLayout layout;
            try
            {
                layout = new TPArch.Core.Walls.WallLayout(wall);
            }
            catch (ArgumentException)
            {
                return solids;
            }

            double wallTop = wall.BaseElevation + wall.Height;
            foreach (WallNicheHost host in wall.Niches.Where(h => h?.Niche != null && h.To - h.From > Tolerance.Length))
            {
                List<Vector2> outline = NicheRules.HostOutline(layout, host);
                if (outline.Count < 3)
                {
                    continue;
                }

                Vector2 a = outline[0];
                Vector2 b = outline[outline.Count - 1];
                Vector2 mouth = (a + b) / 2;
                Vector2 centroid = new Vector2(outline.Average(p => p.X), outline.Average(p => p.Y));
                Vector2 inward = (b - a).Normalized().PerpendicularLeft();
                if (inward.Dot(centroid - mouth) < 0)
                {
                    inward = -inward;
                }

                double bottom = wall.BaseElevation + Math.Max(0, host.Niche.Sill);
                double top = Math.Min(wallTop, bottom + host.Niche.Height);
                if (top - bottom < SectionCutter.Tol)
                {
                    continue;
                }

                Vector2 probe = mouth + inward;
                SectionSolid target = solids.FirstOrDefault(s => PolygonClip.Contains(s.Footprint, probe))
                    ?? solids.OrderBy(s => s.Centroid.DistanceTo(probe)).First();
                target.Niches.Add(new SolidNiche(outline, bottom, top, inward, NicheRules.HostThrough(layout, host)) { Id = host.Niche.Id ?? string.Empty });
            }

            return solids;
        }

        /// <summary>Khối đứng giữa mặt trái (dời <paramref name="left"/>) và mặt phải (dời −<paramref name="right"/>) so với đường tường.</summary>
        private static List<SectionSolid> FromWall(Wall wall, double left, double right, bool joined = false)
        {
            var result = new List<SectionSolid>();
            if (wall is null || wall.Thickness <= 0 || wall.Height <= 0)
            {
                return result;
            }

            if (wall.IsFree)
            {
                // Tường vùng tự do: một khối đáy = đường bao → mặt cắt cắt đúng bề dày tại chỗ cắt (spec xref-normalize câu 12).
                result.Add(new SectionSolid(SolidKinds.Wall, WallFree.Points(wall), wall.BaseElevation, wall.BaseElevation + wall.Height).From(SolidKinds.Wall, wall.Id));
                return result;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return result;
            }

            double t = left + right;
            double miter = 4 * t;
            List<Vector2> leftEdge = Polyline2.Offset(path, wall.Closed, left, miter);
            List<Vector2> rightEdge = Polyline2.Offset(path, wall.Closed, -right, miter);
            if (joined && !wall.Closed)
            {
                var layout = new TPArch.Core.Walls.WallLayout(wall);
                leftEdge[0] = layout.EndPoint(left, finish: false, atStart: true);
                rightEdge[0] = layout.EndPoint(-right, finish: false, atStart: true);
                leftEdge[leftEdge.Count - 1] = layout.EndPoint(left, finish: false, atStart: false);
                rightEdge[rightEdge.Count - 1] = layout.EndPoint(-right, finish: false, atStart: false);
            }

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
                        Math.Min(top, ob + opening.Height)) { Id = opening.Id ?? string.Empty });
                }

                var footprint = new List<Vector2> { rightEdge[k], rightEdge[k1], leftEdge[k1], leftEdge[k] };
                if (hasArcs && arcSegments.Contains(sources[k]))
                {
                    sequence = k > 0 && sources[k - 1] == sources[k] ? sequence + 1 : 0;
                    result.Add(new SectionSolid(SolidKinds.Wall, footprint, bottom, top, openings, $"{wall.Id}/{sources[k]}", sequence).From(SolidKinds.Wall, wall.Id));
                    continue;
                }

                result.Add(new SectionSolid(SolidKinds.Wall, footprint, bottom, top, openings).From(SolidKinds.Wall, wall.Id));
            }

            return result;
        }

        public static SectionSolid FromColumn(Column column) =>
            new SectionSolid(SolidKinds.Column, BeamRules.ColumnOutline(column), column.BaseElevation, column.BaseElevation + Math.Max(0, column.Height))
                .From(SolidKinds.Column, column.Id);

        public static SectionSolid FromBeam(Beam beam) =>
            new SectionSolid(SolidKinds.Beam, BeamRules.Outline(beam), beam.TopElevation - Math.Max(0, beam.Depth), beam.TopElevation) // cong: dải cung (G5b)
                .From(SolidKinds.Beam, beam.Id);

        public static SectionSolid FromSlab(Slab slab) =>
            new SectionSolid(SolidKinds.Slab, slab.Points.ToList(), slab.TopElevation - Math.Max(0, slab.Thickness), slab.TopElevation)
                .From(SolidKinds.Slab, slab.Id);
    }
}
