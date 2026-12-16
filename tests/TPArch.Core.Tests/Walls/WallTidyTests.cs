using System.Collections.Generic;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Chuẩn hóa lại tường tool có sẵn (spec deploy-precision P4, 16/12).</summary>
    public class WallTidyTests
    {
        private static Wall Straight(double x0, double y0, double x1, double y1, double thickness)
        {
            Wall wall = Wall.CreateNew();
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Openings = new List<WallOpening>();
            return wall;
        }

        [Fact]
        public void Odd_Thickness_Rounds_And_Keeps_The_Face_In_Line_With_The_Next_Wall()
        {
            // Tường 98 (tim y 49 → mặt 0..98) nối tiếp tường 200 (mặt 0..200 — tim y 100): mặt y = 0 thẳng hàng → giữ mặt PHẢI (theo chiều vẽ +x, phải = −y).
            var walls = new List<Wall> { Straight(0, 49, 3000, 49, 98), Straight(3000, 100, 6000, 100, 200) };

            WallTidyChange change = Assert.Single(WallTidy.Thicknesses(walls));

            Assert.Equal(0, change.Index);
            Assert.Equal(100, change.Thickness, 6);
            Assert.Equal(-1, change.KeepSide);
            Assert.True(WallTypeRules.ApplyTo(new WallType { Id = "t100", Thickness = 100, Finishes = new WallFinishes() }, walls[0], change.KeepSide));
            Assert.Equal(0, walls[0].LeftFaceOffset - walls[0].Thickness + 49, 6); // mặt phải vẫn ở y = 0
        }

        [Fact]
        public void Lone_Wall_Keeps_Its_Centre_And_Round_Walls_Are_Left_Alone()
        {
            var walls = new List<Wall> { Straight(0, 0, 3000, 0, 197), Straight(0, 5000, 3000, 5000, 200) };

            WallTidyChange change = Assert.Single(WallTidy.Thicknesses(walls));

            Assert.Equal(200, change.Thickness, 6);
            Assert.Equal(0, change.KeepSide);
        }

        [Fact]
        public void Only_Walls_In_Scope_Change()
        {
            var walls = new List<Wall> { Straight(0, 0, 3000, 0, 197), Straight(0, 5000, 3000, 5000, 98) };

            WallTidyChange change = Assert.Single(WallTidy.Thicknesses(walls, i => i == 1));

            Assert.Equal(1, change.Index);
        }

        [Fact]
        public void Door_Near_The_Wall_End_Snaps_Flush_And_Rounds_Its_Width()
        {
            Wall wall = Straight(0, 0, 5000, 0, 100);
            wall.Openings.Add(new WallOpening { Station = 402.5, Width = 801 }); // 2 .. 803 → 0 .. 800
            wall.Openings.Add(new WallOpening { Station = 2500, Width = 900 });

            Assert.True(WallTidy.Openings(wall));

            Assert.Equal(800, wall.Openings[0].Width, 6);
            Assert.Equal(400, wall.Openings[0].Station, 6);
            Assert.Equal(2500, wall.Openings[1].Station, 6);
            Assert.False(WallTidy.Openings(wall));
        }
    }
}
