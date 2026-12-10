using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    public class DoorSamplesTests
    {
        private static readonly double Quarter = Math.Tan(Math.PI / 8); // bulge cung 90°

        private static DoorSampleShape Rect(double x0, double y0, double x1, double y1) =>
            DoorSampleShape.Curve(new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) }, true);

        private static DoorSampleShape Line(double x0, double y0, double x1, double y1) => DoorSampleShape.Curve(new[] { P(x0, y0), P(x1, y1) }, false);

        private static BulgePoint P(double x, double y, double bulge = 0) => new BulgePoint(new Vector2(x, y), bulge);

        /// <summary>Cửa đi 900 mặt đứng đặt ở (1000, 2000): khung bao 900 × 2100, khuôn 50 hai bên + trên, đường pano giữa.</summary>
        private static List<DoorSampleShape> Elevation() => new List<DoorSampleShape>
        {
            Rect(1000, 2000, 1900, 4100),
            Rect(1050, 2000, 1850, 4050),
            Line(1450, 2300, 1450, 3800),
        };

        /// <summary>Mặt bằng cửa 900 trên mặt tường y = 0 (tường y −100…0): hai má khuôn 50, cánh mở ở bản lề trái, cung từ má phải về đầu cánh.</summary>
        private static List<DoorSampleShape> Plan() => new List<DoorSampleShape>
        {
            Rect(0, -100, 50, 0),
            Rect(850, -100, 900, 0),
            Line(50, 0, 50, 800),
            DoorSampleShape.Curve(new[] { P(850, 0, Quarter), P(50, 800) }, false),
        };

        private static List<DoorSampleShape> Map(IEnumerable<DoorSampleShape> shapes, Func<Vector2, Vector2> map, bool flip) =>
            shapes.Select(s => s.With(s.Points().Select(l => l.Select(p => new BulgePoint(map(p.Point), flip ? -p.Bulge : p.Bulge))))).ToList();

        [Fact]
        public void Elevation_Normalize_Uses_Bounding_Box_And_Measures_Frame_Bands()
        {
            DoorSample? sample = DoorSamples.Normalize(DoorViewKind.Elevation, Elevation());

            Assert.NotNull(sample);
            Assert.Equal(900, sample!.Width, 6);
            Assert.Equal(2100, sample.Height, 6);
            Assert.Equal(50, sample.Left, 6);
            Assert.Equal(50, sample.Right, 6);
            Assert.Equal(50, sample.Top, 6);
            Assert.Equal(0, sample.Bottom, 6); // khuôn không có ngưỡng dưới
            (Vector2 min, _) = DoorSamples.Bounds(sample.Shapes);
            Assert.Equal(0, min.X, 6);
            Assert.Equal(0, min.Y, 6);
        }

        [Fact]
        public void Elevation_Fit_Keeps_Frame_Thickness_And_Stretches_The_Middle()
        {
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, Elevation())!;

            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, 800, 2200);

            List<BulgePoint> inner = fitted[1].Points()[0];
            Assert.Equal(50, inner[0].Point.X, 6); // khuôn trái vẫn 50
            Assert.Equal(750, inner[1].Point.X, 6); // khuôn phải vẫn 50 tính từ mép 800
            Assert.Equal(2150, inner[2].Point.Y, 6); // khuôn trên vẫn 50 dưới đỉnh 2200
            Assert.Equal(400, fitted[2].Points()[0][0].Point.X, 6); // nét pano giữa vẫn ở giữa
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(fitted);
            Assert.Equal(800, max.X - min.X, 6);
            Assert.Equal(2200, max.Y - min.Y, 6);
        }

        [Fact]
        public void Section_Fit_Keeps_Depth_And_Stretches_Height_Only()
        {
            var shapes = new List<DoorSampleShape> { Rect(0, 0, 100, 2100), Rect(30, 0, 70, 2050), Rect(0, 2050, 100, 2100) };
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Section, shapes)!;

            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, 900, 2400);

            Assert.Equal(0, sample.Left, 6);
            Assert.Equal(50, sample.Top, 6);
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(fitted);
            Assert.Equal(100, max.X - min.X, 6);
            Assert.Equal(2400, max.Y, 6);
            Assert.Equal(2350, fitted[2].Points()[0][0].Point.Y, 6); // khuôn trên giữ dày 50
        }

        [Fact]
        public void Plan_Normalize_Finds_Hinge_Corner_Wall_Face_And_Swing_Side()
        {
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, Plan(), new Vector2(5, 3))!;

            Assert.Equal(900, sample.Width, 6);
            Assert.Equal(100, sample.Depth, 6);
            Assert.Equal(800, sample.Height, 6);
            Assert.Equal(50, sample.Left, 6);
            Assert.Equal(50, sample.Right, 6);
        }

        [Fact]
        public void Plan_Normalize_Gives_The_Same_Sample_For_A_Rotated_Mirrored_Drawing()
        {
            // Cùng cửa vẽ trên tường đứng (dọc Y), bản lề ở trên, mở sang trái: (x, y) → (−y + 5000, −x + 3000) — xoay + lật (đảo chiều cung).
            List<DoorSampleShape> drawn = Map(Plan(), p => new Vector2(-p.Y + 5000, -p.X + 3000), true);

            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, drawn, new Vector2(5002, 2998))!;

            Assert.Equal(900, sample.Width, 6);
            Assert.Equal(100, sample.Depth, 6);
            Assert.Equal(800, sample.Height, 6);
            DoorSample reference = DoorSamples.Normalize(DoorViewKind.Plan, Plan(), new Vector2(0, 0))!;
            (Vector2 a0, Vector2 a1) = DoorSamples.Bounds(sample.Shapes);
            (Vector2 b0, Vector2 b1) = DoorSamples.Bounds(reference.Shapes);
            Assert.True(a0.IsEqualTo(b0, 1e-6) && a1.IsEqualTo(b1, 1e-6));
            BulgePoint arcStart = sample.Shapes[3].Points()[0][0];
            Assert.Equal(Quarter, arcStart.Bulge, 6); // cung về lại ngược chiều kim đồng hồ trong hệ mẫu
        }

        [Fact]
        public void Plan_Without_Hinge_Point_Is_Not_Normalized()
        {
            Assert.Null(DoorSamples.Normalize(DoorViewKind.Plan, Plan()));
            Assert.Null(DoorSamples.Normalize(DoorViewKind.Elevation, new List<DoorSampleShape>()));
        }

        [Fact]
        public void Plan_Fit_Stretches_The_Wall_Part_And_Scales_The_Swing_Around_The_Hinge()
        {
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, Plan(), new Vector2(0, 0))!;

            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, 800, 0);

            List<BulgePoint> rightJamb = fitted[1].Points()[0];
            Assert.Equal(750, rightJamb[0].Point.X, 6);
            Assert.Equal(-100, rightJamb[0].Point.Y, 6); // chiều sâu trong tường giữ nguyên
            List<BulgePoint> leaf = fitted[2].Points()[0];
            Assert.Equal(50, leaf[0].Point.X, 6);
            Assert.Equal(700, leaf[1].Point.Y, 6); // cánh 700 = 800 − 2 khuôn
            List<BulgePoint> arc = fitted[3].Points()[0];
            Assert.True(arc[0].Point.IsEqualTo(new Vector2(750, 0), 1e-6));
            Assert.True(arc[1].Point.IsEqualTo(new Vector2(50, 700), 1e-6));
            Assert.Equal(Quarter, arc[0].Bulge, 9);
        }

        [Fact]
        public void Plan_Swing_Of_A_Right_Hinged_Leaf_Scales_Around_The_Right_Hinge()
        {
            List<DoorSampleShape> shapes = Map(Plan(), p => new Vector2(900 - p.X, p.Y), true); // bản lề phải
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, shapes, new Vector2(0, 0))!; // bấm góc trái → hệ mẫu vẫn có bản lề ở phải

            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, 800, 0);

            List<BulgePoint> leaf = fitted[2].Points()[0];
            Assert.Equal(750, leaf[0].Point.X, 6);
            Assert.Equal(700, leaf[1].Point.Y, 6);
        }

        [Fact]
        public void Plan_Frame_Takes_Hinge_And_Swing_From_The_Partner_Arc()
        {
            // Khe hai mặt tường dày 200 (y = 0 và y = −200), cửa đối tác: bản lề (50, 0), cung mở lên phía y > 0.
            var gaps = new[] { new Segment2(new Vector2(0, 0), new Vector2(900, 0)), new Segment2(new Vector2(0, -200), new Vector2(900, -200)) };
            var symbol = new[] { Line(50, 0, 50, 800), DoorSampleShape.Curve(new[] { P(850, 0, Quarter), P(50, 800) }, false) };

            DoorPlanFrame frame = DoorSamples.PlanFrame(gaps, symbol)!;

            Assert.True(frame.Origin.IsEqualTo(new Vector2(0, 0), 1e-6));
            Assert.True(frame.X.IsEqualTo(Vector2.UnitX, 1e-9));
            Assert.True(frame.Y.IsEqualTo(Vector2.UnitY, 1e-9));
            Assert.Equal(900, frame.Width, 6);
            Assert.Equal(200, frame.Thickness, 6);
            Assert.False(frame.Mirrored);

            // Cửa mở xuống, bản lề phải trên mặt y = −200.
            var down = new[] { DoorSampleShape.Curve(new[] { P(50, -200, Quarter), P(850, -1000) }, false) };
            DoorPlanFrame other = DoorSamples.PlanFrame(gaps, down)!;
            Assert.True(other.Origin.IsEqualTo(new Vector2(900, -200), 1e-6));
            Assert.True(other.X.IsEqualTo(-Vector2.UnitX, 1e-9));
            Assert.True(other.Y.IsEqualTo(-Vector2.UnitY, 1e-9));
            Assert.True(other.Map(new Vector2(100, 50)).IsEqualTo(new Vector2(800, -250), 1e-6));

            // Không có cung: khe đầu, phía mở = phía xa mặt tường kia; không có khe → null.
            DoorPlanFrame plain = DoorSamples.PlanFrame(gaps, null)!;
            Assert.True(plain.Y.IsEqualTo(Vector2.UnitY, 1e-9));
            Assert.Null(DoorSamples.PlanFrame(Array.Empty<Segment2>(), symbol));
            Assert.Equal(900, DoorSamples.PlanFrame(new[] { new Segment2(new Vector2(0, 0), new Vector2(899.63, 0)) }, null)!.Width, 6); // nét lệch vài phần mm → tròn 10
        }

        [Fact]
        public void Window_Block_Slightly_Askew_To_The_Normalized_Wall_Is_Turned_Into_Line()
        {
            // Thử AutoCAD 02/12 (lượt 5): cửa sổ đối tác trên tường xiên vẽ côn lệch tường tool 0,5° → khung nhô 8 mm khỏi mặt tường. Giờ xoay về hướng tường: sâu đúng 100.
            double a = 0.5 * Math.PI / 180;
            Vector2 R(double x, double y) => new Vector2((x * Math.Cos(a)) - (y * Math.Sin(a)), (x * Math.Sin(a)) + (y * Math.Cos(a)));
            DoorSampleShape Rect(double x0, double y0, double x1, double y1) => DoorSampleShape.Curve(new[] { R(x0, y0), R(x1, y0), R(x1, y1), R(x0, y1) }.Select(p => new BulgePoint(p, 0)), true);
            var window = new[] { Rect(0, -100, 900, 0), Rect(50, -60, 850, -40) };
            var frame = new DoorPlanFrame(Vector2.Zero, Vector2.UnitX, Vector2.UnitY, 900, 200);

            DoorSample sample = DoorSamples.FromPlanFrame(window, frame)!;

            Assert.Equal(100, sample.Depth, 3);
            Assert.Equal(0, sample.Height, 3);
            Assert.All(sample.Shapes.SelectMany(s => s.Points()[0]), p => Assert.True(Math.Abs(p.Point.Y - Math.Round(p.Point.Y)) < 1e-3, p.Point.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));

            // Nhô 2 mm khỏi mặt tường (mặt tường tool là trung bình hai mặt côn) → sát mặt tường.
            DoorSample proud = DoorSamples.FromPlanFrame(new[] { Rect(0, -98, 900, 2) }, frame)!;
            Assert.Equal(0, proud.Height, 3);
            Assert.Equal(100, proud.Depth, 3);

            // Cửa đặt chéo hẳn (5°) — giữ nguyên.
            a = 5 * Math.PI / 180;
            Assert.True(DoorSamples.FromPlanFrame(new[] { Rect(0, -100, 900, 0) }, frame)!.Height > 50);
        }

        [Fact]
        public void Plan_Frame_Of_A_Door_Hinged_In_The_Middle_Of_The_Wall_Is_On_The_Open_Side_Face()
        {
            // Ảnh 1–4 (02/12, lượt 5): khuôn cửa đối tác sát mặt KIA của tường 200, bản lề giữa bề dày (cách đều hai mặt), cánh mở xuống. Trước: lấy khe gần tâm cung nhất → trùng
            // khoảng cách, chọn nhầm mặt trên → cả cửa lệch ra ngoài tường một bề dày.
            var gaps = new[] { new Segment2(new Vector2(0, 0), new Vector2(900, 0)), new Segment2(new Vector2(0, -200), new Vector2(900, -200)) };
            var symbol = new[]
            {
                Line(0, 0, 0, -100), Line(900, 0, 900, -100),
                DoorSampleShape.Curve(new[] { P(850, -100, -Quarter), P(50, -900) }, false),
            };

            DoorPlanFrame frame = DoorSamples.PlanFrame(gaps, symbol)!;
            DoorSample sample = DoorSamples.FromPlanFrame(symbol, frame)!;

            Assert.Equal(-200, frame.Origin.Y, 6);
            Assert.True(frame.Y.IsEqualTo(-Vector2.UnitY, 1e-9));
            Assert.Equal(200, frame.Thickness, 6);
            Assert.Equal(200, sample.Depth, 6); // khuôn nằm trong tường, sát mặt kia — như block gốc
            Assert.Equal(700, sample.Height, 6);
        }

        [Fact]
        public void Plan_Shapes_Fit_The_Gap_And_Move_The_Wall_Part_By_Placement()
        {
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, Plan(), new Vector2(0, 0))!; // sâu 100 trong tường
            var frame = new DoorPlanFrame(Vector2.Zero, Vector2.UnitX, Vector2.UnitY, 800, 200);

            List<DoorSampleShape> open = DoorSamples.PlanShapes(sample, frame, DoorDepthPlacement.Open);
            List<DoorSampleShape> other = DoorSamples.PlanShapes(sample, frame, DoorDepthPlacement.Other);

            Assert.Equal(750, open[1].Points()[0][0].Point.X, 6); // má phải theo rộng 800
            Assert.Equal(-100, open[1].Points()[0][0].Point.Y, 6);
            Assert.Equal(-200, other[1].Points()[0][0].Point.Y, 6); // lùi 100 = 200 − 100 → sát mặt kia
            Assert.Equal(600, other[2].Points()[0][1].Point.Y, 6); // cánh đi theo khuôn (10/12 — cả cửa dời, cánh không tách khỏi khuôn)
        }

        [Fact]
        public void Model_Door_Plan_Symbol_Uses_The_Plan_Sample_Fitted_To_The_Opening()
        {
            // Cửa tool vẽ có mẫu mặt bằng: ký hiệu = nét mẫu (khung đặt như block tự vẽ), ô 800 → cánh 700, bản lề ở má đầu + khuôn 50 trên mặt tường phía mở (trái, y = 100).
            var frame = new WallPathFrame(new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0) }, false);
            WallOpening door = WallOpening.CreateNew();
            door.Width = 800;
            door.Hinge = OpeningHinge.Start;
            door.Swing = OpeningSwing.Left;
            door.Style.SetSample(DoorViewKind.Plan, DoorSamples.Normalize(DoorViewKind.Plan, Plan(), new Vector2(0, 0)));

            OpeningSymbol symbol = OpeningSymbolGeometry.Build(frame, 0, 600, 1400, 100, -100, door, DoorSymbol.Door1);

            ArcData arc = Assert.Single(symbol.Arcs);
            Assert.Equal(700, arc.Radius, 6);
            Assert.True(arc.Center.IsEqualTo(new Vector2(650, 100), 1e-6));
            Assert.Contains(symbol.Lines, l => l.Start.IsEqualTo(new Vector2(650, 100), 1e-6) && l.End.IsEqualTo(new Vector2(650, 800), 1e-6)); // cánh mở
            Assert.Contains(symbol.Lines, l => l.Start.IsEqualTo(new Vector2(1350, 0), 1e-6) || l.End.IsEqualTo(new Vector2(1350, 0), 1e-6)); // khuôn má kia, sâu 100 trong tường
            Assert.Null(symbol.Block);

            door.Hinge = OpeningHinge.End; // bản lề má cuối → cung quanh (750 + 600, 100)
            Assert.True(Assert.Single(OpeningSymbolGeometry.Build(frame, 0, 600, 1400, 100, -100, door, DoorSymbol.Door1).Arcs).Center.IsEqualTo(new Vector2(1350, 100), 1e-6));
        }

        [Fact]
        public void Stretch_Keeps_Every_Narrow_Frame_Member_Including_The_Middle_Mullion()
        {
            // Ảnh 30/11: cửa sổ 2 cánh, khuôn 80 hai bên + khung giữa 80 — giãn 2080 → 2600 thì khung giữa vẫn 80 (trước: 100), hai ô kính chia phần giãn.
            var shapes = new List<DoorSampleShape> { Rect(0, 0, 2080, 1400), Rect(80, 80, 1000, 1320), Rect(1080, 80, 2000, 1320) };
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;

            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, 2600, 1400);

            List<BulgePoint> left = fitted[1].Points()[0];
            List<BulgePoint> right = fitted[2].Points()[0];
            Assert.Equal(80, left[0].Point.X, 6); // khuôn trái 80
            Assert.Equal(80, right[0].Point.X - left[1].Point.X, 6); // khung giữa 80
            Assert.Equal(2600 - 80, right[1].Point.X, 6); // khuôn phải 80
            Assert.Equal(left[1].Point.X - left[0].Point.X, right[1].Point.X - right[0].Point.X, 6); // hai ô kính bằng nhau
            Assert.Equal(new List<double> { 0, 80, 1000, 1080, 2000, 2080 }, sample.XCuts);
        }

        [Fact]
        public void Slice_Stretch_Falls_Back_To_Uniform_When_Everything_Is_Narrow()
        {
            Assert.Equal(150, DoorSamples.SliceStretch(100, new[] { 0.0, 100, 200 }, 200, 300), 6);
            Assert.Equal(1080, DoorSamples.SliceStretch(1080, new[] { 0.0, 80, 1000, 1080, 2000, 2080 }, 2080, 2080), 6);
        }

        [Fact]
        public void Hatch_Keeps_Its_Angle_And_Scale_In_The_Sample_Frame()
        {
            // Hatch kính 45° tỉ lệ 20 (ảnh 30/11): mặt đứng giữ nguyên; mặt bằng vẽ trên tường đứng (xoay 90°) → góc theo hệ mẫu.
            DoorSampleShape glass = DoorSampleShape.Hatch("GOST_GLASS", new[] { new[] { P(100, 100), P(300, 100), P(300, 900), P(100, 900) } }, Math.PI / 4, 20);
            DoorSample elevation = DoorSamples.Normalize(DoorViewKind.Elevation, new List<DoorSampleShape> { Rect(0, 0, 900, 2100), glass })!;
            DoorSampleShape kept = elevation.Shapes.Single(s => s.IsHatch);
            Assert.Equal(Math.PI / 4, kept.Angle, 9);
            Assert.Equal(20, kept.Scale, 9);
            Assert.Equal(20, DoorSamples.Fit(elevation, 800, 2200).Single(s => s.IsHatch).Scale, 9);

            List<DoorSampleShape> rotated = Map(Plan(), p => new Vector2(-p.Y, p.X), false); // xoay 90°: hệ mẫu X = +Y bản vẽ
            rotated.Add(DoorSampleShape.Hatch("ANSI31", new[] { new[] { P(0, 0), P(-50, 0), P(-50, 50) } }, Math.PI / 2));
            DoorSample plan = DoorSamples.Normalize(DoorViewKind.Plan, rotated, new Vector2(0, 0))!;
            Assert.Equal(0, plan.Shapes.Single(s => s.IsHatch).Angle, 9); // 90° bản vẽ = dọc ô cửa trong hệ mẫu
        }

        [Fact]
        public void Window_Plan_Without_Swing_Arc_Stays_Inside_The_Wall_And_Is_Not_Scaled_Up()
        {
            // Ảnh 30/11: mẫu mặt bằng cửa sổ (không cung) bị coi cả thân là cánh mở → phóng to + nằm ngoài tường. Bấm góc ở mặt tường y = 0, thân cửa sổ sâu 120 về phía y > 0.
            var window = new List<DoorSampleShape> { Rect(0, 0, 1000, 120), Rect(0, 0, 50, 120), Rect(950, 0, 1000, 120), Line(50, 60, 950, 60) };

            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, window, new Vector2(2, 3))!;
            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, 2800, 0);

            Assert.Equal(120, sample.Depth, 6); // cả thân trong tường
            Assert.Equal(0, sample.Height, 6);
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(fitted);
            Assert.Equal(2800, max.X - min.X, 6);
            Assert.Equal(-120, min.Y, 6); // chiều sâu giữ 120, không phóng
            Assert.Equal(0, max.Y, 6);
        }

        [Fact]
        public void Transformed_Flips_And_Rotates_The_Sample_And_Remeasures()
        {
            DoorSample elevation = DoorSamples.Normalize(DoorViewKind.Elevation, new List<DoorSampleShape> { Rect(0, 0, 900, 2100), Rect(0, 0, 100, 2100) })!;

            DoorSample flipped = DoorSamples.Transformed(elevation, DoorSampleTransform.FlipX);
            Assert.Equal(800, flipped.Shapes[1].Points()[0].Min(p => p.Point.X), 6); // khung trái sang phải
            DoorSample rotated = DoorSamples.Transformed(elevation, DoorSampleTransform.Rotate);
            Assert.Equal(2100, rotated.Width, 6);
            Assert.Equal(900, rotated.Height, 6);
            Assert.Equal(0, DoorSamples.Bounds(rotated.Shapes).Min.X, 6);

            // Mặt bằng (10/12 — "nút này làm cửa văng ra khỏi tường"): cửa có khuôn trong tường + cánh ra phía mở → lật KHUÔN quanh giữa chính nó, cánh / cung giữ nguyên.
            DoorSample plan = DoorSamples.Normalize(DoorViewKind.Plan, Plan(), new Vector2(0, 0))!;
            DoorSample other = DoorSamples.Transformed(plan, DoorSampleTransform.FlipY);
            Assert.Equal(800, other.Height, 6);
            Assert.Equal(100, other.Depth, 6);
            Assert.Equal(-100, other.Shapes[0].Points()[0].Min(p => p.Point.Y), 6);
            Assert.Equal(0, other.Shapes[0].Points()[0].Max(p => p.Point.Y), 6);
            Assert.Equal(800, other.Shapes[2].Points()[0].Max(p => p.Point.Y), 6); // cánh vẫn ra phía mở
            Assert.Same(plan, DoorSamples.Transformed(plan, DoorSampleTransform.Rotate)); // mặt bằng không xoay
        }

        [Fact]
        public void Plan_Flip_Keeps_The_Door_In_The_Wall()
        {
            // Khuôn có gờ lệch (gờ phía mở) — lật đổi gờ sang phía kia, khuôn vẫn trong tường.
            DoorSample stepped = DoorSamples.FromBlock(DoorViewKind.Plan, new List<DoorSampleShape>
            {
                Rect(0, -100, 50, 0),
                Rect(0, -100, 80, -60),
                Line(50, 0, 50, 800),
            }, 900, 0)!;
            DoorSample flipped = DoorSamples.Transformed(stepped, DoorSampleTransform.FlipY);
            Assert.Equal(-40, flipped.Shapes[1].Points()[0].Min(p => p.Point.Y), 6);
            Assert.Equal(0, flipped.Shapes[1].Points()[0].Max(p => p.Point.Y), 6);
            Assert.Equal(800, flipped.Height, 6);

            // Chỉ có thân trong tường (cửa sổ): lật quanh giữa thân, vẫn trong tường.
            DoorSample window = DoorSamples.FromBlock(DoorViewKind.Plan, new List<DoorSampleShape> { Rect(0, -160, 900, -100), Line(0, -150, 900, -150) }, 900, 0)!;
            DoorSample turned = DoorSamples.Transformed(window, DoorSampleTransform.FlipY);
            Assert.Equal(-110, turned.Shapes[1].Points()[0][0].Point.Y, 6);
            Assert.Equal(160, turned.Depth, 6);

            // Cung cánh nằm trong tường (lần lật cũ / nhận nhầm phía) → lật quanh mặt tường trả cánh ra phía mở.
            DoorSample wrong = DoorSamples.FromBlock(DoorViewKind.Plan, Map(Plan(), p => new Vector2(p.X, -p.Y), true), 900, 0)!;
            DoorSample back = DoorSamples.Transformed(wrong, DoorSampleTransform.FlipY);
            Assert.Equal(800, back.Height, 6);
            Assert.Equal(100, back.Depth, 6);
        }

        [Fact]
        public void Mirror_X_Flips_Points_And_Arc_Direction()
        {
            List<DoorSampleShape> mirrored = DoorSamples.MirrorX(new[] { DoorSampleShape.Curve(new[] { P(100, 0, Quarter), P(0, 100) }, false) }, 900);

            List<BulgePoint> loop = mirrored[0].Points()[0];
            Assert.Equal(800, loop[0].Point.X, 6);
            Assert.Equal(900, loop[1].Point.X, 6);
            Assert.Equal(-Quarter, loop[0].Bulge, 9);
            Assert.Equal(-Quarter, DoorSamples.MirrorY(new[] { DoorSampleShape.Curve(new[] { P(100, 0, Quarter), P(0, 100) }, false) })[0].Points()[0][0].Bulge, 9);
        }

        [Theory]
        [InlineData(DoorDepthPlacement.Open, 220, 100, 0)]
        [InlineData(DoorDepthPlacement.Center, 220, 100, 60)]
        [InlineData(DoorDepthPlacement.Other, 220, 100, 120)]
        [InlineData(DoorDepthPlacement.Other, 110, 150, 0)]
        [InlineData("", 220, 100, 0)]
        public void Depth_Offset_Places_The_Sample_In_The_Wall_Thickness(string placement, double wall, double depth, double expected)
        {
            Assert.Equal(expected, DoorSamples.DepthOffset(placement, wall, depth), 6);
        }

        [Fact]
        public void Hatch_Takes_The_Material_With_The_Same_Pattern_Or_The_Remembered_Choice()
        {
            var materials = new List<MaterialDefinition>
            {
                new MaterialDefinition("glass", "Kính", "K", "AR-SAND", 1),
                new MaterialDefinition("wood", "Gỗ", "G", "WOOD7", 1),
            };
            var sample = new DoorSample
            {
                View = DoorViewKind.Elevation,
                Shapes = new List<DoorSampleShape>
                {
                    DoorSampleShape.Hatch("ar-sand", new[] { new[] { P(0, 0), P(10, 0), P(10, 10) } }),
                    DoorSampleShape.Hatch("ANSI32", new[] { new[] { P(0, 0), P(10, 0), P(10, 10) } }),
                    DoorSampleShape.Hatch("ANSI32", new[] { new[] { P(0, 0), P(5, 0), P(5, 5) } }),
                },
            };

            List<string> unknown = DoorSamples.AssignMaterials(sample, materials);

            Assert.Equal("glass", sample.Shapes[0].Material);
            Assert.Equal(new[] { "ANSI32" }, unknown);
            DoorSamples.SetMaterial(sample, "ansi32", "wood");
            Assert.Empty(DoorSamples.UnknownPatterns(sample));
            Assert.Equal("wood", DoorSamples.MaterialFor("ANSI32", materials, new Dictionary<string, string> { ["ansi32"] = "wood" }));
            Assert.Equal(string.Empty, DoorSamples.MaterialFor("ANSI32", materials, new Dictionary<string, string> { ["ANSI32"] = "missing" }));
        }

        [Fact]
        public void Stretch_Falls_Back_To_Uniform_Scale_When_Bands_Do_Not_Fit()
        {
            Assert.Equal(50, DoorSamples.Stretch(100, 200, 150, 150, 100), 6);
            Assert.Equal(30, DoorSamples.Stretch(30, 900, 50, 50, 800), 6);
            Assert.Equal(780, DoorSamples.Stretch(880, 900, 50, 50, 800), 6);
        }

        [Fact]
        public void Arc_Of_A_Bulge_Has_The_Right_Center_Either_Direction()
        {
            Curve2 ccw = DoorSamples.ArcOf(new Vector2(100, 0), new Vector2(0, 100), Quarter)!;
            Curve2 cw = DoorSamples.ArcOf(new Vector2(0, 100), new Vector2(100, 0), -Quarter)!;

            Assert.True(ccw.Center.IsEqualTo(Vector2.Zero, 1e-6));
            Assert.True(cw.Center.IsEqualTo(Vector2.Zero, 1e-6));
            Assert.Equal(100, ccw.Radius, 6);
            Assert.Null(DoorSamples.ArcOf(Vector2.Zero, new Vector2(10, 0), 0));
        }

        [Fact]
        public void Old_Material_Table_Gets_Glass_Once_And_Not_Again_After_Deleting_It()
        {
            // Người dùng 30/11: thêm vật liệu kính (AR-RROOF xoay 45°) vào mẫu của tool.
            ProjectSettings old = JsonCodec.Deserialize<ProjectSettings>("{\"materials\":[{\"id\":\"brick-fired\",\"name\":\"Tường gạch\",\"code\":\"TG\",\"hatch\":\"ANSI31\",\"hatchScale\":200}]}");
            MaterialDefinition glass = old.FindMaterial(ConstructionMaterials.Glass)!;
            Assert.Equal("AR-RROOF", glass.Hatch);
            Assert.Equal(45, glass.HatchAngle, 6);
            Assert.Equal(Math.PI / 4, glass.HatchAngleRadians, 9);

            old.Materials.RemoveAll(m => m.Id == ConstructionMaterials.Glass);
            ProjectSettings again = JsonCodec.Deserialize<ProjectSettings>(JsonCodec.Serialize(old));
            Assert.Null(again.FindMaterial(ConstructionMaterials.Glass)); // đã xóa → không thêm lại
        }

        private static DoorSample DynamicSample(string view = DoorViewKind.Elevation) => new DoorSample
        {
            View = view,
            Width = 1000,
            Height = 2300,
            Shapes = Elevation(),
            Dynamic = new DoorSampleDynamic
            {
                Block = "CUA_DONG",
                WidthParam = "RONG",
                WidthRate = 1,
                HeightParam = "CAO",
                HeightRate = 2,
                Values = new List<DoorDynamicValue>
                {
                    new DoorDynamicValue("RONG", "900", true),
                    new DoorDynamicValue("CAO", "1100", true),
                    new DoorDynamicValue("Kieu", "Pano", false),
                },
            },
        };

        [Fact]
        public void Dynamic_Values_Move_Width_And_Height_Parameters_By_The_Measured_Rate()
        {
            List<DoorDynamicValue> values = DoorSamples.DynamicValues(DynamicSample(), 800, 2500);

            Assert.Equal("700", values.Single(v => v.Name == "RONG").Value); // 900 + (800 − 1000) / 1
            Assert.Equal("1200", values.Single(v => v.Name == "CAO").Value); // 1100 + (2500 − 2300) / 2
            Assert.Equal("Pano", values.Single(v => v.Name == "Kieu").Value);
        }

        [Fact]
        public void Dynamic_Section_Keeps_Its_Depth_And_Only_Changes_Height()
        {
            List<DoorDynamicValue> values = DoorSamples.DynamicValues(DynamicSample(DoorViewKind.Section), 60, 2300);

            Assert.Equal("900", values.Single(v => v.Name == "RONG").Value);
            Assert.Equal("1100", values.Single(v => v.Name == "CAO").Value);
            Assert.Empty(DoorSamples.DynamicValues(new DoorSample { Width = 900, Height = 2100 }, 900, 2100));
        }

        [Fact]
        public void Transformed_Dynamic_Sample_Flips_The_Scale_And_Rotation_Swaps_Width_And_Height()
        {
            DoorSampleDynamic flipped = DoorSamples.Transformed(DynamicSample(), DoorSampleTransform.FlipX).Dynamic!;
            Assert.Equal(-1, flipped.ScaleX);
            Assert.Equal(1, flipped.ScaleY);

            DoorSampleDynamic upside = DoorSamples.Transformed(DynamicSample(), DoorSampleTransform.FlipY).Dynamic!;
            Assert.Equal(-1, upside.ScaleY);

            DoorSampleDynamic turned = DoorSamples.Transformed(DynamicSample(), DoorSampleTransform.Rotate).Dynamic!;
            Assert.Equal(Math.PI / 2, turned.Rotation, 6);
            Assert.Equal("CAO", turned.WidthParam);
            Assert.Equal(2, turned.WidthRate);
            Assert.Equal("RONG", turned.HeightParam);
            Assert.Equal("CUA_DONG", turned.Block);
        }

        [Fact]
        public void Dynamic_Sample_Survives_Json_And_Plan_Transform_Drops_It()
        {
            var style = new OpeningStyle();
            style.SetSample(DoorViewKind.Elevation, DynamicSample());
            DoorSample copy = JsonCodec.Deserialize<OpeningStyle>(JsonCodec.Serialize(style)).Sample(DoorViewKind.Elevation)!;
            Assert.Equal("CUA_DONG", copy.Dynamic!.Block);
            Assert.Equal(3, copy.Dynamic.Values.Count);
            Assert.True(copy.Dynamic.Values[0].Number);

            Assert.Null(new DoorSample { View = DoorViewKind.Elevation, Width = 900, Height = 2100 }.Dynamic);
            Assert.Null(DoorSamples.Transformed(DynamicSample(DoorViewKind.Plan), DoorSampleTransform.FlipX).Dynamic);
        }

        [Fact]
        public void From_Block_Reads_An_Edited_Elevation_Block_As_The_New_Sample_At_The_Block_Size()
        {
            var shapes = new List<DoorSampleShape> { Rect(0, 0, 900, 2200), Rect(60, 60, 840, 2140), Line(450, 60, 450, 2140) };

            DoorSample sample = DoorSamples.FromBlock(DoorViewKind.Elevation, shapes, 900, 2200)!;

            Assert.Equal(900, sample.Width);
            Assert.Equal(2200, sample.Height);
            Assert.Equal(900, sample.ForWidth);
            Assert.Equal(2200, sample.ForHeight);
            Assert.Contains(450, sample.XCuts!);
            List<DoorSampleShape> wider = DoorSamples.Fit(sample, 1000, 2200);
            Assert.Equal(1000, DoorSamples.Bounds(wider).Max.X, 3);
            Assert.Null(DoorSamples.FromBlock(DoorViewKind.Elevation, new List<DoorSampleShape>(), 900, 2200));
        }

        [Fact]
        public void From_Block_Moves_The_Plan_Wall_Part_Back_By_The_Placement_Shift()
        {
            var shapes = new List<DoorSampleShape>
            {
                Rect(0, -100, 900, -50), // cả cửa đã lùi 30 (giữa tường — 10/12: cánh đi theo khuôn)
                DoorSampleShape.Curve(new[] { P(900, -30), P(0, 870, Quarter) }, false), // cung cánh ra phía mở
            };

            DoorSample sample = DoorSamples.FromBlock(DoorViewKind.Plan, shapes, 900, 0, shift: 30)!;

            Assert.Equal(DoorViewKind.Plan, sample.View);
            Assert.Equal(70, sample.Depth, 6);
            Assert.Equal(900, sample.Height, 6);
            Assert.Equal(0, sample.ForHeight);
            Assert.Equal(-20, sample.Shapes[0].Points()[0].Max(p => p.Point.Y), 6);
        }

        [Fact]
        public void Opening_Style_Keeps_Samples_Through_Json_And_Old_Json_Has_None()
        {
            var style = new OpeningStyle();
            style.SetSample(DoorViewKind.Elevation, DoorSamples.Normalize(DoorViewKind.Elevation, Elevation()));
            style.DepthPlacement = DoorDepthPlacement.Center;

            OpeningStyle back = JsonCodec.Deserialize<OpeningStyle>(JsonCodec.Serialize(style));
            OpeningStyle old = JsonCodec.Deserialize<OpeningStyle>("{\"modelId\":\"\",\"frameWidth\":50}");

            Assert.NotNull(back.Sample(DoorViewKind.Elevation));
            Assert.Equal(900, back.Sample(DoorViewKind.Elevation)!.Width, 6);
            Assert.Equal(DoorDepthPlacement.Center, back.DepthPlacement);
            Assert.True(style.SameDrawing(back));
            Assert.True(style.SameDrawing(style.Clone()));
            Assert.Empty(old.Samples);
            Assert.Equal(DoorDepthPlacement.Open, old.DepthPlacement);
            Assert.False(old.SameDrawing(back));
            string plain = JsonCodec.Serialize(new OpeningStyle());
            Assert.DoesNotContain("samples", plain);
            Assert.DoesNotContain("depthPlacement", plain);
            style.SetSample(DoorViewKind.Elevation, null);
            Assert.Null(style.Sample(DoorViewKind.Elevation));
        }
    }
}
