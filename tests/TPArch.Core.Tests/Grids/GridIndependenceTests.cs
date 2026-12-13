using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>V4 (06/12): mỗi lưới độc lập (Đồng bộ | Riêng), trục độc lập như Revit + "Cả dãy", bảng vẽ lưới gọn.</summary>
    public class GridIndependenceTests
    {
        private static string Id(GridSystem s, string name) => GridTestData.Id(s, name);

        private static double X(GridSystem s, string name) => GridLayout.Compute(s).Axis(Id(s, name))!.Curve.Start.X;

        [Fact]
        public void Own_Grid_Keeps_Its_System_When_Shared_Changes()
        {
            GridSystem mine = GridTestData.Rectangle();
            var own = new PlacedGrid(mine.Clone(), 100, 200, 0.3) { Own = true, Scale = 50 };
            var synced = new PlacedGrid(mine.Clone(), 0, 0, 0);
            GridSystem shared = GridQuick.Build(new GridQuickInput { XSpacing = "2x6000", YSpacing = "5000" }, out _)!;

            PlacedGrid a = own.Follow(shared);
            PlacedGrid b = synced.Follow(shared);

            Assert.Equal(mine.Axes.Count, a.System.Axes.Count);
            Assert.True(a.Own);
            Assert.Equal(50, a.Scale);
            Assert.Equal(shared.Axes.Count, b.System.Axes.Count);
            Assert.False(b.Own);
            Assert.Same(own.System, own.Source(shared));
            Assert.Same(shared, synced.Source(shared));
        }

        [Fact]
        public void Own_Flag_Survives_Clone_With_Transform_And_Storage()
        {
            var own = new PlacedGrid(GridTestData.Rectangle(), 0, 0, 0) { Own = true };
            Assert.True(own.Clone().Own);
            Assert.True(own.With(new GridSystem()).Own);
            Assert.True(own.Transform(p => new Vector2(p.X + 10, p.Y)).Own);

            PlacedGrid back = PlacedGridStorage.Serializer.Unwrap(PlacedGridStorage.Serializer.Wrap(own));
            Assert.True(back.Own);
        }

        [Fact]
        public void Old_V3_Grid_Reads_As_Synced()
        {
            var old = new PlacedGrid(GridTestData.Rectangle(), 5, 6, 0);
            var envelope = new DataEnvelope(PlacedGridStorage.DataType, 3, JsonCodec.Serialize(old));

            PlacedGrid back = PlacedGridStorage.Serializer.Unwrap(envelope);

            Assert.False(back.Own);
            Assert.Equal(5, back.OriginX);
            Assert.Equal(4, PlacedGridStorage.CurrentVersion);
        }

        [Fact]
        public void Set_Gap_Alone_Keeps_Following_Axes_Still()
        {
            GridSystem system = GridTestData.Rectangle();

            GridTableResult alone = GridAxisEdits.SetGap(system, Id(system, "3"), 4000, chain: false);
            GridTableResult row = GridAxisEdits.SetGap(system, Id(system, "3"), 4000, chain: true);

            Assert.True(alone.Ok);
            Assert.Equal(7600, X(alone.System, "3"), 6);
            Assert.Equal(10800, X(alone.System, "4"), 6); // trục 4 đứng yên
            Assert.Equal(11200, X(row.System, "4"), 6); // Cả dãy: trục 4 dời theo
            Assert.False(GridAxisEdits.SetGap(system, Id(system, "3"), 7300, chain: false).Ok); // vượt qua trục 4
            Assert.True(GridAxisEdits.SetGap(system, Id(system, "5"), 5000, chain: false).Ok); // trục cuối: không có trục sau để bù
        }

        [Fact]
        public void Move_Body_Alone_Moves_Only_That_Axis()
        {
            GridSystem system = GridTestData.Rectangle();

            GridSystem middle = GridAxisEdits.MoveBody(system, Id(system, "2"), new Vector2(4000, 0), chain: false).System;
            Assert.Equal(4000, X(middle, "2"), 6);
            Assert.Equal(7200, X(middle, "3"), 6);

            GridSystem first = GridAxisEdits.MoveBody(system, Id(system, "1"), new Vector2(-500, 0), chain: false).System;
            Assert.Equal(-500, X(first, "1"), 6);
            Assert.Equal(3600, X(first, "2"), 6); // trục đầu nhóm dời, các trục sau đứng yên

            GridSystem fan = GridTestData.Fan();
            GridSystem ring = GridAxisEdits.SetGap(fan, Id(fan, "E"), 7000, chain: false).System;
            Assert.Equal(new[] { 7000.0, 8000, 10000 }, ring.FindGroup("arcs")!.Radii);
            GridSystem rings = GridAxisEdits.SetGap(fan, Id(fan, "E"), 7000, chain: true).System;
            Assert.Equal(new[] { 7000.0, 9000, 11000 }, rings.FindGroup("arcs")!.Radii);
        }

        [Fact]
        public void Quick_Table_Builds_Rectangle_And_Reads_It_Back()
        {
            GridSystem? system = GridQuick.Build(new GridQuickInput { XSpacing = "3x3600 4500", XFirst = "1", YSpacing = "2x3000", YFirst = "A" }, out string error);

            Assert.NotNull(system);
            Assert.Equal(string.Empty, error);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, system!.AxesOf(system.Groups[0].Id).Select(a => a.Name));
            Assert.Equal(new[] { "A", "B", "C" }, system.AxesOf(system.Groups[1].Id).Select(a => a.Name));
            Assert.Equal(15300, X(system, "5"), 6);
            Assert.Equal(6000, GridLayout.Compute(system).Axis(Id(system, "C"))!.Curve.Start.Y, 6);

            GridQuickInput back = GridQuick.Describe(system)!;
            Assert.Equal("3x3600 4500", back.XSpacing);
            Assert.Equal("2x3000", back.YSpacing);
            Assert.Equal("A", back.YFirst);
            Assert.Null(GridQuick.Describe(GridTestData.Fan())); // quạt / cung → bảng đầy đủ
        }

        [Fact]
        public void Quick_Table_Errors_Are_Vietnamese()
        {
            Assert.Null(GridQuick.Build(new GridQuickInput { XSpacing = "abc" }, out string bad));
            Assert.StartsWith("Trục dọc:", bad);
            Assert.Null(GridQuick.Build(new GridQuickInput { XSpacing = "3600", XFirst = "A", YFirst = "A" }, out string dup));
            Assert.Contains("\"A\"", dup);

            GridSystem one = GridQuick.Build(new GridQuickInput(), out _)!; // ô trống = một trục mỗi phương
            Assert.Equal(2, one.Axes.Count);
        }

        [Fact]
        public void Next_Gap_Moves_Selected_Axis_Or_The_Row_After()
        {
            GridSystem system = GridTestData.Rectangle();

            GridSystem alone = GridAxisEdits.SetNextGap(system, Id(system, "2"), 3000, chain: false).System;
            Assert.Equal(4200, X(alone, "2"), 6); // trục 2 dời về phía trục 3
            Assert.Equal(7200, X(alone, "3"), 6);

            GridSystem row = GridAxisEdits.SetNextGap(system, Id(system, "2"), 3000, chain: true).System;
            Assert.Equal(3600, X(row, "2"), 6);
            Assert.Equal(6600, X(row, "3"), 6);
            Assert.Equal(10200, X(row, "4"), 6);

            GridSystem first = GridAxisEdits.SetNextGap(system, Id(system, "1"), 3000, chain: false).System;
            Assert.Equal(600, X(first, "1"), 6);
            Assert.False(GridAxisEdits.SetNextGap(system, Id(system, "5"), 3000).Ok); // trục cuối
        }

        [Fact]
        public void Temp_Dims_Measure_To_Previous_And_Next_Axis()
        {
            var placed = new PlacedGrid(GridTestData.Rectangle(), 1000, 0, 0);
            var dims = GridAxisDims.For(placed, Id(placed.System, "2"));

            Assert.Equal(2, dims.Count);
            Assert.Equal(GridAxisDims.Previous, dims[0].Segment);
            Assert.Equal(3600, dims[0].Value, 6);
            Assert.Equal("1", dims[0].Target);
            Assert.Equal(GridAxisDims.Next, dims[1].Segment);
            Assert.Equal("3", dims[1].Target);
            Assert.Single(GridAxisDims.For(placed, Id(placed.System, "1")));
            GridSystem fan = GridTestData.Fan();
            Assert.Empty(GridAxisDims.For(new PlacedGrid(fan, 0, 0, 0), Id(fan, "10")));
        }

        [Fact]
        public void Sub_Axis_Has_Temp_Dims_To_Nearest_Parallel_Axes_And_Typing_Moves_Only_It()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult added = GridAxisEdits.AddOffset(system, Id(system, "2"), 1200); // "2a" giữa 2 và 3 (3600)
            string sub = added.NewRowId!;
            var placed = new PlacedGrid(added.System, 1000, 500, 0.3);
            var dims = GridAxisDims.For(placed, sub);

            Assert.Equal(2, dims.Count);
            Assert.All(dims, d => Assert.Equal(GridAxisDims.Neighbor, d.Segment));
            Assert.Equal(new[] { "2", "3" }, dims.Select(d => d.Target).OrderBy(t => t));
            Assert.Equal(1200, dims.Single(d => d.Target == "2").Value, 6);
            Assert.Equal(2400, dims.Single(d => d.Target == "3").Value, 6);

            GridTableResult toNext = GridAxisEdits.SetDistance(added.System, sub, "3", 1000);
            Assert.True(toNext.Ok);
            Assert.Equal(6200, X(toNext.System, added.System.FindAxis(sub)!.Name), 6); // 3 ở 7200 → trục phụ cách 1000
            Assert.Equal(3600, X(toNext.System, "2"), 6); // trục kia đứng yên
            Assert.Equal(7200, X(toNext.System, "3"), 6);

            GridTableResult toRef = GridAxisEdits.SetDistance(added.System, sub, "2", 900);
            Assert.Equal(4500, X(toRef.System, added.System.FindAxis(sub)!.Name), 6);
            Assert.False(GridAxisEdits.SetDistance(added.System, sub, "2", 0).Ok);
            Assert.False(GridAxisEdits.SetDistance(added.System, sub, "A", 500).Ok); // trục vuông góc: không đo
        }
    }
}
