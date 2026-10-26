using System.Linq;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Bóng trục là thuộc tính trên block lưới, sửa tên ở bóng → đổi tên trục (ADR-0011, spec interop I7c).</summary>
    public class GridObjectsTests
    {
        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        private static AxisGrid Grid(bool bothEnds = true)
        {
            var grid = new AxisGrid { BubbleBothEnds = bothEnds };
            grid.Vertical.Clear();
            grid.Horizontal.Clear();
            grid.Vertical.Add(new GridAxis("1", 0));
            grid.Vertical.Add(new GridAxis("2", 3600));
            grid.Horizontal.Add(new GridAxis("A", 0));
            grid.Horizontal.Add(new GridAxis("B", 4200));
            return grid;
        }

        [Fact]
        public void Bubble_Tags_Round_Trip()
        {
            Assert.Equal("TRUC_D1", GridObjects.BubbleTag(true, 0, false));
            Assert.Equal("TRUC_N2_2", GridObjects.BubbleTag(false, 1, true));
            Assert.True(GridObjects.TryParseTag("truc_n2_2", out bool vertical, out int index, out bool end));
            Assert.False(vertical);
            Assert.Equal(1, index);
            Assert.True(end);
            Assert.False(GridObjects.TryParseTag("TEN", out _, out _, out _));
            string id = GridObjects.NewBimId();
            Assert.StartsWith("grid:", id);
            Assert.NotEqual(id, GridObjects.NewBimId());
            Assert.StartsWith("TPA_LUOI_", GridObjects.BlockName(id));
        }

        [Fact]
        public void Shape_Has_One_Tag_Per_Bubble()
        {
            GridShape shape = GridGeometry.Compute(Grid(), 300);

            Assert.Equal(shape.Bubbles.Count, shape.BubbleTags.Count);
            Assert.Equal(8, shape.BubbleTags.Distinct().Count());
            Assert.Contains("TRUC_D2_2", shape.BubbleTags);
        }

        [Fact]
        public void Rename_At_One_Bubble_Renames_Axis()
        {
            AxisGrid grid = Grid();

            GridSyncResult result = GridObjects.ApplyBubbleNames(grid, new[] { Attr("TRUC_N2_2", " C ") });

            Assert.True(result.Changed);
            Assert.Equal("C", grid.Horizontal[1].Name);
            Assert.Equal(("B", "C"), result.Renamed.Single());
        }

        [Fact]
        public void Duplicate_Or_Empty_Or_Mismatched_Names_Change_Nothing()
        {
            AxisGrid grid = Grid();

            Assert.False(GridObjects.ApplyBubbleNames(grid, new[] { Attr("TRUC_D1", "2") }).Ok);
            Assert.False(GridObjects.ApplyBubbleNames(grid, new[] { Attr("TRUC_D1", " ") }).Ok);
            Assert.False(GridObjects.ApplyBubbleNames(grid, new[] { Attr("TRUC_D1", "5"), Attr("TRUC_D1_2", "6") }).Ok);
            Assert.Equal("1", grid.Vertical[0].Name);
        }

        [Fact]
        public void Transform_Moves_Origin_And_Rotates()
        {
            AxisGrid grid = Grid();
            grid.OriginX = 1000;

            AxisGrid moved = GridObjects.Transform(grid, p => new TPArch.Core.Geometry.Vector2(-p.Y, p.X)); // xoay 90° quanh gốc

            Assert.Equal(0, moved.OriginX, 6);
            Assert.Equal(1000, moved.OriginY, 6);
            Assert.Equal(System.Math.PI / 2, moved.Angle, 6);
            Assert.Equal(1000, grid.OriginX, 6);
        }

        [Fact]
        public void Swapping_Two_Names_Is_Allowed()
        {
            AxisGrid grid = Grid(bothEnds: false);

            GridSyncResult result = GridObjects.ApplyBubbleNames(grid, new[] { Attr("TRUC_D1", "2"), Attr("TRUC_D2", "1") });

            Assert.True(result.Ok);
            Assert.Equal("2", grid.Vertical[0].Name);
            Assert.Equal("1", grid.Vertical[1].Name);
        }
    }
}
