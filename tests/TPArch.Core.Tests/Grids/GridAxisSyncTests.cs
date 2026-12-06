using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>ADR-0012: mỗi trục một block — đọc lại đổi tên / dời / xóa / chép từng trục thành sửa lưới chung.</summary>
    public class GridAxisSyncTests
    {
        private static Func<Vector2, Vector2> Shift(double dx, double dy) => p => new Vector2(p.X + dx, p.Y + dy);

        private static Func<Vector2, Vector2> Turn(double degrees, Vector2 about) =>
            p => about + Angles.Direction(((p - about).Angle) + (degrees * Math.PI / 180)) * (p - about).Length;

        private static (GridSystem System, PlacedGrid Placed) Grid(double x = 0, double y = 0, double angle = 0)
        {
            GridSystem system = GridTestData.Rectangle();
            return (system, new PlacedGrid(system.Clone(), x, y, angle));
        }

        private static AxisObservation Obs(GridSystem system, string name) => new AxisObservation(GridTestData.Id(system, name));

        [Fact]
        public void Rename_From_One_Bubble()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation o = Obs(system, "2");
            o.Name = "2";
            o.EndName = "9";
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.True(result.SystemChanged);
            Assert.Equal("9", result.System.FindAxis(GridTestData.Id(system, "2"))!.Name);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Two_Different_Names_Or_Duplicate_Name_Are_Refused()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation o = Obs(system, "2");
            o.Name = "7";
            o.EndName = "8";
            Assert.NotEmpty(GridAxisSync.Apply(system, placed, new[] { o }).Errors);

            AxisObservation dup = Obs(system, "2");
            dup.Name = "3";
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { dup });
            Assert.False(result.SystemChanged);
            Assert.NotEmpty(result.Errors);
        }

        [Fact]
        public void Moving_One_Axis_Changes_Spacing()
        {
            (GridSystem system, PlacedGrid placed) = Grid(1000, 500, 0);
            AxisObservation o = Obs(system, "2");
            o.Moved = Shift(600, 0);
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.Empty(result.Errors);
            Assert.Equal(4200, result.System.FindGroup("v")!.Spacings[0], 6);
            Assert.Equal(3000, result.System.FindGroup("v")!.Spacings[1], 6); // V4 câu 6: MOVE chỉ đổi trục bị đụng — trục sau đứng yên
            Assert.False(result.PlacementMoved);
        }

        [Fact]
        public void Moving_Along_Itself_Does_Nothing()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation o = Obs(system, "2");
            o.Moved = Shift(0, 750); // trục dọc dời theo phương của nó
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.False(result.Changed);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Moving_All_Axes_Moves_The_Placement_Only()
        {
            (GridSystem system, PlacedGrid placed) = Grid(1000, 500, 0);
            Func<Vector2, Vector2> map = Turn(30, new Vector2(2000, 2000));
            List<AxisObservation> all = system.Axes.Select(a => new AxisObservation(a.Id) { Moved = map }).ToList();
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, all);
            Assert.True(result.PlacementMoved);
            Assert.False(result.SystemChanged);
            Assert.Equal(map(placed.Origin).X, result.Placement.OriginX, 6);
            Assert.Equal(30 * Math.PI / 180, result.Placement.Angle, 6);
        }

        [Fact]
        public void Rotating_One_Axis_Or_Mirroring_Is_Refused()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation turned = Obs(system, "2");
            turned.Moved = Turn(10, new Vector2(3600, 0));
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { turned });
            Assert.False(result.SystemChanged);
            Assert.Contains(result.Errors, e => e.Contains("song song"));

            AxisObservation flipped = Obs(system, "2");
            flipped.Moved = Shift(500, 0);
            flipped.Mirrored = true;
            Assert.NotEmpty(GridAxisSync.Apply(system, placed, new[] { flipped }).Errors);
        }

        [Fact]
        public void Erasing_One_Axis_Removes_It_And_All_Removes_Placement()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation o = Obs(system, "3");
            o.Erased = true;
            GridAxisSyncResult one = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.Null(one.System.FindAxis(GridTestData.Id(system, "3")));
            Assert.Equal(system.Axes.Count - 1, one.System.Axes.Count);

            List<AxisObservation> all = system.Axes.Select(a => new AxisObservation(a.Id) { Erased = true }).ToList();
            GridAxisSyncResult every = GridAxisSync.Apply(system, placed, all);
            Assert.True(every.PlacementRemoved);
            Assert.False(every.SystemChanged);
        }

        [Fact]
        public void Copying_One_Axis_Adds_A_Sub_Axis()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation o = Obs(system, "2");
            o.Copies.Add((Shift(1200, 0), "2")); // bóng bản chép vẫn ghi "2" → tên gợi ý
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.Empty(result.Errors);
            GridAxisDef added = result.System.Axes.Last();
            Assert.Equal("2a", added.Name);
            LaidOutAxis laid = GridLayout.Compute(result.System).Axis(added.Id)!;
            Assert.Equal(3600 + 1200, laid.Curve.Start.X, 6);

            AxisObservation named = Obs(system, "2");
            named.Copies.Add((Shift(1200, 0), "2B"));
            Assert.Equal("2B", GridAxisSync.Apply(system, placed, new[] { named }).System.Axes.Last().Name);
        }

        [Fact]
        public void Copying_All_Axes_Makes_A_New_Placement()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            List<AxisObservation> all = system.Axes.Select(a =>
            {
                var o = new AxisObservation(a.Id);
                o.Copies.Add((Shift(30000, 0), a.Name));
                return o;
            }).ToList();
            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, all);
            PlacedGrid copy = Assert.Single(result.NewPlacements);
            Assert.Equal(30000, copy.OriginX, 6);
            Assert.False(result.SystemChanged);
        }

        [Fact]
        public void Stacked_Copies_Of_All_Axes_Do_Not_Make_A_New_Placement()
        {
            // Ảnh 23/11: bộ block trục thừa nằm đè đúng chỗ lưới gốc → trước đây mỗi lần đồng bộ sinh thêm một chỗ đặt lưới tại đúng chỗ đó (16 lớp chồng).
            (GridSystem system, PlacedGrid placed) = Grid(-4500, 13700);
            List<AxisObservation> all = system.Axes.Select(a =>
            {
                var o = new AxisObservation(a.Id);
                o.Copies.Add((p => p, a.Name));
                return o;
            }).ToList();

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, all);

            Assert.Empty(result.NewPlacements);
            Assert.False(result.SystemChanged);
            Assert.Equal(system.Axes.Count, result.StackedCopiesRemoved);
            Assert.Empty(result.Errors);
        }

        [Fact]
        public void Stacked_Copy_Of_One_Axis_Is_Dropped_Without_Error()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            AxisObservation o = Obs(system, "2");
            o.Copies.Add((p => p, "2"));

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });

            Assert.False(result.SystemChanged);
            Assert.Equal(system.Axes.Count, result.System.Axes.Count);
            Assert.Empty(result.Errors);
            Assert.Equal(1, result.StackedCopiesRemoved);
        }

        [Fact]
        public void Real_Copy_Still_Works_Next_To_Stacked_Copies()
        {
            (GridSystem system, PlacedGrid placed) = Grid();
            List<AxisObservation> all = system.Axes.Select(a =>
            {
                var o = new AxisObservation(a.Id);
                o.Copies.Add((p => p, a.Name));
                o.Copies.Add((Shift(30000, 0), a.Name));
                return o;
            }).ToList();

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, all);

            Assert.Equal(30000, Assert.Single(result.NewPlacements).OriginX, 6);
            Assert.False(result.SystemChanged);
        }

        [Fact]
        public void Axis_Objects_Names_Tags_And_BimId()
        {
            Assert.Equal("TPA_TRUC_B__", GridAxisObjects.BlockName("B'", "grid:1/x").Substring(0, 12));
            Assert.StartsWith("TPA_TRUC_D_", GridAxisObjects.BlockName("Đ", "x"));
            Assert.Equal("X", GridAxisObjects.CleanName("  "));
            Assert.True(GridAxisObjects.TryParseBimId(GridAxisObjects.BimId("grid:abc", "v:2"), out string grid, out string axis));
            Assert.Equal("grid:abc", grid);
            Assert.Equal("v:2", axis);

            LaidOutAxis two = new PlacedGrid(GridTestData.Rectangle(), 0, 0, 0).Layout(300).Axis("v:2")!;
            Assert.Equal(new[] { GridAxisObjects.NameTag, GridAxisObjects.EndNameTag }, GridAxisObjects.BubbleTags(two));
            Assert.Equal("Tên trục (đầu kia)", GridAxisObjects.Prompt(GridAxisObjects.EndNameTag));

            var placed = new PlacedGrid(GridTestData.Rectangle(), 0, 0, 0) { AxisRefs = new Dictionary<string, long> { ["v:2"] = 0x2AB } };
            PlacedGrid back = JsonCodec.Deserialize<PlacedGrid>(JsonCodec.Serialize(placed));
            Assert.Equal(0x2AB, back.AxisRefs!["v:2"]);
            Assert.Null(JsonCodec.Deserialize<PlacedGrid>(JsonCodec.Serialize(new PlacedGrid(GridTestData.Rectangle(), 0, 0, 0))).AxisRefs);
        }
    }
}
