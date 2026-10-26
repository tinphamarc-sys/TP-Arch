using System.Linq;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Bóng trục là thuộc tính trên block lưới, sửa tên ở bóng → đổi tên trục (ADR-0011, spec interop I7c; lưới v2 — G1b).</summary>
    public class GridObjectsTests
    {
        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        private static GridSystem Grid(bool bothEnds = true)
        {
            var grid = new AxisGrid { BubbleBothEnds = bothEnds };
            grid.Vertical.Clear();
            grid.Horizontal.Clear();
            grid.Vertical.Add(new GridAxis("1", 0));
            grid.Vertical.Add(new GridAxis("2", 3600));
            grid.Horizontal.Add(new GridAxis("A", 0));
            grid.Horizontal.Add(new GridAxis("B", 4200));
            return GridMigration.FromAxisGrid(grid);
        }

        private static string Name(GridSystem system, string id) => system.FindAxis(id)!.Name;

        [Fact]
        public void Bubble_Tags_Round_Trip()
        {
            GridSystem system = Grid();
            Assert.Equal("TRUC_D1", GridObjects.BubbleTag(true, 0, false));
            Assert.Equal("TRUC_N2_2", GridObjects.BubbleTag(system, "v1-h1", end: true));
            Assert.True(GridObjects.TryParseTag("truc_n2_2", out string family, out int index, out bool end));
            Assert.Equal(GridObjects.HorizontalFamily, family);
            Assert.Equal(1, index);
            Assert.True(end);
            Assert.True(GridObjects.TryParseTag("TRUC_G3_4", out string group, out int third, out _));
            Assert.Equal("G3_", group);
            Assert.Equal(3, third);
            Assert.False(GridObjects.TryParseTag("TEN", out _, out _, out _));
            string id = GridObjects.NewBimId();
            Assert.StartsWith("grid:", id);
            Assert.NotEqual(id, GridObjects.NewBimId());
            Assert.StartsWith("TPA_LUOI_", GridObjects.BlockName(id));
        }

        [Fact]
        public void Layout_Has_One_Tag_Per_Bubble_Like_V1()
        {
            GridSystem system = Grid();
            GridLayoutResult layout = GridLayout.Compute(system, new GridLayoutOptions { BubbleRadius = 300 });

            var tags = layout.Axes.SelectMany(a => GridObjects.BubbleTags(system, a)).ToList();

            Assert.Equal(layout.Axes.Sum(a => a.Bubbles.Count), tags.Count);
            Assert.Equal(8, tags.Distinct().Count());
            Assert.Contains("TRUC_D2_2", tags);
            Assert.Equal(GridObjects.VerticalFamily, GridObjects.FamilyOf(system, "v1-v0"));
        }

        [Fact]
        public void Lone_And_Extra_Group_Axes_Get_Own_Family()
        {
            GridSystem system = Grid();
            system.Axes.Add(new GridAxisDef { Id = "2a", Name = "2a", Ref = "v1-v1", Offset = 1200 });

            Assert.Equal("TRUC_L1", GridObjects.BubbleTag(system, "2a", end: false));
            Assert.Equal("Tên trục lẻ thứ 1", GridObjects.BubblePrompt("TRUC_L1"));
        }

        [Fact]
        public void Rename_At_One_Bubble_Renames_Axis()
        {
            GridSystem system = Grid();

            GridSyncResult result = GridObjects.ApplyBubbleNames(system, new[] { Attr("TRUC_N2_2", " C ") });

            Assert.True(result.Changed);
            Assert.Equal("C", Name(system, "v1-h1"));
            Assert.Equal(("B", "C"), result.Renamed.Single());
        }

        [Fact]
        public void Duplicate_Or_Empty_Or_Mismatched_Names_Change_Nothing()
        {
            GridSystem system = Grid();

            Assert.False(GridObjects.ApplyBubbleNames(system, new[] { Attr("TRUC_D1", "2") }).Ok);
            Assert.False(GridObjects.ApplyBubbleNames(system, new[] { Attr("TRUC_D1", " ") }).Ok);
            Assert.False(GridObjects.ApplyBubbleNames(system, new[] { Attr("TRUC_D1", "5"), Attr("TRUC_D1_2", "6") }).Ok);
            Assert.Equal("1", Name(system, "v1-v0"));
        }

        [Fact]
        public void Rename_Finds_Axis_By_Old_Name_When_Index_Shifted()
        {
            var v1 = new AxisGrid();
            v1.Vertical.Clear();
            v1.Vertical.Add(new GridAxis("0", 0)); // lưới chung thêm trục đầu sau khi gửi file
            v1.Vertical.Add(new GridAxis("1", 3000));
            v1.Vertical.Add(new GridAxis("2", 3600));
            GridSystem system = GridMigration.FromAxisGrid(v1);

            var field = new FieldChange { Field = ChangeFields.AttributePrefix + "TRUC_D1", Before = "1", After = "1A" };
            Assert.True(GridObjects.ApplyBubbleNames(system, new[] { field }).Changed);
            Assert.Equal("0", Name(system, "v1-v0"));
            Assert.Equal("1A", Name(system, "v1-v1"));

            var gone = new FieldChange { Field = ChangeFields.AttributePrefix + "TRUC_D2", Before = "9", After = "9A" };
            Assert.False(GridObjects.ApplyBubbleNames(system, new[] { gone }).Ok);
        }

        [Fact]
        public void Renames_Apply_By_Old_Name_And_Swap()
        {
            GridSystem system = Grid();

            Assert.Equal(2, GridRenames.Apply(system, new[] { ("1", "2"), ("2", "1") }));
            Assert.Equal("2", Name(system, "v1-v0"));
            Assert.Equal("1", Name(system, "v1-v1"));
        }

        [Fact]
        public void Swapping_Two_Names_Is_Allowed()
        {
            GridSystem system = Grid(bothEnds: false);

            GridSyncResult result = GridObjects.ApplyBubbleNames(system, new[] { Attr("TRUC_D1", "2"), Attr("TRUC_D2", "1") });

            Assert.True(result.Ok);
            Assert.Equal("2", Name(system, "v1-v0"));
            Assert.Equal("1", Name(system, "v1-v1"));
        }
    }
}
