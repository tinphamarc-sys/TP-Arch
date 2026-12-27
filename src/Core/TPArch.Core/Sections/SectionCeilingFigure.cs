using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Hình trần trên bảng nhỏ. Hình chính: một căn phòng nhìn cắt, trần đúng các bậc và khe đang có (bề rộng ép lại cho vừa mắt) — rộng từng khoảng ở hàng dưới, cao bậc nằm trong chỗ lõm, cao trần bên phải.
    /// Hình phóng to máng hắt (<see cref="Detail"/>, phần gập của bảng): rộng máng, cao gờ, dày tấm. Dựng bằng chính <see cref="SectionCeilings"/> nên giống hệt nét sẽ vẽ.
    /// Test <c>SectionCeilingFigureTests</c>.
    /// </summary>
    /// <remarks>Ô số trên bảng có cỡ cố định còn hình thì co giãn → mọi khoảng hở quanh ô số tính bằng điểm ảnh rồi chia cho tỷ lệ mà khung hình sẽ chọn.</remarks>
    internal static class SectionCeilingFigure
    {
        /// <summary>Khung số của bảng nhỏ (<c>DimFigure</c>, đã trừ lề): bề ngang còn cho hình sau khi chừa ô "tự động" bên phải, và bề cao.</summary>
        private const double Across = 203;
        private const double Tall = 118;

        private const double Board = 5;
        private const double Wall = 8;

        /// <summary>Khung xương, đèn thu nhỏ theo.</summary>
        private const double Zoom = 0.35;

        /// <summary>Bề ngang một khoảng trên hình: vừa một ô số ở hàng dưới; chỗ lõm vừa một / hai số cao bậc. Nhiều khoảng quá thì hàng số xếp so le, khoảng hẹp lại. Ít khoảng thì cả hình giãn ra.</summary>
        private const double Low = 44;
        private const double Recess = 52;
        private const double TightLow = 26;
        private const double TightRecess = 42;
        private const double TwoSteps = 100;
        private const double Usual = 150;

        /// <summary>Điểm ảnh: tâm ô số cách nét nó đo, hai hàng số cách nhau, ô "cao trần" cách tường.</summary>
        private const double Row = 15;
        private const double NextRow = 21;
        private const double Inside = 29;
        private const double Beside = 42;

        private static readonly Vector2 Down = new Vector2(0, -1);
        private static readonly Vector2 Right = new Vector2(1, 0);
        private static readonly Vector2 Left = new Vector2(-1, 0);

        /// <param name="height">Cao trần đang đặt; 0 = tự theo sàn trên.</param>
        /// <param name="mirrored">Khoảng đầu của dữ liệu nằm bên phải trên bản vẽ (người dùng đã MIRROR).</param>
        public static void Add(SectionPart part, double height, bool mirrored, List<FigureShape> shapes, List<FigureNumber> numbers)
        {
            SectionCeiling shown = SectionCeilings.Copy(part.Ceiling ?? new SectionCeiling());
            if (mirrored)
            {
                SectionCeilings.Mirror(shown);
            }

            List<SectionCeilingSpan> spans = shown.Spans;
            int n = spans.Count;
            bool template = SectionCeilings.IsTemplate(shown);
            string SpanKey(int i) => SectionCeilings.SpanPrefix + (mirrored ? n - 1 - i : i);
            string StepKey(int j) => SectionCeilings.StepPrefix + (mirrored ? n - 2 - j : j);

            // Mọi bậc cao như nhau trên hình, đủ chỗ cho ô số.
            var levels = new List<double>();
            foreach (double raise in spans.Select(s => s.Raise).OrderBy(r => r))
            {
                if (levels.Count == 0 || raise > levels[levels.Count - 1] + SectionShapes.Tol)
                {
                    levels.Add(raise);
                }
            }

            int[] rank = spans.Select(s => levels.FindLastIndex(r => r <= s.Raise + SectionShapes.Tol)).ToArray();
            int[] steps = Enumerable.Range(0, n - 1).Where(j => !HasTwin(j)).ToArray();
            steps = template ? steps.Take(1).ToArray() : steps; // mẫu chỉ có một cao bậc: giữa thấp thì hai rìa cùng một số
            int[] inside = Enumerable.Range(0, n).Select(i => steps.Count(j => (rank[j + 1] > rank[j] ? j + 1 : j) == i)).ToArray();
            double[] Widths(double low, double recess) => inside.Select(count => count > 1 ? TwoSteps : count == 1 ? recess : low).ToArray();
            double ScaleOf(double sum) => Math.Min(1, Math.Floor((Across / (sum + Wall) * 20) + 1e-6) / 20); // DimFigure thu hình từng nấc 0,05
            double[] wide = Widths(Low, Recess);
            bool crowded = ScaleOf(wide.Sum()) < 0.94;
            wide = crowded ? Widths(TightLow, TightRecess) : wide;
            int widest = Enumerable.Range(0, n).OrderByDescending(i => spans[i].Width > 0 ? spans[i].Width : double.MaxValue).First();
            wide[widest] += Math.Max(0, Usual - wide.Sum());
            double width = wide.Sum(), scale = ScaleOf(width);
            double Pixels(double px) => px / scale;

            bool Twin(int i) => template && spans.Take(i).Any(s => Math.Abs(s.Width - spans[i].Width) <= SectionShapes.Tol); // mẫu: hai rìa cùng một số
            double under = Row + (crowded ? NextRow : 0) + 15, over = levels.Count > 2 ? 14 : 22;
            double rise = Pixels(Math.Min(36, (Tall - 14 - Board - over - under) / Math.Max(1, levels.Count - 1)));
            double high = (levels.Count - 1) * rise, slab = high + Board + Pixels(over), floor = -Pixels(under);
            shapes.Add(Around(-Wall, width + Wall, slab, slab + Pixels(7)));
            shapes.Add(Around(-Wall, width + Wall, floor - Pixels(7), floor));
            shapes.Add(Around(-Wall, 0, floor, slab));
            shapes.Add(Around(width, width + Wall, floor, slab));

            var picture = new SectionCeiling
            {
                Zoom = Zoom,
                Spans = spans.Select((s, i) => new SectionCeilingSpan(wide[i], rank[i] * rise, i + 1 < n && s.Cove > 0 ? TightLow - Board - 3 : 0, i + 1 < n && s.Lip > 0 ? rise / 3 : 0)).ToList(),
                Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, width, slab) },
            };
            Draw(picture, Board, shown, shapes);

            double edge = 0;
            for (int i = 0; i < n; i++)
            {
                double from = edge, to = edge += wide[i];
                if (n > 1 && spans[i].Width > 0 && !Twin(i))
                {
                    numbers.Add(new FigureNumber(SpanKey(i), new Vector2(from, 0), new Vector2(to, 0), Down, Pixels(Row + (crowded && i % 2 == 1 ? NextRow : 0)), spans[i].Width, WidthTip(shown, i) + (template ? string.Empty : " — 0 = bỏ")));
                }

                if (steps.Contains(i))
                {
                    bool up = rank[i + 1] > rank[i];
                    double low = Math.Min(rank[i], rank[i + 1]) * rise, top = Math.Max(rank[i], rank[i + 1]) * rise, room = wide[up ? i + 1 : i];
                    numbers.Add(new FigureNumber(StepKey(i), new Vector2(edge, low), new Vector2(edge, top), up ? Right : Left, Math.Min(Pixels(Inside), room / 2), Math.Abs(spans[i + 1].Raise - spans[i].Raise), "Cao bậc — 0 = bỏ"));
                }
            }

            numbers.Add(new FigureNumber(SectionFigures.Height, new Vector2(width, floor), new Vector2(width, 0), Right, Pixels(Beside), height > 0 ? height : (double?)null, "Cao trần — xóa trống: tự theo sàn trên", "tự động"));

            // Chỗ lõm có hai bậc bằng nhau ở hai bên: chỉ ghi số ở bên phải.
            bool HasTwin(int j)
            {
                int k = j + 1;
                while (k < n && rank[k] > rank[j])
                {
                    k++;
                }

                return rank[j + 1] > rank[j] && k < n && rank[k] == rank[j] && rank[k - 1] == rank[j + 1];
            }
        }

        /// <summary>Máng hắt phóng to: rộng máng, cao gờ, dày tấm. Trần không có máng: chỉ dày tấm.</summary>
        public static Figure Detail(SectionPart part)
        {
            const double Thick = 8, Edge = 78, Trough = 56, Rise = 40, End = 190, Slab = 66;
            SectionCeiling shown = part.Ceiling ?? new SectionCeiling();
            SectionCeilingSpan? step = shown.Spans.Take(shown.Spans.Count - 1).Where(s => s.Cove > 0).OrderByDescending(s => s.Lip).FirstOrDefault();
            var picture = new SectionCeiling { Zoom = 0.7, Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, End, Slab) } };
            picture.Spans = step is null ? new List<SectionCeilingSpan> { new SectionCeilingSpan(End) }
                : new List<SectionCeilingSpan> { new SectionCeilingSpan(Edge, 0, Trough, step.Lip > 0 ? 14 : 0), new SectionCeilingSpan(End - Edge, Rise) };
            var shapes = new List<FigureShape> { Around(0, End, Slab, Slab + 6) };
            Draw(picture, Thick, shown, shapes);

            var end = new Vector2(End, (step is null ? 0 : Rise) + (Thick / 2));
            var numbers = new List<FigureNumber> { new FigureNumber(SectionFigures.Width, end, end, Right, 32, part.Width, "Dày tấm trần") };
            if (step != null)
            {
                var lip = new Vector2(Edge, Thick + (step.Lip > 0 ? 7 : 0));
                numbers.Insert(0, new FigureNumber(SectionCeilings.LipKey, lip, lip, Right, 38, step.Lip, "Cao gờ che đèn — 0 = bỏ"));
                numbers.Insert(0, new FigureNumber(SectionCeilings.CoveKey, new Vector2(Edge - Trough, 0), new Vector2(Edge, 0), Down, 16, step.Cove, "Rộng máng hắt, từ mép tới tấm đứng — 0 = bỏ"));
            }

            return new Figure(shapes, numbers);
        }

        private static void Draw(SectionCeiling picture, double board, SectionCeiling shown, List<FigureShape> shapes)
        {
            List<Vector2> outline = SectionCeilings.Outline(picture, board);
            foreach (SectionBit bit in SectionCeilings.Bits(new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = board, Ceiling = picture }, outline))
            {
                bool off = shown.IsOff(bit.Key);
                if (bit.Fill is null)
                {
                    shapes.Add(new FigureShape(off ? FigureTone.Ghost : FigureTone.Layer, bit.Closed, bit.Points));
                    continue;
                }

                double x0 = bit.Points.Min(p => p.X), x1 = bit.Points.Max(p => p.X), y0 = bit.Points.Min(p => p.Y), y1 = bit.Points.Max(p => p.Y);
                for (double x = x0 + 7; !off && x < x1 - 3; x += 14)
                {
                    shapes.Add(new FigureShape(FigureTone.Around, false, new[] { new Vector2(x, y0), new Vector2(x, y1) })); // ty treo
                }
            }

            shapes.Add(new FigureShape(FigureTone.Main, true, outline));
        }

        private static string WidthTip(SectionCeiling ceiling, int i)
        {
            string shape = SectionCeilings.ShapeOf(ceiling, i);
            return shape == SectionCeilingKinds.Curtain ? "Rộng khe rèm" : shape == SectionCeilingKinds.Led ? "Rộng khe LED nhìn thấy" : shape == SectionCeilingKinds.Step ? "Rộng phần trần cao" : "Rộng phần trần thấp";
        }

        private static FigureShape Around(double x0, double x1, double y0, double y1) => new FigureShape(FigureTone.Around, true, SectionShapes.Rect(x0, x1, y0, y1));
    }
}
