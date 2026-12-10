using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>
    /// Mẫu cửa quét từ bản vẽ (người dùng 10/12): giữ chữ / ký hiệu của người dùng, khoét hatch kính chỗ đè lên đố / khung.
    /// </summary>
    public class DoorSampleNotesTests
    {
        private static BulgePoint P(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        private static DoorSampleShape Rect(double x0, double y0, double x1, double y1) =>
            DoorSampleShape.Curve(new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) }, true);

        private static DoorSampleShape Line(double x0, double y0, double x1, double y1) => DoorSampleShape.Curve(new[] { P(x0, y0), P(x1, y1) }, false);

        private static DoorSampleShape Glass(double x0, double y0, double x1, double y1) =>
            DoorSampleShape.Hatch("AR-RROOF", new[] { new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) } }, Math.PI / 4, 10);

        /// <summary>Cửa lùa 2000 × 2400 đặt ở (5000, 1000): khung ngoài, đố giữa 100 vẽ bằng HAI NÉT ĐƠN, kính hatch phủ trùm qua đố.</summary>
        private static List<DoorSampleShape> Sliding() => new List<DoorSampleShape>
        {
            Rect(5000, 1000, 7000, 3400),
            Line(5950, 1000, 5950, 3400),
            Line(6050, 1000, 6050, 3400),
            Glass(5000, 1000, 7000, 3400),
        };

        private static double Area(DoorSampleShape hatch) =>
            hatch.Points().Select(l => Polyline2.SignedArea(l.Select(p => p.Point).ToList())).Sum(); // biên ngoài dương, lỗ âm

        [Fact]
        public void Glass_Hatch_Is_Cut_Away_From_A_Mullion_Drawn_With_Two_Lines()
        {
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, Sliding())!;

            DoorSampleShape hatch = Assert.Single(sample.Shapes, s => s.IsHatch);
            Assert.Equal(2, hatch.Points().Count); // hai ô kính hai bên đố
            Assert.Equal((2000 * 2400) - (100 * 2400), Area(hatch), 0);
            foreach (List<BulgePoint> loop in hatch.Points())
            {
                double minX = loop.Min(p => p.Point.X), maxX = loop.Max(p => p.Point.X);
                Assert.True(maxX <= 950 + 0.5 || minX >= 1050 - 0.5, $"ô kính {minX}…{maxX} đè lên đố 950…1050");
            }

            Assert.Equal("AR-RROOF", hatch.Pattern);
            Assert.Equal(Math.PI / 4, hatch.Angle, 6);
            Assert.Equal(2000, sample.Width, 3);
            Assert.Equal(2400, sample.Height, 3);
        }

        [Fact]
        public void Glass_Hatch_Is_Cut_From_Frame_Bands_And_Glazing_Beads()
        {
            var shapes = new List<DoorSampleShape>
            {
                Rect(0, 0, 1000, 2000),
                Rect(60, 60, 940, 1940), // khung 60
                Rect(90, 90, 910, 1910), // nẹp kính 30
                Glass(0, 0, 1000, 2000),
            };

            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;

            DoorSampleShape hatch = Assert.Single(sample.Shapes, s => s.IsHatch);
            Assert.Equal(820 * 1820, Area(hatch), 0); // chỉ còn ô kính trong nẹp
        }

        [Fact]
        public void Hatch_Without_Frame_Lines_Nearby_Or_Solid_Fill_Is_Kept()
        {
            DoorSampleShape arrow = DoorSampleShape.Hatch(DoorSampleShape.SolidPattern, new[] { new[] { P(5960, 2000), P(6040, 2020), P(5960, 2040) } });
            List<DoorSampleShape> shapes = Sliding().Take(1).Concat(new[] { Glass(5200, 1200, 5800, 3200), Line(5950, 1000, 5950, 3400), Line(6050, 1000, 6050, 3400), arrow }).ToList();

            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;

            Assert.Equal(600 * 2000, Area(sample.Shapes.Single(s => s.IsHatch && !s.IsSolidFill)), 0);
            Assert.Equal(3, sample.Shapes.Single(s => s.IsSolidFill).Points()[0].Count); // mũi tên tô đặc nằm trên đố vẫn giữ
            Assert.Equal(new[] { "AR-RROOF" }, DoorSamples.UnknownPatterns(sample)); // tô đặc không hỏi vật liệu
        }

        /// <summary>
        /// Người dùng 10/12 ("xử lý quá nặng, load quá lâu"): khung vẽ 20 nét song song + đố 10 nét — bản đầu trừ mọi CẶP nét (hàng nghìn dải chồng nhau), 10 nét đã mất 78 giây.
        /// Giờ gộp dải thành ít chữ nhật: kết quả như cũ, xong trong tích tắc. Hatch tiết diện khung (hẹp cỡ một dải) giữ nguyên.
        /// </summary>
        [Fact]
        public void Frame_Drawn_With_Many_Parallel_Lines_Clips_Fast_And_Keeps_Profile_Hatch()
        {
            var shapes = new List<DoorSampleShape>();
            for (int k = 0; k < 20; k++)
            {
                shapes.Add(Rect(k * 5, k * 5, 2400 - (k * 5), 2400 - (k * 5))); // khung 0…95
            }

            for (int k = 0; k < 10; k++)
            {
                shapes.Add(Line(1150 + (k * 10), 95, 1150 + (k * 10), 2305)); // đố 1150…1240
            }

            shapes.Add(Glass(0, 0, 2400, 2400));
            shapes.Add(DoorSampleShape.Hatch("ANSI32", new[] { new[] { P(0, 0), P(95, 0), P(95, 2400), P(0, 2400) } }, 0, 5)); // hatch nhôm khung trái

            var watch = System.Diagnostics.Stopwatch.StartNew();
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;
            watch.Stop();

            Assert.True(watch.ElapsedMilliseconds < 3000, $"khoét hatch mất {watch.ElapsedMilliseconds} ms");
            DoorSampleShape glass = sample.Shapes.Single(s => s.Pattern == "AR-RROOF");
            Assert.Equal(2, glass.Points().Count);
            Assert.Equal((2210 - 90) * 2210, Area(glass), 0);
            Assert.Equal(95 * 2400, Area(sample.Shapes.Single(s => s.Pattern == "ANSI32")), 0);
        }

        [Fact]
        public void User_Text_Is_Kept_Without_Changing_The_Door_Size()
        {
            List<DoorSampleShape> shapes = Sliding();
            shapes.Add(DoorSampleShape.Note("FIT", new Vector2(5500, 2200), 100));
            shapes.Add(DoorSampleShape.Note("GHI CHÚ NGOÀI", new Vector2(6000, 600), 100)); // chữ nằm ngoài khung cửa

            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;

            Assert.Equal(2000, sample.Width, 3);
            Assert.Equal(2400, sample.Height, 3);
            DoorSampleShape fit = sample.Shapes.Single(s => s.Text == "FIT");
            Assert.Equal(new Vector2(500, 1200), fit.Points()[0][0].Point);
            Assert.Equal(100, fit.TextHeight, 6);
            Assert.Equal(new Vector2(1000, -400), sample.Shapes.Single(s => s.Text == "GHI CHÚ NGOÀI").Points()[0][0].Point);
        }

        [Fact]
        public void Plan_Sample_Drops_Text()
        {
            var shapes = new List<DoorSampleShape>
            {
                Rect(0, -100, 50, 0),
                Rect(850, -100, 900, 0),
                Line(50, 0, 50, 800),
                DoorSampleShape.Note("D1", new Vector2(450, 400), 100),
            };

            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Plan, shapes, new Vector2(50, 0))!;

            Assert.DoesNotContain(sample.Shapes, s => s.IsText);
        }

        [Fact]
        public void Text_Stretches_Position_Only_And_Survives_Json()
        {
            List<DoorSampleShape> shapes = Sliding();
            shapes.Add(DoorSampleShape.Note("FIT", new Vector2(5500, 2200), 100, 0.3));
            DoorSample sample = JsonCodec.Deserialize<DoorSample>(JsonCodec.Serialize(DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!));

            DoorSampleShape fitted = DoorSamples.Fit(sample, 3000, 2400).Single(s => s.IsText);

            Assert.Equal("FIT", fitted.Text);
            Assert.Equal(100, fitted.TextHeight, 6); // cỡ chữ không giãn theo cửa
            Assert.Equal(0.3, fitted.Angle, 6);
            Assert.True(fitted.Points()[0][0].Point.X > 500 + 100, "chữ dời theo ô kính giãn");
        }

        [Fact]
        public void Flip_Moves_Text_But_Keeps_It_Readable()
        {
            List<DoorSampleShape> shapes = Sliding();
            shapes.Add(DoorSampleShape.Note("FIT", new Vector2(5500, 2200), 100));
            DoorSample sample = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;

            DoorSampleShape flipped = DoorSamples.Transformed(sample, DoorSampleTransform.FlipX).Shapes.Single(s => s.IsText);
            DoorSampleShape rotated = DoorSamples.Transformed(sample, DoorSampleTransform.Rotate).Shapes.Single(s => s.IsText);

            Assert.Equal(1500, flipped.Points()[0][0].Point.X, 3);
            Assert.Equal(0, flipped.Angle, 6);
            Assert.Equal(Math.PI / 2, rotated.Angle, 6);
        }

        [Fact]
        public void Door_Block_Carries_Text_And_Content_Hash_Changes_Only_With_Text()
        {
            DoorSample plain = DoorSamples.Normalize(DoorViewKind.Elevation, Sliding())!;
            List<DoorSampleShape> shapes = Sliding();
            shapes.Add(DoorSampleShape.Note("FIT", new Vector2(5500, 2200), 100));
            DoorSample noted = DoorSamples.Normalize(DoorViewKind.Elevation, shapes)!;

            DeployDoorBlock a = RoomDeployRules.SampleDoorBlock("S1", DoorViewKind.Elevation, plain, 2000, 2400, Vector2.Zero, default);
            DeployDoorBlock b = RoomDeployRules.SampleDoorBlock("S1", DoorViewKind.Elevation, noted, 2000, 2400, Vector2.Zero, default);

            Assert.Empty(a.Texts);
            DeployDoorText text = Assert.Single(b.Texts);
            Assert.Equal("FIT", text.Text);
            Assert.Equal(new Vector2(500, 1200), text.Center);
            Assert.NotEqual(SectionBlockRules.DoorContentHash(a), SectionBlockRules.DoorContentHash(b));
        }

        [Fact]
        public void Mirror_About_Y_Twice_Gives_The_Same_Shapes()
        {
            List<DoorSampleShape> shapes = Sliding();
            shapes.Add(DoorSampleShape.Note("FIT", new Vector2(5500, 2200), 100));

            List<DoorSampleShape> once = DoorSamples.MirrorAboutY(shapes);
            List<DoorSampleShape> twice = DoorSamples.MirrorAboutY(once);

            Assert.Equal(-5500, once.Single(s => s.IsText).Points()[0][0].Point.X, 6);
            Assert.Equal(0, once.Single(s => s.IsText).Angle, 6); // chữ không lật
            Assert.Equal(Math.PI - (Math.PI / 4), once.Single(s => s.IsHatch).Angle, 6);
            for (int i = 0; i < shapes.Count; i++)
            {
                Assert.Equal(shapes[i].Loops, twice[i].Loops);
                Assert.Equal(shapes[i].Angle, twice[i].Angle, 6);
            }
        }
    }
}
