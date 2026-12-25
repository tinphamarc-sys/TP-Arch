using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Hình trần thạch cao trên mặt cắt đúng quy ước hình triển khai (spec docs/specs/ui/draw-any-view.md mục 12): tấm trần là MỘT polyline kín chạy theo cả giật cấp, khe rèm, khe LED, máng hắt; tấm đứng ở
    /// phía cao; trên tấm là nét khung xương, dây LED nằm trên máng, ty treo tới đáy sàn. Bề rộng mỗi khoảng đo giữa các MÉP NHÌN THẤY từ dưới — bằng đúng số người dùng đo lại bằng DIM. Thuần — test
    /// <c>SectionCeilingsTests</c>.
    /// </summary>
    /// <remarks>
    /// Thứ tự đỉnh cố định: mặt dưới trái → phải, rồi mặt trên phải → trái. Nhờ vậy hình đã dời, xoay, lật, co giãn vẫn đọc lại được mọi số đo (<see cref="Read"/>), kéo một cạnh thì phần còn lại đi theo
    /// (<see cref="Follow"/>). Người dùng sửa thành hình khác hẳn (thêm đỉnh, trần dốc) thì không còn số, nhưng khung xương và ty treo vẫn theo mặt trên của hình đó.
    /// </remarks>
    public static partial class SectionCeilings
    {
        /// <summary>Tấm thạch cao (người dùng 24/11: "dày 10").</summary>
        public const double DefaultThickness = 10;

        /// <summary>Nét khung xương chạy trên tấm trần.</summary>
        public const string Frame = "frame";

        /// <summary>Dây LED trên máng ("led.1"…).</summary>
        public const string Led = "led";

        /// <summary>Mảng ty treo ("hanger.1"…).</summary>
        public const string Hanger = "hanger";

        /// <summary>Gờ máng không mỏng hơn số này.</summary>
        private const double LipThickness = 10;

        /// <summary>Hai mặt tấm sát hơn chừng này thì hình tự chạm nhau.</summary>
        private const double Clear = 1;

        /// <summary>Mảng ty treo hẹp hơn số này in ra thành vệt đặc (thử 30/11).</summary>
        private const double MinHanger = 100;

        private const double Tol = SectionShapes.Tol;

        /// <summary>
        /// Đầu trần vuông góc mặt dưới tới chừng này (đỉnh lưu làm tròn 0,01 mm). Tấm chỉ dày 10 nên dốc nhẹ cũng chỉ làm đầu tấm lệch vài phần mười mm: nới bằng <see cref="Tol"/> là trần dốc bị đọc thành trần
        /// phẳng xoay nghiêng.
        /// </summary>
        private const double Square = 0.03;

        // Số đo mà mỗi đỉnh đi theo. Ngang: hai đầu trần, mép thấy và tấm đứng của từng chỗ đổi cao; đứng: mặt từng khoảng, đầu gờ.
        private const int LeftEnd = -1;
        private const int RightEnd = -2;

        private static int EdgeOf(int step) => 2 * step;

        private static int PlateOf(int step) => (2 * step) + 1;

        private static int LevelOf(int span) => 2 * span;

        private static int LipOf(int step) => (2 * step) + 1;

        /// <summary>Mẫu chưa đặt vào phòng: còn khoảng "phần còn lại".</summary>
        public static bool IsTemplate(SectionCeiling? ceiling) => ceiling is null || ceiling.Spans.Any(s => !(s.Width > 0));

        /// <summary>Cả bề ngang trần.</summary>
        public static double WidthOf(SectionCeiling ceiling) => (ceiling ?? throw new ArgumentNullException(nameof(ceiling))).Spans.Sum(s => s.Width);

        /// <summary>Nét bao trong hệ trục riêng: 0 = đầu trái, cao 0 = mặt dưới của khoảng có <see cref="SectionCeilingSpan.Raise"/> 0. Khoảng rỗng tự bỏ, máng / gờ không đủ chỗ tự thu lại.</summary>
        public static List<Vector2> Outline(SectionCeiling ceiling, double thickness)
        {
            if (ceiling is null)
            {
                throw new ArgumentNullException(nameof(ceiling));
            }

            return Corners(Fit(ceiling.Spans, thickness, ceiling.Zoom), thickness, ceiling.Zoom).Select(c => c.At).ToList();
        }

        /// <summary>Đọc lại các khoảng và bề dày từ nét bao (chỗ thấp nhất = 0). Người dùng đã sửa thành hình khác → null.</summary>
        public static (List<SectionCeilingSpan> Spans, double Thickness)? Read(IReadOnlyList<Vector2>? outline, double zoom = 1)
        {
            if (outline is null || outline.Count < 4 || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            List<Vector2> at = frame.ToLocal(outline);
            int n = at.Count;
            double t = at[n - 1].Y - at[0].Y;
            if (!(t > Tol) || Math.Abs(at[n - 1].X - at[0].X) > Square || Math.Abs(at[0].X) > Tol)
            {
                return null;
            }

            var spans = new List<SectionCeilingSpan>();
            double left = 0;
            for (int i = 0; ;)
            {
                if (i + 1 >= n || Math.Abs(at[i + 1].Y - at[i].Y) > Tol || at[i + 1].X <= at[i].X + Tol)
                {
                    return null; // mặt dưới của một khoảng luôn chạy ngang sang phải
                }

                Vector2 end = at[i + 1];
                double level = at[i].Y;
                if (end.X >= frame.Width - Tol)
                {
                    spans.Add(new SectionCeilingSpan(end.X - left, level));
                    break;
                }

                if (!(StepAt(at, i + 1, t) is (double edge, double cove, double lip, int next)))
                {
                    return null;
                }

                spans.Add(new SectionCeilingSpan(edge - left, level, cove, lip));
                left = edge;
                i = next;
            }

            // Đọc theo cạnh thì vài hình khác cũng lọt; dựng lại mà trùng từng đỉnh mới đúng là trần.
            List<Vector2> again = Corners(spans, t, zoom).Select(c => c.At).ToList();
            if (again.Count != n || !Enumerable.Range(0, n).All(k => again[k].DistanceTo(at[k]) <= 2 * Tol))
            {
                return null;
            }

            double Tidy(double value) => Math.Round(value, 3) + 0.0; // + 0: khỏi ra "-0"
            return (spans.Select(s => new SectionCeilingSpan(Tidy(s.Width), Tidy(s.Raise), Tidy(s.Cove), Tidy(s.Lip))).ToList(), Tidy(t));
        }

        /// <summary>Hình người dùng đã sửa khác đi: không còn đọc ra số đo.</summary>
        public static bool IsFree(SectionPart? part, IReadOnlyList<Vector2>? outline) => part?.Ceiling is SectionCeiling ceiling && Read(outline, ceiling.Zoom) is null;

        /// <summary>
        /// Hệ trục riêng của trần: 0 = đầu trái, cao 0 = chỗ thấp nhất. Hình tự do thì cạnh đầu có thể đã xiên → lấy phương mà nhiều cạnh cùng theo nhất (trục bản vẽ trước, rồi tới đầu trần), nhờ vậy ty treo của
        /// trần dốc vẫn thẳng đứng, trần đã xoay vẫn đúng theo trần.
        /// </summary>
        public static SectionFrame? FrameOf(IReadOnlyList<Vector2>? outline, double zoom = 1)
        {
            if (outline is null || outline.Count < 3 || Read(outline, zoom) != null)
            {
                return SectionFrame.Of(outline);
            }

            int n = outline.Count;
            List<Vector2> edges = outline.Select((p, i) => outline[(i + 1) % n] - p).Where(e => e.Length > Tol).ToList();
            int Fits(Vector2 way) => edges.Count(e => Math.Min(Math.Abs(e.Dot(way)), Math.Abs(e.Cross(way))) <= Math.Max(Square, e.Length * 1e-3));
            double Reach(Vector2 way) => outline.Max(p => p.Dot(way)) - outline.Min(p => p.Dot(way));
            Vector2 along = new[] { new Vector2(1, 0), outline[n - 1] - outline[0] }.Concat(edges).Where(e => e.Length > Tol).Select(e => e.Normalized()).OrderByDescending(Fits).First();
            along = Reach(along) >= Reach(along.PerpendicularLeft()) ? along : along.PerpendicularLeft(); // trần luôn dài hơn cao
            double back = outline.Min(p => (p - outline[0]).Dot(along)), ahead = outline.Max(p => (p - outline[0]).Dot(along));
            return SectionFrame.Along(outline, -back > ahead ? -along : along); // đỉnh đầu nằm ở đầu trái
        }

        /// <summary>
        /// Người dùng vừa kéo một đỉnh, một cạnh hay một khúc (grip, STRETCH) làm tấm trần méo: phần còn lại đi theo để tấm vẫn đều bề dày — kéo mép là dời mép, kéo tấm đứng là đổi rộng máng, kéo đầu gờ là đổi cao gờ.
        /// Chỗ người dùng thả giữ đúng từng mm; không làm được vậy, hoặc kéo hẳn một đầu trần lên xuống (trần dốc) → null (giữ nguyên hình của họ).
        /// </summary>
        public static List<Vector2>? Follow(IReadOnlyList<Vector2> was, IReadOnlyList<Vector2> now, double zoom = 1)
        {
            if (was is null)
            {
                throw new ArgumentNullException(nameof(was));
            }

            if (now is null)
            {
                throw new ArgumentNullException(nameof(now));
            }

            if (Read(now, zoom) != null)
            {
                return now.ToList();
            }

            if (was.Count != now.Count || !(Read(was, zoom) is (List<SectionCeilingSpan> spans, double t)) || !(SectionFrame.Of(was) is SectionFrame frame))
            {
                return null;
            }

            List<Corner> corners = Corners(spans, t, zoom);
            List<Vector2> target = frame.ToLocal(now);
            if (Tilts(corners, target))
            {
                return null;
            }

            Dictionary<int, double> across = new Dictionary<int, double>(), levels = new Dictionary<int, double>();
            for (int i = 0; i < corners.Count; i++)
            {
                Vector2 move = target[i] - corners[i].At;
                if (!Take(across, corners[i].Across, move.X) || !Take(levels, corners[i].Level, move.Y))
                {
                    return null; // hai đỉnh của cùng một cạnh đi hai nơi
                }
            }

            double Moved(Dictionary<int, double> moves, int key) => moves.TryGetValue(key, out double by) ? by : 0;
            double start = Moved(across, LeftEnd), edge = 0, from = start;
            var next = new List<SectionCeilingSpan>();
            for (int j = 0; j < spans.Count; j++)
            {
                SectionCeilingSpan span = spans[j];
                edge += span.Width;
                bool last = j == spans.Count - 1;
                double to = edge + Moved(across, last ? RightEnd : EdgeOf(j));
                var moved = new SectionCeilingSpan(to - from, span.Raise + Moved(levels, LevelOf(j)));
                if (!last && span.Cove > 0)
                {
                    bool up = spans[j + 1].Raise > span.Raise;
                    int low = up ? j : j + 1;
                    double plate = edge + (up ? -span.Cove : span.Cove) + Moved(across, PlateOf(j));
                    moved.Cove = up ? to - plate : plate - to;
                    moved.Lip = span.Lip > 0 ? Math.Max(0, span.Lip + Moved(levels, LipOf(j)) - Moved(levels, LevelOf(low))) : 0;
                    if (!(moved.Cove > 0))
                    {
                        return null; // tấm đứng bị kéo qua khỏi mép
                    }
                }

                next.Add(moved);
                from = to;
            }

            if (next.Any(s => !(s.Width > Tol)))
            {
                return null;
            }

            List<Vector2> result = Corners(Fit(next, t, zoom), t, zoom).Select(c => c.At + new Vector2(start, 0)).ToList();
            bool kept = result.Count == corners.Count
                && Enumerable.Range(0, result.Count).All(i => target[i].DistanceTo(corners[i].At) <= Tol || result[i].DistanceTo(target[i]) <= 2 * Tol);
            return kept ? frame.ToWorld(result) : null;

            bool Take(Dictionary<int, double> moves, int key, double by)
            {
                if (Math.Abs(by) <= Tol)
                {
                    return true;
                }

                if (moves.TryGetValue(key, out double already))
                {
                    return Math.Abs(already - by) <= Tol;
                }

                moves[key] = by;
                return true;
            }
        }

        /// <summary>Kéo hẳn một đầu trần — cả mặt dưới lẫn mặt trên — lên hoặc xuống là muốn trần dốc, không phải nâng cả khoảng.</summary>
        private static bool Tilts(List<Corner> corners, List<Vector2> target)
        {
            Vector2 By(int i) => target[i] - corners[i].At;
            foreach (int end in new[] { LeftEnd, RightEnd })
            {
                List<int> at = Enumerable.Range(0, corners.Count).Where(i => corners[i].Across == end).ToList();
                Vector2 move = By(at[0]);
                if (Math.Abs(move.Y) > Math.Max(Tol, Math.Abs(move.X)) && at.All(i => By(i).IsEqualTo(move, Tol))
                    && !Enumerable.Range(0, corners.Count).Any(i => !at.Contains(i) && corners[i].Level == corners[at[0]].Level && Math.Abs(By(i).Y) > Tol))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Khung xương, dây LED, ty treo của trần ở đúng chỗ của nó — kể cả thứ người dùng đã tắt (<see cref="SectionCeiling.Off"/>), bên gọi tự bỏ. Hình tự do: khung xương, ty treo theo mặt trên của hình; dây LED
        /// thì không biết máng ở đâu nữa nên bên vẽ giữ nguyên sợi đang có.
        /// </summary>
        public static List<SectionBit> Bits(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            var bits = new List<SectionBit>();
            if (!(part.Ceiling is SectionCeiling ceiling) || !(FrameOf(outline, ceiling.Zoom) is SectionFrame frame))
            {
                return bits;
            }

            List<(Vector2 From, Vector2 To)> frames = FramesOver(Crest(frame.ToLocal(outline)), RoomDeployRules.CeilingFrameDepth * ceiling.Zoom);
            if (ceiling.Over is null || frames.Any(f => ceiling.Over.Any(o => o.Level - Math.Min(f.From.Y, f.To.Y) > 1)))
            {
                var line = new List<Vector2>();
                foreach (Vector2 p in frames.SelectMany(f => new[] { f.From, f.To }))
                {
                    if (line.Count == 0 || line[line.Count - 1].DistanceTo(p) > Tol)
                    {
                        line.Add(p);
                    }
                }

                bits.Add(new SectionBit(Frame, frame.ToWorld(line), nameof(DeployStroke.Thin), closed: false));
            }

            if (Read(outline, ceiling.Zoom) is (List<SectionCeilingSpan> spans, double t))
            {
                bits.AddRange(Leds(spans, t, ceiling.Zoom, frame));
            }

            int hanger = 0;
            foreach ((Vector2 from, Vector2 to) in frames)
            {
                foreach (SectionCeilingOver over in ceiling.Over ?? new List<SectionCeilingOver>())
                {
                    if (AreaOver(from, to, over, MinHanger * ceiling.Zoom) is List<Vector2> area)
                    {
                        bits.Add(new SectionBit(Hanger + "." + ++hanger, frame.ToWorld(area), nameof(DeployStroke.Thin))
                        {
                            Fill = new SectionFill(RoomDeployRules.HangerPattern, Math.PI / 4, RoomDeployRules.HangerPaperSpacing),
                        });
                    }
                }
            }

            return bits;
        }

        /// <summary>Dây LED nằm trên máng, sát trong gờ.</summary>
        private static IEnumerable<SectionBit> Leds(List<SectionCeilingSpan> spans, double t, double zoom, SectionFrame frame)
        {
            double w = LipOfBoard(t, zoom), gap = RoomDeployRules.CoveLedGap * zoom, wide = RoomDeployRules.CoveLedWidth * zoom, edge = 0;
            int led = 0;
            for (int j = 0; j + 1 < spans.Count; j++)
            {
                edge += spans[j].Width;
                if (spans[j].Cove > 0 && spans[j].Lip > 0 && spans[j].Cove >= w + gap + wide + t - Tol)
                {
                    double side = spans[j + 1].Raise > spans[j].Raise ? -1 : 1, floor = Math.Min(spans[j].Raise, spans[j + 1].Raise) + t, x = edge + (side * (w + gap)), far = x + (side * wide);
                    yield return new SectionBit(Led + "." + ++led, frame.Rect(Math.Min(x, far), Math.Max(x, far), floor, floor + (RoomDeployRules.CoveLedHeight * zoom)), DeployLayers.Elec);
                }
            }
        }

        /// <summary>Mặt trên của tấm trong hệ trục riêng, trái → phải, mỗi đoạn một khúc thẳng; hai đoạn liền nhau lệch cao = có tấm đứng ở giữa. Nhìn từ trên xuống nên hình người dùng sửa ra sao cũng đọc được.</summary>
        private static List<(Vector2 From, Vector2 To)> Crest(IReadOnlyList<Vector2> at)
        {
            var result = new List<(Vector2 From, Vector2 To)>();
            double[] stops = at.Select(p => p.X).OrderBy(x => x).ToArray();
            double a = stops[0];
            foreach (double b in stops)
            {
                if (b - a <= Tol)
                {
                    continue;
                }

                double middle = (a + b) / 2;
                (Vector2 P, Vector2 Q)? top = null;
                double high = double.MinValue;
                for (int i = 0; i < at.Count; i++)
                {
                    Vector2 p = at[i], q = at[(i + 1) % at.Count];
                    if (Math.Min(p.X, q.X) < middle && Math.Max(p.X, q.X) > middle && Lerp(p, q, middle).Y > high)
                    {
                        (top, high) = ((p, q), Lerp(p, q, middle).Y);
                    }
                }

                if (top is (Vector2 s, Vector2 e))
                {
                    (Vector2 from, Vector2 to) = (Lerp(s, e, a), Lerp(s, e, b));
                    if (result.Count > 0 && result[result.Count - 1] is (Vector2 first, Vector2 last) && last.DistanceTo(from) <= Tol && last.DistanceTo(Lerp(first, to, last.X)) <= 0.05)
                    {
                        result[result.Count - 1] = (first, to); // vẫn trên một đường thẳng
                    }
                    else
                    {
                        result.Add((from, to));
                    }
                }

                a = b;
            }

            return result;
        }

        /// <summary>Khung xương cách mặt trên tấm <paramref name="lift"/>; chỗ đổi cao thì vòng ra sau tấm đứng, về phía thấp — đúng quy ước <see cref="RoomDeployRules.CeilingFrameSegments"/>, thêm được khúc dốc.</summary>
        private static List<(Vector2 From, Vector2 To)> FramesOver(List<(Vector2 From, Vector2 To)> crest, double lift)
        {
            var result = new List<(Vector2 From, Vector2 To)>();
            if (crest.Count == 0)
            {
                return result;
            }

            double start = crest[0].From.X, end = crest[crest.Count - 1].To.X;
            var up = new Vector2(0, lift);
            for (int i = 0; i < crest.Count; i++)
            {
                (Vector2 from, Vector2 to) = crest[i];
                double until = end;
                if (i + 1 < crest.Count)
                {
                    double jump = crest[i + 1].From.Y - to.Y;
                    until = Math.Min(end, Math.Max(start, Math.Abs(jump) <= Tol ? to.X : jump > 0 ? to.X - lift : to.X + lift));
                }

                if (until - start > Tol)
                {
                    result.Add((Lerp(from, to, start) + up, Lerp(from, to, until) + up));
                }

                start = until;
            }

            return result;
        }

        /// <summary>Mảng ty treo giữa một khúc khung xương và một khúc đáy sàn; khung dốc chạm sàn thì dừng ở đó. Hẹp quá, không còn chỗ → null.</summary>
        private static List<Vector2>? AreaOver(Vector2 from, Vector2 to, SectionCeilingOver over, double least)
        {
            double a = Math.Max(from.X, over.From), b = Math.Min(to.X, over.To), top = over.Level - 1, rise = (to.Y - from.Y) / (to.X - from.X);
            if (Math.Abs(rise) > 1e-9)
            {
                double meet = from.X + ((top - from.Y) / rise); // chỗ khung chạm đáy sàn
                (a, b) = rise > 0 ? (a, Math.Min(b, meet)) : (Math.Max(a, meet), b);
            }

            if (b - a < least || Math.Min(Lerp(from, to, a).Y, Lerp(from, to, b).Y) >= top)
            {
                return null;
            }

            return new List<Vector2> { Lerp(from, to, a), Lerp(from, to, b), new Vector2(b, over.Level), new Vector2(a, over.Level) };
        }

        /// <summary>Điểm có hoành độ <paramref name="x"/> trên đường thẳng qua hai điểm.</summary>
        private static Vector2 Lerp(Vector2 a, Vector2 b, double x) => new Vector2(x, a.Y + ((b.Y - a.Y) * ((x - a.X) / (b.X - a.X))));

        /// <summary>Tên này là thứ đi theo trần (khung xương, dây LED, ty treo).</summary>
        public static bool IsBit(string? key) => key != null && (key == Frame || IsLed(key) || key.StartsWith(Hanger + ".", StringComparison.Ordinal));

        public static bool IsLed(string? key) => key != null && key.StartsWith(Led + ".", StringComparison.Ordinal);

        /// <summary>SCALE đều cả trần: mọi số đo nhân theo, khung xương và đèn cũng to theo.</summary>
        public static void Rescale(SectionPart part, double factor)
        {
            if (!(part?.Ceiling is SectionCeiling ceiling) || !(factor > 0))
            {
                return;
            }

            part.Width *= factor;
            part.Height *= factor;
            ceiling.Zoom *= factor;
            foreach (SectionCeilingSpan span in ceiling.Spans)
            {
                span.Width *= factor;
                span.Raise *= factor;
                span.Cove *= factor;
                span.Lip *= factor;
            }

            foreach (SectionCeilingOver over in ceiling.Over ?? new List<SectionCeilingOver>())
            {
                over.From *= factor;
                over.To *= factor;
                over.Level *= factor;
            }
        }

        private static double LipOfBoard(double t, double zoom) => Math.Max(t, LipThickness * zoom);

        /// <summary>Chỗ đổi cao bắt đầu ở đỉnh <paramref name="i"/> (cuối mặt dưới một khoảng): mép thấy, rộng máng, cao gờ, đỉnh đầu của khoảng kế. Không ra hình đó → null.</summary>
        private static (double Edge, double Cove, double Lip, int Next)? StepAt(IReadOnlyList<Vector2> at, int i, double t)
        {
            bool Has(int count) => i + count < at.Count;
            if (!Has(2) || Math.Abs(at[i + 1].X - at[i].X) > Tol)
            {
                return null;
            }

            Vector2 a = at[i], b = at[i + 1], c = at[i + 2];
            if (c.X > b.X + Tol)
            {
                return (a.X, 0, 0, i + 1); // không máng: một cạnh đứng rồi chạy tiếp sang phải
            }

            if (b.Y > a.Y)
            {
                // Bên phải cao: mép thấy ở a, máng chạy ngược về trái tới tấm đứng.
                double lip = b.Y - a.Y - t;
                int inner = lip > Tol ? i + 4 : i + 2; // đỉnh trong của tấm đứng, trên máng
                return !Has(inner - i + 1) ? ((double, double, double, int)?)null : (a.X, a.X - at[inner].X + t, lip > Tol ? lip : 0, inner + 1);
            }

            // Bên trái cao: tấm đứng ở a, máng chạy sang trái tới mép thấy.
            if (!Has(3))
            {
                return null;
            }

            bool plain = at[i + 3].Y < c.Y;
            int edge = plain ? i + 2 : i + 4;
            return !Has(edge - i + 1) ? ((double, double, double, int)?)null
                : (at[edge].X, a.X - at[edge].X + t, plain ? 0 : at[edge].Y - b.Y, edge + 1);
        }

        /// <summary>Số đo vẽ được: bỏ khoảng rỗng, gộp khoảng cùng cao, thu máng và gờ cho vừa chỗ. Số đang vẽ được thì giữ nguyên từng mm.</summary>
        private static List<SectionCeilingSpan> Fit(IEnumerable<SectionCeilingSpan> source, double t, double zoom)
        {
            List<SectionCeilingSpan> spans = source.Select(s => s.Clone()).ToList();
            for (bool again = true; again;)
            {
                again = false;
                Merge(spans);
                for (int i = 0; i < spans.Count && !again; i++)
                {
                    bool left = i > 0 && spans[i - 1].Raise > spans[i].Raise, right = i + 1 < spans.Count && spans[i + 1].Raise > spans[i].Raise;
                    if (spans.Count > 1 && spans[i].Width < ((left ? t : 0) + (right ? t : 0) + Clear) - Tol)
                    {
                        // Hẹp hơn chính các tấm đứng dựng trên nó: không còn là một khoảng.
                        spans[i].Raise = i == 0 ? spans[1].Raise : i == spans.Count - 1 ? spans[i - 1].Raise : Nearer(spans[i].Raise, spans[i - 1].Raise, spans[i + 1].Raise);
                        again = true;
                    }
                }
            }

            double w = LipOfBoard(t, zoom);
            for (int j = 0; j < spans.Count; j++)
            {
                SectionCeilingSpan step = spans[j];
                double rise = j + 1 < spans.Count ? Math.Abs(spans[j + 1].Raise - step.Raise) : 0;
                step.Cove = step.Cove > 0 && rise > t + Clear ? step.Cove : 0;
                step.Lip = step.Cove > 0 ? Math.Max(0, Math.Min(step.Lip, rise - t - Clear)) : 0;
            }

            for (int i = 0; i < spans.Count; i++)
            {
                // Máng ở hai đầu một khoảng thấp chia nhau bề rộng của chính khoảng đó.
                SectionCeilingSpan? left = i > 0 && spans[i - 1].Raise > spans[i].Raise ? spans[i - 1] : null, right = i + 1 < spans.Count && spans[i + 1].Raise > spans[i].Raise ? spans[i] : null;
                double room = spans[i].Width - Clear;
                double a = left is null ? 0 : left.Cove > 0 ? left.Cove : t, b = right is null ? 0 : right.Cove > 0 ? right.Cove : t;
                if (a + b <= room + Tol)
                {
                    continue;
                }

                bool two = left?.Cove > 0 && right?.Cove > 0;
                Shrink(left, two ? room / 2 : room - b);
                Shrink(right, two ? room / 2 : room - (left is null ? 0 : left.Cove > 0 ? left.Cove : t));
            }

            foreach (SectionCeilingSpan step in spans)
            {
                step.Cove = step.Cove >= t + (step.Lip > 0 ? w : 0) + Clear - Tol ? step.Cove : 0;
                step.Lip = step.Cove > 0 ? step.Lip : 0;
            }

            return spans;

            void Shrink(SectionCeilingSpan? step, double room)
            {
                if (step != null && step.Cove > 0)
                {
                    step.Cove = Math.Max(0, Math.Min(step.Cove, Math.Floor(room)));
                }
            }
        }

        private static double Nearer(double value, double a, double b) => Math.Abs(a - value) <= Math.Abs(b - value) ? a : b;

        /// <summary>Bỏ khoảng rỗng, gộp hai khoảng liền nhau cùng cao độ (mép phải của khoảng sau thành mép phải của cả hai).</summary>
        private static void Merge(List<SectionCeilingSpan> spans)
        {
            for (int i = 0; i < spans.Count;)
            {
                bool empty = !(spans[i].Width > Tol);
                if (empty && spans.Count > 1)
                {
                    if (i > 0 && spans[i].Cove > 0)
                    {
                        (spans[i - 1].Cove, spans[i - 1].Lip) = (spans[i].Cove, spans[i].Lip);
                    }

                    spans.RemoveAt(i);
                    i = Math.Max(0, i - 1);
                }
                else if (i + 1 < spans.Count && Math.Abs(spans[i + 1].Raise - spans[i].Raise) <= Tol)
                {
                    spans[i + 1].Width += spans[i].Width;
                    spans.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }
        }

        /// <summary>Các đỉnh theo đúng thứ tự vẽ, kèm số đo mà đỉnh đó đi theo.</summary>
        private static List<Corner> Corners(IReadOnlyList<SectionCeilingSpan> spans, double t, double zoom)
        {
            double w = LipOfBoard(t, zoom), edge = 0;
            var under = new List<Corner> { new Corner(0, spans[0].Raise, LeftEnd, LevelOf(0)) };
            var top = new List<Corner> { new Corner(0, spans[0].Raise + t, LeftEnd, LevelOf(0)) };
            for (int j = 0; j + 1 < spans.Count; j++)
            {
                edge += spans[j].Width;
                double cove = spans[j].Cove, lip = spans[j].Lip;
                bool up = spans[j + 1].Raise > spans[j].Raise;
                int low = up ? j : j + 1, high = up ? j + 1 : j, plateKey = cove > 0 ? PlateOf(j) : EdgeOf(j);
                double side = up ? -1 : 1, y = spans[low].Raise; // tấm đứng, máng nằm về phía khoảng thấp
                double plate = edge + (side * (cove > 0 ? cove : t)), inner = plate - (side * t);
                var step = new List<Corner> { new Corner(edge, y, EdgeOf(j), LevelOf(low)) };
                if (cove > 0)
                {
                    if (lip > 0)
                    {
                        step.Add(new Corner(edge, y + t + lip, EdgeOf(j), LipOf(j)));
                        step.Add(new Corner(edge + (side * w), y + t + lip, EdgeOf(j), LipOf(j)));
                        step.Add(new Corner(edge + (side * w), y + t, EdgeOf(j), LevelOf(low)));
                    }
                    else
                    {
                        step.Add(new Corner(edge, y + t, EdgeOf(j), LevelOf(low)));
                    }

                    step.Add(new Corner(inner, y + t, plateKey, LevelOf(low)));
                }

                step.Add(new Corner(inner, spans[high].Raise, plateKey, LevelOf(high)));
                if (!up)
                {
                    step.Reverse();
                }

                under.AddRange(step);
                top.Add(new Corner(plate, spans[j].Raise + t, plateKey, LevelOf(j)));
                top.Add(new Corner(plate, spans[j + 1].Raise + t, plateKey, LevelOf(j + 1)));
            }

            int last = spans.Count - 1;
            edge += spans[last].Width;
            under.Add(new Corner(edge, spans[last].Raise, RightEnd, LevelOf(last)));
            top.Add(new Corner(edge, spans[last].Raise + t, RightEnd, LevelOf(last)));
            top.Reverse();
            under.AddRange(top);
            return under;
        }

        /// <summary>Một đỉnh và hai số đo nó đi theo: kéo đỉnh là đổi đúng số đó.</summary>
        private readonly struct Corner
        {
            public Corner(double x, double y, int across, int level)
            {
                At = new Vector2(x, y);
                Across = across;
                Level = level;
            }

            public Vector2 At { get; }

            public int Across { get; }

            public int Level { get; }
        }
    }
}
