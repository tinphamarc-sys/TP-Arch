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
    /// (<see cref="Follow"/>).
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
            if (!(t > Tol) || Math.Abs(at[n - 1].X - at[0].X) > Tol || Math.Abs(at[0].X) > Tol)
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

        /// <summary>
        /// Người dùng vừa kéo một đỉnh, một cạnh hay một khúc (grip, STRETCH) làm tấm trần méo: phần còn lại đi theo để tấm vẫn đều bề dày — kéo mép là dời mép, kéo tấm đứng là đổi rộng máng, kéo đầu gờ là đổi cao gờ.
        /// Chỗ người dùng thả giữ đúng từng mm; không làm được vậy → null (giữ nguyên hình của họ).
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

        /// <summary>Khung xương, dây LED, ty treo của trần ở đúng chỗ của nó — kể cả thứ người dùng đã tắt (<see cref="SectionCeiling.Off"/>), bên gọi tự bỏ. Hình tự do → rỗng.</summary>
        public static List<SectionBit> Bits(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            var bits = new List<SectionBit>();
            if (!(part.Ceiling is SectionCeiling ceiling) || !(Read(outline, ceiling.Zoom) is (List<SectionCeilingSpan> spans, double t)) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return bits;
            }

            double zoom = ceiling.Zoom, lift = RoomDeployRules.CeilingFrameDepth * zoom, w = LipOfBoard(t, zoom), edge = 0, back = 0;
            var boards = new List<(double X0, double X1, double Y)>();
            int led = 0;
            for (int j = 0; j < spans.Count; j++)
            {
                edge += spans[j].Width;
                if (j == spans.Count - 1)
                {
                    boards.Add((back, edge, spans[j].Raise));
                    break;
                }

                bool up = spans[j + 1].Raise > spans[j].Raise;
                double side = up ? -1 : 1, low = Math.Min(spans[j].Raise, spans[j + 1].Raise), cove = spans[j].Cove, plate = edge + (side * (cove > 0 ? cove : t));
                boards.Add((back, plate, spans[j].Raise));
                back = plate;
                double gap = RoomDeployRules.CoveLedGap * zoom, wide = RoomDeployRules.CoveLedWidth * zoom;
                if (cove > 0 && spans[j].Lip > 0 && cove >= w + gap + wide + t - Tol)
                {
                    double x = edge + (side * (w + gap));
                    bits.Add(new SectionBit(Led + "." + ++led, frame.Rect(Math.Min(x, x + (side * wide)), Math.Max(x, x + (side * wide)), low + t, low + t + (RoomDeployRules.CoveLedHeight * zoom)), DeployLayers.Elec));
                }
            }

            List<(double X0, double X1, double Y)> frames = RoomDeployRules.CeilingFrameSegments(boards, t + lift, lift);
            if (ceiling.Over is null || frames.Any(f => ceiling.Over.Any(o => o.Level - f.Y > 1)))
            {
                var line = new List<Vector2>();
                foreach (Vector2 p in frames.SelectMany(f => new[] { new Vector2(f.X0, f.Y), new Vector2(f.X1, f.Y) }))
                {
                    if (line.Count == 0 || line[line.Count - 1].DistanceTo(p) > Tol)
                    {
                        line.Add(p);
                    }
                }

                bits.Insert(0, new SectionBit(Frame, frame.ToWorld(line), nameof(DeployStroke.Thin), closed: false));
            }

            int hanger = 0;
            foreach ((double x0, double x1, double y) in frames)
            {
                foreach (SectionCeilingOver over in ceiling.Over ?? new List<SectionCeilingOver>())
                {
                    double a = Math.Max(x0, over.From), b = Math.Min(x1, over.To);
                    if (b - a >= MinHanger * zoom && over.Level - y > 1)
                    {
                        bits.Add(new SectionBit(Hanger + "." + ++hanger, frame.Rect(a, b, y, over.Level), nameof(DeployStroke.Thin))
                        {
                            Fill = new SectionFill(RoomDeployRules.HangerPattern, Math.PI / 4, RoomDeployRules.HangerPaperSpacing),
                        });
                    }
                }
            }

            return bits;
        }

        /// <summary>Tên này là thứ đi theo trần (khung xương, dây LED, ty treo).</summary>
        public static bool IsBit(string? key) => key != null && (key == Frame || key.StartsWith(Led + ".", StringComparison.Ordinal) || key.StartsWith(Hanger + ".", StringComparison.Ordinal));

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
