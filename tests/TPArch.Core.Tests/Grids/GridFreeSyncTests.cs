using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>
    /// AGENTS mục 29, 37: MOVE · COPY · MIRROR · SCALE · ERASE + OOPS · BREAK trên một trục, một dãy, cả lưới → lưới tính lại đúng bằng nét người dùng để trên màn hình.
    /// </summary>
    public class GridFreeSyncTests
    {
        private static readonly PlanarMap Mirror = new PlanarMap(new Vector2(20000, 0), new Vector2(20000, 0), Math.PI, 1, true); // lật qua đường đứng x = 20000
        private static readonly PlanarMap Grow = new PlanarMap(new Vector2(-1000, 500), new Vector2(-1000, 500), 0, 1.5);

        private static string Id(GridSystem system, string name) => GridTestData.Id(system, name);

        private static (GridSystem System, PlacedGrid Placed) Grid(GridSystem? system = null)
        {
            system ??= GridTestData.Rectangle();
            return (system, new PlacedGrid(system.Clone(), 1000, 500, 0));
        }

        /// <summary>Hiện trạng mọi trục: trục trong <paramref name="names"/> (null = mọi trục) đi qua phép <paramref name="map"/>, trục khác đứng yên.</summary>
        private static List<AxisObservation> See(PlacedGrid placed, Func<Vector2, Vector2> map, params string[]? names)
        {
            GridLayoutResult drawn = placed.Layout();
            return drawn.Axes.Select(a => new AxisObservation(a.Id)
            {
                Line = GridAxisLine.Of(a.Curve, names is null || names.Length == 0 || names.Contains(a.Name) ? map : p => p),
            }).ToList();
        }

        private static List<AxisObservation> Copied(PlacedGrid placed, Func<Vector2, Vector2> map, long firstKey, params string[] names)
        {
            List<AxisObservation> all = See(placed, p => p);
            foreach (AxisObservation o in all.Where(o => names.Length == 0 || names.Contains(placed.System.FindAxis(o.AxisId)!.Name)))
            {
                o.Copies.Add(new AxisCopy(GridAxisLine.Of(placed.Layout().Axis(o.AxisId)!.Curve, map), null, firstKey++));
            }

            return all;
        }

        private static void AssertDrawn(PlacedGrid was, PlacedGrid now, Func<Vector2, Vector2> map)
        {
            GridLayoutResult before = was.Layout(), after = now.Layout();
            Assert.Equal(before.Axes.Count, after.Axes.Count);
            foreach (LaidOutAxis axis in before.Axes)
            {
                Curve2 expected = GridAxisLine.Through(axis.Curve, map)!;
                Assert.True(GridAxisLine.Same(expected, after.Axis(axis.Id)!.Curve, 1e-4), "trục " + axis.Name);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Mirroring_Or_Scaling_The_Only_Placement_Changes_The_Shared_Grid(bool mirror)
        {
            PlanarMap map = mirror ? Mirror : Grow;
            (GridSystem system, PlacedGrid placed) = Grid(GridTestData.LWing());
            List<AxisObservation> seen = See(placed, map.Apply);
            Assert.NotNull(GridAxisSync.Whole(placed, seen));
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, seen, null, GridReshapeScope.Shared);
            Assert.Empty(result.Errors);
            Assert.Empty(result.Kept);
            Assert.True(result.SystemChanged && result.PlacementMoved);
            Assert.False(result.BecameOwn);
            AssertDrawn(placed, result.Placement.With(result.System), map.Apply);
        }

        [Fact]
        public void Mirroring_One_Of_Many_Placements_Makes_It_An_Own_Grid()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, See(placed, Mirror.Apply));
            Assert.True(result.BecameOwn);
            Assert.True(result.Placement.Own);
            AssertDrawn(placed, result.Placement, Mirror.Apply);
            Assert.Contains(result.Messages, m => m.Contains("lưới riêng"));
            Assert.Equal(3600, system.FindGroup("v")!.Spacings[0], 6); // lưới chung người gọi giữ không đổi

            var own = new PlacedGrid(system.Clone(), 0, 0, 0) { Own = true };
            GridAxisSyncResult again = GridAxisSync.Apply(own.System, own, See(own, Grow.Apply), null, GridReshapeScope.Shared);
            Assert.False(again.BecameOwn); // vốn đã riêng
            Assert.Equal(5400, again.System.FindGroup("v")!.Spacings[0], 6);
        }

        [Fact]
        public void The_Second_Placement_Mirrored_The_Same_Way_Only_Moves()
        {
            GridSystem system = GridTestData.Rectangle();
            var one = new PlacedGrid(system.Clone(), 0, 0, 0);
            var two = new PlacedGrid(system.Clone(), 0, 30000, 0);
            GridAxisSyncResult first = GridAxisSync.Apply(system, one, See(one, Mirror.Apply), null, GridReshapeScope.Shared);
            GridAxisSyncResult second = GridAxisSync.Apply(first.System, two, See(two, Mirror.Apply), null, GridReshapeScope.AlreadyShared);
            Assert.False(second.SystemChanged);
            AssertDrawn(two, second.Placement.With(first.System), Mirror.Apply);
        }

        [Theory]
        [InlineData(0, 90)]
        [InlineData(90, 0)]
        [InlineData(20, 160)]
        public void Two_Placements_Facing_Different_Ways_Flip_Together(double one, double two)
        {
            // Lưới chung đặt hai chỗ nghiêng khác nhau, lật cả hai cùng lúc: hệ lưới chỉ đổi một lần, chỗ nào cũng đúng hình.
            GridSystem system = GridTestData.LWing();
            var a = new PlacedGrid(system.Clone(), 0, 0, one * GridTestData.Deg);
            var b = new PlacedGrid(system.Clone(), 5000, 90000, two * GridTestData.Deg);
            GridAxisSyncResult first = GridAxisSync.Apply(system, a, See(a, Mirror.Apply), null, GridReshapeScope.Shared);
            GridAxisSyncResult second = GridAxisSync.Apply(first.System, b, See(b, Mirror.Apply), null, GridReshapeScope.AlreadyShared);
            AssertDrawn(a, first.Placement.With(first.System), Mirror.Apply);
            AssertDrawn(b, second.Placement.With(first.System), Mirror.Apply);
        }

        [Fact]
        public void Moving_A_Whole_Row_Of_Axes_Moves_Every_One_Of_Them()
        {
            // Quét chọn cả dãy trục đứng rồi MOVE đúng một khoảng (3600): trục 1 tới chỗ trục 2 cũ — trước đây va nhau giữa chừng rồi trả về.
            foreach (double dx in new[] { 3600.0, 777, -5200 })
            {
                (GridSystem system, PlacedGrid placed) = Grid();
                GridAxisSyncResult result = GridAxisSync.Apply(system, placed, See(placed, p => p + new Vector2(dx, 0), "1", "2", "3", "4", "5"));
                Assert.Empty(result.Errors);
                Assert.Empty(result.Kept);
                GridLayoutResult now = result.Placement.With(result.System).Layout();
                Assert.Equal(1000 + dx, now.Axis(Id(system, "1"))!.Curve.Start.X, 4);
                Assert.Equal(1000 + dx + (4 * 3600), now.Axis(Id(system, "5"))!.Curve.Start.X, 4);
                Assert.Equal(new[] { 3600.0, 3600, 3600, 3600 }, result.System.FindGroup("v")!.Spacings.Select(s => Math.Round(s, 4)));
            }
        }

        [Fact]
        public void A_Copy_Left_At_The_Old_Place_Of_A_Moved_Axis_Is_Not_A_Duplicate()
        {
            // Một biểu thức LISP chép trục 2 tại chỗ rồi dời bản gốc đi: hai nét ở hai chỗ, cả hai đều là trục.
            (GridSystem system, PlacedGrid placed) = Grid();
            List<AxisObservation> seen = Copied(placed, p => p, 70, "2");
            AxisObservation two = seen.Single(o => o.AxisId == Id(system, "2"));
            two.Line = GridAxisLine.Of(placed.Layout().Axis(two.AxisId)!.Curve, p => p + new Vector2(900, 0));
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, seen);
            Assert.Empty(result.Errors);
            Assert.Empty(result.Stacked);
            GridLayoutResult now = result.Placement.With(result.System).Layout();
            Assert.Equal(1000 + 3600 + 900, now.Axis(two.AxisId)!.Curve.Start.X, 4);
            Assert.Equal(1000 + 3600, now.Axis(result.Adopted[70])!.Curve.Start.X, 4);
        }

        [Fact]
        public void One_Bad_Move_Does_Not_Block_The_Others()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            List<AxisObservation> seen = See(placed, p => p);
            GridLayoutResult drawn = placed.Layout();
            seen.Single(o => o.AxisId == Id(system, "2")).Line = GridAxisLine.Of(drawn.Axis(Id(system, "2"))!.Curve, p => p + new Vector2(3600, 0)); // đè đúng trục 3
            seen.Single(o => o.AxisId == Id(system, "5")).Line = GridAxisLine.Of(drawn.Axis(Id(system, "5"))!.Curve, p => p + new Vector2(900, 0));
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, seen);
            Assert.Single(result.Errors);
            Assert.Equal(new[] { Id(system, "2") }, result.Kept);
            Assert.Equal(1000 + (4 * 3600) + 900, result.Placement.With(result.System).Layout().Axis(Id(system, "5"))!.Curve.Start.X, 4);
        }

        [Fact]
        public void Copying_A_Fixed_Axis_Or_Along_Itself_Gives_Exactly_The_Copied_Line()
        {
            GridSystem system = GridSingleAxis.Add(GridTestData.Rectangle(), new Vector2(17000, -900), new Vector2(17000, 8000)).System;
            string alone = system.Axes.Last().Id;
            var placed = new PlacedGrid(system.Clone(), 0, 0, 0);
            Func<Vector2, Vector2> map = p => p + new Vector2(1370, 730);
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, Copied(placed, map, 70, system.FindAxis(alone)!.Name, "3"));
            Assert.Empty(result.Errors);
            Assert.Empty(result.Loose);
            Assert.Equal(2, result.Adopted.Count);
            GridLayoutResult now = result.Placement.With(result.System).Layout();
            foreach ((string source, long key) in placed.Layout().Axes.Where(a => a.Id == alone || a.Name == "3").Select((a, i) => (a.Id, 70L + i)))
            {
                Assert.True(GridAxisLine.Same(GridAxisLine.Through(placed.Layout().Axis(source)!.Curve, map)!, now.Axis(result.Adopted[key])!.Curve, 1e-4), source);
            }

            GridAxisSyncResult along = GridAxisSync.Apply(system, placed, Copied(placed, p => p + new Vector2(0, 14000), 5, "2")); // chép dọc theo chính nó
            Assert.Equal(12500, along.Placement.With(along.System).Layout().Axis(along.Adopted[5])!.Curve.Start.Y, 4);
        }

        [Fact]
        public void Copying_A_Rotated_Axis_Of_A_Group_Makes_A_Free_Axis()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            var turn = new PlanarMap(new Vector2(4600, 500), new Vector2(4600, 500), 30 * GridTestData.Deg);
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, Copied(placed, turn.Apply, 9, "2"));
            Assert.Empty(result.Errors);
            GridAxisDef fresh = result.System.FindAxis(result.Adopted[9])!;
            Assert.Null(fresh.Group);
            Assert.Equal("6", fresh.Name);
            Assert.True(GridAxisLine.Same(GridAxisLine.Through(placed.Layout().Axis(Id(system, "2"))!.Curve, turn.Apply)!,
                result.Placement.With(result.System).Layout().Axis(fresh.Id)!.Curve, 1e-4));
        }

        [Fact]
        public void Copying_The_Whole_Grid_Hands_Over_The_Copied_Lines()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            GridAxisSyncResult moved = GridAxisSync.Apply(system, placed, Copied(placed, p => p + new Vector2(40000, 0), 100));
            GridPlacementCopy copy = Assert.Single(moved.NewPlacements);
            Assert.Equal(system.Axes.Count, copy.Lines.Count);
            Assert.False(copy.Grid.Own);
            Assert.Empty(moved.Loose);
            Assert.Empty(moved.Adopted);

            GridAxisSyncResult mirrored = GridAxisSync.Apply(system, placed, Copied(placed, Mirror.Apply, 100));
            GridPlacementCopy flipped = Assert.Single(mirrored.NewPlacements);
            Assert.True(flipped.Grid.Own); // bản lật không còn là lưới chung
            Assert.False(mirrored.SystemChanged);
            AssertDrawn(placed, flipped.Grid, Mirror.Apply);
        }

        [Fact]
        public void Two_Whole_Copies_At_Once_Are_Two_Placements()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            List<AxisObservation> seen = Copied(placed, p => p + new Vector2(40000, 0), 100);
            foreach ((AxisObservation o, int i) in seen.Select((o, i) => (o, i)))
            {
                o.Copies.Insert(0, new AxisCopy(GridAxisLine.Of(placed.Layout().Axis(o.AxisId)!.Curve, p => p + new Vector2(0, 40000)), null, 200 + i));
            }

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, seen);
            Assert.Equal(new[] { 1000.0, 41000 }, result.NewPlacements.Select(n => Math.Round(n.Grid.OriginX, 4)).OrderBy(x => x));
            Assert.All(result.NewPlacements, n => Assert.Equal(system.Axes.Count, n.Lines.Count));
        }

        [Fact]
        public void A_Grid_With_One_Axis_Gets_Another_Axis_When_Copied()
        {
            var system = new GridSystem { Overhang = 1500, Axes = { new GridAxisDef { Id = "a", Name = "1", Line = new List<double> { 0, -1500, 0, 7500 } } } };
            var placed = new PlacedGrid(system.Clone(), 0, 0, 0);
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, Copied(placed, p => p + new Vector2(4000, 0), 8));
            Assert.Empty(result.NewPlacements);
            Assert.Equal("2", result.System.FindAxis(result.Adopted[8])!.Name);
            Assert.True(GridLayout.Compute(result.System).Axis("a") != null);
        }

        [Fact]
        public void A_Line_Broken_In_Two_Is_Still_One_Axis()
        {
            // BREAK trục 2 để chừa chỗ cho chữ: khúc dưới là nét cũ bị ngắn lại, khúc trên là nét mới (GridAxisPieces).
            (GridSystem system, PlacedGrid placed) = Grid();
            string two = Id(system, "2");
            Curve2 whole = placed.Layout().Axis(two)!.Curve;
            List<BulgePoint> Part(double from, double to) => GridAxisPolyline.Of(from == 0 && to == 1 ? whole : whole.Sub(from, to), out _);
            GridAxisSyncResult Sync(params GridAxisPiece[] pieces) => GridAxisSync.Apply(system, placed, new[] { new AxisObservation(two) { Line = GridAxisPieces.Read(pieces) } });
            GridAxisPiece low = new GridAxisPiece(Part(0, 1), false, Part(0, 0.4), false), high = new GridAxisPiece(null, false, Part(0.5, 1), false);
            GridAxisSyncResult result = Sync(low, high);
            Assert.False(result.SystemChanged);
            Assert.Empty(result.Errors);
            Assert.Empty(result.Kept);

            // Chỉ còn một khúc (TRIM một đầu, xóa khúc kia) = rút ngắn trục.
            GridAxisSyncResult trimmed = Sync(low);
            Assert.True(trimmed.SystemChanged);
            Assert.Empty(trimmed.Kept);
            Assert.True(GridAxisLine.Same(whole.Sub(0, 0.4), trimmed.Placement.With(trimmed.System).Layout().Axis(two)!.Curve, 1e-4));

            // Dời cả hai khúc = dời trục.
            List<BulgePoint> Moved(double from, double to) => Part(from, to).Select(p => new BulgePoint(p.Point + new Vector2(300, 0), 0)).ToList();
            GridAxisSyncResult moved = Sync(new GridAxisPiece(Part(0, 0.4), false, Moved(0, 0.4), false), new GridAxisPiece(Part(0.5, 1), false, Moved(0.5, 1), false));
            Assert.True(moved.SystemChanged);
            Assert.Equal(whole.Start.X + 300, moved.Placement.With(moved.System).Layout().Axis(two)!.Curve.Start.X, 6);
        }

        [Fact]
        public void A_Restored_Line_Brings_The_Old_Grid_Back()
        {
            (GridSystem system, PlacedGrid placed) = Grid(GridTestData.LWing());
            string three = Id(system, "3");
            Curve2 line = placed.Layout().Axis(three)!.Curve;
            GridAxisSyncResult erased = GridAxisSync.Apply(system, placed, new[] { new AxisObservation(three) { Erased = true } });
            Assert.Null(erased.System.FindAxis(three));

            PlacedGrid after = placed.With(erased.System);
            GridAxisSyncResult back = GridAxisSync.Apply(erased.System, after, See(after, p => p), null, GridReshapeScope.Placement,
                new[] { new RestoredAxis(three, line, system, erased.System, 55) });
            Assert.Empty(back.Errors);
            Assert.True(GridLineEdits.SameData(system, back.System)); // đúng lưới trước khi xóa
            Assert.Equal(three, back.Adopted[55]);
        }

        [Fact]
        public void A_Line_Restored_After_Other_Edits_Joins_Its_Row_Again()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            string three = Id(system, "3");
            Curve2 line = placed.Layout().Axis(three)!.Curve;
            GridSystem erased = GridAxisSync.Apply(system, placed, new[] { new AxisObservation(three) { Erased = true } }).System;
            GridSystem later = GridAxisEdits.Rename(erased, Id(erased, "5"), "9", false).System;
            PlacedGrid now = placed.With(later);

            GridAxisSyncResult back = GridAxisSync.Apply(later, now, See(now, p => p), null, GridReshapeScope.Placement,
                new[] { new RestoredAxis(three, GridAxisLine.Through(line, p => p + new Vector2(400, 0))!, system, erased, 55) }); // cắt rồi dán lệch 400
            Assert.Empty(back.Errors);
            Assert.Equal(new[] { "1", "2", "3", "4", "9" }, back.System.AxesOf("v").Select(a => a.Name));
            Assert.Equal(line.Start.X + 400, back.Placement.With(back.System).Layout().Axis(three)!.Curve.Start.X, 4);
            Assert.Equal(1000 + (3 * 3600), back.Placement.With(back.System).Layout().Axis(Id(system, "4"))!.Curve.Start.X, 4);
        }

        [Fact]
        public void A_Hand_Shaped_Line_Moves_With_The_User()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            string two = Id(system, "2");
            double x = placed.Layout().Axis(two)!.Curve.Start.X;
            List<BulgePoint> Bent(double dx) => new List<BulgePoint>
            {
                new BulgePoint(new Vector2(x + dx, -1000), 0), new BulgePoint(new Vector2(x + dx, 4000), 0), new BulgePoint(new Vector2(x + dx + 300, 11000), 0),
            };
            var o = new AxisObservation(two) { Line = GridAxisLine.Read(Bent(0), false, Bent(500), false), Hand = true };
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.Empty(result.Errors);
            Assert.Equal(new[] { two }, result.Kept);
            Assert.Equal(x + 500, result.Placement.With(result.System).Layout().Axis(two)!.Curve.Start.X, 4);
        }

        [Fact]
        public void Nothing_Changed_Means_Nothing_To_Do()
        {
            (GridSystem system, PlacedGrid placed) = Grid(GridTestData.Fan());
            List<AxisObservation> seen = See(placed, p => p);
            Assert.Null(GridAxisSync.Whole(placed, seen));
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, seen);
            Assert.False(result.Changed);
            Assert.Empty(result.Kept);
            Assert.Empty(result.Errors);
        }
    }
}
