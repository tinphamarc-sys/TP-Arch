using System.Collections.Generic;
using TPArch.Core.Hatching;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class StandardsHarvestTests
    {
        [Fact]
        public void NewLayer_Copies_Layer_Style()
        {
            LayerDefinition? layer = StandardsHarvest.NewLayer("layer-9", "KT-KHUAT", 4, "", "HIDDEN", 25, 30, new List<LayerDefinition>());

            Assert.NotNull(layer);
            Assert.Equal("KT-KHUAT", layer!.Layer);
            Assert.Equal(4, layer.Color);
            Assert.Equal("HIDDEN", layer.Linetype);
            Assert.Equal(25, layer.LineWeight);
            Assert.Equal(30, layer.Transparency);
            Assert.True(layer.StyleSet);
        }

        [Fact]
        public void NewLayer_Continuous_Becomes_Empty_And_Existing_Is_Null()
        {
            var existing = new List<LayerDefinition> { new LayerDefinition("wall", "Tường", "A_Wall", 4) };

            Assert.Null(StandardsHarvest.NewLayer("x", "a_wall", 4, "", "Continuous", -3, 0, existing));
            Assert.Null(StandardsHarvest.NewLayer("x", "  ", 4, "", "", -3, 0, existing));
            Assert.Equal(string.Empty, StandardsHarvest.NewLayer("x", "KT-TUONG", 2, "", "Continuous", -3, 0, existing)!.Linetype);
        }

        [Fact]
        public void NewMaterial_Takes_Hatch_And_Computes_Paper_Spacing()
        {
            // ANSI31 acadiso: khoảng nét gốc 3,175; tỉ lệ 31,5 ở 1:50 → 2 mm khi in.
            MaterialDefinition? material = StandardsHarvest.NewMaterial("m1", "AR-PARQ1", 31.5, 370, 33, "wood", 3.175, 50, new List<MaterialDefinition>());

            Assert.NotNull(material);
            Assert.Equal("AR-PARQ1", material!.Hatch);
            Assert.Equal("AR-PARQ1", material.Name);
            Assert.Equal(2, material.HatchSpacing, 6);
            Assert.Equal(10, material.HatchAngle, 6);
            Assert.Equal(33, material.Color);
            Assert.Equal("wood", material.LayerId);
            Assert.Equal(31.5, material.HatchScale, 6);
        }

        [Fact]
        public void NewMaterial_Existing_Pattern_Is_Null()
        {
            var existing = new List<MaterialDefinition> { new MaterialDefinition("brick", "Tường gạch", "", "ANSI31", 1) };
            Assert.Null(StandardsHarvest.NewMaterial("m", "ansi31", 1, 0, 256, "", 3.175, 50, existing));
        }

        [Fact]
        public void PaperSpacing_Without_Native_Uses_Default()
        {
            Assert.Equal(HatchDensity.DefaultPaperSpacing, StandardsHarvest.PaperSpacing(10, null, 50));
            Assert.Equal(HatchDensity.DefaultPaperSpacing, StandardsHarvest.PaperSpacing(10, 3, 0));
        }
    }
}
