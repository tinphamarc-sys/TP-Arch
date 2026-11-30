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
