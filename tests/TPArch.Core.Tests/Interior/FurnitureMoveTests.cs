using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    public class FurnitureMoveTests
    {
        private static List<Vector2> Rect(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        private static FurnitureScene Scene(params PlacedFurniture[] items) =>
            new FurnitureScene(new[] { new FurnitureFace(new Segment2(new Vector2(0, 0), new Vector2(0, 5000)), Vector2.UnitX, 200) }, items);

        [Theory]
        [InlineData(-970, -1000)] // còn hở 30 → chạm tường
        [InlineData(-1040, -1000)] // lấn 40 → kéo về
        [InlineData(-900, -900)] // ngoài tầm → tự do
        public void Edge_Near_Wall_Touches(double dx, double expected)
        {
            FurnitureMoveSnap snap = FurnitureMove.Snap(Scene(), Rect(1000, 1000, 1600, 1500), new Vector2(dx, 7), 60);
            Assert.Equal(expected, snap.Delta.X, 6);
            Assert.Equal(7, snap.Delta.Y, 6);
            Assert.Empty(snap.Guides);
        }

        [Fact]
        public void Center_Lines_Up_With_Other_Item_And_Shows_Guide()
        {
            FurnitureScene scene = Scene(new PlacedFurniture(Rect(2000, 3000, 3000, 3600), Vector2.UnitX));
            FurnitureMoveSnap snap = FurnitureMove.Snap(scene, Rect(1000, 1000, 1600, 1500), new Vector2(1180, 0), 60);
            Assert.Equal(1200, snap.Delta.X, 6); // tim 1300 + 1200 = 2500
            Assert.Equal(2500, Assert.Single(snap.Guides).Start.X, 6);
        }

        [Fact]
        public void Ctrl_Is_Free_And_Shift_Keeps_Direction()
        {
            Assert.Equal(new Vector2(-970, 7), FurnitureMove.Snap(Scene(), Rect(1000, 1000, 1600, 1500), new Vector2(-970, 7), 0).Delta);
            FurnitureMoveSnap up = FurnitureMove.Snap(Scene(), Rect(1030, 1000, 1600, 1500), new Vector2(-20, 400), 60, along: Vector2.UnitY);
            Assert.Equal(new Vector2(0, 400), up.Delta);
        }

        [Fact]
        public void Overlap_Is_Never_Blocked()
        {
            FurnitureScene scene = Scene(new PlacedFurniture(Rect(2000, 1000, 3000, 1600), Vector2.UnitX));
            FurnitureMoveSnap snap = FurnitureMove.Snap(scene, Rect(1000, 1000, 1600, 1500), new Vector2(1290, 210), 20);
            Assert.Equal(new Vector2(1290, 210), snap.Delta);
        }
    }
}
