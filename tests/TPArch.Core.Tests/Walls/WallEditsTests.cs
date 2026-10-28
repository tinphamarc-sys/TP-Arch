using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Lệnh sửa tường theo nhịp AutoCAD: TRIM / EXTEND / OFFSET / COPY / ARRAY (WallEdits, 28/10).</summary>
    public class WallEditsTests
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
        public void Trim_Between_Two_Cutters_Keeps_Both_Outer_Pieces()
        {
            Wall wall = Line("w", 0, 0, 9000, 0);
            Wall c1 = Line("c1", 3000, -2000, 3000, 2000);
            Wall c2 = Line("c2", 6000, -2000, 6000, 2000);

            WallEditsResult result = WallEdits.Trim(wall, P(4500, 50), new[] { wall, c1, c2 });

            Assert.True(result.Ok, result.Error);
            Assert.Equal("w", result.Updated!.Id);
            Assert.Single(result.Added);
            Assert.NotEqual("w", result.Added[0].Id);
            var pieces = new[] { result.Updated, result.Added[0] }.OrderBy(p => p.Path.Min(v => v.X)).ToList();
            Assert.Equal(0, pieces[0].Path.Min(v => v.X), 3);
            Assert.Equal(3000, pieces[0].Path.Max(v => v.X), 3);
            Assert.Equal(6000, pieces[1].Path.Min(v => v.X), 3);
            Assert.Equal(9000, pieces[1].Path.Max(v => v.X), 3);
        }

        [Fact]
        public void Trim_End_Piece_Keeps_One_Wall()
        {
            Wall wall = Line("w", 0, 0, 9000, 0);
            Wall cutter = Line("c", 6000, -2000, 6000, 2000);

            WallEditsResult result = WallEdits.Trim(wall, P(8000, 0), new[] { cutter });

            Assert.True(result.Ok, result.Error);
            Assert.Empty(result.Added);
            Assert.Equal("w", result.Updated!.Id);
            Assert.Equal(6000, result.Updated.Path.Max(v => v.X), 3);
            Assert.Equal(0, result.Updated.Path.Min(v => v.X), 3);
        }

        [Fact]
        public void Trim_Uses_Tee_Wall_Ending_At_The_Face_And_Reports_Removed_Part()
        {
            Wall wall = Line("w", 0, 0, 9000, 0);
            Wall tee = Line("t", 6000, 100, 6000, 3000);   // vẽ từ MẶT trên tường w (dày 200)

            WallEditsResult result = WallEdits.Trim(wall, P(8000, 0), new[] { tee });

            Assert.True(result.Ok, result.Error);
            Assert.Equal(6000, result.Updated!.Path.Max(v => v.X), 3);
            Assert.Equal(6000, result.Removed!.Path.Min(v => v.X), 3);
            Assert.Equal(9000, result.Removed.Path.Max(v => v.X), 3);
        }

        [Fact]
        public void Trim_Without_Cutters_Fails()
        {
            Wall wall = Line("w", 0, 0, 9000, 0);
            Wall far = Line("f", 0, 5000, 9000, 5000);

            Assert.False(WallEdits.Trim(wall, P(4000, 0), new[] { far }).Ok);
        }

        [Fact]
        public void Extend_Moves_Nearest_End_To_Next_Wall_Axis()
        {
            Wall wall = Line("w", 0, 0, 4000, 0);
            Wall near = Line("n", 6000, -2000, 6000, 2000);
            Wall far = Line("f", 9000, -2000, 9000, 2000);
            Wall behind = Line("b", -3000, -2000, -3000, 2000);

            WallEditsResult result = WallEdits.Extend(wall, P(3500, 0), new[] { far, near, behind });

            Assert.True(result.Ok, result.Error);
            Assert.Equal(6000, result.Updated!.Path.Last().X, 6);
            Assert.Equal(0, result.Updated.Path.First().X, 6);
            Assert.Empty(result.Added);
        }

        [Fact]
        public void Extend_Keeps_Door_At_Its_Real_Position()
        {
            Wall wall = Line("w", 0, 0, 4000, 0);
            wall.Openings.Add(new WallOpening { Id = Guid.NewGuid().ToString("D"), Name = "D1", Station = 1000, Width = 900, Height = 2200 });
            Wall boundary = Line("n", -2000, -2000, -2000, 2000);

            WallEditsResult result = WallEdits.Extend(wall, P(300, 0), new[] { boundary });

            Assert.True(result.Ok, result.Error);
            Assert.Equal(-2000, result.Updated!.Path.First().X, 6);
            Assert.Equal(3000, result.Updated.Openings[0].Station, 6);
        }

        [Fact]
        public void Extend_Without_Boundary_Ahead_Fails()
        {
            Wall wall = Line("w", 0, 0, 4000, 0);
            Wall parallel = Line("p", 0, 2000, 9000, 2000);

            Assert.False(WallEdits.Extend(wall, P(3900, 0), new[] { parallel }).Ok);
        }

        [Fact]
        public void Offset_Copies_To_The_Picked_Side()
        {
            Wall wall = Line("w", 0, 0, 4000, 0);
            wall.Openings.Add(new WallOpening { Id = Guid.NewGuid().ToString("D"), Name = "D1", Station = 1000, Width = 900, Height = 2200 });

            WallEditsResult up = WallEdits.Offset(wall, 1500, P(2000, 800));
            WallEditsResult down = WallEdits.Offset(wall, 1500, P(2000, -800));

            Assert.True(up.Ok, up.Error);
            Assert.Null(up.Updated);
            Wall copy = Assert.Single(up.Added);
            Assert.NotEqual("w", copy.Id);
            Assert.Empty(copy.Openings);
            Assert.All(copy.Path, v => Assert.Equal(1500, v.Y, 6));
            Assert.All(down.Added[0].Path, v => Assert.Equal(-1500, v.Y, 6));
            Assert.False(WallEdits.Offset(wall, 0, P(0, 1)).Ok);
        }

        [Fact]
        public void Copy_Moves_Path_And_Gives_New_Ids()
        {
            Wall wall = Line("w", 0, 0, 4000, 0);
            wall.Openings.Add(new WallOpening { Id = "o1", Name = "D1", Station = 1000, Width = 900, Height = 2200 });

            Wall copy = WallEdits.Copy(wall, new Vector2(100, 2000));

            Assert.NotEqual("w", copy.Id);
            Assert.NotEqual("o1", copy.Openings[0].Id);
            Assert.Equal(1000, copy.Openings[0].Station, 6);
            Assert.Equal(100, copy.Path[0].X, 6);
            Assert.Equal(2000, copy.Path[1].Y, 6);
            Assert.Equal(0, wall.Path[0].X, 6);   // bản gốc không đổi
        }

        [Fact]
        public void Array_Makes_Columns_Times_Rows_Minus_Original()
        {
            Wall wall = Line("w", 0, 0, 1000, 0);

            List<Wall> copies = WallEdits.Array(new[] { wall }, 3, 2, 2000, 5000);

            Assert.Equal(5, copies.Count);
            Assert.Contains(copies, c => Math.Abs(c.Path[0].X - 4000) < 1e-6 && Math.Abs(c.Path[0].Y - 5000) < 1e-6);
            Assert.DoesNotContain(copies, c => Math.Abs(c.Path[0].X) < 1e-6 && Math.Abs(c.Path[0].Y) < 1e-6);
            Assert.Empty(WallEdits.Array(new[] { wall }, 0, 2, 1, 1));
        }

        [Fact]
        public void Axis_Follows_Center_Line_For_Side_Justified_Walls()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Left, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0) }, false, NewSettings());

            Segment2 axis = WallEdits.Axis(wall).Single();

            Assert.Equal(Math.Abs(wall.CenterOffset), Math.Abs(axis.Start.Y), 6);
            Assert.True(Math.Abs(wall.CenterOffset) > 1);
        }
    }
}
