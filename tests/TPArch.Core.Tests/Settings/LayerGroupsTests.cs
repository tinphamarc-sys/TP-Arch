using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class LayerGroupsTests
    {
        private static LayerDefinition L(string id, string layer) => new LayerDefinition(id, id, layer, 7);

        [Fact]
        public void SortByName_Orders_A_To_Z_Ignoring_Case_With_Numbers_By_Value_And_Unnamed_Last()
        {
            var rows = new[] { L("a", "A_Wall"), L("b", ""), L("c", "a_door"), L("d", "A_Layer10"), L("e", "A_Layer2"), L("f", "A_Grid") };

            var sorted = LayerGroups.SortByName(LayerGroups.Group(rows, r => r.Id, r => r.Layer));

            Assert.Equal(new[] { "a_door", "A_Grid", "A_Layer2", "A_Layer10", "A_Wall", "" }, sorted.Select(g => g.Layer));
        }

        [Fact]
        public void SortByName_Keeps_Original_Order_For_Equal_Names_In_Different_Groups()
        {
            var rows = new[] { L(LayerIds.Skirting, "A_Len"), L("layer-x", "a_len") };

            var sorted = LayerGroups.SortByName(LayerGroups.Group(rows, r => r.Id, r => r.Layer));

            Assert.True(sorted[0].IsSystem);
            Assert.False(sorted[1].IsSystem);
        }

        [Fact]
        public void NaturalOrder_Compares_Numbers_By_Value_Even_Very_Long()
        {
            Assert.True(NaturalOrder.Instance.Compare("D2", "D10") < 0);
            Assert.True(NaturalOrder.Instance.Compare("D10", "S1") < 0);
            Assert.Equal(0, NaturalOrder.Instance.Compare("a_wall", "A_WALL"));
            Assert.True(NaturalOrder.Instance.Compare("L99999999999999999999999999999999", "L100000000000000000000000000000000") < 0);
            Assert.True(NaturalOrder.Instance.Compare("L007", "L8") < 0);
        }

        [Fact]
        public void Group_Merges_Same_Layer_Name_Keeping_First_Order()
        {
            var rows = new[]
            {
                L(LayerIds.WallEdge, "A_Wall"),
                L(LayerIds.Column, "A_Structure slab"),
                L(LayerIds.Text, "A_Text"),
                L(LayerIds.Beam, "a_structure SLAB "),
            };

            var groups = LayerGroups.Group(rows, r => r.Id, r => r.Layer);

            Assert.Equal(new[] { "A_Wall", "A_Structure slab", "A_Text" }, groups.Select(g => g.Layer));
            Assert.Equal(new[] { LayerIds.Column, LayerIds.Beam }, groups[1].Members.Select(m => m.Id));
            Assert.All(groups, g => Assert.False(g.IsSystem));
        }

        [Fact]
        public void Group_Keeps_System_Layers_Apart_Even_With_Same_Name()
        {
            var rows = new[] { L(LayerIds.Skirting, "A_Len"), L("layer-x", "A_Len"), L(LayerIds.WallCenter, "A_Wall_Center") };

            var groups = LayerGroups.Group(rows, r => r.Id, r => r.Layer);

            Assert.Equal(3, groups.Count);
            Assert.True(groups[0].IsSystem);
            Assert.False(groups[1].IsSystem);
            Assert.True(groups[2].IsSystem);
        }

        [Fact]
        public void Group_Does_Not_Merge_Blank_Layer_Names()
        {
            var groups = LayerGroups.Group(new[] { L("a", " "), L("b", "") }, r => r.Id, r => r.Layer);

            Assert.Equal(2, groups.Count);
        }

        [Theory]
        [InlineData(LayerIds.WallCenter, true)]
        [InlineData(LayerIds.Skirting, true)]
        [InlineData(LayerIds.Cornice, true)]
        [InlineData(LayerIds.CeilingStep, true)]
        [InlineData(LayerIds.CeilingCurtain, true)]
        [InlineData(LayerIds.CeilingLed, true)]
        [InlineData(LayerIds.WallEdge, false)]
        [InlineData(LayerIds.Dim, false)]
        [InlineData("layer-1234", false)]
        [InlineData(null, false)]
        public void IsSystem_Matches_Spec_List(string? id, bool expected)
        {
            Assert.Equal(expected, LayerIds.IsSystem(id));
        }

        [Fact]
        public void ShouldApply_Creates_Normal_But_Only_Updates_Existing_System_Layers()
        {
            Assert.True(LayerGroups.ShouldApply(L(LayerIds.WallEdge, "A_Wall"), existsInDrawing: false));
            Assert.True(LayerGroups.ShouldApply(L(LayerIds.WallEdge, "A_Wall"), existsInDrawing: true));
            Assert.False(LayerGroups.ShouldApply(L(LayerIds.Skirting, "A_Len"), existsInDrawing: false));
            Assert.True(LayerGroups.ShouldApply(L(LayerIds.Skirting, "A_Len"), existsInDrawing: true));
            Assert.False(LayerGroups.ShouldApply(L(LayerIds.WallEdge, " "), existsInDrawing: false));
        }

        [Fact]
        public void Route_Defaults_To_Dim_And_Hatch_Layers()
        {
            ProjectSettings settings = TestStandards.Load();

            Assert.Equal("A_Dim", LayerGroups.RouteValue(settings, settings.DimLayer));
            Assert.Equal("A_Hatch", LayerGroups.RouteValue(settings, settings.HatchLayer));
        }

        [Fact]
        public void Route_Empty_Missing_Or_System_Means_Use_Current()
        {
            ProjectSettings settings = TestStandards.Load();

            Assert.Equal(LayerGroups.UseCurrent, LayerGroups.RouteValue(settings, string.Empty));
            Assert.Equal(LayerGroups.UseCurrent, LayerGroups.RouteValue(settings, "khong-co"));
            Assert.Equal(LayerGroups.UseCurrent, LayerGroups.RouteValue(settings, LayerIds.Skirting));
            Assert.Equal("A_Wall", LayerGroups.RouteValue(settings, LayerIds.WallEdge));
        }

        [Fact]
        public void Default_Route_Is_Not_Written_So_Old_Set_Stamp_Stays()
        {
            ProjectSettings settings = TestStandards.Load();
            string before = StandardsSets.Stamp(settings);

            settings.DimLayer = LayerIds.Dim;
            settings.HatchLayer = LayerIds.WallHatch;

            Assert.Null(settings.DimLayerId);
            Assert.Null(settings.HatchLayerId);
            Assert.Equal(before, StandardsSets.Stamp(settings));
            Assert.DoesNotContain("dimLayer", JsonCodec.Serialize(settings));
        }

        [Fact]
        public void Route_Choice_Survives_Round_Trip()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.DimLayer = LayerIds.Text;
            settings.HatchLayer = string.Empty;

            ProjectSettings copy = SettingsStorage.Clone(settings);

            Assert.Equal(LayerIds.Text, copy.DimLayer);
            Assert.Equal(string.Empty, copy.HatchLayer);
            Assert.Equal(LayerGroups.UseCurrent, LayerGroups.RouteValue(copy, copy.HatchLayer));
        }

        [Fact]
        public void Old_Illustrator_Default_Name_Is_Lowercased_On_Read_Only_For_Tool_Rows()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.FindLayer(LayerIds.Illustrator)!.Layer = "A_Illustrator";
            settings.FindLayer(LayerIds.FinishInner)!.Layer = "A_Illustrator";
            settings.Layers.Add(L("layer-x", "A_Illustrator"));

            ProjectSettings read = SettingsStorage.Clone(settings);

            Assert.Equal("A_illustrator", read.FindLayer(LayerIds.Illustrator)!.Layer);
            Assert.Equal("A_illustrator", read.FindLayer(LayerIds.FinishInner)!.Layer);
            Assert.Equal("A_Illustrator", read.FindLayer("layer-x")!.Layer); // layer người dùng tự thêm giữ nguyên
            Assert.Equal("A_illustrator", TestStandards.Load().FindLayer(LayerIds.FinishOuter)!.Layer);
        }

        [Fact]
        public void Default_Standards_Have_Each_System_Layer_And_No_Duplicate_Tiles_Out_Of_Order()
        {
            ProjectSettings settings = TestStandards.Load();
            var groups = LayerGroups.Group(settings.Layers, l => l.Id, l => l.Layer);

            Assert.All(LayerIds.SystemIds, id => Assert.NotNull(settings.FindLayer(id)));
            Assert.Equal(LayerIds.SystemIds.Count, groups.Count(g => g.IsSystem));

            // Mặc định xếp gọn: các dòng chung layer nằm liền nhau → mỗi tên layer chỉ một ô, hệ thống ở cuối.
            var names = settings.Layers.Select(l => l.Layer).ToList();
            Assert.Equal(names.Distinct().Count(), groups.Count);
            Assert.All(groups.SkipWhile(g => !g.IsSystem), g => Assert.True(g.IsSystem));
        }
    }
}
