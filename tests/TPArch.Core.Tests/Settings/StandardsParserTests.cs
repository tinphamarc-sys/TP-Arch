using System.Linq;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class StandardsParserTests
    {
        [Fact]
        public void Parse_Repo_Standards_Reads_All_Sections()
        {
            ProjectSettings settings = TestStandards.Load();

            Assert.Equal(50, settings.DrawingScale);
            Assert.Equal(2.5, settings.PaperTextHeightMm);
            Assert.Equal(3600, settings.Levels.UpperSlabElevation);
            Assert.Equal(400, settings.Levels.BeamDepth);
            Assert.Equal(19, settings.Materials.Count); // bảng hatch vật liệu công ty (07/11) + kính / gương (30/11)
            Assert.Equal(6, settings.DoorTypes.Count);
            Assert.Equal(32, settings.Layers.Count); // bảng layer công ty (07/11): 12 bắt buộc + sàn / phòng / nội thất + tường BTCT, khung tên, nét thấy / khuất / mảnh + 6 layer vẽ tay + len / phào (28/11) + giật cấp / khe rèm / LED (29/11) + tim tường ẩn (01/12)
            Assert.NotNull(settings.FindLayer(LayerIds.WallCenter));
            Assert.NotNull(settings.FindLayer(LayerIds.Slab));
            Assert.NotNull(settings.FindLayer(LayerIds.Room));
            Assert.NotNull(settings.FindLayer(LayerIds.Furniture));
            Assert.Equal(2, settings.Naming.Rules.Count);
            Assert.Equal(120, settings.Construction.SlabThickness);
            Assert.Equal(2, settings.Construction.FloorLayers.Count);
        }

        [Fact]
        public void Parse_Repo_Standards_Is_Valid()
        {
            Assert.Empty(SettingsValidator.Validate(TestStandards.Load()));
        }

        [Fact]
        public void Parse_Reads_Material_Fields()
        {
            MaterialDefinition? fire = TestStandards.Load().FindMaterial("fire-wall");

            Assert.NotNull(fire);
            Assert.Equal("TCL", fire!.Code);
            Assert.Equal("ANSI38", fire.Hatch);
            Assert.Equal(200, fire.HatchScale);
            Assert.Equal(2, fire.HatchSpacing);
        }

        [Fact]
        public void Parse_Company_Hatch_Table()
        {
            ProjectSettings settings = TestStandards.Load();

            // Vật liệu đầu = vật liệu kiểu tường mặc định; giữ id cũ để tường đã vẽ không mất vật liệu.
            Assert.Equal("brick-fired", settings.Materials[0].Id);
            Assert.Equal("Tường gạch", settings.Materials[0].Name);
            Assert.Equal("ANSI31", settings.Materials[0].Hatch);
            Assert.Equal("BT-01", settings.FindMaterial("concrete")!.Hatch);
            Assert.Equal("DOTS", settings.FindMaterial("fill")!.Hatch);
            Assert.Equal("WOOD2", settings.FindMaterial("wood-cut")!.Hatch);
            Assert.Null(settings.FindMaterial("brick-unfired"));
            Assert.Null(settings.FindMaterial("aac"));
            Assert.Equal("GRAVEL", settings.FindMaterial("stone")!.Hatch);
            Assert.Null(settings.FindMaterial("panel")); // gộp vào "Tấm tường / panel"
            Assert.All(settings.Materials, m => Assert.True(m.HatchSpacing > 0, m.Id));
        }

        [Fact]
        public void Old_Material_Json_Without_Spacing_Gets_Default()
        {
            ProjectSettings settings = StandardsParser.Parse(name => name == StandardsParser.MaterialsFile
                ? "{\"materials\":[{\"id\":\"x\",\"name\":\"X\",\"code\":\"\",\"hatch\":\"ANSI31\",\"hatchScale\":200}]}"
                : null);

            Assert.Equal(Core.Hatching.HatchDensity.DefaultPaperSpacing, settings.FindMaterial("x")!.HatchSpacing);
        }

        [Fact]
        public void Parse_Company_Layer_Table()
        {
            ProjectSettings settings = TestStandards.Load();

            Assert.Equal("A_Wall", settings.GetLayer(LayerIds.WallEdge).Layer);
            Assert.Equal(35, settings.GetLayer(LayerIds.WallEdge).LineWeight);
            Assert.Equal("A_Structure slab", settings.GetLayer(LayerIds.WallStructure).Layer);
            Assert.Equal("A_Structure slab", settings.GetLayer(LayerIds.Column).Layer);
            Assert.Equal("A_Structure slab", settings.GetLayer(LayerIds.Beam).Layer);
            Assert.Equal("ACAD_ISO04W100", settings.GetLayer(LayerIds.WallAxis).Linetype);
            Assert.Equal(20, settings.GetLayer(LayerIds.WallHatch).Transparency);
            Assert.Equal("179,89,0", settings.GetLayer(LayerIds.Border).TrueColor);
            Assert.All(settings.Layers, l => Assert.StartsWith("A_", l.Layer));
        }

        [Fact]
        public void Old_Layer_Json_Gets_Default_Style()
        {
            ProjectSettings settings = StandardsParser.Parse(name => name == StandardsParser.LayersFile
                ? "{\"layers\":[{\"id\":\"dim\",\"name\":\"Dim\",\"layer\":\"TPA_DIM\",\"color\":8}]}"
                : null);

            LayerDefinition dim = settings.GetLayer(LayerIds.Dim);
            Assert.Equal(string.Empty, dim.TrueColor);
            Assert.Equal(string.Empty, dim.Linetype);
            Assert.Equal(LayerStyles.DefaultLineWeight, dim.LineWeight);
            Assert.Equal(0, dim.Transparency);
        }

        [Fact]
        public void Parse_Empty_Hatch_Means_No_Hatch()
        {
            Assert.False(TestStandards.Load().FindMaterial("wall-panel")!.HasHatch);
        }

        [Fact]
        public void Parse_Wall_Naming_Rule_Matches_Video_Default()
        {
            NamingRule? rule = TestStandards.Load().FindNamingRule(NamingObjectTypes.Wall);

            Assert.NotNull(rule);
            Assert.Equal("T", rule!.Prefix);
            Assert.Equal(NamingGrouping.SameSize, rule.Grouping);
            Assert.Equal("{name}.{n}", rule.InstanceFormat);
        }

        [Fact]
        public void Parse_Missing_Files_Uses_Code_Defaults()
        {
            ProjectSettings settings = StandardsParser.Parse(_ => null);

            Assert.Equal(50, settings.DrawingScale);
            Assert.Equal(3200, SettingsRules.WallHeight(settings));
            Assert.Empty(settings.Materials);
        }

        [Fact]
        public void Parse_Missing_Member_Keeps_Default()
        {
            ProjectSettings settings = StandardsParser.Parse(name =>
                name == StandardsParser.MaterialsFile ? "{\"materials\":[{\"id\":\"x\",\"name\":\"X\"}]}" : null);

            MaterialDefinition material = settings.Materials.Single();
            Assert.Equal(200, material.HatchScale);
            Assert.Equal(string.Empty, material.Hatch);
        }

        [Fact]
        public void Parse_Bad_Json_Throws_With_File_Name()
        {
            var ex = Assert.Throws<System.IO.InvalidDataException>(() =>
                StandardsParser.Parse(name => name == StandardsParser.LayersFile ? "{ not json" : null));

            Assert.Contains(StandardsParser.LayersFile, ex.Message);
        }
    }
}
