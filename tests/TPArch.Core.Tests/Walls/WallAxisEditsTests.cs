using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>W5a: nét tim bị sửa đỉnh bằng grip / PEDIT / Properties → đường vẽ tường mới, cửa giữ chỗ.</summary>
    public class WallAxisEditsTests
    {
        private static Wall Wall(string justification = WallJustification.Center, double thickness = 200, params Vector2[] points)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = justification,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(points.Length > 0 ? points : new[] { P(0, 0), P(6000, 0) }, false, NewSettings());
            wall.Id = "w";
            wall.Name = "T";
            return wall;
        }

        private static List<BulgePoint> Pts(params Vector2[] points) => points.Select(p => new BulgePoint(p, 0)).ToList();

        [Fact]
        public void Untouched_Axis_Is_Unchanged()
        {
            Wall wall = Wall();

            WallAxisEditResult result = WallAxisEdits.Apply(wall, WallAxisEdits.Drawn(wall), false);

            Assert.True(result.Unchanged);
            Assert.Null(result.Updated);
        }

        [Fact]
        public void Dragging_The_End_Vertex_Lengthens_The_Wall_And_Keeps_The_Door()
        {
            Wall wall = Wall();
            wall.Openings.Add(new WallOpening { Id = "d1", Name = "D1", Station = 4000, Width = 900, Height = 2100 });

            WallAxisEditResult result = WallAxisEdits.Apply(wall, Pts(P(0, 0), P(7000, 0)), false);

            Assert.False(result.Failed, result.Reason);
            Assert.Equal(7000, result.Updated!.Path.Last().X, 3);
            Assert.Equal(4000, result.Updated.Openings[0].Station, 3);
        }

        [Fact]
        public void Dragging_The_Start_Vertex_Keeps_The_Door_On_The_Drawing()
        {
            Wall wall = Wall();
            wall.Openings.Add(new WallOpening { Id = "d1", Station = 4000, Width = 900, Height = 2100 });

            WallAxisEditResult result = WallAxisEdits.Apply(wall, Pts(P(-1000, 0), P(6000, 0)), false);

            Assert.Equal(5000, result.Updated!.Openings[0].Station, 3); // cửa đứng yên ở x = 4000 → station tính từ đầu mới
        }

        [Fact]
        public void Adding_A_Vertex_Makes_A_Bent_Wall()
        {
            Wall wall = Wall();

            WallAxisEditResult result = WallAxisEdits.Apply(wall, Pts(P(0, 0), P(6000, 0), P(6000, 3000)), false);

            Assert.Equal(3, result.Updated!.Path.Count);
            Assert.Equal(3000, result.Updated.Path[2].Y, 3);
        }

        [Fact]
        public void Wall_Drawn_From_A_Face_Gets_Its_Path_Offset_Back_From_The_Axis()
        {
            // Vẽ từ mặt trái: đường vẽ là mặt trái, tim nằm bên phải 100.
            Wall wall = Wall(WallJustification.Left);
            List<BulgePoint> axis = WallAxisEdits.Drawn(wall);
            Assert.Equal(-100, axis[0].Point.Y, 3);

            WallAxisEditResult result = WallAxisEdits.Apply(wall, Pts(P(0, -100), P(8000, -100)), false);

            Assert.Equal(WallJustification.Left, result.Updated!.Justification);
            Assert.Equal(0, result.Updated.Path[0].Y, 3);
            Assert.Equal(8000, result.Updated.Path[1].X, 3);
        }

        [Fact]
        public void Curved_Edit_Of_A_Face_Drawn_Wall_Switches_To_Center()
        {
            Wall wall = Wall(WallJustification.Left);
            var current = new List<BulgePoint> { new BulgePoint(P(0, -100), 0.3), new BulgePoint(P(6000, -100), 0) };

            WallAxisEditResult result = WallAxisEdits.Apply(wall, current, false);

            Assert.Equal(WallJustification.Center, result.Updated!.Justification);
            Assert.Equal(0.3, result.Updated.Path[0].Bulge, 6);
            Assert.Single(result.Notes);
        }

        [Fact]
        public void Door_Left_Off_The_Wall_Fails()
        {
            Wall wall = Wall();
            wall.Openings.Add(new WallOpening { Id = "d1", Name = "D1", Station = 3000, Width = 900, Height = 2100 });

            WallAxisEditResult result = WallAxisEdits.Apply(wall, Pts(P(0, 0), P(0, 6000)), false); // xoay tường đi chỗ khác quanh đầu

            Assert.True(result.Failed);
            Assert.Contains("D1", result.Reason);
        }

        [Fact]
        public void Moved_Mirrored_Or_Reversed_Axis_Is_Not_A_Vertex_Edit()
        {
            Wall wall = Wall(WallJustification.Center, 200, P(0, 0), P(6000, 0), P(6000, 3000));
            wall.Path[1].Bulge = 0.25; // một đoạn cong
            List<BulgePoint> drawn = WallAxisEdits.Drawn(wall);

            // MOVE 500, 200
            List<BulgePoint> moved = drawn.Select(v => new BulgePoint(v.Point + new Vector2(500, 200), v.Bulge)).ToList();
            Assert.True(WallAxisEdits.Matches(wall, moved, false, p => p + new Vector2(500, 200)));

            // MIRROR qua trục Y: thứ tự đỉnh giữ nguyên, bulge đổi dấu
            List<BulgePoint> mirrored = drawn.Select(v => new BulgePoint(new Vector2(-v.Point.X, v.Point.Y), -v.Bulge)).ToList();
            Assert.True(WallAxisEdits.Matches(wall, mirrored, false, p => new Vector2(-p.X, p.Y), mirrored: true));

            // REVERSE: đỉnh ngược thứ tự, bulge đoạn đổi chỗ + đổi dấu
            var reversed = new List<BulgePoint>();
            for (int k = drawn.Count - 1; k >= 0; k--)
            {
                reversed.Add(new BulgePoint(drawn[k].Point, k > 0 ? -drawn[k - 1].Bulge : 0));
            }

            Assert.True(WallAxisEdits.Matches(wall, reversed, false));

            // Sửa đỉnh thật
            List<BulgePoint> edited = drawn.ToList();
            edited[edited.Count - 1] = new BulgePoint(edited[edited.Count - 1].Point + new Vector2(0, 800), 0);
            Assert.False(WallAxisEdits.Matches(wall, edited, false));
        }

        [Fact]
        public void Closed_Axis_Starting_At_Another_Vertex_Still_Matches()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) }, true, NewSettings());
            List<BulgePoint> drawn = WallAxisEdits.Drawn(wall);
            List<BulgePoint> shifted = drawn.Skip(2).Concat(drawn.Take(2)).ToList();

            Assert.True(WallAxisEdits.Matches(wall, shifted, true));
            Assert.False(WallAxisEdits.Matches(wall, shifted, false)); // mở nét kín = sửa
        }

        [Fact]
        public void Too_Short_Axis_Fails()
        {
            Wall wall = Wall();

            Assert.True(WallAxisEdits.Apply(wall, Pts(P(0, 0)), false).Failed);
        }

        [Theory]
        [InlineData(WallJustification.Center)]
        [InlineData(WallJustification.Left)]
        public void Axis_Whose_Ends_Meet_Becomes_A_Closed_Wall(string justification)
        {
            Wall wall = Wall(justification, 200, P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000), P(0, 1500));
            List<BulgePoint> axis = WallAxisEdits.Drawn(wall);
            axis[axis.Count - 1] = axis[0];

            WallAxisEditResult result = WallAxisEdits.Apply(wall, axis, false);

            Assert.False(result.Failed, result.Reason);
            Assert.True(result.Updated!.Closed);
            Assert.Equal(4, result.Updated.Path.Count);
        }
    }
}
