using System;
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
        public void Chamfer_Replaces_An_Existing_Fillet_Arc_And_Zero_Makes_It_Sharp()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall l = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 4000) }, false, NewSettings());
            l.Id = "l";
            Wall rounded = WallFillet.Apply(l, P(1000, 0), l, P(4000, 3000), 600, chamfer: false).Merged!;
            Assert.Contains(rounded.Path, v => Math.Abs(v.Bulge) > 1e-6);

            WallFilletResult chamfered = WallFillet.Apply(rounded, P(1000, 0), rounded, P(4000, 3000), 600, chamfer: true);
            WallFilletResult sharp = WallFillet.Apply(rounded, P(1000, 0), rounded, P(4000, 3000), 0, chamfer: false);
            WallFilletResult refillet = WallFillet.Apply(chamfered.Merged!, P(1000, 0), chamfered.Merged!, P(4000, 3000), 300, chamfer: false);

            Assert.True(chamfered.Ok, chamfered.Error);
            Assert.DoesNotContain(chamfered.Merged!.Path, v => Math.Abs(v.Bulge) > 1e-6);
            Assert.Equal(4, chamfered.Merged.Path.Count);
            Assert.True(sharp.Ok, sharp.Error);
            Assert.Equal(3, sharp.Merged!.Path.Count);
            Assert.Equal(4000, sharp.Merged.Path[1].X, 3);
            Assert.Equal(0, sharp.Merged.Path[1].Y, 3);
            Assert.True(refillet.Ok, refillet.Error);
            Assert.Contains(refillet.Merged!.Path, v => Math.Abs(v.Bulge) > 1e-6);
        }

        [Fact]
        public void Real_Middle_Edge_Is_Not_Removed()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall u = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(9000, 3000) }, false, NewSettings());
            u.Id = "u";

            Assert.False(WallFillet.Apply(u, P(1000, 0), u, P(6000, 3000), 300, chamfer: true).Ok);   // bậc thang: đoạn giữa là cạnh thật
        }

        [Fact]
        public void Solid_Fill_Keeps_Walls_Separate_And_Zero_Removes_It()
        {
            Wall host = Line("h", 0, 0, 6000, 0);
            Wall stem = Line("s", 3000, -3000, 3000, 0);
            WallJoinResult joined = WallJoiner.Compute(new[] { host, stem });
            host.Joins = joined.Joins[host.Id];
            stem.Joins = joined.Joins[stem.Id];

            FillCorner? left = WallFillet.LocateFill(stem, P(3000, -1000), host, P(1000, 0));
            FillCorner? right = WallFillet.LocateFill(host, P(5000, 0), stem, P(3000, -1000));
            WallFilletResult filled = WallFillet.Fill(stem, P(3000, -1000), host, P(1000, 0), 400, chamfer: false);

            Assert.Equal("s", left!.Stem.Id);
            Assert.False(left.AtStart);
            Assert.True(left.Left);          // đi lên, phía x nhỏ = trái
            Assert.False(right!.Left);
            Assert.True(filled.Ok, filled.Error);
            Assert.Equal(400, filled.Filled!.FillAt(atStart: false, left: true)!.Radius, 6);
            Assert.Null(filled.Merged);
            filled.Filled.FillAt(false, true)!.Hollow = true;
            WallFilletResult again = WallFillet.Fill(filled.Filled, P(3000, -1000), host, P(1000, 0), 500, chamfer: true);
            Assert.True(again.Filled!.FillAt(false, true)!.Hollow);       // giữ xây rỗng khi bo lại
            Assert.Null(WallFillet.Fill(again.Filled, P(3000, -1000), host, P(1000, 0), 0, chamfer: false).Filled!.CornerFills);
            Assert.False(WallFillet.Fill(Line("x", 0, 9000, 100, 9000), P(50, 9000), host, P(1000, 0), 300, chamfer: false).Ok);
        }

        [Fact]
        public void Solid_Fill_Works_On_An_L_Corner()
        {
            Wall a = Line("a", 0, 0, 4000, 0);
            Wall b = Line("b", 4000, 0, 4000, -4000);
            WallJoinResult joined = WallJoiner.Compute(new[] { a, b });
            a.Joins = joined.Joins[a.Id];
            b.Joins = joined.Joins[b.Id];

            WallFilletResult filled = WallFillet.Fill(a, P(1000, 0), b, P(4000, -3000), 600, chamfer: false);

            Assert.True(filled.Ok, filled.Error);
            Assert.NotNull(filled.Filled!.CornerFills);
            CornerFill fill = filled.Filled.CornerFills![0];
            CornerFillShape? shape = new WallLayout(filled.Filled).FillShape(fill.AtStart, fill.Left, finish: false);
            Assert.NotNull(shape);
            Assert.All(shape!.Edge, p => Assert.True(p.X < 4000 && p.Y < 0, $"({p.X}, {p.Y}) nằm ngoài góc trong"));   // lấp phía trong chữ L
        }

        [Fact]
        public void Bent_Single_Wall_Split_At_Corner_Can_Be_Solid_Filled()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall l = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, -4000) }, false, NewSettings());
            l.Id = "l";

            WallSplitResult split = WallSplit.AtPoints(l, P(4000, 0), null);
            WallJoinResult joined = WallJoiner.Compute(split.Pieces);
            foreach (Wall piece in split.Pieces)
            {
                piece.Joins = joined.Joins[piece.Id];
            }

            Wall a = split.Pieces.First(p => p.Path.Any(v => Math.Abs(v.X) < 1e-6));
            Wall b = split.Pieces.First(p => !ReferenceEquals(p, a));
            WallFilletResult filled = WallFillet.Fill(a, P(1000, 0), b, P(4000, -3000), 500, chamfer: true);

            Assert.Equal(2, split.Pieces.Count);
            Assert.True(filled.Ok, filled.Error);
            Assert.True(filled.Filled!.CornerFills![0].Chamfer);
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
