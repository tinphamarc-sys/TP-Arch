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
        public void Copy_Keeps_Pattern_Density_Angle_And_Layer()
        {
            var source = new MaterialDefinition("glass", "Kính", "K", "AR-RROOF", 50) { HatchSpacing = 4, HatchAngle = 45, LayerId = LayerIds.Door };

            MaterialDefinition copy = MaterialRules.Copy(source, "material-x", "Kính (2)");

            Assert.Equal(("material-x", "Kính (2)", "K", "AR-RROOF", 50.0, 4.0, 45.0, LayerIds.Door),
                (copy.Id, copy.Name, copy.Code, copy.Hatch, copy.HatchScale, copy.HatchSpacing, copy.HatchAngle, copy.LayerId));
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
    }
}
