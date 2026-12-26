using System;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    /// <summary>Nắn điểm rê tự do: chỉ trong tầm tay lệch vài điểm ảnh.</summary>
    public class SectionSteeringTests
    {
        private const double Pixel = 10; // 6 điểm ảnh = 60 mm
        private static readonly SectionDrawOptions Options = new SectionDrawOptions { DefaultHeight = 3600 };
        private static readonly Vector2[] None = Array.Empty<Vector2>();

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static SectionPart Wall(double width) => new SectionPart { Kind = SolidKinds.Wall, Width = width };

        private static SectionScene TwoFloors()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 10000, -120, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 10000, 3480, 3600), true, SolidKinds.Slab);
            return scene;
        }

        private static SectionSteer Steer(SectionPart part, SectionScene scene, double x, double y, params Vector2[] clicks) =>
            SectionSteering.Steer(part, Options, clicks, P(x, y), scene, Pixel);

        [Theory]
        [InlineData(0.2, 1)]
        [InlineData(1, 1)]
        [InlineData(4, 5)]
        [InlineData(8, 10)]
        [InlineData(21.6, 50)]
        [InlineData(2000, 500)]
        public void TheStep_FollowsTheZoom(double pixel, double step) => Assert.Equal(step, SectionSteering.StepFor(pixel));

        [Theory]
        [InlineData(8004, 30, 8000, 0)] // lệch tay: ngang, dài ra số tròn
        [InlineData(-7996, -30, -8000, 0)]
        [InlineData(20, 1503, 0, 1500)] // giật cấp đứng
        [InlineData(8000, 200, 8000, 200)] // dốc thật giữ dốc
        [InlineData(8000, 0, 8000, 0)]
        public void Slab_NearlyLevel_BecomesLevel(double x, double y, double toX, double toY)
        {
            Vector2 at = Steer(new SectionPart { Kind = SolidKinds.Slab, Width = 120 }, new SectionScene(), x, y, P(0, 0)).At;
            Assert.InRange(at.DistanceTo(P(toX, toY)), 0, toY == 200 ? 5 : 1e-6);
            Assert.True(Math.Abs(Math.Atan2(at.Y, at.X) - Math.Atan2(toY, toX)) < 1e-9);
        }

        [Fact]
        public void TheFirstClick_IsNotTouched()
        {
            Assert.Equal(P(13, 27), Steer(new SectionPart { Kind = SolidKinds.Slab, Width = 120 }, TwoFloors(), 13, 27).At);
        }

        [Fact]
        public void TypedLengths_FollowWhatIsShown_AndTypedPointsStayPut()
        {
            Vector2 way = P(8000, 105).Normalized();
            Assert.True(SectionSteering.TypedLength(P(100, 50), P(100, 50) + (way * 5000), P(3000, 50)).IsEqualTo(P(5100, 50), 1e-6)); // gõ 5000, hình rê đang ngang
            Assert.Equal(P(8000, 30), SectionSteering.TypedLength(P(0, 0), P(8000, 30), P(3000, 0))); // gõ toạ độ
            double slope = 0.2 * Math.PI / 180;
            Vector2 polar = P(5000 * Math.Cos(slope), 5000 * Math.Sin(slope));
            Assert.Equal(polar, SectionSteering.TypedLength(P(0, 0), polar, P(3000, 0))); // gõ 5000<0.2
            Assert.Equal(P(0, 5000), SectionSteering.TypedLength(P(0, 0), P(0, 5000), P(3000, 0)));
        }

        [Theory]
        [InlineData(2960, 2950)] // tim gần mép trái dầm nhất: mép tường trùng mép dầm (2900)
        [InlineData(3010, 3000)] // trùng tim dầm
        [InlineData(3075, 3050)] // mép phải
        public void Wall_LinesUpWithTheBeamAbove(double x, double middle)
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(2900, 3100, 3100, 3480), true, SolidKinds.Beam);
            SectionSteer steer = Steer(Wall(100), scene, x, 1500);
            Assert.Equal(middle, steer.At.X, 6);
            Assert.NotNull(steer.Guide);
            Assert.Equal(0, steer.Guide!.Value.Start.Y, 6);
            Assert.Equal(3480, steer.Guide.Value.End.Y, 6);
        }

        [Fact]
        public void Wall_CentresOnAnAxisLine()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(new[] { P(5000, -2000), P(5000, 8000) }, false);
            Assert.Equal(5000, Steer(Wall(200), scene, 5040, 1500).At.X, 6);
        }

        [Fact]
        public void Wall_IgnoresDrawingsFarAboveOrBelow()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(2900, 3100, 20000, 20400), true, SolidKinds.Beam);
            SectionSteer steer = Steer(Wall(100), scene, 2960, 1500);
            Assert.Equal(2960, steer.At.X, 6);
            Assert.Null(steer.Guide);
        }

        [Fact]
        public void GapsComeOutRound_AndTheMiddleIsFound()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(0, 200, 0, 3480), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(5200, 5400, 0, 3480), true, SolidKinds.Wall);
            Assert.Equal(1750, Steer(Wall(100), scene, 1753, 1500).At.X, 6); // cách trái 1500
            Assert.Equal(4150, Steer(Wall(100), scene, 4146, 1500).At.X, 6); // cách phải 1000
            Assert.Equal(2700, Steer(Wall(100), scene, 2672, 1500).At.X, 6); // giữa hai tường
        }

        [Fact]
        public void RunEnds_TouchTheColumnFace_OrComeOutRound()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(6000, 6300, 0, 3480), true, SolidKinds.Column);
            var beam = new SectionPart { Kind = SolidKinds.Beam, Width = 200, Height = 400, Along = true, View = DrawViews.Elevation };
            Assert.Equal(6300, Steer(beam, scene, 6320, 3000).At.X, 6);
            Assert.Equal(8300, Steer(beam, scene, 8297, 3000, P(6300, 3000)).At.X, 6);
            Assert.Equal(P(8297, 3000), Steer(beam, scene, 8297, 3000).At); // điểm đầu ở chỗ trống: không nắn
        }

        [Fact]
        public void NothingAround_LeavesTheCursorAlone()
        {
            Assert.Equal(P(123, 456), Steer(Wall(100), new SectionScene(), 123, 456).At);
        }
    }
}
