using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class TempDimTests
    {
        private static Wall Line(double x0, double y0, double x1, double y1, double thickness = 200) =>
            new WallTemplate { Thickness = thickness, Justification = WallJustification.Center }
                .CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());

        [Fact]
        public void WallDims_Nearest_Parallel_Each_Side()
        {
            Wall selected = Line(0, 3000, 6000, 3000);
            var others = new List<Wall>
            {
                Line(0, 0, 6000, 0),          // phải (dưới) 3000
                Line(0, 7000, 6000, 7000),    // trái (trên) 4000
                Line(0, 9000, 6000, 9000),    // xa hơn — bỏ
                Line(0, 0, 0, 9000),          // vuông góc — bỏ
            };

            List<TempDim> dims = TempDimRules.WallDims(selected, others);

            Assert.Equal(2, dims.Count);
            Assert.Equal(3800, dims[0].Value, 6); // mặt lõi → mặt lõi (tim 4000 − 100 − 100)
            Assert.Equal(2800, dims[1].Value, 6);
            Assert.Equal(3100, dims[0].From.Y, 6);
            Assert.Equal(6900, dims[0].To.Y, 6);
        }

        [Fact]
        public void WallMoveFor_Moves_To_Requested_Distance()
        {
            Wall selected = Line(0, 3000, 6000, 3000);
            List<TempDim> dims = TempDimRules.WallDims(selected, new[] { Line(0, 0, 6000, 0) });

            Vector2 delta = TempDimRules.WallMoveFor(dims[0], 3100); // thông thủy 2800 → 3100: tường lên 300
            TempDimRules.Translate(selected, delta);

            Assert.Equal(3300, selected.Path[0].Y, 6);
        }

        [Fact]
        public void MoveWall_Drags_Attached_Ends()
        {
            Wall selected = Line(0, 3000, 6000, 3000);
            Wall tee = Line(2000, 0, 2000, 3000);       // chữ T: đầu cuối chạm tim tường chọn
            Wall far = Line(9000, 0, 9000, 3000);       // không nối

            List<Wall> changed = TempDimRules.MoveWall(selected, new Vector2(0, 500), new[] { tee, far });

            Assert.Single(changed);
            Assert.Equal(3500, tee.Path[1].Y, 6);
            Assert.Equal(3000, far.Path[1].Y, 6);
        }

        [Fact]
        public void DoorDims_And_Station()
        {
            Wall wall = Line(0, 0, 5000, 0);
            WallOpening door = new OpeningTemplate { Width = 900 }.CreateOpening(2000, OpeningHinge.Start, OpeningSwing.Left);
            WallPathFrame frame = WallGripRules.FrameOf(wall);

            List<TempDim> dims = TempDimRules.DoorDims(frame, door, 0, 5000, 300);

            Assert.Equal(1550, dims[0].Value, 6);
            Assert.Equal(2550, dims[1].Value, 6);
            Assert.Equal(1200 + 450, TempDimRules.DoorStationFor(dims[0], door, 0, 5000, 1200), 6);
            Assert.Equal(5000 - 1000 - 450, TempDimRules.DoorStationFor(dims[1], door, 0, 5000, 1000), 6);
        }

        [Fact]
        public void Snap_Rounds_To_Step()
        {
            Assert.Equal(1245, TempDimRules.Snap(1247, 5), 6);
            Assert.Equal(1250, TempDimRules.Snap(1247, 10), 6);
            Assert.Equal(1247.3, TempDimRules.Snap(1247.3, 0), 6);
        }
    }
}
