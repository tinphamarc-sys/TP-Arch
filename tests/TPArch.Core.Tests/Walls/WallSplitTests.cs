using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Tách tường (spec docs/specs/walls/wall-split.md): cắt 1 / 2 điểm, theo cạnh, tường kín, cung, cửa chia theo đoạn.</summary>
    public class WallSplitTests
    {
        private static Wall Rectangle()
        {
            Wall wall = Straight(1000, 100, WallJustification.Left);
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(10000, 0), new WallVertex(10000, 6000), new WallVertex(0, 6000) };
            wall.Closed = true;
            return wall;
        }

        private static WallOpening Door(string name, double station) =>
            new WallOpening { Id = Guid.NewGuid().ToString("D"), Name = name, Station = station, Width = 900, Height = 2200 };

        private static List<Vector2> Points(Wall wall) => wall.Path.Select(v => new Vector2(v.X, v.Y)).ToList();

        private static void AssertPoint(Vector2 expected, Vector2 actual) => Assert.True(expected.DistanceTo(actual) < 0.01, $"{expected} ≠ {actual}");

        [Fact]
        public void Explode_Polyline_Wall_Gives_One_Wall_Per_Segment_With_Doors_Kept()
        {
            Wall wall = Straight(1000, 100, WallJustification.Center);
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(0, -4000), new WallVertex(1500, -4000), new WallVertex(1500, -9000) };
            wall.Openings.Add(Door("D1", 2000));    // trên đoạn đầu (dài 4000)
            wall.Openings.Add(Door("D2", 8000));    // trên đoạn cuối: 4000 + 1500 + 2500
            wall.NoStartCoat = true;

            WallSplitResult result = WallSplit.Explode(wall);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(3, result.Pieces.Count);
            Assert.All(result.Pieces, p => Assert.Equal(2, p.Path.Count));
            Assert.Single(result.Pieces, p => p.Id == wall.Id);
            Assert.Equal(3, result.Pieces.Select(p => p.Id).Distinct().Count());
            Assert.Contains(result.Pieces[0].Openings, o => o.Name == "D1" && Math.Abs(o.Station - 2000) < 0.01);
            Assert.Contains(result.Pieces[2].Openings, o => o.Name == "D2" && Math.Abs(o.Station - 2500) < 0.01);
            Assert.True(result.Pieces[0].NoStartCoat);
            Assert.False(result.Pieces[1].NoStartCoat);
        }

        [Fact]
        public void Explode_Closed_Wall_Gives_Open_Edges_And_Single_Segment_Fails()
        {
            WallSplitResult closed = WallSplit.Explode(Rectangle());

            Assert.True(closed.Ok, closed.Error);
            Assert.Equal(4, closed.Pieces.Count);
            Assert.All(closed.Pieces, p => Assert.False(p.Closed));
            Assert.False(WallSplit.Explode(Straight(3000, 100, WallJustification.Left)).Ok);
        }

        // ---------- Để hở ô cửa (EXPLODE block cửa — AGENTS 37) ----------

        /// <summary>Vùng gộp + lớp trát tool vẽ ra: hai bản vẽ như nhau ⇔ mọi góc bản này nằm trên biên bản kia và ngược lại.</summary>
        private static List<Segment2> Drawing(params Wall[] walls)
        {
            var shapes = walls.Select(w => (w, WallGeometry.Compute(w))).ToList();
            return WallRegions.Build(shapes.Select(s => WallRegions.PieceOf(s.w, s.Item2))).Concat(WallRegions.BuildFinishes(shapes, new List<IReadOnlyList<Vector2>>()))
                .SelectMany(r => r.Loops).SelectMany(l => Polyline2.Segments(l.Points, !l.Open)).ToList();
        }

        private static void AssertSameDrawing(List<Segment2> before, List<Segment2> after)
        {
            void Covered(List<Segment2> lines, List<Segment2> by) => Assert.All(lines.SelectMany(s => new[] { s.Start, (s.Start + s.End) / 2, s.End }),
                p => Assert.True(by.Any(o => o.DistanceTo(p) <= 0.5), $"{p} không nằm trên nét nào"));
            Covered(before, after);
            Covered(after, before);
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(15, false)]
        [InlineData(15, true)]
        public void Opened_Doorway_Of_A_Closed_Wall_Leaves_The_Drawing_As_It_Is(double coat, bool noJambCoat)
        {
            Wall wall = Rectangle();
            wall.Finishes.Left = new WallFinish(FinishType.Inner, coat, coat > 0, 0);
            wall.Finishes.Right = new WallFinish(FinishType.Outer, coat, coat > 0, 0);
            wall.Openings.Add(Door("D1", 3000));
            wall.Openings.Add(Door("D2", 13000));
            wall.Openings[0].NoJambCoat = noJambCoat;
            List<Segment2> before = Drawing(wall);

            WallSplitResult result = WallSplit.Open(wall, wall.Openings[0].Id);

            Wall open = Assert.Single(result.Pieces);
            Assert.True(result.Ok);
            Assert.False(open.Closed);
            Assert.Equal(wall.Id, open.Id);
            Assert.Equal("D2", Assert.Single(open.Openings).Name);
            AssertSameDrawing(before, Drawing(open));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(15)]
        public void Opened_Doorway_Cuts_An_Open_Wall_In_Two(double coat)
        {
            Wall wall = Straight(6000, 100, WallJustification.Left);
            wall.Finishes.Left = new WallFinish(FinishType.Inner, coat, coat > 0, 0);
            wall.NoStartCoat = true;
            wall.Openings.Add(Door("D1", 2000));
            wall.Openings.Add(Door("D2", 4500));
            List<Segment2> before = Drawing(wall);

            WallSplitResult result = WallSplit.Open(wall, wall.Openings[0].Id);

            Assert.Equal(2, result.Pieces.Count);
            Assert.Equal(wall.Id, result.Pieces[result.KeepIndex].Id);
            Assert.Equal(1, result.KeepIndex); // đoạn dài giữ mã
            Assert.Empty(result.Pieces[0].Openings);
            Assert.Equal("D2", Assert.Single(result.Pieces[1].Openings).Name);
            Assert.True(result.Pieces[0].NoStartCoat); // đầu thật của tường giữ cài đặt
            AssertSameDrawing(before, Drawing(result.Pieces.ToArray()));
        }

        [Fact]
        public void Opened_Doorway_At_The_End_Leaves_One_Piece_And_A_Doorway_As_Long_As_The_Wall_Leaves_None()
        {
            Wall wall = Straight(6000, 100, WallJustification.Left);
            wall.Openings.Add(Door("D1", 450));
            Assert.Equal(5100, Points(Assert.Single(WallSplit.Open(wall, wall.Openings[0].Id).Pieces)).First().DistanceTo(P(6000, 0)), 3);

            Wall small = Straight(900, 100, WallJustification.Left);
            small.Openings.Add(Door("D1", 450));
            WallSplitResult none = WallSplit.Open(small, small.Openings[0].Id);
            Assert.Empty(none.Pieces);
            Assert.Empty(none.Error);
            Assert.False(WallSplit.Open(small, "không có").Ok);
        }

        [Fact]
        public void Edge_Of_Closed_Wall_Becomes_Its_Own_Wall()
        {
            Wall wall = Rectangle();
            WallSplitResult result = WallSplit.Edge(wall, P(4000, 6050));

            Assert.True(result.Ok);
            Assert.Equal(2, result.Pieces.Count);
            Wall edge = result.Pieces[result.SelectedIndex];
            Wall rest = result.Pieces[result.KeepIndex];
            Assert.NotEqual(result.SelectedIndex, result.KeepIndex);
            Assert.Equal(2, edge.Path.Count);
            AssertPoint(P(10000, 6000), Points(edge)[0]);
            AssertPoint(P(0, 6000), Points(edge)[1]);
            Assert.Equal(new[] { P(0, 6000), P(0, 0), P(10000, 0), P(10000, 6000) }.Length, rest.Path.Count);
            AssertPoint(P(0, 6000), Points(rest)[0]);
            AssertPoint(P(10000, 6000), Points(rest).Last());
            Assert.All(result.Pieces, p => Assert.False(p.Closed));
            Assert.Equal(wall.Id, rest.Id);
            Assert.NotEqual(wall.Id, edge.Id);
            Assert.Equal(wall.Thickness, edge.Thickness);
        }

        [Fact]
        public void Two_Points_On_Closed_Wall_Take_The_Short_Piece()
        {
            Wall wall = Rectangle();
            WallSplitResult result = WallSplit.AtPoints(wall, P(5000, 6000), P(2000, 6000));

            Wall piece = result.Pieces[result.SelectedIndex];
            Assert.Equal(2, result.Pieces.Count);
            Assert.Equal(3000, WallPath.LengthAt(piece, 0), 3);
            Assert.Equal(32000 - 3000, WallPath.LengthAt(result.Pieces[result.KeepIndex], 0), 3);
        }

        [Fact]
        public void Two_Points_On_Open_Wall_Make_Three_Pieces_And_Doors_Follow()
        {
            Wall wall = Straight(1000, 200, WallJustification.Center);
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0), new WallVertex(6000, 4000) };
            wall.Openings.Add(Door("D1", 3000));
            wall.Openings.Add(Door("D2", 7000)); // 1000 lên cánh thứ hai
            wall.Host = new GridSpanHost { Axis = "a" };

            WallSplitResult result = WallSplit.AtPoints(wall, P(2000, 30), P(4500, -20));

            Assert.True(result.Ok);
            Assert.Equal(3, result.Pieces.Count);
            Assert.Equal(1, result.SelectedIndex);
            Assert.Equal(new[] { 2000.0, 2500, 5500 }, result.Pieces.Select(p => Math.Round(WallPath.LengthAt(p, 0), 3)));
            Assert.Equal(2, result.KeepIndex); // đoạn dài nhất giữ mã tường
            WallOpening d1 = Assert.Single(result.Pieces[1].Openings);
            Assert.Equal("D1", d1.Name);
            Assert.Equal(1000, d1.Station, 3);
            WallOpening d2 = Assert.Single(result.Pieces[2].Openings);
            Assert.Equal(2500, d2.Station, 3);
            Assert.All(result.Pieces, p => Assert.Null(p.Host));
            Assert.NotEmpty(result.Notes);
            Assert.Equal(3000, wall.Openings[0].Station); // tường gốc không đổi
        }

        [Fact]
        public void Door_Across_The_Cut_Is_Kept_Inside_Its_Piece()
        {
            Wall wall = Straight(6000, 200, WallJustification.Center);
            wall.Openings.Add(Door("D1", 3100));
            WallSplitResult result = WallSplit.AtPoints(wall, P(3000, 0), null);

            Assert.Equal(2, result.Pieces.Count);
            WallOpening door = Assert.Single(result.Pieces[1].Openings);
            Assert.Equal(450, door.Station, 3);
            Assert.Contains(result.Notes, n => n.Contains("D1"));
        }

        [Fact]
        public void Arc_Is_Cut_Into_Real_Arcs()
        {
            Wall wall = Straight(1000, 200, WallJustification.Center);
            wall.Path = new List<WallVertex> { new WallVertex(0, 0, 1), new WallVertex(10000, 0) }; // nửa vòng, tâm (5000, 0), qua (5000, -5000)
            WallSplitResult result = WallSplit.AtPoints(wall, P(5000, -5100), null);

            Assert.Equal(2, result.Pieces.Count);
            foreach (Wall piece in result.Pieces)
            {
                Assert.Equal(Math.Tan(Math.PI / 8), piece.Path[0].Bulge, 6);
                Assert.Equal(Math.PI * 5000 / 2, WallPath.LengthAt(piece, 0), 0);
            }

            AssertPoint(P(5000, -5000), Points(result.Pieces[0]).Last());
        }

        [Fact]
        public void Cut_At_The_End_Or_Edge_Of_Single_Segment_Is_Refused()
        {
            Wall wall = Straight(6000, 200, WallJustification.Center);
            Assert.False(WallSplit.AtPoints(wall, P(3, 0), null).Ok);
            Assert.False(WallSplit.Edge(wall, P(3000, 0)).Ok);
        }

        [Fact]
        public void Cut_Point_Is_The_Projection_On_The_Path()
        {
            AssertPoint(P(10000, 2500), WallSplit.CutPoint(Rectangle(), P(10300, 2500)));
        }

        [Fact]
        public void One_Point_Opens_A_Closed_Wall()
        {
            WallSplitResult result = WallSplit.AtPoints(Rectangle(), P(5000, 0), null);

            Wall piece = Assert.Single(result.Pieces);
            Assert.False(piece.Closed);
            AssertPoint(P(5000, 0), Points(piece)[0]);
            AssertPoint(P(5000, 0), Points(piece).Last());
            Assert.Equal(32000, WallPath.LengthAt(piece, 0), 3);
        }
    }
}
