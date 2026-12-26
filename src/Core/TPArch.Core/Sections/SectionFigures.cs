using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Hình trên bảng nhỏ của cấu kiện vẽ rời (spec docs/specs/ui/draw-any-view.md): đúng cấu kiện đang vẽ, số nằm trên dim. Không theo tỷ lệ thật — cỡ ép trong khoảng dễ nhìn, vẫn thấy to / nhỏ
    /// hơn. Lớp bằng 0 vẽ nét đứt mờ: gõ số vào là có. Test <c>SectionFiguresTests</c>.
    /// </summary>
    public static class SectionFigures
    {
        public const string Width = "width";
        public const string Height = "height";
        public const string LayerPrefix = "layer.";

        /// <summary>Cửa, hốc: cao đáy, sâu hốc, lanh tô trên, đà dưới bậu.</summary>
        public const string Sill = "sill";
        public const string Depth = "depth";
        public const string LintelTop = "lintel.top";
        public const string LintelBottom = "lintel.bottom";

        private const double Slab = 14;
        private const double Coat = 8;

        /// <summary>Cửa chưa nằm trong tường nào: hình trên bảng coi như tường dày chừng này.</summary>
        private const double AnyWall = 230;
        private static readonly Vector2 Up = new Vector2(0, 1);
        private static readonly Vector2 Down = new Vector2(0, -1);
        private static readonly Vector2 Right = new Vector2(1, 0);
        private static readonly Vector2 Left = new Vector2(-1, 0);

        /// <summary>Mã số của lớp phụ một mặt.</summary>
        public static string LayerKey(string side) => LayerPrefix + side;

        /// <summary>Mặt của mã số lớp phụ; mã khác → null.</summary>
        public static string? SideOf(string key) => key != null && key.StartsWith(LayerPrefix, StringComparison.Ordinal) ? key.Substring(LayerPrefix.Length) : null;

        /// <summary>Hình phóng to của chi tiết nhỏ, nằm ở phần gập của bảng: máng hắt, dày tấm của trần. Loại khác, hình người dùng đã sửa khác đi → null.</summary>
        public static Figure? Detail(SectionPart part, bool free = false) =>
            (part ?? throw new ArgumentNullException(nameof(part))).IsCeiling && !free ? SectionCeilingFigure.Detail(part) : null;

        /// <param name="hatch">Mẫu hatch của vật liệu (rỗng = không).</param>
        /// <param name="height">Cao đang đặt của tường / cột / trần: 0 = tự theo sàn trên.</param>
        /// <param name="free">Người dùng đã sửa thành hình khác: chỉ hình, không số.</param>
        /// <param name="mouthLeft">Mặt cắt: miệng hốc / phía cửa mở ở mặt trái tường (mặc định mặt phải). Mặt đứng: cửa không bị lật. Trần: khoảng đầu nằm bên trái (chưa bị lật).</param>
        public static Figure Of(SectionPart part, string hatch, double height, bool free = false, bool mouthLeft = false)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            var shapes = new List<FigureShape>();
            var numbers = new List<FigureNumber>();
            hatch ??= string.Empty;
            if (part.IsHole)
            {
                AddHole(part, part.Hole ?? new SectionHole(), mouthLeft, shapes, numbers);
            }
            else if (part.IsCeiling)
            {
                SectionCeilingFigure.Add(part, height, !mouthLeft, shapes, numbers);
            }
            else if (part.IsSlab)
            {
                AddSlab(part, hatch, shapes, numbers);
            }
            else if (part.IsBeam)
            {
                AddBeam(part, hatch, shapes, numbers);
            }
            else if (part.IsWall && !part.IsCut)
            {
                AddFace(hatch, height, shapes, numbers);
            }
            else
            {
                AddUpright(part, hatch, height, shapes, numbers);
            }

            return new Figure(shapes, free ? new List<FigureNumber>() : numbers);
        }

        private static void AddBeam(SectionPart part, string hatch, List<FigureShape> shapes, List<FigureNumber> numbers)
        {
            double depth = Clamp(part.Height * 0.11, 36, 72);
            if (part.Along || !part.IsCut)
            {
                const double Half = 84;
                shapes.Add(Shape(FigureTone.Around, -Half - 10, Half + 10, -Slab, 0));
                shapes.Add(Shape(FigureTone.Main, -Half, Half, -depth, -Slab, hatch));
                numbers.Add(HeightOf(part.Height, Half, -depth, 0, 32, "Cao dầm, tính từ mặt sàn"));
                return;
            }

            double half = Clamp(part.Width * 0.07, 11, 34), reach = half + 36;
            shapes.Add(Shape(FigureTone.Around, -reach, reach, -Slab, 0));
            shapes.Add(Shape(FigureTone.Main, -half, half, -depth, -Slab, hatch));
            numbers.Add(new FigureNumber(Width, new Vector2(-half, -depth), new Vector2(half, -depth), Down, 13, part.Width, "Rộng dầm"));
            numbers.Add(HeightOf(part.Height, half, -depth, 0, 58, "Cao dầm, tính từ mặt sàn"));
        }

        private static void AddSlab(SectionPart part, string hatch, List<FigureShape> shapes, List<FigureNumber> numbers)
        {
            const double Half = 74;
            double thick = Clamp(part.Width * 0.2, 18, 40);
            shapes.Add(Shape(Tone(part, SectionSides.Top), -Half, Half, 0, Coat));
            shapes.Add(Shape(Tone(part, SectionSides.Bottom), -Half, Half, -thick - Coat, -thick));
            shapes.Add(Shape(FigureTone.Main, -Half, Half, -thick, 0, hatch));
            numbers.Add(new FigureNumber(Width, new Vector2(Half, -thick), new Vector2(Half, 0), Right, 28, part.Width, "Dày sàn"));
            numbers.Add(new FigureNumber(LayerKey(SectionSides.Top), new Vector2(-Half, 0), new Vector2(-Half, Coat), Left, 28, part.LayerAt(SectionSides.Top), "Dày lớp hoàn thiện trên sàn"));
            numbers.Add(new FigureNumber(LayerKey(SectionSides.Bottom), new Vector2(-Half, -thick - Coat), new Vector2(-Half, -thick), Left, 28, part.LayerAt(SectionSides.Bottom), "Dày vữa dưới sàn"));
        }

        /// <summary>Tường cắt, cột: đứng giữa sàn dưới và dầm / sàn trên.</summary>
        private static void AddUpright(SectionPart part, string hatch, double height, List<FigureShape> shapes, List<FigureNumber> numbers)
        {
            const double Tall = 74;
            double half = Clamp(part.Width * 0.07, 7, 30), coat = part.IsWall ? Coat : 0, side = half + coat, reach = side + 26;
            shapes.Add(Shape(FigureTone.Around, -reach, reach, -Slab, 0));
            shapes.Add(Shape(FigureTone.Around, -reach, reach, Tall, Tall + Slab));
            if (part.IsWall)
            {
                shapes.Add(Shape(Tone(part, SectionSides.Left), -side, -half, 0, Tall));
                shapes.Add(Shape(Tone(part, SectionSides.Right), half, side, 0, Tall));
            }

            shapes.Add(Shape(FigureTone.Main, -half, half, 0, Tall, hatch));
            numbers.Add(new FigureNumber(Width, new Vector2(-half, 0), new Vector2(half, 0), Down, Slab + 13, part.Width, part.IsWall ? "Dày lõi tường" : "Rộng cột"));
            if (part.IsWall)
            {
                numbers.Add(new FigureNumber(LayerKey(SectionSides.Left), new Vector2(-side, Tall / 2), new Vector2(-half, Tall / 2), Left, 40, part.LayerAt(SectionSides.Left), "Vữa bên trái"));
                numbers.Add(new FigureNumber(LayerKey(SectionSides.Right), new Vector2(half, Tall / 2), new Vector2(side, Tall / 2), Right, 40, part.LayerAt(SectionSides.Right), "Vữa bên phải"));
            }

            numbers.Add(HeightOf(height, side, 0, Tall, part.IsWall ? 92 : 58, AutoHeightTip));
        }

        /// <summary>Tường trên mặt đứng: mảng từ sàn tới trần.</summary>
        private static void AddFace(string hatch, double height, List<FigureShape> shapes, List<FigureNumber> numbers)
        {
            const double Half = 70, Tall = 70;
            shapes.Add(new FigureShape(FigureTone.Around, false, new[] { new Vector2(-Half - 16, 0), new Vector2(Half + 16, 0) }));
            shapes.Add(new FigureShape(FigureTone.Around, false, new[] { new Vector2(-Half - 16, Tall), new Vector2(Half + 16, Tall) }));
            shapes.Add(Shape(FigureTone.Main, -Half, Half, 0, Tall, hatch));
            numbers.Add(HeightOf(height, Half, 0, Tall, 36, AutoHeightTip));
        }

        /// <summary>
        /// Cửa, hốc. Mặt cắt: cột tường đứng giữa hai sàn, hở ở ô, lanh tô trên và đà dưới là hai dải bên trái (đang tắt: nét đứt, gõ số vào là có). Mặt đứng: mảng tường có ô.
        /// </summary>
        private static void AddHole(SectionPart part, SectionHole hole, bool mouthLeft, List<FigureShape> shapes, List<FigureNumber> numbers)
        {
            const double Tall = 96, Lintel = 10, Head = 66;
            bool raised = hole.Sill > 0;
            double foot = raised ? 26 : 8, half = part.IsCut ? 14 : Clamp(part.Width * 0.026, 16, 44), reach = part.IsCut ? half + 26 : 68;
            shapes.Add(Shape(FigureTone.Around, -reach, reach, -Slab, 0));
            shapes.Add(Shape(FigureTone.Around, -reach, reach, Tall, Tall + Slab));
            FigureTone none = raised ? FigureTone.Around : FigureTone.Ghost; // cửa đứng ngay trên sàn: chừa một khe để gõ cao đáy
            if (part.IsCut)
            {
                double deep = part.IsNiche ? half * 0.9 : 2 * half, x0 = mouthLeft ? -half : half - deep, x1 = x0 + deep; // ô khoét từ mặt nào
                bool top = hole.LintelTop > 0, under = raised && hole.LintelBottom > 0;
                shapes.Add(Shape(FigureTone.Around, -half, half, Head, Tall));
                shapes.Add(Shape(none, -half, half, 0, foot));
                if (part.IsNiche)
                {
                    shapes.Add(mouthLeft ? Shape(FigureTone.Around, x1, half, foot, Head) : Shape(FigureTone.Around, -half, x0, foot, Head));
                }

                shapes.Add(Shape(top ? FigureTone.Layer : FigureTone.Ghost, x0, x1, Head, Head + Lintel));
                if (raised)
                {
                    shapes.Add(Shape(under ? FigureTone.Layer : FigureTone.Ghost, x0, x1, foot - Lintel, foot));
                    numbers.Add(new FigureNumber(LintelBottom, new Vector2(-half, foot - Lintel), new Vector2(-half, foot), Left, 28, hole.LintelBottom, "Cao đà dưới bậu — 0 = bỏ"));
                }

                numbers.Add(new FigureNumber(LintelTop, new Vector2(-half, Head), new Vector2(-half, Head + Lintel), Left, 28, hole.LintelTop, "Cao lanh tô trên — 0 = bỏ"));
                shapes.Add(Shape(FigureTone.Main, x0, x1, foot, Head));
                AddBody(part, hole, mouthLeft ? -half : half, mouthLeft ? half : -half, foot, Head, shapes);
                if (part.IsNiche)
                {
                    numbers.Add(new FigureNumber(Depth, new Vector2(x0, 0), new Vector2(x1, 0), Down, Slab + 13, hole.Depth, "Sâu hốc, tính từ mặt tường hoàn thiện"));
                }
            }
            else
            {
                shapes.Add(Shape(FigureTone.Around, -reach + 10, reach - 10, 0, Tall));
                shapes.Add(Shape(none, -half, half, 0, foot));
                shapes.Add(Shape(FigureTone.Main, -half, half, foot, Head));
                if (!AddBody(part, hole, mouthLeft ? -half : half, mouthLeft ? half : -half, foot, Head, shapes) && hole.IsWindow)
                {
                    shapes.Add(new FigureShape(FigureTone.Layer, false, new[] { new Vector2(0, foot), new Vector2(0, Head) }));
                }

                numbers.Add(new FigureNumber(Width, new Vector2(-half, Head), new Vector2(half, Head), Up, 13, part.Width, part.IsNiche ? "Rộng hốc" : "Rộng cửa"));
            }

            double side = part.IsCut ? half : reach - 10;
            numbers.Add(new FigureNumber(Height, new Vector2(half, foot), new Vector2(half, Head), Right, side - half + 44, part.Height, part.IsNiche ? "Cao hốc" : "Cao cửa"));
            numbers.Add(new FigureNumber(Sill, new Vector2(half, 0), new Vector2(half, foot), Right, side - half + 44, hole.Sill, "Đáy ô cao hơn sàn"));
        }

        /// <summary>Thân cửa trong ô, đúng nét đang vẽ trên bản vẽ (mẫu của kiểu, chưa có mẫu thì khung + kính, khuôn + cánh); đang tắt → nét đứt. Không có thân → false.</summary>
        /// <param name="x0">Chỗ của mặt tường phía cửa mở (mặt đứng: mép bản lề) trên hình.</param>
        /// <param name="x1">Chỗ của mặt kia.</param>
        private static bool AddBody(SectionPart part, SectionHole hole, double x0, double x1, double foot, double head, List<FigureShape> shapes)
        {
            if (hole.Symbol.Length == 0)
            {
                return false;
            }

            double zoom = hole.Zoom > 0 ? hole.Zoom : 1, across = part.IsCut ? (hole.Depth > SectionShapes.Tol ? hole.Depth / zoom : AnyWall) : part.Width / zoom, high = part.Height / zoom;
            var plain = new SectionPart
            {
                Kind = part.Kind,
                View = part.View,
                Align = part.Align,
                Hole = new SectionHole { Symbol = hole.Symbol, Sample = hole.Sample, Offset = hole.Offset / zoom },
            };
            if (!(SectionBody.Of(plain, SectionShapes.Rect(0, across, 0, high)) is SectionBody body))
            {
                return false;
            }

            FigureTone tone = SectionHoles.HasBody(hole) ? FigureTone.Layer : FigureTone.Ghost;
            foreach ((List<Vector2> points, bool closed) in body.Lines())
            {
                shapes.Add(new FigureShape(tone, closed, points.Select(p => new Vector2(x0 + ((x1 - x0) * (body.Offset + p.X) / across), foot + ((head - foot) * p.Y / high))).ToList()));
            }

            return true;
        }

        private const string AutoHeightTip = "Cao — xóa trống: tự chạm sàn, dầm phía trên";

        private static FigureNumber HeightOf(double value, double x, double y0, double y1, double offset, string tip) =>
            new FigureNumber(Height, new Vector2(x, y0), new Vector2(x, y1), Right, offset, value > 0 ? value : (double?)null, tip, "tự chạm");

        private static FigureTone Tone(SectionPart part, string side) => part.LayerAt(side) > 0 ? FigureTone.Layer : FigureTone.Ghost;

        private static FigureShape Shape(FigureTone tone, double x0, double x1, double y0, double y1, string hatch = "") =>
            new FigureShape(tone, true, SectionShapes.Rect(x0, x1, y0, y1), hatch);

        private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));
    }
}
