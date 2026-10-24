using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Phía ngoài nhà + giữ mặt ngoài khi đổi kiểu tường ngoài (spec docs/specs/project/tags-v2.md T2).</summary>
    public class WallExteriorTests
    {
        private static Wall Make(double thickness, bool closed, params (double X, double Y)[] points)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = points.Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.Closed = closed;
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        [Fact]
        public void Closed_Box_Drawn_Counter_Clockwise_Has_Exterior_On_Right()
        {
            Wall box = Make(100, true, (0, 0), (6000, 0), (6000, 4000), (0, 4000));

            Assert.Equal(-1, WallExterior.ExteriorSide(box, new[] { box }));
        }

        [Fact]
        public void Wall_Drawn_Clockwise_Has_Exterior_On_Left()
        {
            Wall bottom = Make(100, false, (6000, 0), (0, 0));
            Wall top = Make(100, false, (0, 4000), (6000, 4000));

            Assert.Equal(1, WallExterior.ExteriorSide(bottom, new[] { bottom, top }));
        }

        [Fact]
        public void Interior_And_Free_Standing_Walls_Have_No_Exterior()
        {
            Wall box = Make(100, true, (0, 0), (6000, 0), (6000, 4000), (0, 4000));
            Wall inner = Make(100, false, (3000, 0), (3000, 4000));
            Wall alone = Make(100, false, (20000, 0), (25000, 0));

            Assert.Equal(0, WallExterior.ExteriorSide(inner, new[] { box, inner }));
            Assert.Equal(0, WallExterior.ExteriorSide(alone, new[] { alone }));
        }

        [Fact]
        public void Thicker_Type_On_Exterior_Wall_Keeps_Outer_Face()
        {
            Wall bottom = Make(100, false, (0, 0), (6000, 0)); // mặt phải (y = −50) là mặt ngoài
            var t200 = new WallType { Id = "t200", Code = "T200", Thickness = 200, MaterialId = "brick" };

            Assert.True(WallTypeRules.ApplyTo(t200, bottom, exteriorSide: -1));

            Assert.Equal(200, bottom.Thickness);
            Assert.Equal(-50, bottom.CenterOffset - (bottom.Thickness / 2), 6); // mặt ngoài đứng yên
            Assert.Equal(150, bottom.LeftFaceOffset, 6); // dày thêm vào trong
        }

        [Fact]
        public void Thicker_Type_With_Exterior_On_Left_Keeps_Left_Face()
        {
            Wall wall = Make(100, false, (6000, 0), (0, 0));
            var t200 = new WallType { Id = "t200", Code = "T200", Thickness = 200, MaterialId = "brick" };

            WallTypeRules.ApplyTo(t200, wall, exteriorSide: 1);

            Assert.Equal(50, wall.LeftFaceOffset, 6);
            Assert.Equal(-150, wall.CenterOffset - 100, 6);
        }

        [Fact]
        public void Interior_Wall_Keeps_Center_As_Before()
        {
            Wall wall = Make(100, false, (0, 0), (6000, 0));
            var t200 = new WallType { Id = "t200", Code = "T200", Thickness = 200, MaterialId = "brick" };

            WallTypeRules.ApplyTo(t200, wall);

            Assert.Equal(0, wall.CenterOffset, 6);
            Assert.Equal(100, wall.LeftFaceOffset, 6);
        }

        [Fact]
        public void Walls_On_Other_Levels_Are_Ignored()
        {
            Wall bottom = Make(100, false, (0, 0), (6000, 0));
            bottom.LevelId = "L1";
            Wall top = Make(100, false, (0, 4000), (6000, 4000));
            top.LevelId = "L2";

            Assert.Equal(0, WallExterior.ExteriorSideOnLevel(bottom, new[] { bottom, top }));
            top.LevelId = "L1";
            Assert.Equal(-1, WallExterior.ExteriorSideOnLevel(bottom, new[] { bottom, top }));
        }

        [Fact]
        public void Reread_Copy_Of_Same_Wall_Is_Not_A_Neighbour()
        {
            Wall bottom = Make(100, false, (0, 0), (6000, 0));
            Wall top = Make(100, false, (0, 4000), (6000, 4000));
            Wall copy = Make(100, false, (0, 0), (6000, 0));
            copy.Id = bottom.Id;

            Assert.Equal(-1, WallExterior.ExteriorSide(bottom, new[] { copy, top }));
        }
    }
}
