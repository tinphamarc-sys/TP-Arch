using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Bóng tên trục đi theo đầu trục nhưng giữ chỗ người dùng đã dời / xoay / phóng (AGENTS mục 29, 37).</summary>
    public class GridBubblePoseTests
    {
        private const double Deg = GridTestData.Deg;

        private static void Near(Vector2 expected, Vector2 actual, double tolerance = 1e-6) =>
            Assert.True(expected.DistanceTo(actual) <= tolerance, $"{expected.X:0.###},{expected.Y:0.###} ≠ {actual.X:0.###},{actual.Y:0.###}");

        private static LaidOutAxis Axis(string name, double radius = 500) =>
            new PlacedGrid(GridTestData.Rectangle(), 0, 0, 0).Layout(radius).Axis(GridTestData.Id(GridTestData.Rectangle(), name))!;

        [Fact]
        public void An_Untouched_Bubble_Goes_Exactly_Where_The_Grid_Puts_It()
        {
            var before = new GridBubblePose(new Vector2(0, 11000), 0, 100, 90 * Deg);
            var after = new GridBubblePose(new Vector2(700, 12500), 30 * Deg, 50, 120 * Deg);
            Assert.True(before.Follow(before, after).Same(after));
        }

        [Fact]
        public void A_Moved_Bubble_Keeps_Its_Offset_From_The_Axis_End()
        {
            var laid = new GridBubblePose(new Vector2(0, 11000), 0, 100, 90 * Deg);
            var moved = new GridBubblePose(new Vector2(800, 11300), 15 * Deg, 100, 90 * Deg); // người dùng dời sang phải 800, lên 300, xoay chữ 15°

            GridBubblePose shifted = moved.Follow(laid, new GridBubblePose(new Vector2(3600, 11000), 0, 100, 90 * Deg)); // trục dời 3600
            Near(new Vector2(4400, 11300), shifted.Center);
            Assert.Equal(15 * Deg, shifted.Rotation, 9);

            GridBubblePose turned = moved.Follow(laid, new GridBubblePose(new Vector2(-11000, 0), 0, 100, 180 * Deg)); // cả lưới xoay 90°
            Near(new Vector2(-11300, 800), turned.Center);

            GridBubblePose scaled = moved.Follow(laid, new GridBubblePose(new Vector2(0, 10750), 0, 50, 90 * Deg)); // tỷ lệ 1/100 → 1/50
            Near(new Vector2(400, 10900), scaled.Center);
            Assert.Equal(50, scaled.Scale, 6);
        }

        [Fact]
        public void A_Moved_Bubble_Stays_Put_When_The_Grid_Stops_Pushing_Bubbles_Out()
        {
            // Lưới khít: tool đẩy bóng ra 1500 (đầu trục ở y = 10500). Người dùng kéo bóng sang phải 700. Sau đó lưới giãn ra: bóng thôi bị đẩy, chỗ tool đặt về sát đầu trục.
            var pushed = new GridBubblePose(new Vector2(0, 12000), 0, 100, 90 * Deg, 1500);
            var near = new GridBubblePose(new Vector2(0, 11000), 0, 100, 90 * Deg);
            Near(new Vector2(0, 10500), pushed.Tip);
            Near(new Vector2(0, 10500), near.Tip);

            var moved = new GridBubblePose(new Vector2(700, 12000), 0, 100, 90 * Deg);
            Near(new Vector2(700, 12000), moved.Follow(pushed, near).Center); // không bị kéo theo xuống
            Near(near.Center, pushed.Follow(pushed, near).Center); // chưa ai dời: về sát đầu trục
            Near(new Vector2(700 + 4200, 12000), moved.Follow(pushed, new GridBubblePose(new Vector2(4200, 11000), 0, 100, 90 * Deg)).Center); // trục dời 4200

            GridBubblePose turnedOnly = new GridBubblePose(pushed.Center, 20 * Deg, 100, 90 * Deg).Follow(pushed, near); // chỉ xoay chữ: chỗ vẫn do tool đặt
            Near(near.Center, turnedOnly.Center);
            Assert.Equal(20 * Deg, turnedOnly.Rotation, 9);
        }

        [Fact]
        public void The_Grid_Pose_Knows_How_Far_A_Pushed_Bubble_Is()
        {
            var system = new GridSystem();
            GridTestData.Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 600.0 }, "1", "2");
            LaidOutAxis two = new PlacedGrid(system, 0, 0, 0).Layout(500).Axes[1];
            GridBubblePose end = GridBubblePose.Of(two, 1, 100);
            Assert.True(end.Away > 900);
            Near(two.Curve.End, end.Tip);
            Assert.Equal(end.Away, GridBubblePose.Unpack(end.Pack())!.Value.Away, 6);
            Assert.Equal(end.Away * 1.5, end.Through(new PlanarMap(new Vector2(0, 0), new Vector2(0, 0), 0, 1.5)).Away, 6);
            Assert.Equal(500, GridBubblePose.Unpack(new List<double> { 0, 0, 0, 100, 0 })!.Value.Away, 6); // dữ liệu ghi trước đây
        }

        private static LaidOutAxis Tight(string name)
        {
            var system = new GridSystem();
            GridTestData.Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 600.0, 4200 }, "1", "2", "3");
            GridTestData.Parallel(system, "h", GridAnchor.AtPoint(0, 0), 0, GridGroup.LeftSide, new[] { 5000.0, 5000 }, "A", "B", "C");
            return new PlacedGrid(system, 0, 0, 0).Layout(500).Axes.Single(a => a.Name == name);
        }

        [Fact]
        public void The_Leader_Is_The_Same_As_The_Layout_Draws()
        {
            LaidOutAxis two = Tight("2");
            Assert.Equal(2, two.Leaders.Count);
            for (int i = 0; i < 2; i++)
            {
                Segment2 leader = GridBubblePose.Of(two, i, 100).Leader!.Value;
                Near(two.Leaders[i].Start, leader.Start);
                Near(two.Leaders[i].End, leader.End);
            }

            Assert.Null(GridBubblePose.Of(Tight("1"), 0, 100).Leader); // bóng sát đầu trục
            Assert.Null(new GridBubblePose(new Vector2(0, 0), 0, 100, 0).Leader);
        }

        [Fact]
        public void A_Hand_Drawn_Tight_Axis_Keeps_Its_Bubble_Pushed_Out()
        {
            LaidOutAxis two = Tight("2");
            Vector2 top = two.Curve.End;
            var bent = new List<BulgePoint> { new BulgePoint(two.Curve.Start, 0), new BulgePoint(top - new Vector2(0, 3000), 0), new BulgePoint(top + new Vector2(3000, 0), 0) };
            GridBubblePose laid = GridBubblePose.Of(two, 1, 100), now = GridBubblePose.Of(two, 1, 100, bent, false, false);
            Assert.True(laid.Away > 900);
            Assert.Equal(laid.Away, now.Away, 6);
            Near(top + new Vector2(3000, 0), now.Leader!.Value.Start);
            Near(now.Tip + (Angles.Direction(45 * Deg) * (laid.Away - 500)), now.Leader!.Value.End);

            GridBubblePose far = now.Pushed(3000); // lần trước bị đẩy xa hơn: vẫn cách đầu nét chừng đó
            Near(now.Tip, far.Tip);
            Near(now.Tip + (Angles.Direction(45 * Deg) * 3000), far.Center);
            Assert.Equal(now.Away, now.Pushed(200).Away, 9);
        }

        [Fact]
        public void The_Move_Between_Two_Places_Carries_Anything_Hanging_On_The_Axis_End()
        {
            var before = new GridBubblePose(new Vector2(0, 12000), 0, 100, 90 * Deg, 1500);
            PlanarMap move = before.To(new GridBubblePose(new Vector2(-12000, 0), 0, 50, 180 * Deg, 500)); // xoay 90° quanh gốc, tỷ lệ 1/100 → 1/50, lưới thôi đẩy bóng
            Near(new Vector2(-11500, 0), move.Apply(new Vector2(0, 10500))); // đầu trục
            Near(new Vector2(-12000, 100), move.Apply(new Vector2(200, 11500))); // lệch ngang 200, ra ngoài 1000 → một nửa
            Assert.True(before.To(before).IsIdentity(1e-9));
        }

        [Fact]
        public void A_Bubble_Goes_Through_The_Same_Move_As_The_Whole_Grid()
        {
            var pose = new GridBubblePose(new Vector2(0, 11000), 10 * Deg, 100, 90 * Deg);

            GridBubblePose turned = pose.Through(new PlanarMap(new Vector2(0, 0), new Vector2(500, 0), 90 * Deg, 1.5)); // xoay 90°, phóng 1,5, dời 500
            Near(new Vector2(500 - 16500, 0), turned.Center);
            Assert.Equal(100 * Deg, turned.Rotation, 9);
            Assert.Equal(150, turned.Scale, 9);
            Assert.Equal(180 * Deg, turned.Outward, 9);
        }

        [Theory]
        [InlineData(180, 0, 0)] // lật qua trục đứng: chữ thẳng vẫn thẳng, không ngược gương
        [InlineData(180, 10, -10)]
        [InlineData(0, 10, -10)] // lật qua trục ngang
        [InlineData(90, 0, 90)] // lật qua đường chéo: chữ đọc từ dưới lên
        [InlineData(210, 0, 30)]
        public void Mirroring_The_Whole_Grid_Keeps_Names_Readable(double turnDeg, double beforeDeg, double afterDeg)
        {
            var map = new PlanarMap(new Vector2(0, 0), new Vector2(0, 0), turnDeg * Deg, 1, true);
            var pose = new GridBubblePose(new Vector2(3000, 11000), beforeDeg * Deg, 100, 90 * Deg);
            GridBubblePose mirrored = pose.Through(map);
            Near(map.Apply(pose.Center), mirrored.Center);
            Assert.Equal(afterDeg * Deg, mirrored.Rotation, 9);
            Assert.Equal(100, mirrored.Scale, 9);
            Near(Angles.Direction((turnDeg - 90) * Deg), Angles.Direction(mirrored.Outward)); // hướng ra ngoài lật theo
        }

        [Fact]
        public void The_Grid_Pose_Sits_Outside_Each_End()
        {
            LaidOutAxis two = Axis("2");
            GridBubblePose start = GridBubblePose.Of(two, 0, 100), end = GridBubblePose.Of(two, 1, 100);
            Near(new Vector2(3600, -2000), start.Center);
            Near(new Vector2(3600, 11000), end.Center);
            Assert.Equal(-1, Math.Sin(start.Outward), 9);
            Assert.Equal(1, Math.Sin(end.Outward), 9);
            Assert.Equal(0, start.Rotation, 9);
        }

        [Fact]
        public void A_Hand_Drawn_Line_Carries_Its_Bubbles_At_Its_Real_Ends()
        {
            LaidOutAxis two = Axis("2");
            var bent = new List<BulgePoint>
            {
                new BulgePoint(new Vector2(3600, -1500), 0), new BulgePoint(new Vector2(3600, 6000), 0), new BulgePoint(new Vector2(5600, 8000), 0),
            };
            Near(new Vector2(3600, -2000), GridBubblePose.Of(two, 0, 100, bent, false, false).Center); // đầu còn đúng chỗ
            GridBubblePose end = GridBubblePose.Of(two, 1, 100, bent, false, false);
            Near(new Vector2(5600, 8000) + (Angles.Direction(45 * Deg) * 500), end.Center, 1e-6);
            Assert.Equal(45 * Deg, end.Outward, 9);

            bent.Reverse();
            Near(end.Center, GridBubblePose.Of(two, 1, 100, bent, false, true).Center); // nét ghi ngược chiều
            Near(new Vector2(3600, 11000), GridBubblePose.Of(two, 1, 100, bent, true, false).Center); // nét khép kín → theo lưới
        }

        [Fact]
        public void A_Line_Cut_In_The_Middle_Leaves_The_Bubble_At_The_Axis_End()
        {
            LaidOutAxis two = Axis("2");
            var rest = new List<BulgePoint> { new BulgePoint(new Vector2(3600, -1500), 0), new BulgePoint(new Vector2(3600, 4000), 0) };
            Near(new Vector2(3600, 11000), GridBubblePose.Of(two, 1, 100, rest, false, false).Center);
        }

        [Theory]
        [InlineData(1.0, -90, 90)] // nửa vòng ngược kim: ra khỏi A đi xuống, tới B đi lên
        [InlineData(-1.0, 90, -90)]
        [InlineData(0.0, 0, 0)]
        public void Arc_Ends_Point_Along_The_Tangent(double bulge, double startDeg, double endDeg)
        {
            var arc = new List<BulgePoint> { new BulgePoint(new Vector2(0, 0), bulge), new BulgePoint(new Vector2(4000, 0), 0) };
            Vector2 start = Angles.Direction(startDeg * Deg) * -1, end = Angles.Direction(endDeg * Deg);
            Near(start * 500, GridBubblePose.AtEnd(arc, false, 100).Center, 1e-6);
            Near(new Vector2(4000, 0) + (end * 500), GridBubblePose.AtEnd(arc, true, 100).Center, 1e-6);
        }

        [Fact]
        public void Pack_Round_Trips_And_Bad_Data_Reads_As_Nothing()
        {
            var pose = new GridBubblePose(new Vector2(123.456789, -987.654321), 0.3, 75, 2.5);
            Assert.True(GridBubblePose.Unpack(pose.Pack())!.Value.Same(pose, 1e-5));
            Assert.Null(GridBubblePose.Unpack(null));
            Assert.Null(GridBubblePose.Unpack(new List<double> { 1, 2, 3 }));
            Assert.Null(GridBubblePose.Unpack(new List<double> { 1, 2, 3, 0, 5 }));
            Assert.Throws<ArgumentException>(() => GridBubblePose.AtEnd(new List<BulgePoint>(), true, 100));
            Assert.Throws<ArgumentNullException>(() => GridBubblePose.Of(null!, 0, 100));
        }

        [Fact]
        public void Same_Sees_Moves_Turns_And_Sizes()
        {
            var pose = new GridBubblePose(new Vector2(0, 0), 0, 100, 0);
            Assert.True(pose.Same(new GridBubblePose(new Vector2(0.4, 0), 0, 100, 1), 0.5));
            Assert.False(pose.Same(new GridBubblePose(new Vector2(0.6, 0), 0, 100, 0), 0.5));
            Assert.False(pose.Same(new GridBubblePose(new Vector2(0, 0), 1 * Deg, 100, 0), 0.5));
            Assert.False(pose.Same(new GridBubblePose(new Vector2(0, 0), 0, 101, 0), 0.5));
            Assert.True(pose.Same(new GridBubblePose(new Vector2(0, 0), 2 * Math.PI, 100, 0), 0.5));
        }
    }
}
