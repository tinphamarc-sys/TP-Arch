using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Đặt cửa kiểu Revit: nách tường, hút giữa, làm tròn, hướng cửa (spec opening.md).</summary>
    public class OpeningPlacementTests
    {
        private static Wall LWall()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            return template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000) }, false, NewSettings());
        }

        private static WallPathFrame FrameOf(Wall wall) => new WallPathFrame(wall.Points, wall.Closed);

        [Fact]
        public void Segment_Limits_Stop_At_Inner_Corner()
        {
            IReadOnlyList<(double Lo, double Hi)> limits = WallGeometry.SegmentLimits(LWall());

            Assert.Equal(0, limits[0].Lo, 6);       // đầu tường hở
            Assert.Equal(3900, limits[0].Hi, 6);    // nách trong của góc L (tim dày 200)
            Assert.Equal(100, limits[1].Lo, 6);
            Assert.Equal(3000, limits[1].Hi, 6);
        }

        [Fact]
        public void Solve_Clamps_Inside_Free_Span()
        {
            Wall wall = LWall();
            OpeningSpot spot = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), P(3800, 50), 900, 0, 0);

            Assert.True(spot.Valid);
            Assert.Equal(3900, spot.End, 6);
            Assert.Equal(0, spot.EndClearance, 6);
            Assert.True(spot.CursorOnLeft);
        }

        [Fact]
        public void Solve_Snaps_To_Middle_Of_Span()
        {
            Wall wall = LWall();
            OpeningSpot spot = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), P(1990, -80), 900, 10, 100);

            Assert.True(spot.Centered);
            Assert.Equal(1950, spot.Center, 6);     // giữa [0, 3900]
            Assert.Equal(spot.StartClearance, spot.EndClearance, 6);
            Assert.False(spot.CursorOnLeft);
        }

        [Fact]
        public void Solve_Rounds_Clearance_To_Step()
        {
            Wall wall = LWall();
            OpeningSpot spot = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), P(1013, 0), 900, 50, 0);

            Assert.Equal(550, spot.StartClearance, 6); // 1013 − 450 = 563 → 550
        }

        [Fact]
        public void Solve_Rounds_Clearance_To_Nearer_Jamb()
        {
            // Gần nách cuối (3900): 3900 − (3277 + 450) = 173 → 200 (không làm tròn theo nách đầu cho ra 170 phía cuối).
            Wall wall = LWall();
            OpeningSpot spot = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), P(3277, 0), 900, 100, 0);

            Assert.Equal(200, spot.EndClearance, 6);
            Assert.Equal(3250, spot.Center, 6);
        }

        [Fact]
        public void Solve_Uses_Other_Openings_And_Crossings_As_Obstacles()
        {
            Wall wall = LWall();
            wall.Openings.Add(new OpeningTemplate { Width = 800 }.CreateOpening(1000, OpeningHinge.Start, OpeningSwing.Left));

            OpeningSpot spot = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, new[] { 3000.0 }, P(2000, 0), 900, 0, 0);

            Assert.Equal(1400, spot.Lower, 6);      // mép cửa có sẵn
            Assert.Equal(3000, spot.Upper, 6);      // tường khác cắt qua
        }

        [Theory]
        [InlineData(500, 1400, 1700, 1350)]    // gần nách đầu (500) → mép đầu đứng yên, nở về phía cuối
        [InlineData(2500, 3400, 1700, 2550)]  // gần nách cuối (500) → mép cuối đứng yên
        [InlineData(1500, 2400, 1700, 1950)]  // đang giữa (EQ 1500 / 1500) → giữ giữa
        public void Resize_Keeps_Clearance_To_Nearest_Jamb(double start, double end, double newWidth, double expectedCenter)
        {
            double center = OpeningPlacementSolver.ResizeCenter(start, end, 0, 3900, newWidth);

            Assert.Equal(expectedCenter, center, 6);
        }

        [Fact]
        public void Resize_Shifts_When_Far_Side_Too_Short()
        {
            // Cách nách đầu 100, nở 900 → 3850: giữ mép đầu thì lố 50 → dịch lùi vừa khít nách cuối.
            double center = OpeningPlacementSolver.ResizeCenter(100, 1000, 0, 3900, 3850);

            Assert.Equal(1975, center, 6);
        }

        [Fact]
        public void Gap_Ignores_Lifted_Opening_And_Finds_Neighbours()
        {
            Wall wall = LWall();
            WallOpening a = new OpeningTemplate { Width = 800 }.CreateOpening(1000, OpeningHinge.Start, OpeningSwing.Left);
            WallOpening b = new OpeningTemplate { Width = 800 }.CreateOpening(2500, OpeningHinge.Start, OpeningSwing.Left);
            wall.Openings.Add(a);
            wall.Openings.Add(b);

            bool found = OpeningPlacementSolver.TryGap(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings.Where(o => o != b), Array.Empty<double>(), 2500,
                out int segment, out double lower, out double upper, out WallOpening? blocking);

            Assert.True(found);
            Assert.Null(blocking);
            Assert.Equal(0, segment);
            Assert.Equal(1400, lower, 6);
            Assert.Equal(3900, upper, 6);
        }

        [Theory]
        [InlineData(true, OpeningSwing.Left, true)]
        [InlineData(false, OpeningSwing.Left, false)]
        [InlineData(false, OpeningSwing.Right, true)]
        public void Open_Toward_Cursor_Matches_Existing_Swing(bool cursorLeft, string swing, bool expected)
        {
            WallOpening opening = new OpeningTemplate().CreateOpening(1000, OpeningHinge.Start, swing);

            Assert.Equal(expected, OpeningOrientation.OpenTowardCursor(opening, cursorLeft));
            (string s, _) = OpeningOrientation.ToModel(cursorLeft, expected, true);
            Assert.Equal(swing, s);
        }

        [Fact]
        public void Solve_Reports_Too_Small_Span()
        {
            Wall wall = LWall();
            OpeningSpot spot = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, new[] { 500.0, 1200.0 }, P(800, 0), 900, 0, 0);

            Assert.False(spot.Valid);
            Assert.NotEmpty(spot.Reason);
        }

        [Fact]
        public void Exact_Clearance_From_Start_Side()
        {
            Wall wall = LWall();
            OpeningSpot reference = OpeningPlacementSolver.Solve(
                FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), P(2000, 0), 900, 0, 0);

            OpeningSpot? exact = OpeningPlacementSolver.AtClearance(reference, 250, 900);
            Assert.NotNull(exact);
            Assert.Equal(700, exact!.Center, 6);
            Assert.Null(OpeningPlacementSolver.AtClearance(reference, 3500, 900));
        }

        [Theory]
        [InlineData(true, true, true, OpeningSwing.Left, OpeningHinge.End)]
        [InlineData(true, true, false, OpeningSwing.Left, OpeningHinge.Start)]
        [InlineData(true, false, true, OpeningSwing.Right, OpeningHinge.Start)]
        [InlineData(false, true, true, OpeningSwing.Right, OpeningHinge.Start)]
        public void Orientation_Maps_Viewer_Terms_To_Model(bool cursorLeft, bool toward, bool hingeLeft, string swing, string hinge)
        {
            (string s, string h) = OpeningOrientation.ToModel(cursorLeft, toward, hingeLeft);
            Assert.Equal(swing, s);
            Assert.Equal(hinge, h);

            var opening = new WallOpening { Swing = s, Hinge = h };
            Assert.Equal(hingeLeft, OpeningOrientation.HingeOnViewerLeft(opening));
        }

        private static OpeningSpot Snap(double x, OpeningSnapOptions options)
        {
            Wall wall = LWall();
            return OpeningPlacementSolver.Solve(FrameOf(wall), WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), P(x, 0), 900, options);
        }

        [Fact]
        public void Nach_Offset_Snaps_Edge_To_100_Before_Step()
        {
            // Mép cách nách đầu 130 (trong bán kính 50 của 100) → 100, dù bước 50 sẽ cho 150.
            OpeningSpot spot = Snap(580, new OpeningSnapOptions { Step = 50, NachOffset = 100 });

            Assert.True(spot.NachSnapped);
            Assert.Equal(100, spot.StartClearance, 6);
            Assert.True(spot.NearStart);
        }

        [Fact]
        public void Nach_Offset_Works_On_Far_Jamb()
        {
            OpeningSpot spot = Snap(3330, new OpeningSnapOptions { NachOffset = 100 });

            Assert.True(spot.NachSnapped);
            Assert.Equal(100, spot.EndClearance, 6);
            Assert.False(spot.NearStart);
        }

        [Fact]
        public void Nach_Offset_Outside_Magnet_Falls_Back_To_Step()
        {
            OpeningSpot spot = Snap(700, new OpeningSnapOptions { Step = 50, NachOffset = 100 });

            Assert.False(spot.NachSnapped);
            Assert.Equal(250, spot.StartClearance, 6);
        }

        [Fact]
        public void Nach_Offset_Zero_Is_Off()
        {
            OpeningSpot spot = Snap(580, new OpeningSnapOptions { Step = 10, NachOffset = 0 });

            Assert.False(spot.NachSnapped);
            Assert.Equal(130, spot.StartClearance, 6);
        }

        [Fact]
        public void Align_Station_Wins_Over_Nach_And_Step()
        {
            OpeningSpot spot = Snap(590, new OpeningSnapOptions { Step = 50, NachOffset = 100, AlignStations = new[] { 3000.0, 560.0 } });

            Assert.Equal(1, spot.Aligned);
            Assert.Equal(560, spot.Center, 6);
            Assert.False(spot.NachSnapped);
        }

        [Fact]
        public void Center_Wins_Over_Align()
        {
            OpeningSpot spot = Snap(1960, new OpeningSnapOptions { CenterMagnet = 100, AlignStations = new[] { 1900.0 } });

            Assert.True(spot.Centered);
            Assert.Equal(-1, spot.Aligned);
            Assert.Equal(1950, spot.Center, 6);
        }

        [Fact]
        public void Align_Station_That_Does_Not_Fit_Is_Ignored()
        {
            // Tâm 3800 với cửa 900 vượt nách 3900 → bỏ, kẹp như thường.
            OpeningSpot spot = Snap(3760, new OpeningSnapOptions { AlignStations = new[] { 3800.0 } });

            Assert.Equal(-1, spot.Aligned);
            Assert.Equal(3900, spot.End, 6);
        }

        [Fact]
        public void Align_Stations_Project_Parallel_Doors_Only()
        {
            WallPathFrame frame = FrameOf(LWall());
            var doors = new[]
            {
                (P(2000, 3000), P(1, 0)),   // song song đoạn 0
                (P(500, 100), P(0, 1)),     // vuông góc → bỏ
                (P(1200, -900), P(-1, 0)),  // song song ngược chiều
            };

            var sources = new List<int>();
            List<double> first = OpeningPlacementSolver.AlignStations(frame, 0, doors, sources);
            List<double> second = OpeningPlacementSolver.AlignStations(frame, 1, new[] { (P(3000, 1200), P(0, -1)) });

            Assert.Equal(new[] { 2000.0, 1200.0 }, first);
            Assert.Equal(new[] { 0, 2 }, sources);
            Assert.Single(second);
            Assert.Equal(frame.SegmentStart(1) + 1200, second[0], 6);
        }

        [Fact]
        public void Near_Hinge_Follows_Closer_Jamb_And_Flips()
        {
            OpeningSpot nearStart = Snap(600, new OpeningSnapOptions());
            OpeningSpot nearEnd = Snap(3300, new OpeningSnapOptions());

            Assert.Equal("start", OpeningPlacementSolver.NearHinge(nearStart, false));
            Assert.Equal("end", OpeningPlacementSolver.NearHinge(nearStart, true));
            Assert.Equal("end", OpeningPlacementSolver.NearHinge(nearEnd, false));
        }

        [Fact]
        public void Door4_Draws_Four_Leaves()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center, 3600);
            WallOpening door = new OpeningTemplate { Width = 2400, Symbol = DoorSymbol.Door4 }
                .CreateOpening(2250, OpeningHinge.Start, OpeningSwing.Left);
            wall.Openings.Add(door);

            OpeningSymbol symbol = WallGeometry.Compute(wall, _ => DoorSymbol.Door1).Symbols.Single();

            Assert.Equal(DoorSymbol.Door4, symbol.Symbol);
            Assert.Equal(4, symbol.Arcs.Count);
            Assert.All(symbol.Arcs, a => Assert.Equal(600, a.Radius, 6));
        }
    }
}
