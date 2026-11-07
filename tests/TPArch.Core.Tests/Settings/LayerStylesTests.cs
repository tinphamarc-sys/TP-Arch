using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class LayerStylesTests
    {
        [Theory]
        [InlineData("179,89,0", 179, 89, 0)]
        [InlineData(" 12, 0 ,255 ", 12, 0, 255)]
        public void ParseTrueColor_Reads_Rgb(string text, byte r, byte g, byte b)
        {
            Assert.Equal(((byte)r, (byte)g, (byte)b), LayerStyles.ParseTrueColor(text));
        }

        [Theory]
        [InlineData("")]
        [InlineData("179,89")]
        [InlineData("300,0,0")]
        [InlineData("a,b,c")]
        public void ParseTrueColor_Rejects_Bad_Text(string text)
        {
            Assert.Null(LayerStyles.ParseTrueColor(text));
        }

        [Theory]
        [InlineData("", null)]
        [InlineData("Continuous", null)]
        [InlineData("CONTINOUS", null)] // lỗi gõ trong bảng công ty
        [InlineData("DASHED", "DASHED")]
        [InlineData(" ACAD_ISO04W100 ", "ACAD_ISO04W100")]
        public void LinetypeToLoad_Treats_Continuous_As_Solid(string text, string? expected)
        {
            Assert.Equal(expected, LayerStyles.LinetypeToLoad(text));
        }

        [Theory]
        [InlineData(35, 35)]
        [InlineData(36, 35)]
        [InlineData(10, 9)]
        [InlineData(-3, LayerStyles.DefaultLineWeight)]
        public void NearestLineWeight_Snaps_To_AutoCAD_Values(int input, int expected)
        {
            Assert.Equal(expected, LayerStyles.NearestLineWeight(input));
        }

        [Theory]
        [InlineData(0, 255)]
        [InlineData(20, 204)]
        [InlineData(200, 26)]
        public void Alpha_From_Transparency(int percent, byte alpha)
        {
            Assert.Equal(alpha, LayerStyles.Alpha(percent));
        }

        [Fact]
        public void WallEdgeFor_Concrete_Uses_Structure_Layer_Only_When_Defined()
        {
            var settings = new ProjectSettings();
            Assert.Equal(LayerIds.WallEdge, LayerIds.WallEdgeFor(settings, ConstructionMaterials.Concrete));

            settings.Layers.Add(new LayerDefinition(LayerIds.WallStructure, "Tường BTCT", "A_structure wall", 1));
            Assert.Equal(LayerIds.WallStructure, LayerIds.WallEdgeFor(settings, ConstructionMaterials.Concrete));
            Assert.Equal(LayerIds.WallEdge, LayerIds.WallEdgeFor(settings, "brick-fired"));
        }

        [Fact]
        public void Validator_Checks_True_Color_And_Transparency()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.GetLayer(LayerIds.Border).TrueColor = "1,2";
            settings.GetLayer(LayerIds.Furniture).Transparency = 95;

            var errors = SettingsValidator.Validate(settings);

            Assert.Contains(errors, e => e.Contains("R,G,B"));
            Assert.Contains(errors, e => e.Contains("trong suốt"));
        }

        [Fact]
        public void Clone_Copies_Style()
        {
            var layer = new LayerDefinition("x", "X", "A_X", 3) { TrueColor = "1,2,3", Linetype = "DASHED", LineWeight = 50, Transparency = 20 };

            LayerDefinition copy = layer.Clone();

            Assert.Equal("1,2,3", copy.TrueColor);
            Assert.Equal("DASHED", copy.Linetype);
            Assert.Equal(50, copy.LineWeight);
            Assert.Equal(20, copy.Transparency);
        }
    }
}
