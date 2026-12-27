using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả tính giao: chỗ nối mới của từng tường (theo Id) + số chỗ mỗi loại (để báo người dùng).</summary>
    public sealed class WallJoinResult
    {
        public Dictionary<string, WallJoins> Joins { get; } = new Dictionary<string, WallJoins>(StringComparer.Ordinal);

        public int Corners { get; internal set; }

        public int Tees { get; internal set; }

        public int Crosses { get; internal set; }

        public int Butts { get; internal set; }

        /// <summary>Tường bỏ qua vì thông số lỗi (Id → lỗi đầu tiên) — không nối với tường nào; báo người dùng (29/10: "tường không nối vào nhau").</summary>
        public Dictionary<string, string> Invalid { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Tường đang tắt trim giao (ô "Không trim giao").</summary>
        public List<string> Off { get; } = new List<string>();

        public int Total => Corners + Tees + Crosses + Butts;
    }

    /// <summary>
    /// Tính chỗ giao L / T / X / nối thẳng giữa các tường (spec docs/specs/walls/wall-joins.md). Hàm thuần của hình học:
    /// cùng đầu vào → cùng kết quả. Dùng hình gốc của tường (bỏ qua joins cũ). Chỉ đoạn thẳng.
    /// </summary>
    public static class WallJoiner
    {
        /// <summary>sin 15° — dưới góc này coi là song song.</summary>
        public const double ParallelSine = 0.2588;

        public static WallJoinResult Compute(IReadOnlyList<Wall> walls)
        {
            if (walls is null)
            {
                throw new ArgumentNullException(nameof(walls));
            }

            var result = new WallJoinResult();
            var infos = new List<Info>();
            foreach (Wall wall in walls)
            {
                if (string.IsNullOrEmpty(wall.Id))
                {
                    continue;
                }

                result.Joins[wall.Id] = new WallJoins();
                if (wall.NoJoin)
                {
                    result.Off.Add(wall.Id);
                    continue;
                }

                IReadOnlyList<string> errors = WallValidator.Validate(new Wall
                {
                    Id = wall.Id,
                    Thickness = wall.Thickness,
                    Height = wall.Height,
                    Justification = wall.Justification,
                    Closed = wall.Closed,
                    Path = wall.Path,
                    Finishes = wall.Finishes,
                });
                if (errors.Count == 0)
                {
                    infos.Add(new Info(wall, result.Joins[wall.Id]));
                }
                else
                {
                    result.Invalid[wall.Id] = errors[0];
                }
            }

            // Đầu tường xử lý theo 3 lượt (spec wall-joins.md "Nút nhiều tường"): nối thẳng → góc L → chữ T.
            // Nhờ vậy nút chữ T / chữ thập do lưới trục chia đoạn (3–4 đầu tường chung một điểm) ra đúng: cặp thẳng hàng
            // nối liền làm tường chính, các đầu còn lại thành thân phụ vào cặp đó.
            var context = new Context(infos, result);
            foreach (Info w in infos)
            {
                foreach (bool atStart in w.OpenEnds)
                {
                    TryButt(w, atStart, context);
                }
            }

            CornerPass(infos, context);

            foreach (Info w in infos)
            {
                foreach (bool atStart in w.OpenEnds)
                {
                    TryTee(w, atStart, context);
                }
            }

            for (int i = 0; i < infos.Count; i++)
            {
                for (int j = i + 1; j < infos.Count; j++)
                {
                    if (infos[i].Bounds.Overlaps(infos[j].Bounds))
                    {
                        Cross(infos[i], infos[j], result);
                    }
                }
            }

            foreach (WallJoins joins in result.Joins.Values)
            {
                joins.Gaps = joins.Gaps.OrderBy(g => g.Line, StringComparer.Ordinal).ThenBy(g => g.From).ToList();
                joins.HatchGaps = joins.HatchGaps.OrderBy(g => g.LeftFrom + g.RightFrom).ToList();
            }

            return result;
        }

        // ------------------------------------------------------------------ đầu tường (L, T, nối thẳng)

        private static void TryButt(Info w, bool atStart, Context c)
        {
            if (c.Used.Contains((w, atStart)))
            {
                return;
            }

            Vector2 p = w.EndPoint(atStart);
            Vector2 outward = w.Outward(atStart);
            Info? best = null;
            bool bestStart = false;
            double bestDistance = double.MaxValue;
            foreach (Info o in c.Near(w, p))
            {
                foreach (bool oStart in o.OpenEnds)
                {
                    if (c.Used.Contains((o, oStart)))
                    {
                        continue;
                    }

                    Vector2 oOut = o.Outward(oStart);
                    double distance = p.DistanceTo(o.EndPoint(oStart));
                    if (w.FartherEnd(atStart, o.EndPoint(oStart), distance))
                    {
                        continue;
                    }

                    if (Math.Abs(outward.Cross(oOut)) < ParallelSine && outward.Dot(oOut) < 0
                        && distance <= Math.Max(w.Thickness, o.Thickness) && distance < bestDistance && InLine(w, p, outward, o, o.EndPoint(oStart)))
                    {
                        best = o;
                        bestStart = oStart;
                        bestDistance = distance;
                    }
                }
            }

            if (best is null)
            {
                return;
            }

            Vector2 middle = (p + best.EndPoint(bestStart)) * 0.5;
            if (c.ButtNodes.Any(n => n.DistanceTo(middle) <= Math.Max(w.Thickness, best.Thickness)))
            {
                return; // nút đã có một cặp thẳng hàng (chữ thập) → cặp này thành thân phụ ở lượt chữ T
            }

            if (c.InsideBody(middle, w, best))
            {
                // Hai tường chạm hai bên một tường LIỀN (vách phòng trên + vách phòng dưới cùng chỗ): KHÔNG nối thẳng xuyên qua thân tường kia
                // (hai thân chồng nhau, hatch chéo chữ X, nét đứt — lỗi người dùng báo 27/10) → mỗi đầu là thân phụ chữ T vào tường liền.
                return;
            }

            Butt(w, atStart, best, bestStart);
            c.Used.Add((w, atStart));
            c.Used.Add((best, bestStart));
            c.ButtNodes.Add(middle);
            c.Result.Butts++;
        }

        /// <summary>
        /// Nối thẳng chỉ khi hai tường THẲNG HÀNG (tim trùng) hoặc PHẲNG MỘT MẶT (lệch tim đúng nửa hiệu bề dày) — hai tường cùng dày lệch tim 100 (đối tác vẽ gãy khúc ngay
        /// chỗ vách chạm vào, thử file thật 01/12) không nối thẳng: góc L với vách + chân chữ T, vùng gộp kín không mẩu hở.
        /// </summary>
        private static bool InLine(Info w, Vector2 p, Vector2 outward, Info o, Vector2 q)
        {
            double lateral = Math.Abs((q - p).Cross(outward));
            return lateral <= 1 || Math.Abs(lateral - (Math.Abs(w.Thickness - o.Thickness) / 2)) <= 1;
        }

        /// <summary>
        /// Lượt góc L: mọi cặp đầu tường hợp lệ xét theo khoảng cách TĂNG DẦN trên toàn bản vẽ (không theo thứ tự tường) — đầu tường đi với đầu GẦN NHẤT của nó (chỗ gãy khúc:
        /// vách trùng đúng đầu tường trên → góc L với tường trên, tường dưới thành chân chữ T; trước đây tường nào duyệt trước lấy mất).
        /// </summary>
        private static void CornerPass(List<Info> infos, Context c)
        {
            var pairs = new List<(double Distance, Info W, bool WStart, Info O, bool OStart)>();
            foreach (Info w in infos)
            {
                foreach (bool atStart in w.OpenEnds)
                {
                    foreach ((Info o, bool oStart, double distance) in CornerCandidates(w, atStart, c))
                    {
                        pairs.Add((distance, w, atStart, o, oStart));
                    }
                }
            }

            foreach (var pair in pairs.OrderBy(x => x.Distance).ThenBy(x => x.W.Wall.Id, StringComparer.Ordinal).ThenBy(x => x.WStart).ThenBy(x => x.O.Wall.Id, StringComparer.Ordinal))
            {
                if (c.Used.Contains((pair.W, pair.WStart)) || c.Used.Contains((pair.O, pair.OStart)))
                {
                    continue;
                }

                TryCorner(pair.W, pair.WStart, pair.O, pair.OStart, c);
            }
        }

        private static IEnumerable<(Info O, bool OStart, double Distance)> CornerCandidates(Info w, bool atStart, Context c)
        {
            if (c.Used.Contains((w, atStart)))
            {
                yield break;
            }

            Vector2 p = w.EndPoint(atStart);
            if (c.ButtNodes.Any(n => n.DistanceTo(p) <= 2 * w.Thickness))
            {
                yield break; // đầu chạm vào cặp nối thẳng → chữ T
            }

            Vector2 outward = w.Outward(atStart);
            foreach (Info o in c.Near(w, p))
            {
                foreach (bool oStart in o.OpenEnds)
                {
                    if (c.Used.Contains((o, oStart)))
                    {
                        continue;
                    }

                    double distance = p.DistanceTo(o.EndPoint(oStart));
                    if (w.FartherEnd(atStart, o.EndPoint(oStart), distance) || o.FartherEnd(oStart, p, distance))
                    {
                        continue; // tường ngắn (dài < tổng bề dày): đầu XA cũng lọt tầm — chỉ nối đầu gần (thử file thật 01/12: góc L mất một nhánh)
                    }

                    if (!MeetAtCorner(w, atStart, o, oStart))
                    {
                        continue; // đầu kia chạm GIỮA thân tường này (chữ T sát đầu tường) — không phải góc L (thử file thật 01/12: tường biên bị cụt 250)
                    }

                    if (Math.Abs(outward.Cross(o.Outward(oStart))) >= ParallelSine && distance <= w.Thickness + o.Thickness)
                    {
                        yield return (o, oStart, distance);
                    }
                }
            }
        }

        private static void TryCorner(Info w, bool atStart, Info best, bool bestStart, Context c)
        {
            bool wPrimary = w.Thickness > best.Thickness + Tolerance.Length
                || (Math.Abs(w.Thickness - best.Thickness) <= Tolerance.Length && string.CompareOrdinal(w.Wall.Id, best.Wall.Id) < 0);
            Info a = wPrimary ? w : best;
            bool aStart = wPrimary ? atStart : bestStart;
            Info b = wPrimary ? best : w;
            bool bStart = wPrimary ? bestStart : atStart;
            if (Corner(a, aStart, b, bStart, c))
            {
                c.Used.Add((a, aStart));
                c.Used.Add((b, bStart));
                c.Result.Corners++;
            }
        }

        /// <summary>Góc L thật: giao điểm hai tim (đoạn đầu / cuối) cách mỗi đầu không quá bề dày lớn hơn của hai tường.</summary>
        private static bool MeetAtCorner(Info w, bool wStart, Info o, bool oStart)
        {
            Vector2 p = w.EndPoint(wStart), q = o.EndPoint(oStart);
            var a = new Segment2(p, p + w.Outward(wStart));
            var b = new Segment2(q, q + o.Outward(oStart));
            if (!a.TryIntersectLines(b, out Vector2 x, out _, out _))
            {
                return true;
            }

            double reach = Math.Max(w.Thickness, o.Thickness) + Tolerance.Length;
            return x.DistanceTo(p) <= reach && x.DistanceTo(q) <= reach;
        }

        private static void TryTee(Info w, bool atStart, Context c)
        {
            if (c.Used.Contains((w, atStart)))
            {
                return;
            }

            Vector2 p = w.EndPoint(atStart);
            Vector2 outward = w.Outward(atStart);
            Info? tee = null;
            int teeSegment = -1;
            double teeDistance = double.MaxValue;
            foreach (Info o in c.Near(w, p))
            {
                for (int k = 0; k < o.Frame.Segments.Count; k++)
                {
                    Segment2 s = o.Frame.Segments[k];
                    Vector2 u = s.Direction;
                    if (Math.Abs(outward.Cross(u)) < ParallelSine)
                    {
                        continue;
                    }

                    double t = (p - s.Start).Dot(u);
                    double h = u.Cross(p - s.Start);
                    if (t < -Tolerance.Length || t > s.Length + Tolerance.Length)
                    {
                        continue;
                    }

                    if (h < o.Layout.RightFace - w.Thickness || h > o.Layout.LeftFace + w.Thickness)
                    {
                        continue;
                    }

                    double distance = Math.Abs(h - o.Layout.Center);
                    double toAxis = Math.Abs(outward.Cross(u)) > Tolerance.Unit ? (h - o.Layout.Center) / -u.Cross(outward) : 0;
                    if (toAxis < -((o.Thickness / 2) + Tolerance.Length))
                    {
                        continue; // thân tường này đã chạy QUA tim tường kia (đầu tường nằm bên kia) — không phải chân chữ T (thử file thật 01/12)
                    }

                    Vector2 other = w.EndPoint(!atStart);
                    double otherT = (other - s.Start).Dot(u);
                    if (!w.Wall.Closed && otherT >= -Tolerance.Length && otherT <= s.Length + Tolerance.Length
                        && Math.Abs(u.Cross(other - s.Start) - o.Layout.Center) < distance - Tolerance.Length)
                    {
                        continue; // đầu kia của tường (ngắn) gần thân tường này hơn → đầu kia mới là chân chữ T
                    }

                    if (distance < teeDistance - Tolerance.Length)
                    {
                        tee = o;
                        teeSegment = k;
                        teeDistance = distance;
                    }
                }
            }

            if (tee != null && Stem(w, atStart, tee, teeSegment, c))
            {
                c.Used.Add((w, atStart));
                c.Result.Tees++;
            }
        }

        /// <summary>Góc L: A (chính) kéo tới mặt xa của B, có nắp; B (phụ) là thân phụ vào A.</summary>
        private static bool Corner(Info a, bool aStart, Info b, bool bStart, Context c)
        {
            int bSegment = b.EndSegment(bStart);
            double aSide = Side(b.Frame.Direction(bSegment), a.Inward(aStart));
            double far = -aSide;
            var join = new EndJoin
            {
                Kind = EndJoinKind.Extend,
                OtherId = b.Wall.Id,
                Cut = b.FaceLine(bSegment, b.Layout.FaceOn(far, false)),
                FinishCut = b.FaceLine(bSegment, b.Layout.FaceOn(far, true)),
            };
            if (!a.Fits(aStart, join))
            {
                return false;
            }

            if (!Stem(b, bStart, a, a.EndSegment(aStart), c))
            {
                return false;
            }

            a.SetEnd(aStart, join);
            return true;
        }

        /// <summary>Nối thẳng: cắt cả hai tại đường vuông góc qua trung điểm; cùng mặt → không nắp.</summary>
        private static void Butt(Info w, bool wStart, Info o, bool oStart)
        {
            Vector2 middle = (w.EndPoint(wStart) + o.EndPoint(oStart)) * 0.5;
            Vector2 outward = w.Outward(wStart);
            var line = new JoinLine(middle, new Vector2(-outward.Y, outward.X));

            // Hai mặt của O (quy về pháp tuyến của W) trùng hai mặt của W → liền một tường, không nắp.
            Vector2 nw = w.Frame.Normal(w.EndSegment(wStart));
            double sameSense = nw.Dot(o.Frame.Normal(o.EndSegment(oStart))) >= 0 ? 1 : -1;
            double h = nw.Dot(o.EndPoint(oStart) - w.EndPoint(wStart));
            double oa = h + (sameSense * o.Layout.LeftFace);
            double ob = h + (sameSense * o.Layout.RightFace);
            double tol = Tolerance.Length * 10;
            bool aligned = Math.Abs(Math.Max(oa, ob) - w.Layout.LeftFace) <= tol && Math.Abs(Math.Min(oa, ob) - w.Layout.RightFace) <= tol;
            string kind = aligned ? EndJoinKind.Butt : EndJoinKind.Extend;
            w.SetEnd(wStart, new EndJoin { Kind = kind, OtherId = o.Wall.Id, Cut = line, FinishCut = line.Clone() });
            o.SetEnd(oStart, new EndJoin { Kind = kind, OtherId = w.Wall.Id, Cut = line.Clone(), FinishCut = line.Clone() });
        }

        /// <summary>
        /// Thân phụ W (đầu <paramref name="atStart"/>) vào đoạn <paramref name="segment"/> của O: W cắt tới mặt gần của O
        /// (trát tới nét trát gần), O hở mép + nét trát mặt gần đúng bề rộng W.
        /// </summary>
        private static bool Stem(Info w, bool atStart, Info o, int segment, Context c)
        {
            Vector2 u = o.Frame.Direction(segment);
            double side = Side(u, w.Inward(atStart));
            var join = new EndJoin
            {
                Kind = EndJoinKind.Stem,
                OtherId = o.Wall.Id,
                Cut = o.FaceLine(segment, o.Layout.FaceOn(side, false)),
                FinishCut = o.FaceLine(segment, o.Layout.FaceOn(side, true)),
            };
            if (!w.Fits(atStart, join))
            {
                return false;
            }

            w.SetEnd(atStart, join);

            int wSegment = w.EndSegment(atStart);
            string faceLine = side > 0 ? LineKind.Left : LineKind.Right;
            AddGap(o, segment, faceLine, o.Layout.FaceOn(side, false), w, wSegment, w.Layout.LeftFace, w.Layout.RightFace);
            if (o.Layout.HasFinishOn(side))
            {
                string finishLine = side > 0 ? LineKind.LeftFinish : LineKind.RightFinish;
                AddGap(o, segment, finishLine, o.Layout.FaceOn(side, true), w, wSegment, w.Layout.LeftFinish, w.Layout.RightFinish);
            }

            // Bo góc đặc ở đầu này (CornerFill, 28/10): O hở mép (+ nét trát) thêm đoạn từ góc tới điểm tiếp xúc của mép bo.
            foreach (bool left in new[] { true, false })
            {
                CornerFill? fill = w.Wall.Closed ? null : w.Wall.FillAt(atStart, left);
                if (fill is null)
                {
                    continue;
                }

                AddFillGap(w, atStart, wSegment, o, segment, side, fill, finish: false);
                if (o.Layout.HasFinishOn(side) && w.Layout.HasFinishOn(fill.SideSign))
                {
                    AddFillGap(w, atStart, wSegment, o, segment, side, fill, finish: true);
                }
            }

            // Thân phụ chạm đúng chỗ O nối thẳng với tường khác (nút chữ T / chữ thập) → tường kia cũng hở mép phía này.
            Vector2 p = w.EndPoint(atStart);
            foreach (bool oStart in o.OpenEnds)
            {
                EndJoin? butt = oStart ? o.Joins.Start : o.Joins.End;
                if (butt is null || butt.Kind == EndJoinKind.Stem || butt.Kind == EndJoinKind.Extend
                    || o.EndPoint(oStart).DistanceTo(p) > w.Thickness + o.Thickness
                    || !c.ById.TryGetValue(butt.OtherId, out Info? partner))
                {
                    continue;
                }

                foreach (bool pStart in partner.OpenEnds)
                {
                    EndJoin? back = pStart ? partner.Joins.Start : partner.Joins.End;
                    if (back?.OtherId != o.Wall.Id)
                    {
                        continue;
                    }

                    int ps = partner.EndSegment(pStart);
                    double partnerSide = Side(partner.Frame.Direction(ps), w.Inward(atStart));
                    AddGap(partner, ps, partnerSide > 0 ? LineKind.Left : LineKind.Right, partner.Layout.FaceOn(partnerSide, false),
                        w, wSegment, w.Layout.LeftFace, w.Layout.RightFace);
                    if (partner.Layout.HasFinishOn(partnerSide))
                    {
                        AddGap(partner, ps, partnerSide > 0 ? LineKind.LeftFinish : LineKind.RightFinish, partner.Layout.FaceOn(partnerSide, true),
                            w, wSegment, w.Layout.LeftFinish, w.Layout.RightFinish);
                    }
                }
            }

            return true;
        }

        /// <summary>Hở mặt (hoặc nét trát) phía <paramref name="oSide"/> của O từ góc tới điểm tiếp xúc mép bo góc đặc của thân phụ W.</summary>
        private static void AddFillGap(Info w, bool atStart, int wk, Info o, int ok, double oSide, CornerFill fill, bool finish)
        {
            double s = fill.SideSign;
            double fw = w.Layout.FaceOn(s, finish);
            double fo = o.Layout.FaceOn(oSide, finish);
            double? tw = Intersect(w, wk, fw, o, ok, fo);
            double? to = Intersect(o, ok, fo, w, wk, fw);
            if (!tw.HasValue || !to.HasValue)
            {
                return;
            }

            Vector2 corner = w.Frame.PointAt(wk, tw.Value, fw);
            Vector2 uo = o.Frame.Direction(ok);
            Vector2 other = uo.Dot(w.Frame.Normal(wk)) * s >= 0 ? uo : uo * -1;
            double coat = finish ? (fill.Left ? w.Wall.Finishes.Left.Thickness : w.Wall.Finishes.Right.Thickness) : 0;
            double radius = fill.Chamfer ? fill.Radius : Math.Max(fill.Radius - coat, 1);
            CornerFillShape? shape = CornerFillGeometry.Compute(corner, w.Inward(atStart), other, radius, fill.Chamfer, finish ? 0 : fill.ShellFor(w.Wall.Thickness));
            if (shape is null)
            {
                return;
            }

            // Xây rỗng: mặt O vẫn vẽ từ góc tới mép trong của vỏ (bao phần rỗng), chỉ hở đoạn vỏ chạm vào.
            double dir = other.Dot(uo) >= 0 ? 1 : -1;
            double a = o.Frame.SegmentStart(ok) + to.Value + (dir * shape.InnerDistance);
            double b = o.Frame.SegmentStart(ok) + to.Value + (dir * shape.Distance);
            string line = finish ? (oSide > 0 ? LineKind.LeftFinish : LineKind.RightFinish) : (oSide > 0 ? LineKind.Left : LineKind.Right);
            o.Joins.Gaps.Add(new LineGap { Line = line, From = Math.Min(a, b), To = Math.Max(a, b), OtherId = w.Wall.Id });
        }

        // ------------------------------------------------------------------ giao X

        private static void Cross(Info w, Info o, WallJoinResult result)
        {
            for (int k = 0; k < w.Frame.Segments.Count; k++)
            {
                for (int j = 0; j < o.Frame.Segments.Count; j++)
                {
                    Vector2 uw = w.Frame.Direction(k);
                    Vector2 uo = o.Frame.Direction(j);
                    if (Math.Abs(uw.Cross(uo)) < ParallelSine)
                    {
                        continue;
                    }

                    // Giao của hai tim thật (giữa hai mặt).
                    double? tw = Intersect(w, k, w.Layout.Center, o, j, o.Layout.Center);
                    double? to = Intersect(o, j, o.Layout.Center, w, k, w.Layout.Center);
                    if (!tw.HasValue || !to.HasValue)
                    {
                        continue;
                    }

                    double margin = Math.Max(w.Thickness, o.Thickness) / 2;
                    if (!w.Interior(k, tw.Value, margin) || !o.Interior(j, to.Value, margin))
                    {
                        continue;
                    }

                    Vector2 point = w.Frame.PointAt(k, tw.Value, w.Layout.Center);
                    if (w.EndJoinedNear(o, point) || o.EndJoinedNear(w, point) || Alongside(w.Arms(k, tw.Value, margin), o.Arms(j, to.Value, margin)))
                    {
                        continue;
                    }

                    AddCrossGaps(w, k, o, j);
                    AddCrossGaps(o, j, w, k);

                    bool wSecondary = w.Thickness < o.Thickness - Tolerance.Length
                        || (Math.Abs(w.Thickness - o.Thickness) <= Tolerance.Length && string.CompareOrdinal(w.Wall.Id, o.Wall.Id) > 0);
                    Info secondary = wSecondary ? w : o;
                    Info primary = wSecondary ? o : w;
                    int sk = wSecondary ? k : j;
                    int pk = wSecondary ? j : k;
                    (double lf, double lt)? left = Span(secondary, sk, secondary.Layout.LeftFace, primary, pk, primary.Layout.LeftFace, primary.Layout.RightFace);
                    (double rf, double rt)? right = Span(secondary, sk, secondary.Layout.RightFace, primary, pk, primary.Layout.LeftFace, primary.Layout.RightFace);
                    if (left.HasValue && right.HasValue)
                    {
                        secondary.Joins.HatchGaps.Add(new HatchGap
                        {
                            LeftFrom = left.Value.lf,
                            LeftTo = left.Value.lt,
                            RightFrom = right.Value.rf,
                            RightTo = right.Value.rt,
                            OtherId = primary.Wall.Id,
                        });
                    }

                    result.Crosses++;
                }
            }
        }

        /// <summary>
        /// Hai tường cùng gấp góc ở đây và đi cùng hướng cả hai nhánh = tường nằm trùng / gần trùng lên nhau (chép tại chỗ, chép lệch vài phân), không phải tường này băng qua tường kia:
        /// không cắt góc của tường nào — phần chồng do lúc gộp vùng lo (<see cref="WallRegionOverlap"/>).
        /// </summary>
        private static bool Alongside((Vector2 A, Vector2 B) w, (Vector2 A, Vector2 B) o)
        {
            bool Same(Vector2 a, Vector2 b) => a.Dot(b) > 0 && Math.Abs(a.Cross(b)) < ParallelSine;
            return (Same(w.A, o.A) && Same(w.B, o.B)) || (Same(w.A, o.B) && Same(w.B, o.A));
        }

        /// <summary>Mép của W hở trong thân O; nét trát của W hở trong (thân + trát) O.</summary>
        private static void AddCrossGaps(Info w, int k, Info o, int j)
        {
            foreach (string line in new[] { LineKind.Left, LineKind.Right, LineKind.LeftFinish, LineKind.RightFinish })
            {
                bool finish = LineKind.IsFinish(line);
                if (finish && !(line == LineKind.LeftFinish ? w.Layout.HasLeftFinish : w.Layout.HasRightFinish))
                {
                    continue;
                }

                double a = finish ? o.Layout.LeftFinish : o.Layout.LeftFace;
                double b = finish ? o.Layout.RightFinish : o.Layout.RightFace;
                (double from, double to)? span = Span(w, k, w.Layout.OffsetOf(line), o, j, a, b);
                if (span.HasValue)
                {
                    w.Joins.Gaps.Add(new LineGap { Line = line, From = span.Value.from, To = span.Value.to, OtherId = o.Wall.Id });
                }
            }
        }

        // ------------------------------------------------------------------ hỗ trợ hình học

        /// <summary>
        /// Khoảng station trên nét dời <paramref name="offset"/> của W (đoạn k) nằm giữa hai đường dời <paramref name="a"/>,
        /// <paramref name="b"/> của O (đoạn j).
        /// </summary>
        private static (double From, double To)? Span(Info w, int k, double offset, Info o, int j, double a, double b)
        {
            double? ta = Intersect(w, k, offset, o, j, a);
            double? tb = Intersect(w, k, offset, o, j, b);
            if (!ta.HasValue || !tb.HasValue)
            {
                return null;
            }

            double start = w.Frame.SegmentStart(k);
            return (start + Math.Min(ta.Value, tb.Value), start + Math.Max(ta.Value, tb.Value));
        }

        /// <summary>
        /// Hở nét <paramref name="line"/> (dời <paramref name="offset"/>, đoạn k) của O giữa hai nét dời a, b của W (đoạn j). Mỗi đoạn của O chỉ hở trong PHẦN CỦA
        /// NÓ: ở đỉnh gấp khoảng hở dừng đúng đỉnh (lỗi 29/10 — thân phụ chạm ngay góc gấp của tường gấp khúc: khoảng hở lố qua góc ăn mất mép đoạn kế bằng bề dày
        /// thân phụ). Thân phụ phủ qua đỉnh (đoạn kế thẳng hàng / gần thẳng) → đoạn kế hở tiếp phần của nó. Đầu tường hở vẫn được lố (đoạn kéo dài khi nối).
        /// </summary>
        private static void AddGap(Info o, int k, string line, double offset, Info w, int j, double a, double b)
        {
            int count = o.Frame.Segments.Count;
            foreach (int step in new[] { 0, -1, 1 })
            {
                int s = k + step;
                if (o.Wall.Closed)
                {
                    s = ((s % count) + count) % count;
                }
                else if (s < 0 || s >= count)
                {
                    continue;
                }

                if (step != 0 && s == k)
                {
                    continue;
                }

                (double from, double to)? span = Span(o, s, offset, w, j, a, b);
                if (!span.HasValue)
                {
                    continue;
                }

                double segmentFrom = o.Frame.SegmentStart(s);
                double segmentTo = segmentFrom + o.Frame.Segments[s].Length;
                if (step != 0)
                {
                    // Đoạn kế chỉ hở khi thân phụ phủ qua đỉnh chung (khoảng hở chứa đỉnh) — không lấy giao điểm xa của các đường thẳng vô hạn.
                    double vertex = step < 0 ? segmentTo : segmentFrom;
                    if (span.Value.from > vertex + Tolerance.Length || span.Value.to < vertex - Tolerance.Length)
                    {
                        continue;
                    }
                }

                double gapFrom = s > 0 || o.Wall.Closed ? Math.Max(span.Value.from, segmentFrom) : span.Value.from;
                double gapTo = s < count - 1 || o.Wall.Closed ? Math.Min(span.Value.to, segmentTo) : span.Value.to;
                if (gapTo - gapFrom > Tolerance.Length)
                {
                    o.Joins.Gaps.Add(new LineGap { Line = line, From = gapFrom, To = gapTo, OtherId = w.Wall.Id });
                }
            }
        }

        /// <summary>t trên đoạn k của W (nét dời d) tại chỗ cắt nét dời e của đoạn j của O; null nếu song song.</summary>
        private static double? Intersect(Info w, int k, double d, Info o, int j, double e)
        {
            Vector2 uw = w.Frame.Direction(k);
            Vector2 uo = o.Frame.Direction(j);
            double denominator = uw.Cross(uo);
            if (Math.Abs(denominator) < 1e-9)
            {
                return null;
            }

            Vector2 pw = w.Frame.Segments[k].Start + (w.Frame.Normal(k) * d);
            Vector2 po = o.Frame.Segments[j].Start + (o.Frame.Normal(j) * e);
            return (po - pw).Cross(uo) / denominator;
        }

        /// <summary>&gt; 0 nếu hướng <paramref name="direction"/> chỉ sang trái của <paramref name="u"/>.</summary>
        private static double Side(Vector2 u, Vector2 direction) => u.Cross(direction) >= 0 ? 1 : -1;

        /// <summary>Trạng thái chung của một lần tính: đầu đã nối, các nút nối thẳng, tra tường theo Id.</summary>
        private sealed class Context
        {
            private readonly List<Info> _all;

            public Context(List<Info> all, WallJoinResult result)
            {
                _all = all;
                Result = result;
                foreach (Info info in all)
                {
                    ById[info.Wall.Id] = info;
                }
            }

            public WallJoinResult Result { get; }

            public HashSet<(Info, bool)> Used { get; } = new HashSet<(Info, bool)>();

            public List<Vector2> ButtNodes { get; } = new List<Vector2>();

            public Dictionary<string, Info> ById { get; } = new Dictionary<string, Info>(StringComparer.Ordinal);

            /// <summary>
            /// Điểm <paramref name="p"/> nằm trong THÂN (giữa hai mặt, giữa đoạn — không phải đầu hở) của một tường thứ ba khác
            /// <paramref name="a"/>, <paramref name="b"/>. Tường thứ ba phải đi QUA hẳn cặp a–b (đầu hở cách p quá nửa bề dày cặp): tường chỉ chạm tới mặt xa của cặp
            /// (vd. vẽ tới đúng góc ngoài của chỗ chữ T — lỗi 29/10 "tường không nối vào nhau") là thân phụ, cặp vẫn nối thẳng.
            /// </summary>
            public bool InsideBody(Vector2 p, Info a, Info b)
            {
                foreach (Info o in _all.Where(o => !ReferenceEquals(o, a) && !ReferenceEquals(o, b) && o.Bounds.Contains(p, a.Thickness)))
                {
                    for (int k = 0; k < o.Frame.Segments.Count; k++)
                    {
                        Segment2 s = o.Frame.Segments[k];
                        double t = (p - s.Start).Dot(s.Direction);
                        double h = s.Direction.Cross(p - s.Start);
                        if (o.Interior(k, t, (Math.Max(o.Thickness, Math.Max(a.Thickness, b.Thickness)) / 2) + Tolerance.Length)
                            && h >= o.Layout.RightFace - Tolerance.Length && h <= o.Layout.LeftFace + Tolerance.Length)
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            /// <summary>Tường khác có hộp bao gần điểm <paramref name="p"/>.</summary>
            public IEnumerable<Info> Near(Info w, Vector2 p) =>
                _all.Where(o => !ReferenceEquals(o, w) && o.Bounds.Contains(p, w.Thickness + o.Thickness));
        }

        private sealed class Info
        {
            public Info(Wall wall, WallJoins joins)
            {
                Wall = wall;
                Joins = joins;
                Layout = new WallLayout(wall, useJoins: false);
                Frame = Layout.Frame;
                Thickness = wall.Thickness;
                double reach = Math.Max(Math.Abs(Layout.LeftFinish), Math.Abs(Layout.RightFinish));
                Bounds = Box.Of(Layout.Path, reach);
            }

            public Wall Wall { get; }

            public WallJoins Joins { get; }

            public WallLayout Layout { get; }

            public WallPathFrame Frame { get; }

            public double Thickness { get; }

            public Box Bounds { get; }

            public IEnumerable<bool> OpenEnds => Wall.Closed ? Array.Empty<bool>() : new[] { true, false };

            public int EndSegment(bool atStart) => atStart ? 0 : Frame.Segments.Count - 1;

            public Vector2 EndPoint(bool atStart) => atStart ? Layout.Path[0] : Layout.Path[Layout.Path.Count - 1];

            /// <summary>Đầu kia của tường (hở) gần <paramref name="point"/> hơn khoảng <paramref name="distance"/> đang xét → không phải đầu nối.</summary>
            public bool FartherEnd(bool atStart, Vector2 point, double distance) =>
                !Wall.Closed && EndPoint(!atStart).DistanceTo(point) < distance - Tolerance.Length;

            /// <summary>Hướng đi ra ngoài tường ở đầu này.</summary>
            public Vector2 Outward(bool atStart) => atStart ? Frame.Direction(0) * -1 : Frame.Direction(Frame.Segments.Count - 1);

            public Vector2 Inward(bool atStart) => Outward(atStart) * -1;

            /// <summary>Đường dời <paramref name="offset"/> của đoạn k (đường vô hạn).</summary>
            public JoinLine FaceLine(int k, double offset) =>
                new JoinLine(Frame.Segments[k].Start + (Frame.Normal(k) * offset), Frame.Direction(k));

            public void SetEnd(bool atStart, EndJoin join)
            {
                if (atStart)
                {
                    Joins.Start = join;
                }
                else
                {
                    Joins.End = join;
                }
            }

            /// <summary>Đầu nối áp được (mọi nét còn dài, không kéo quá xa) — kiểm tra bằng chính WallLayout.</summary>
            public bool Fits(bool atStart, EndJoin join)
            {
                var probe = new Wall
                {
                    Id = Wall.Id,
                    Thickness = Wall.Thickness,
                    Justification = Wall.Justification,
                    Closed = false,
                    Path = Wall.Path,
                    Finishes = Wall.Finishes,
                    Joins = atStart ? new WallJoins { Start = join } : new WallJoins { End = join },
                };
                var layout = new WallLayout(probe);
                return atStart ? layout.JoinAtStart != null : layout.JoinAtEnd != null;
            }

            /// <summary>Điểm (t trên đoạn k) nằm giữa đoạn, cách hai đầu TƯỜNG HỞ ít nhất <paramref name="margin"/>.</summary>
            public bool Interior(int k, double t, double margin)
            {
                double length = Frame.Segments[k].Length;
                if (t < -Tolerance.Length || t > length + Tolerance.Length)
                {
                    return false;
                }

                if (!Wall.Closed && k == 0 && t < margin)
                {
                    return false;
                }

                return Wall.Closed || k != Frame.Segments.Count - 1 || t <= length - margin;
            }

            /// <summary>Hai nhánh tường đi ra từ điểm t trên đoạn k: ngay gần đỉnh gấp (trong <paramref name="margin"/>) thì là hai đoạn kề đỉnh đó, còn lại là hai phía của đoạn thẳng.</summary>
            public (Vector2 A, Vector2 B) Arms(int k, double t, double margin)
            {
                int count = Frame.Segments.Count;
                bool nearStart = t <= Frame.Segments[k].Length - t;
                int other = nearStart ? k - 1 : k + 1;
                if ((nearStart ? t : Frame.Segments[k].Length - t) >= margin || (!Wall.Closed && (other < 0 || other >= count)))
                {
                    return (Frame.Direction(k), Frame.Direction(k) * -1);
                }

                other = (other + count) % count;
                return nearStart ? (Frame.Direction(k), Frame.Direction(other) * -1) : (Frame.Direction(k) * -1, Frame.Direction(other));
            }

            /// <summary>Đầu tường này đã nối với <paramref name="other"/> ngay gần <paramref name="point"/> (để không tính thêm X).</summary>
            public bool EndJoinedNear(Info other, Vector2 point)
            {
                double reach = Thickness + other.Thickness;
                return (Joins.Start?.OtherId == other.Wall.Id && EndPoint(true).DistanceTo(point) <= reach)
                    || (Joins.End?.OtherId == other.Wall.Id && EndPoint(false).DistanceTo(point) <= reach);
            }
        }

        /// <summary>Hộp bao (nới thêm) để lọc nhanh cặp tường ở xa nhau.</summary>
        private readonly struct Box
        {
            private Box(double minX, double minY, double maxX, double maxY)
            {
                MinX = minX;
                MinY = minY;
                MaxX = maxX;
                MaxY = maxY;
            }

            public double MinX { get; }

            public double MinY { get; }

            public double MaxX { get; }

            public double MaxY { get; }

            public static Box Of(IReadOnlyList<Vector2> points, double pad) => new Box(
                points.Min(p => p.X) - pad, points.Min(p => p.Y) - pad, points.Max(p => p.X) + pad, points.Max(p => p.Y) + pad);

            public bool Overlaps(Box other) =>
                MinX <= other.MaxX && other.MinX <= MaxX && MinY <= other.MaxY && other.MinY <= MaxY;

            public bool Contains(Vector2 p, double pad) =>
                p.X >= MinX - pad && p.X <= MaxX + pad && p.Y >= MinY - pad && p.Y <= MaxY + pad;
        }
    }
}
