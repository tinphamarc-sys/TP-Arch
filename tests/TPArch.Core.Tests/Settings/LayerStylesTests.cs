using System.Linq;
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

        [Theory]
        [InlineData(-3, "Mặc định")]
        [InlineData(35, "0.35 mm")]
        [InlineData(0, "0.00 mm")]
        public void LineWeightText_Shows_Mm_Or_Default(int weight, string expected)
        {
            Assert.Equal(expected, LayerStyles.LineWeightText(weight));
        }

        [Theory]
        [InlineData(-5, 0)]
        [InlineData(40, 40)]
        [InlineData(95, 90)]
        public void ClampTransparency_Keeps_0_To_90(int input, int expected)
        {
            Assert.Equal(expected, LayerStyles.ClampTransparency(input));
        }

        [Theory]
        [InlineData(255, 0)]
        [InlineData(0, 90)]
        [InlineData(153, 40)]
        public void TransparencyPercent_Converts_Alpha_And_Clamps(int alpha, int expected)
        {
            Assert.Equal(expected, LayerStyles.TransparencyPercent((byte)alpha));
        }

        [Fact]
        public void CommonLinetypes_Start_With_Continuous_And_Every_Dashed_Type_Loads()
        {
            Assert.Equal("Continuous", LayerStyles.CommonLinetypes[0]);
            Assert.Null(LayerStyles.LinetypeToLoad(LayerStyles.CommonLinetypes[0]));
            Assert.All(LayerStyles.CommonLinetypes.Skip(1), t => Assert.Equal(t, LayerStyles.LinetypeToLoad(t)));
        }

        [Fact]
        public void Applies_Defaults_On_Existing_Layer_Only_When_Style_Set_In_Tab()
        {
            var plain = new LayerDefinition("wall", "Tường", "A_Wall", 4);
            Assert.False(LayerStyles.AppliesLinetype(true, plain));
            Assert.False(LayerStyles.AppliesLineWeight(true, plain));
            Assert.False(LayerStyles.AppliesTransparency(true, plain));
            Assert.True(LayerStyles.AppliesLinetype(false, plain));
            Assert.True(LayerStyles.AppliesLineWeight(false, plain));
            Assert.True(LayerStyles.AppliesTransparency(false, plain));

            var set = plain.Clone();
            set.StyleSet = true;
            Assert.True(set.Clone().StyleSet);
            Assert.True(LayerStyles.AppliesLinetype(true, set));
            Assert.True(LayerStyles.AppliesLineWeight(true, set));
            Assert.True(LayerStyles.AppliesTransparency(true, set));
        }

        [Fact]
        public void Applies_Declared_Values_On_Existing_Layer()
        {
            var declared = new LayerDefinition("hidden", "Nét khuất", "A_Hidden", 8) { Linetype = "DASHED", LineWeight = 13, Transparency = 30 };
            Assert.True(LayerStyles.AppliesLinetype(true, declared));
            Assert.True(LayerStyles.AppliesLineWeight(true, declared));
            Assert.True(LayerStyles.AppliesTransparency(true, declared));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-2, 1)]
        [InlineData(0.5, 0.5)]
        [InlineData(2, 2)]
        [InlineData(0.001, LayerStyles.MinLinetypeFactor)]
        [InlineData(1000, LayerStyles.MaxLinetypeFactor)]
        [InlineData(double.NaN, 1)]
        [InlineData(double.PositiveInfinity, 1)]
        public void LinetypeFactor_Unset_Is_One_And_Clamped(double stored, double expected)
        {
            Assert.Equal(expected, LayerStyles.LinetypeFactor(stored), 9);
            Assert.Equal(expected, LayerStyles.LinetypeFactor(new LayerDefinition { LinetypeScale = stored }), 9);
        }

        [Fact]
        public void LinetypeFactor_Of_Missing_Layer_Is_One()
        {
            Assert.Equal(1, LayerStyles.LinetypeFactor((LayerDefinition?)null));
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(1.0004, 0)]
        [InlineData(0.5, 0.5)]
        [InlineData(0.33333, 0.333)]
        [InlineData(500, LayerStyles.MaxLinetypeFactor)]
        public void StoredLinetypeFactor_Keeps_One_As_Unset(double typed, double expected)
        {
            Assert.Equal(expected, LayerStyles.StoredLinetypeFactor(typed), 9);
        }

        [Theory]
        [InlineData(50, 1, 0.5, 25)]   // nét 1:100 (gạch × 50) — đặt hệ số 0,5 → 25
        [InlineData(25, 0.5, 2, 100)]  // 0,5 → 2: bỏ hệ số cũ rồi nhân hệ số mới
        [InlineData(3, 0, 1, 3)]       // 0 = chưa đặt = 1 → không đổi
        [InlineData(0, 1, 2, 2)]       // độ giãn 0 / sai coi như 1
        public void RescaleLinetype_Swaps_Only_The_Layer_Factor(double current, double oldFactor, double newFactor, double expected)
        {
            Assert.Equal(expected, LayerStyles.RescaleLinetype(current, oldFactor, newFactor), 9);
        }

        [Fact]
        public void RescaleLinetype_Round_Trip_Returns_Original()
        {
            double scaled = LayerStyles.RescaleLinetype(37.5, 1, 0.3);
            Assert.Equal(37.5, LayerStyles.RescaleLinetype(scaled, 0.3, 1), 9);
        }

        [Fact]
        public void LinetypeScale_Is_Cloned_And_Validated()
        {
            var layer = new LayerDefinition("hidden", "Nét khuất", "A_Hidden", 8) { LinetypeScale = 0.5 };
            Assert.Equal(0.5, layer.Clone().LinetypeScale);

            ProjectSettings settings = TestStandards.Load();
            Assert.DoesNotContain(SettingsValidator.Validate(settings), e => e.Contains("độ giãn nét"));
            settings.Layers.Add(new LayerDefinition("bad", "Sai", "A_Bad", 7) { LinetypeScale = -1 });
            Assert.Contains(SettingsValidator.Validate(settings), e => e.Contains("độ giãn nét"));
        }
    }
}
