using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Bo / vát hai tường kiểu FILLET của AutoCAD (WallFillet, 28/10).</summary>
    public class WallFilletTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness = 200)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());
            wall.Id = id;
            return wall;
        }

        [Fact]
        public void Radius_Zero_Extends_Both_Walls_To_Meet()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 5000, 1000, 5000, 5000);

            WallFilletResult result = WallFillet.Apply(a, P(2000, 0), b, P(5000, 3000), 0, chamfer: false);

            Assert.True(result.Ok, result.Error);
            Assert.Null(result.Merged);
            Assert.Equal(5000, result.First!.Path.Last().X, 6);
            Assert.Equal(0, result.First.Path.Last().Y, 6);
            Assert.Equal(5000, result.Second!.Path.First().X, 6);
            Assert.Equal(0, result.Second.Path.First().Y, 6);
        }

        [Fact]
        public void Trims_Keeping_The_Picked_Side_Like_Autocad()
        {
            Wall a = Line("a", 0, 0, 6000, 0);
            Wall b = Line("b", 3000, -1000, 3000, 3000);

            WallFilletResult result = WallFillet.Apply(a, P(1000, 0), b, P(3000, 2000), 0, chamfer: false);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(3000, result.First!.Path.Last().X, 6);      // a giữ phần bên trái chỗ bấm
            Assert.Equal(0, result.First.Path.First().X, 6);
            Assert.Equal(0, result.Second!.Path.First().Y, 6);       // b giữ phần phía trên
            Assert.Equal(3000, result.Second.Path.Last().Y, 6);
        }

        [Fact]
        public void Radius_Merges_And_Rounds_The_Corner()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 5000, 1000, 5000, 5000);

            WallFilletResult result = WallFillet.Apply(a, P(2000, 0), b, P(5000, 3000), 500, chamfer: false);

            Assert.True(result.Ok, result.Error);
            Assert.NotNull(result.Merged);
            Assert.Contains(result.Merged!.Path, v => System.Math.Abs(v.Bulge) > 1e-6);   // có cung
            Assert.Equal(0, result.Merged.Path.First().X, 6);
            Assert.Equal(5000, result.Merged.Path.Last().Y, 6);
        }

        [Fact]
        public void Same_Wall_Adjacent_Edges_Fillet_Their_Corner()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall l = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 4000) }, false, NewSettings());
            l.Id = "l";

            WallFilletResult result = WallFillet.Apply(l, P(2000, 0), l, P(4000, 2000), 600, chamfer: true);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(4, result.Merged!.Path.Count);           // góc vát thành 2 đỉnh
        }

        [Fact]
        public void Chamfer_Zero_Works_Like_Fillet_Zero()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 5000, 1000, 5000, 5000);

            WallFilletResult result = WallFillet.Apply(a, P(2000, 0), b, P(5000, 3000), 0, chamfer: true);

            Assert.True(result.Ok, result.Error);
            Assert.Null(result.Merged);
            Assert.Equal(5000, result.First!.Path.Last().X, 6);
            Assert.Equal(0, result.Second!.Path.First().Y, 6);
        }

        [Fact]
        public void Parallel_Walls_And_Segment_Picking()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 0, 2000, 4000, 2000);

            Assert.False(WallFillet.Apply(a, P(1000, 0), b, P(1000, 2000), 300, chamfer: false).Ok);
            (int segment, double distance) = WallFillet.SegmentNear(a, P(1000, 150));
            Assert.Equal(0, segment);
            Assert.Equal(150, distance, 6);
            Assert.Equal(0, WallFillet.Axis(a, 0).Start.Y, 6);
        }
    }
}
