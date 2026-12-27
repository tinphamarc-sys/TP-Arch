using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Tính các đường của tường trên mặt bằng từ dữ liệu <see cref="Wall"/>. Specs: docs/specs/walls/wall-draw.md, opening.md
    /// Lớp vẽ (WallRenderer) chỉ việc chuyển các danh sách điểm này thành polyline / hatch / cung.
    /// </summary>
    public static class WallGeometry
    {
        /// <summary>Góc quá nhọn: điểm giao mép xa đỉnh hơn (hệ số × dày) thì không nối vát.</summary>
        public const double MiterLimitFactor = 10;

        public static WallShape Compute(Wall wall) => Compute(wall, null);

        /// <param name="symbolOf">Kiểu ký hiệu (DoorSymbol) theo id loại cửa; null → không vẽ ký hiệu cửa.</param>
        public static WallShape Compute(Wall wall, Func<string, string>? symbolOf)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            IReadOnlyList<string> errors = WallValidator.Validate(wall);
            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", errors), nameof(wall));
            }

            if (wall.IsFree)
            {
                WallShape free = WallFree.Shape(wall); // tường vùng tự do: hình = đường bao (không nối góc)
                if (wall.Openings.Count > 0)
                {
                    var freeLayout = new WallLayout(wall);
                    AddOpenings(free, freeLayout, wall.Openings.OrderBy(o => o.Start), symbolOf, jambCoats: false);
                }

                return free;
            }

            var layout = new WallLayout(wall);
            WallPathFrame frame = layout.Frame;
            double leftOffset = layout.LeftFace;
            double rightOffset = -layout.RightFace;
            double t = wall.Thickness;

            List<Vector2>? leftFinish = layout.HasLeftFinish ? layout.Polyline(layout.LeftFinish, finish: true) : null;
            List<Vector2>? rightFinish = layout.HasRightFinish ? layout.Polyline(layout.RightFinish, finish: true) : null;

            var shape = new WallShape(
                wall.Closed,
                layout.Path,
                layout.Polyline(layout.LeftFace, finish: false),
                layout.Polyline(layout.RightFace, finish: false),
                Polyline2.Offset(layout.Path, wall.Closed, leftOffset - (t / 2), layout.MaxMiter),
                leftFinish,
                rightFinish);

            WallJoins joins = wall.NoJoin || wall.Joins is null ? new WallJoins() : wall.Joins;
            List<WallOpening> openings = wall.Openings.OrderBy(o => o.Start).ToList();
            // Ô cửa: nét trát cắt đúng bề rộng cửa; lõi (mép + hatch) lùi thêm lớp vữa bọc má cửa (28/10 — trát quay vào má).
            var openingCuts = openings.Select(o => (o.Start, o.End)).ToList();
            var coreCuts = openings.Select(o => (o.Start - layout.JambCoat(o), o.End + layout.JambCoat(o))).ToList();

            // Nét mép / trát: mỗi nét có đầu / cuối riêng (theo chỗ nối), trừ ô cửa + khoảng hở của chính nét đó.
            void AddPieces(List<WallPiece> target, IReadOnlyList<Vector2> vertices, string line, double offset, bool finish)
            {
                var cuts = new List<(double, double)>(finish ? openingCuts : coreCuts);
                cuts.AddRange(joins.Gaps.Where(g => g.Line == line).Select(g => (g.From, g.To)));
                cuts.AddRange(NicheCuts(wall, layout, line == LineKind.Left || line == LineKind.LeftFinish)); // hốc (spec walls/niche.md): hở mặt có hốc, hốc xuyên hở cả hai
                if (wall.Closed && cuts.Count == 0)
                {
                    target.Add(new WallPiece(vertices, true));
                    return;
                }

                double from = layout.StartStation(offset, finish);
                double to = layout.EndStation(offset, finish);

                // Bo góc đặc (28/10): mặt dừng ở điểm tiếp xúc, mép bo nối sang mặt tường kia.
                bool left = line == LineKind.Left || line == LineKind.LeftFinish;
                CornerFillShape? fillStart = layout.FillShape(true, left, finish);
                CornerFillShape? fillEnd = layout.FillShape(false, left, finish);
                var spans = new List<(double, double)>();
                if (fillStart?.Hollow == true)
                {
                    spans.Add((from, from + fillStart.InnerDistance)); // xây rỗng: mặt vẫn vẽ từ góc tới vỏ
                }

                if (fillEnd?.Hollow == true)
                {
                    spans.Add((to - fillEnd.InnerDistance, to));
                }

                spans.Add((from + (fillStart?.Distance ?? 0), to - (fillEnd?.Distance ?? 0)));
                foreach ((double from2, double to2) in spans)
                {
                    foreach ((double a, double b) in LineIntervals(frame, from2, to2, cuts))
                    {
                        List<Vector2> points = frame.Extract(vertices, offset, a, b);
                        if (points.Count >= 2)
                        {
                            target.Add(new WallPiece(points, false));
                        }
                    }
                }

                foreach (CornerFillShape? fill in new[] { fillStart, fillEnd })
                {
                    if (fill != null)
                    {
                        target.Add(new WallPiece(fill.Edge, false));
                        if (fill.InnerEdge != null)
                        {
                            target.Add(new WallPiece(fill.InnerEdge, false));
                        }
                    }
                }
            }

            AddPieces(shape.LeftEdgePieces, shape.LeftEdge, LineKind.Left, leftOffset, false);
            AddPieces(shape.RightEdgePieces, shape.RightEdge, LineKind.Right, -rightOffset, false);
            if (leftFinish != null)
            {
                AddPieces(shape.LeftFinishPieces, leftFinish, LineKind.LeftFinish, layout.LeftFinish, true);
            }

            if (rightFinish != null)
            {
                AddPieces(shape.RightFinishPieces, rightFinish, LineKind.RightFinish, layout.RightFinish, true);
            }

            AddHatch(shape, layout, openings, joins);
            foreach (bool atStart in new[] { true, false })
            {
                foreach (bool left in new[] { true, false })
                {
                    if (layout.FillShape(atStart, left, finish: false) is CornerFillShape fill)
                    {
                        shape.HatchRegions.Add(new IReadOnlyList<Vector2>[] { fill.Region() });
                    }
                }
            }

            AddCaps(shape, layout);
            AddFinishRegions(shape, layout, openings);

            AddOpenings(shape, layout, openings, symbolOf, jambCoats: true);
            AddNiches(shape, layout, wall);
            return shape;
        }

        /// <summary>Khoảng hở do hốc trên một mặt (station dọc đường vẽ): hốc ở mặt đó, hoặc hốc xuyên.</summary>
        private static IEnumerable<(double, double)> NicheCuts(Wall wall, WallLayout layout, bool left)
        {
            if (wall.Niches is null)
            {
                yield break;
            }

            foreach (WallNicheHost host in wall.Niches)
            {
                if (host.To - host.From > Tolerance.Length && (host.Left == left || NicheRules.HostThrough(layout, host)))
                {
                    yield return (host.From, host.To);
                }
            }
        }

        /// <summary>
        /// Hốc gắn vào tường (spec walls/niche.md — chỉ có lúc tính triển khai / mặt cắt): vùng hatch + vỏ trát trừ lòng hốc (kéo miệng ra quá mặt trát), nét tường cắt quanh hốc
        /// vào mép mặt có hốc (hốc xuyên: hai má vào <see cref="WallShape.Jambs"/>), đường bao hốc (polyline kín nét thấy) vào <see cref="WallShape.NicheOutlines"/>.
        /// </summary>
        private static void AddNiches(WallShape shape, WallLayout layout, Wall wall)
        {
            if (wall.Niches is null || wall.Niches.Count == 0)
            {
                return;
            }

            foreach (WallNicheHost host in wall.Niches.Where(h => h.To - h.From > Tolerance.Length))
            {
                List<Vector2> cutter = NicheRules.HostOutline(layout, host, 1); // miệng hốc ở mặt hoàn thiện (19/12) — kéo ra 1 mm cho chắc trừ hết vỏ trát
                Subtract(shape.HatchRegions, cutter);
                Subtract(shape.LeftFinishShell, cutter);
                Subtract(shape.RightFinishShell, cutter);
                List<List<Vector2>> cutLines = NicheRules.HostCutLines(layout, host);
                if (NicheRules.HostThrough(layout, host))
                {
                    shape.Jambs.AddRange(cutLines.Where(l => l.Count == 2).Select(l => new Segment2(l[0], l[1])));
                }
                else
                {
                    (host.Left ? shape.LeftEdgePieces : shape.RightEdgePieces).AddRange(cutLines.Select(l => new WallPiece(l, false)));
                }

                shape.NicheOutlines.Add((host.Niche.Id, NicheRules.HostOutline(layout, host)));
            }
        }

        /// <summary>Trừ một vòng khỏi các vùng (vòng đầu mỗi vùng = biên ngoài). Phép trừ hỏng → giữ vùng cũ.</summary>
        private static void Subtract(List<IReadOnlyList<IReadOnlyList<Vector2>>> regions, List<Vector2> cutter)
        {
            if (regions.Count == 0 || cutter.Count < 3)
            {
                return;
            }

            var cutters = new[] { PolygonBoolean.Oriented(new SourcedLoop(cutter), true) };
            var result = new List<IReadOnlyList<IReadOnlyList<Vector2>>>();
            foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in regions)
            {
                if (region.Count == 0)
                {
                    continue;
                }

                List<SourcedLoop> subject = region.Select((loop, i) => PolygonBoolean.Oriented(new SourcedLoop(loop.ToList()), i == 0)).ToList();
                if (!PolygonBoolean.TryDifference(subject, cutters, out List<SourcedRegion> pieces))
                {
                    result.Add(region);
                    continue;
                }

                foreach (SourcedRegion piece in pieces.Where(p => p.Area > 1))
                {
                    var loops = new List<IReadOnlyList<Vector2>> { piece.Outer.Points };
                    loops.AddRange(piece.Holes.Select(h => (IReadOnlyList<Vector2>)h.Points));
                    result.Add(loops);
                }
            }

            regions.Clear();
            regions.AddRange(result);
        }

        /// <summary>Má cửa, vữa bọc má và ký hiệu từng ô cửa.</summary>
        private static void AddOpenings(WallShape shape, WallLayout layout, IEnumerable<WallOpening> openings, Func<string, string>? symbolOf, bool jambCoats)
        {
            WallPathFrame frame = layout.Frame;
            double leftOffset = layout.LeftFace;
            double rightOffset = -layout.RightFace;
            foreach (WallOpening opening in openings)
            {
                frame.Locate(opening.Station, out int segment, out double center);
                double t0 = center - (opening.Width / 2);
                double t1 = center + (opening.Width / 2);
                double jc = layout.JambCoat(opening);
                shape.Jambs.Add(Jamb(frame, segment, t0 - jc, leftOffset, -rightOffset));
                shape.Jambs.Add(Jamb(frame, segment, t1 + jc, leftOffset, -rightOffset));
                if (jambCoats && jc > Tolerance.Length)
                {
                    AddJambCoat(shape, layout, frame, segment, t0, -jc);
                    AddJambCoat(shape, layout, frame, segment, t1, jc);
                }

                if (symbolOf != null)
                {
                    string symbol = DoorSymbol.IsValid(opening.Symbol) ? opening.Symbol : symbolOf(opening.DoorTypeId);
                    shape.Symbols.Add(Symbol(frame, segment, t0, t1, leftOffset, -rightOffset, opening, symbol));
                }
            }
        }

        /// <summary>
        /// Các khoảng còn vẽ của một nét: tường hở = [from, to] trừ các khoảng cắt; tường kín = vòng tròn trừ khoảng cắt
        /// (khoảng cuối có thể vượt Total — vòng qua điểm đầu). Khoảng cắt chồng nhau được gộp.
        /// </summary>
        internal static List<(double From, double To)> LineIntervals(WallPathFrame frame, double from, double to, IEnumerable<(double A, double B)> cuts)
        {
            var result = new List<(double, double)>();
            void Add(double a, double b)
            {
                if (b - a > Tolerance.Length)
                {
                    result.Add((a, b));
                }
            }

            double total = frame.Total;
            List<(double A, double B)> sorted;
            if (frame.Closed)
            {
                sorted = cuts
                    .Where(c => c.B - c.A > Tolerance.Length)
                    .Select(c =>
                    {
                        double shift = Math.Floor(c.A / total) * total;
                        return (A: c.A - shift, B: c.B - shift);
                    })
                    .OrderBy(c => c.A)
                    .ToList();
            }
            else
            {
                sorted = cuts.Where(c => c.B - c.A > Tolerance.Length).OrderBy(c => c.A).ToList();
            }

            var merged = new List<(double A, double B)>();
            foreach ((double a, double b) in sorted)
            {
                if (merged.Count > 0 && a <= merged[merged.Count - 1].B + Tolerance.Length)
                {
                    (double pa, double pb) = merged[merged.Count - 1];
                    merged[merged.Count - 1] = (pa, Math.Max(pb, b));
                }
                else
                {
                    merged.Add((a, b));
                }
            }

            if (!frame.Closed)
            {
                double current = from;
                foreach ((double a, double b) in merged)
                {
                    if (b <= current)
                    {
                        continue;
                    }

                    if (a >= to)
                    {
                        break;
                    }

                    Add(current, Math.Min(a, to));
                    current = Math.Max(current, b);
                }

                Add(current, to);
                return result;
            }

            if (merged.Count == 0)
            {
                Add(0, total);
                return result;
            }

            // Khoảng cắt cuối vượt qua điểm đầu vòng sau → gộp vào khoảng đầu.
            while (merged.Count > 1 && merged[merged.Count - 1].B - total >= merged[0].A - Tolerance.Length)
            {
                (double la, double lb) = merged[merged.Count - 1];
                merged[0] = (la - total, Math.Max(merged[0].B, lb - total));
                merged.RemoveAt(merged.Count - 1);
            }

            for (int i = 0; i + 1 < merged.Count; i++)
            {
                Add(merged[i].B, merged[i + 1].A);
            }

            Add(merged[merged.Count - 1].B, merged[0].A + total);
            return result;
        }

        /// <summary>
        /// Vùng hatch: thân tường trừ ô cửa (cắt vuông góc) và vùng bỏ hatch ở chỗ giao X (biên riêng hai mặt).
        /// Mỗi vùng = đoạn mép trái + đoạn mép phải đi ngược.
        /// </summary>
        private static void AddHatch(WallShape shape, WallLayout layout, List<WallOpening> openings, WallJoins joins)
        {
            WallPathFrame frame = layout.Frame;
            double total = frame.Total;
            var cuts = openings.Select(o => (LF: o.Start - layout.JambCoat(o), LT: o.End + layout.JambCoat(o), RF: o.Start - layout.JambCoat(o), RT: o.End + layout.JambCoat(o)))
                .Concat(joins.HatchGaps.Select(g => (LF: g.LeftFrom, LT: g.LeftTo, RF: g.RightFrom, RT: g.RightTo)))
                .Where(c => c.LT - c.LF > Tolerance.Length || c.RT - c.RF > Tolerance.Length)
                .ToList();

            if (layout.Closed && cuts.Count == 0)
            {
                shape.HatchRegions.Add(shape.HatchLoops);
                return;
            }

            void AddRegion(double lf, double lt, double rf, double rt)
            {
                if (lt - lf <= Tolerance.Length && rt - rf <= Tolerance.Length)
                {
                    return;
                }

                List<Vector2> left = lt - lf > Tolerance.Length
                    ? frame.Extract(shape.LeftEdge, layout.LeftFace, lf, lt)
                    : new List<Vector2> { layout.PointAtStation(lf, layout.LeftFace) };
                List<Vector2> right = rt - rf > Tolerance.Length
                    ? frame.Extract(shape.RightEdge, layout.RightFace, rf, rt)
                    : new List<Vector2> { layout.PointAtStation(rf, layout.RightFace) };
                var loop = new List<Vector2>(left);
                for (int i = right.Count - 1; i >= 0; i--)
                {
                    loop.Add(right[i]);
                }

                loop = Polyline2.RemoveDuplicates(loop, true);
                if (loop.Count >= 3 && Math.Abs(Polyline2.SignedArea(loop)) > 1)
                {
                    shape.HatchRegions.Add(new IReadOnlyList<Vector2>[] { loop });
                }
            }

            if (!layout.Closed)
            {
                double curL = layout.StartStation(layout.LeftFace, false);
                double curR = layout.StartStation(layout.RightFace, false);
                double endL = layout.EndStation(layout.LeftFace, false);
                double endR = layout.EndStation(layout.RightFace, false);
                foreach (var c in cuts.OrderBy(x => x.LF + x.RF))
                {
                    if (c.LT <= curL && c.RT <= curR)
                    {
                        continue;
                    }

                    AddRegion(curL, Math.Min(c.LF, endL), curR, Math.Min(c.RF, endR));
                    curL = Math.Max(curL, c.LT);
                    curR = Math.Max(curR, c.RT);
                }

                AddRegion(curL, endL, curR, endR);
                return;
            }

            var ring = cuts
                .Select(c =>
                {
                    double shift = Math.Floor(((c.LF + c.RF) / 2) / total) * total;
                    return (LF: c.LF - shift, LT: c.LT - shift, RF: c.RF - shift, RT: c.RT - shift);
                })
                .OrderBy(c => c.LF + c.RF)
                .ToList();
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = i + 1 < ring.Count ? ring[i + 1] : (LF: ring[0].LF + total, LT: ring[0].LT + total, RF: ring[0].RF + total, RT: ring[0].RT + total);
                AddRegion(a.LT, b.LF, a.RT, b.RF);
            }
        }

        /// <summary>
        /// Nửa vỏ trát từng mặt có trát (W5b): vùng giữa tim (hai mặt cùng trát) hoặc mặt kia (chỉ một mặt trát) và mặt trát, theo station của nét trát (đầu hở kéo ra lớp
        /// vữa bọc, đầu nối cắt theo đường cắt trát), trừ ô cửa — KHÔNG trừ lõi / chỗ tường khác chạm vào. Vùng trát thật = hợp nửa vỏ cùng loại trát − mọi lõi tường − cột
        /// (<see cref="WallRegions.BuildFinishes"/>) — đúng cả ở góc / chữ T / chữ X, vữa bọc đầu tường / má cửa. Bo góc đặc có trát → không dựng
        /// (<see cref="WallShape.FinishRegionsUnsupported"/>).
        /// </summary>
        private static void AddFinishRegions(WallShape shape, WallLayout layout, List<WallOpening> openings)
        {
            if (!layout.HasLeftFinish && !layout.HasRightFinish)
            {
                return;
            }

            foreach (bool atStart in new[] { true, false })
            {
                foreach (bool left in new[] { true, false })
                {
                    if (layout.FillShape(atStart, left, finish: false) != null)
                    {
                        shape.FinishRegionsUnsupported = true;
                        return;
                    }
                }
            }

            WallPathFrame frame = layout.Frame;
            bool both = layout.HasLeftFinish && layout.HasRightFinish;
            var cuts = openings.Select(o => (o.Start, o.End)).ToList();
            foreach (bool left in new[] { true, false })
            {
                double side = left ? 1 : -1;
                if (!layout.HasFinishOn(side))
                {
                    continue;
                }

                List<IReadOnlyList<IReadOnlyList<Vector2>>> target = left ? shape.LeftFinishShell : shape.RightFinishShell;
                double outerOffset = layout.FaceOn(side, finish: true);
                double innerOffset = both ? layout.Center : layout.FaceOn(-side, finish: true);
                List<Vector2> outerLine = layout.Polyline(outerOffset, finish: true);
                List<Vector2> innerLine = layout.Polyline(innerOffset, finish: true);
                if (layout.Closed && cuts.Count == 0)
                {
                    bool outerFirst = Math.Abs(Polyline2.SignedArea(outerLine)) >= Math.Abs(Polyline2.SignedArea(innerLine));
                    target.Add(outerFirst ? new IReadOnlyList<Vector2>[] { outerLine, innerLine } : new IReadOnlyList<Vector2>[] { innerLine, outerLine });
                    continue;
                }

                double from = layout.StartStation(outerOffset, finish: true);
                double to = layout.EndStation(outerOffset, finish: true);
                double innerFrom = layout.StartStation(innerOffset, finish: true);
                double innerTo = layout.EndStation(innerOffset, finish: true);
                foreach ((double a, double b) in LineIntervals(frame, from, to, cuts))
                {
                    if (!layout.Closed && !HasCore(layout, openings, a, b))
                    {
                        continue; // cửa sát đầu tường: bên kia cửa không còn lõi cho vữa bám
                    }

                    double ia = !layout.Closed && Math.Abs(a - from) <= Tolerance.Length ? innerFrom : a;
                    double ib = !layout.Closed && Math.Abs(b - to) <= Tolerance.Length ? innerTo : b;
                    AddBand(target, frame, outerLine, outerOffset, a, b, innerLine, innerOffset, ia, ib);
                }
            }
        }

        /// <summary>Giữa hai mép cửa / đầu tường <paramref name="a"/> … <paramref name="b"/> (station nét trát) có thân tường không.</summary>
        private static bool HasCore(WallLayout layout, List<WallOpening> openings, double a, double b)
        {
            WallOpening? before = openings.FirstOrDefault(o => Math.Abs(o.End - a) <= Tolerance.Length);
            WallOpening? after = openings.FirstOrDefault(o => Math.Abs(o.Start - b) <= Tolerance.Length);
            double from = before != null ? a + layout.JambCoat(before) : Math.Min(layout.StartStation(layout.LeftFace, false), layout.StartStation(layout.RightFace, false));
            double to = after != null ? b - layout.JambCoat(after) : Math.Max(layout.EndStation(layout.LeftFace, false), layout.EndStation(layout.RightFace, false));
            return to - from > WallRegions.SnapTolerance;
        }

        /// <summary>Một mảnh: đường thứ nhất từ a → b, đường thứ hai từ b2 → a2 (ngược lại), khép kín.</summary>
        private static void AddBand(List<IReadOnlyList<IReadOnlyList<Vector2>>> target, WallPathFrame frame, IReadOnlyList<Vector2> first, double firstOffset,
            double a, double b, IReadOnlyList<Vector2> second, double secondOffset, double a2, double b2)
        {
            if (b - a <= Tolerance.Length && b2 - a2 <= Tolerance.Length)
            {
                return;
            }

            var loop = new List<Vector2>(frame.Extract(first, firstOffset, a, b));
            List<Vector2> back = frame.Extract(second, secondOffset, a2, b2);
            for (int i = back.Count - 1; i >= 0; i--)
            {
                loop.Add(back[i]);
            }

            loop = Polyline2.RemoveDuplicates(loop, true);
            if (loop.Count >= 3 && Math.Abs(Polyline2.SignedArea(loop)) > 1)
            {
                target.Add(new IReadOnlyList<Vector2>[] { loop });
            }
        }

        /// <summary>
        /// Lớp vữa bọc một má cửa ở <paramref name="t"/> (mặt cửa đã trát): nét ngang nối nét trát trái ↔ phải ngay tại mép cửa; mặt không trát kéo mép lõi
        /// từ chỗ lõi lùi (<paramref name="t"/> + <paramref name="coat"/>) ra tới mép cửa. Vẽ chung lớp với nắp trát (<see cref="WallShape.FinishCaps"/>).
        /// </summary>
        private static void AddJambCoat(WallShape shape, WallLayout layout, WallPathFrame frame, int segment, double t, double coat)
        {
            Vector2 At(double station, double offset) => Jamb(frame, segment, station, offset, offset).Start;

            Vector2 a = At(t, layout.LeftFinish);
            Vector2 b = At(t, layout.RightFinish);
            shape.FinishCaps.Add((new Segment2(a, b), layout.HasLeftFinish));
            if (!layout.HasLeftFinish)
            {
                shape.FinishCaps.Add((new Segment2(At(t + coat, layout.LeftFace), a), false));
            }

            if (!layout.HasRightFinish)
            {
                shape.FinishCaps.Add((new Segment2(At(t + coat, layout.RightFace), b), true));
            }
        }

        /// <summary>
        /// Nắp đầu tường hở: đầu không nối hoặc "extend" (+ nắp trát nếu có trát); "stem" / "butt" không vẽ nắp. Đầu KHÔNG nối có trát: lớp trát bọc
        /// đầu lõi (nắp trát cách nắp lõi <see cref="WallLayout.EndCoat"/>; mặt không trát kéo mép ra nối vào nắp trát).
        /// </summary>
        private static void AddCaps(WallShape shape, WallLayout layout)
        {
            if (layout.Closed)
            {
                return;
            }

            foreach (bool atStart in new[] { true, false })
            {
                EndJoin? join = atStart ? layout.JoinAtStart : layout.JoinAtEnd;
                if (join != null && !EndJoinKind.HasCap(join.Kind))
                {
                    continue;
                }

                double Station(double offset, bool finish) =>
                    atStart ? layout.StartStation(offset, finish) : layout.EndStation(offset, finish);

                Vector2 left = layout.PointAtStation(Station(layout.LeftFace, false), layout.LeftFace);
                Vector2 right = layout.PointAtStation(Station(layout.RightFace, false), layout.RightFace);
                shape.EndCaps.Add(new Segment2(left, right));

                double endCoat = layout.CoatAt(atStart);
                if (join is null && endCoat > Tolerance.Length)
                {
                    double core = atStart ? 0 : layout.Frame.Total;
                    double coat = atStart ? -endCoat : layout.Frame.Total + endCoat;
                    Vector2 a = layout.PointAtStation(coat, layout.LeftFinish);
                    Vector2 b = layout.PointAtStation(coat, layout.RightFinish);
                    shape.FinishCaps.Add((new Segment2(a, b), layout.HasLeftFinish));
                    if (!layout.HasLeftFinish)
                    {
                        shape.FinishCaps.Add((new Segment2(layout.PointAtStation(core, layout.LeftFace), a), false));
                    }

                    if (!layout.HasRightFinish)
                    {
                        shape.FinishCaps.Add((new Segment2(layout.PointAtStation(core, layout.RightFace), b), true));
                    }

                    continue;
                }

                if (join is null)
                {
                    // Tắt bọc đầu (Wall.NoStartCoat / NoEndCoat): lớp trát dừng bằng đầu lõi — khép dải trát bằng nét ngang qua bề dày trát.
                    double core = atStart ? 0 : layout.Frame.Total;
                    if (layout.HasLeftFinish)
                    {
                        shape.FinishCaps.Add((new Segment2(layout.PointAtStation(core, layout.LeftFace), layout.PointAtStation(core, layout.LeftFinish)), true));
                    }

                    if (layout.HasRightFinish)
                    {
                        shape.FinishCaps.Add((new Segment2(layout.PointAtStation(core, layout.RightFace), layout.PointAtStation(core, layout.RightFinish)), false));
                    }

                    continue;
                }

                if (layout.HasLeftFinish || layout.HasRightFinish)
                {
                    // Nắp trát nằm trên finishCut: từ nét trát (hoặc mép, nếu mặt đó không trát) bên trái tới bên phải.
                    int segment = atStart ? 0 : layout.LastSegment;
                    double? tl = layout.CutStation(segment, layout.LeftFinish, join.FinishCut);
                    double? tr = layout.CutStation(segment, layout.RightFinish, join.FinishCut);
                    if (tl.HasValue && tr.HasValue)
                    {
                        Vector2 a = layout.Frame.PointAt(segment, tl.Value, layout.LeftFinish);
                        Vector2 b = layout.Frame.PointAt(segment, tr.Value, layout.RightFinish);
                        shape.FinishCaps.Add((new Segment2(a, b), layout.HasLeftFinish));
                    }
                }
            }
        }

        /// <summary>
        /// Giới hạn đặt cửa trên từng đoạn (tính trong đoạn, từ 0 tới chiều dài đoạn): ô cửa không được vượt qua
        /// "nách" tường — tức điểm nối vát của mép tường / nét trát ở hai đầu đoạn (góc tường, đầu tường hở = mép nắp).
        /// Dùng chung cho kiểm tra hợp lệ và cho bộ giải vị trí khi đặt cửa.
        /// </summary>
        public static IReadOnlyList<(double Lo, double Hi)> SegmentLimits(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            var frame = new WallPathFrame(path, wall.Closed);
            double t = wall.Thickness;
            double leftOffset = wall.LeftFaceOffset;
            double rightOffset = t - leftOffset;
            double maxMiter = MiterLimitFactor * Math.Max(t, wall.Finishes.Left.Thickness + wall.Finishes.Right.Thickness + t);

            var edges = new List<List<Vector2>>
            {
                Polyline2.Offset(path, wall.Closed, leftOffset, maxMiter),
                Polyline2.Offset(path, wall.Closed, -rightOffset, maxMiter),
            };
            if (wall.Finishes.Left.IsApplied && wall.Finishes.Left.Thickness > 0)
            {
                edges.Add(Polyline2.Offset(path, wall.Closed, leftOffset + wall.Finishes.Left.Thickness, maxMiter));
            }

            if (wall.Finishes.Right.IsApplied && wall.Finishes.Right.Thickness > 0)
            {
                edges.Add(Polyline2.Offset(path, wall.Closed, -(rightOffset + wall.Finishes.Right.Thickness), maxMiter));
            }

            int n = path.Count;
            var limits = new (double Lo, double Hi)[frame.Segments.Count];
            for (int k = 0; k < frame.Segments.Count; k++)
            {
                Segment2 segment = frame.Segments[k];
                Vector2 u = segment.Direction;
                double lo = 0;
                double hi = segment.Length;
                foreach (List<Vector2> edge in edges)
                {
                    lo = Math.Max(lo, (edge[k] - segment.Start).Dot(u));
                    hi = Math.Min(hi, (edge[(k + 1) % n] - segment.Start).Dot(u));
                }

                limits[k] = (lo, hi);
            }

            // Đầu tường đã nối (spec wall-joins.md): nách = nơi các nét bắt đầu / kết thúc sau khi cắt.
            var layout = new WallLayout(wall);
            if (!wall.Closed && limits.Length > 0)
            {
                var lines = new[]
                {
                    (layout.LeftFace, false), (layout.RightFace, false), (layout.LeftFinish, true), (layout.RightFinish, true),
                };
                int last = limits.Length - 1;
                double lastStart = frame.SegmentStart(last);
                foreach ((double offset, bool finish) in lines)
                {
                    if (layout.JoinAtStart != null)
                    {
                        limits[0] = (Math.Max(limits[0].Lo, layout.StartStation(offset, finish)), limits[0].Hi);
                    }

                    if (layout.JoinAtEnd != null)
                    {
                        limits[last] = (limits[last].Lo, Math.Min(limits[last].Hi, layout.EndStation(offset, finish) - lastStart));
                    }
                }
            }

            // Đoạn cung (G5): các dây cung của một cung là MỘT đoạn — nách ở hai đầu cung (giới hạn tính lại theo từng dây cung).
            if (WallPath.HasArcs(wall))
            {
                foreach ((int first, int last, _) in WallPath.SegmentGroups(wall))
                {
                    if (last == first || last >= limits.Length)
                    {
                        continue;
                    }

                    double lo = frame.SegmentStart(first) + limits[first].Lo;
                    double hi = frame.SegmentStart(last) + limits[last].Hi;
                    for (int k = first; k <= last; k++)
                    {
                        limits[k] = (lo - frame.SegmentStart(k), hi - frame.SegmentStart(k));
                    }
                }
            }

            return limits;
        }

        /// <summary>Nét má cửa ngang thân tường tại vị trí <paramref name="t"/> tính từ đầu đoạn <paramref name="segment"/> (ra ngoài đoạn → tìm lại đúng dây cung).</summary>
        private static Segment2 Jamb(WallPathFrame frame, int segment, double t, double left, double right)
        {
            if (t < -Tolerance.Length || t > frame.Segments[segment].Length + Tolerance.Length)
            {
                frame.Locate(frame.SegmentStart(segment) + t, out segment, out t);
            }

            return new Segment2(frame.PointAt(segment, t, left), frame.PointAt(segment, t, right));
        }

        /// <summary>
        /// Ký hiệu cửa: cửa nằm gọn trong một đoạn → như trước; cửa trên đoạn cong (trải qua nhiều dây cung — G5) → dựng trên dây cung nối hai má cửa.
        /// </summary>
        private static OpeningSymbol Symbol(WallPathFrame frame, int segment, double t0, double t1, double left, double right, WallOpening opening, string symbol)
        {
            if (t0 >= -Tolerance.Length && t1 <= frame.Segments[segment].Length + Tolerance.Length)
            {
                return OpeningSymbolGeometry.Build(frame, segment, t0, t1, left, right, opening, symbol);
            }

            Segment2 a = Jamb(frame, segment, t0, 0, 0);
            Segment2 b = Jamb(frame, segment, t1, 0, 0);
            var chord = new WallPathFrame(new[] { a.Start, b.Start }, false);
            return OpeningSymbolGeometry.Build(chord, 0, 0, chord.Total, left, right, opening, symbol);
        }
    }

    /// <summary>Một đoạn nét (polyline) của tường.</summary>
    public sealed class WallPiece
    {
        public WallPiece(IReadOnlyList<Vector2> points, bool closed)
        {
            Points = points;
            Closed = closed;
        }

        public IReadOnlyList<Vector2> Points { get; }

        public bool Closed { get; }
    }

    /// <summary>Kết quả hình học của một tường (mm, toạ độ bản vẽ WCS).</summary>
    public sealed class WallShape
    {
        public WallShape(
            bool closed,
            IReadOnlyList<Vector2> path,
            IReadOnlyList<Vector2> leftEdge,
            IReadOnlyList<Vector2> rightEdge,
            IReadOnlyList<Vector2> axis,
            IReadOnlyList<Vector2>? leftFinish,
            IReadOnlyList<Vector2>? rightFinish)
        {
            Closed = closed;
            Path = path;
            LeftEdge = leftEdge;
            RightEdge = rightEdge;
            Axis = axis;
            LeftFinish = leftFinish;
            RightFinish = rightFinish;
        }

        public bool Closed { get; }

        /// <summary>Đường người dùng vẽ (đã bỏ điểm trùng).</summary>
        public IReadOnlyList<Vector2> Path { get; }

        /// <summary>Mép trái LIỀN (chưa cắt cửa) — dùng cho tính toán; vẽ dùng <see cref="LeftEdgePieces"/>.</summary>
        public IReadOnlyList<Vector2> LeftEdge { get; }

        public IReadOnlyList<Vector2> RightEdge { get; }

        /// <summary>Nét tim (giữa hai mép) — luôn liền, không cắt tại cửa.</summary>
        public IReadOnlyList<Vector2> Axis { get; }

        /// <summary>Nét trát mặt trái LIỀN; null nếu không trát.</summary>
        public IReadOnlyList<Vector2>? LeftFinish { get; }

        public IReadOnlyList<Vector2>? RightFinish { get; }

        /// <summary>Mép trái đã cắt tại ô cửa (các đoạn để vẽ).</summary>
        public List<WallPiece> LeftEdgePieces { get; } = new List<WallPiece>();

        public List<WallPiece> RightEdgePieces { get; } = new List<WallPiece>();

        public List<WallPiece> LeftFinishPieces { get; } = new List<WallPiece>();

        public List<WallPiece> RightFinishPieces { get; } = new List<WallPiece>();

        /// <summary>Má cửa: nét ngang qua thân tường ở hai đầu mỗi ô cửa.</summary>
        public List<Segment2> Jambs { get; } = new List<Segment2>();

        /// <summary>Các vùng hatch; mỗi vùng là danh sách vòng (vòng đầu là biên ngoài).</summary>
        public List<IReadOnlyList<IReadOnlyList<Vector2>>> HatchRegions { get; } = new List<IReadOnlyList<IReadOnlyList<Vector2>>>();

        /// <summary>
        /// Nửa vỏ trát mặt trái (W5b — người dùng chốt 11/11: trát = vùng kín, không hatch): giữa tim (hoặc mặt kia nếu chỉ mặt này trát) và mặt trát, đầu tường theo nét
        /// trát, trừ ô cửa. Vùng trát = hợp các nửa vỏ cùng loại − lõi − cột (<see cref="WallRegions.BuildFinishes"/>). Mỗi vùng là danh sách vòng (vòng đầu là biên
        /// ngoài). Rỗng = mặt đó không trát.
        /// </summary>
        public List<IReadOnlyList<IReadOnlyList<Vector2>>> LeftFinishShell { get; } = new List<IReadOnlyList<IReadOnlyList<Vector2>>>();

        public List<IReadOnlyList<IReadOnlyList<Vector2>>> RightFinishShell { get; } = new List<IReadOnlyList<IReadOnlyList<Vector2>>>();

        /// <summary>Không dựng được dải trát (bo góc đặc có trát) → vẽ nét trát rời như trước (<see cref="LeftFinishPieces"/>, <see cref="FinishCaps"/>).</summary>
        public bool FinishRegionsUnsupported { get; set; }

        /// <summary>"Tự động" trim giao đang tắt: tường chồng lên tường khác thì mỗi tường giữ nguyên nét của nó, không hợp thân (<see cref="WallRegions.PieceOf"/>).</summary>
        public bool KeepApart { get; set; }

        /// <summary>Đường bao từng hốc gắn vào tường (id hốc, vòng kín) — polyline kín nét thấy của bậu hốc (spec walls/niche.md).</summary>
        public List<(string Id, List<Vector2> Outline)> NicheOutlines { get; } = new List<(string Id, List<Vector2> Outline)>();

        /// <summary>Ký hiệu cửa (cánh, cung, nét cửa sổ...).</summary>
        public List<OpeningSymbol> Symbols { get; } = new List<OpeningSymbol>();

        /// <summary>
        /// Biên vùng hatch khi KHÔNG có cửa. Tường hở: một vòng = mép trái + mép phải đi ngược. Tường kín: hai vòng
        /// (vòng ngoài trước, vòng trong sau), vùng hatch là phần giữa hai vòng.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<Vector2>> HatchLoops
        {
            get
            {
                if (Closed)
                {
                    // Vòng ngoài (diện tích lớn hơn) đứng trước — lớp vẽ đánh dấu vòng đầu là biên ngoài.
                    bool leftIsOuter = Math.Abs(Polyline2.SignedArea(LeftEdge)) >= Math.Abs(Polyline2.SignedArea(RightEdge));
                    return leftIsOuter ? new[] { LeftEdge, RightEdge } : new[] { RightEdge, LeftEdge };
                }

                var loop = new List<Vector2>(LeftEdge);
                for (int i = RightEdge.Count - 1; i >= 0; i--)
                {
                    loop.Add(RightEdge[i]);
                }

                return new IReadOnlyList<Vector2>[] { loop };
            }
        }

        /// <summary>Diện tích mặt bằng của thân tường (mm²), đã trừ ô cửa — để kiểm tra, không dùng cho khối lượng.</summary>
        public double PlanArea
        {
            get
            {
                double total = 0;
                foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in HatchRegions.Count > 0 ? HatchRegions : new List<IReadOnlyList<IReadOnlyList<Vector2>>> { HatchLoops })
                {
                    double outer = Math.Abs(Polyline2.SignedArea(region[0]));
                    double holes = region.Skip(1).Sum(l => Math.Abs(Polyline2.SignedArea(l)));
                    total += outer - holes;
                }

                return total;
            }
        }

        /// <summary>Nắp đầu tường hở (mép trái ↔ mép phải) ở đầu không nối hoặc nối "extend". Rỗng nếu tường kín.</summary>
        public List<Segment2> EndCaps { get; } = new List<Segment2>();

        /// <summary>Nắp trát ở đầu nối "extend" (Left = vẽ theo layer trát mặt trái, ngược lại mặt phải).</summary>
        public List<(Segment2 Segment, bool Left)> FinishCaps { get; } = new List<(Segment2 Segment, bool Left)>();
    }
}
