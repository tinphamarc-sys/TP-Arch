using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class MaterialRulesTests
    {
        [Fact]
        public void CopyName_Adds_First_Free_Number_Keeping_Slashes()
        {
            Assert.Equal("Tấm tường / panel (2)", MaterialRules.CopyName("Tấm tường / panel", new[] { "Tấm tường / panel" }));
            Assert.Equal("Gỗ (3)", MaterialRules.CopyName("Gỗ", new[] { "Gỗ", "gỗ (2)" }));
        }

        [Fact]
        public void CopyName_Of_A_Copy_Does_Not_Stack_Numbers()
        {
            Assert.Equal("Đá (3)", MaterialRules.CopyName("Đá (2)", new[] { "Đá", "Đá (2)" }));
            Assert.Equal("Vật liệu (2)", MaterialRules.CopyName("  ", null));
        }

        [Fact]
        public void Copy_Keeps_Pattern_Density_Angle_Layer_And_Color()
        {
            var source = new MaterialDefinition("glass", "Kính", "K", "AR-RROOF", 50) { HatchSpacing = 4, HatchAngle = 45, LayerId = LayerIds.Door, Color = 1 };

            MaterialDefinition copy = MaterialRules.Copy(source, "material-x", "Kính (2)");

            Assert.Equal(("material-x", "Kính (2)", "K", "AR-RROOF", 50.0, 4.0, 45.0, LayerIds.Door, (short)1),
                (copy.Id, copy.Name, copy.Code, copy.Hatch, copy.HatchScale, copy.HatchSpacing, copy.HatchAngle, copy.LayerId, copy.Color));
        }

        [Fact]
        public void Empty_Layer_Is_Not_Written_So_Old_Set_Stamp_Stays()
        {
            ProjectSettings settings = TestStandards.Load();
            string before = StandardsSets.Stamp(settings);

            foreach (MaterialDefinition m in settings.Materials)
            {
                m.LayerId = "  ";
            }

            Assert.Equal(before, StandardsSets.Stamp(settings));
            Assert.DoesNotContain("layerId", JsonCodec.Serialize(settings));
        }

        [Fact]
        public void Material_Layer_Survives_Round_Trip_And_Resolves_Only_Normal_Layers()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.Materials[0].LayerId = LayerIds.Text;
            settings.Materials[1].LayerId = LayerIds.Skirting; // layer hệ thống → theo layer hatch
            settings.Materials[2].LayerId = "khong-co";

            ProjectSettings copy = SettingsStorage.Clone(settings);

            Assert.Equal(LayerIds.Text, copy.Materials[0].LayerId);
            Assert.Equal(settings.FindLayer(LayerIds.Text)!.Layer, LayerGroups.Find(copy.Layers, copy.Materials[0].LayerId)!.Layer);
            Assert.Null(LayerGroups.Find(copy.Layers, copy.Materials[1].LayerId));
            Assert.Null(LayerGroups.Find(copy.Layers, copy.Materials[2].LayerId));
            Assert.Null(LayerGroups.Find(copy.Layers, copy.Materials[3].LayerId));
            Assert.Equal(string.Empty, copy.Materials[3].LayerId);
        }

        [Fact]
        public void Color_Defaults_To_ByLayer_And_Is_Not_Written_So_Old_Set_Stamp_Stays()
        {
            ProjectSettings settings = TestStandards.Load();
            string before = StandardsSets.Stamp(settings);

            Assert.All(settings.Materials, m => Assert.Equal(MaterialColors.ByLayer, m.Color));
            foreach (MaterialDefinition m in settings.Materials)
            {
                m.Color = MaterialColors.ByLayer;
            }

            Assert.Equal(before, StandardsSets.Stamp(settings));
            Assert.DoesNotContain("\"color\"", JsonCodec.Serialize(settings.Materials));
        }

        [Fact]
        public void Color_Survives_Round_Trip_And_Odd_Numbers_Fall_Back_To_ByLayer()
        {
            ProjectSettings settings = TestStandards.Load();
            settings.Materials[0].Color = 1;
            settings.Materials[1].Color = MaterialColors.ByBlock;
            settings.Materials[2].Color = 300;
            settings.Materials[3].Color = -5;

            ProjectSettings copy = SettingsStorage.Clone(settings);

            Assert.Equal((short)1, copy.Materials[0].Color);
            Assert.Equal(MaterialColors.ByBlock, copy.Materials[1].Color);
            Assert.Equal(MaterialColors.ByLayer, copy.Materials[2].Color);
            Assert.Equal(MaterialColors.ByLayer, copy.Materials[3].Color);
            Assert.NotEqual(StandardsSets.Stamp(TestStandards.Load()), StandardsSets.Stamp(settings));
        }

        [Theory]
        [InlineData((short)256, "ByLayer", "BYLAYER")]
        [InlineData((short)0, "ByBlock", "BYBLOCK")]
        [InlineData((short)1, "Màu 1", "1")]
        [InlineData((short)255, "Màu 255", "255")]
        [InlineData((short)999, "ByLayer", "BYLAYER")]
        public void Color_Label_And_Hatch_Variable(short color, string label, string variable)
        {
            Assert.Equal(label, MaterialColors.Label(color));
            Assert.Equal(variable, MaterialColors.HatchVariable(color));
        }

        [Fact]
        public void Same_Hatch_Variable_Ignores_Case_And_Reads_Current_Color_When_Use_Current()
        {
            Assert.True(MaterialColors.SameHatchVariable("ByLayer", "1", MaterialColors.ByLayer));
            Assert.True(MaterialColors.SameHatchVariable(" 7 ", "BYLAYER", 7));
            Assert.True(MaterialColors.SameHatchVariable(".", "BYLAYER", MaterialColors.ByLayer)); // mặc định AutoCAD: khỏi đổi HPCOLOR
            Assert.False(MaterialColors.SameHatchVariable(".", "1", MaterialColors.ByLayer));
            Assert.True(MaterialColors.SameHatchVariable(string.Empty, "1", 1));
            Assert.False(MaterialColors.SameHatchVariable(null, null, 1));
        }
    }
}
