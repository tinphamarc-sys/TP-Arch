using System.Collections.Generic;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Nhận nuôi block đồ nội thất chưa có dữ liệu BIM (ADR-0011 I8b).</summary>
    public class FurnitureAdoptionTests
    {
        [Fact]
        public void Builtin_Block_Name_Gives_Kind_Size_And_Attributes_Override()
        {
            string name = FurnitureRules.BlockName("bed2", 1600, 2000);
            var attributes = new Dictionary<string, string> { [FurnitureAttributeTags.Name] = "Giường master", [FurnitureAttributeTags.Width] = "1800" };

            Furniture item = FurnitureAdoption.FromBlock(name, attributes, 0, 0)!;

            Assert.Equal(FurnitureSource.Builtin, item.Source);
            Assert.Equal("bed2", item.Key);
            Assert.Equal("Giường master", item.Name);
            Assert.Equal(1800, item.Width, 6);
            Assert.Equal(2000, item.Depth, 6);
            Assert.NotEmpty(item.Id);
        }

        [Fact]
        public void Library_File_And_Drawing_Blocks()
        {
            Furniture model = FurnitureAdoption.FromBlock("TPA_NTF_Phòng khách_Sofa_SF5_2200x850_0a1b2c3d", new Dictionary<string, string> { ["TEN"] = "Sofa băng" }, 0, 0,
                "Phòng khách\\Sofa\\SF5.dwg")!;
            Assert.Equal((2200.0, 850.0, "Sofa băng", "Phòng khách"), (model.Width, model.Depth, model.Name, model.Category));

            Furniture file = FurnitureAdoption.FromBlock("TPA_NTF_Sofa goc", null, 2400, 900, "Sofa goc.dwg")!;
            Assert.Equal(FurnitureSource.File, file.Source);
            Assert.Equal("Sofa goc.dwg", file.Key);
            Assert.Equal(2400, file.Width, 6);

            Furniture block = FurnitureAdoption.FromBlock("TU_BEP_CTY", null, 3000, 600)!;
            Assert.Equal(FurnitureSource.Drawing, block.Source);
            Assert.Equal("TU_BEP_CTY", block.Key);

            Assert.Null(FurnitureAdoption.FromBlock("  ", null, 0, 0));
        }

        [Theory]
        [InlineData("TPA_NT_SOFA3_2100x850", "sofa3", 2100, 850)]
        [InlineData("TPA_NT_BED1_1200x2000", "bed1", 1200, 2000)]
        public void Parse_Builtin_Name(string name, string kind, double width, double depth)
        {
            Assert.True(FurnitureAdoption.TryParseBuiltin(name, out string k, out double w, out double d));
            Assert.Equal(kind, k);
            Assert.Equal(width, w, 6);
            Assert.Equal(depth, d, 6);
            Assert.False(FurnitureAdoption.TryParseBuiltin("TPA_NTF_ABC", out _, out _, out _));
        }
    }
}
