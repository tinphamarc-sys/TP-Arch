using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Đường cắt bằng block động ký hiệu mặt cắt của công ty (ADR-0011, spec interop I8d).</summary>
    public class SectionCutBlocksTests
    {
        private static readonly DynamicParameterInfo[] Parameters =
        {
            new DynamicParameterInfo("Angle1", DynamicParameterKind.Angle),
            new DynamicParameterInfo("Distance1", DynamicParameterKind.Distance, 6000),
            new DynamicParameterInfo("Flip state1", DynamicParameterKind.Flip),
        };

        private static SectionCutBlockMap Map() =>
            SectionCutBlocks.Suggest("NT_Ky hieu cat doi", Parameters, new[] { "BANVE", "ky hieu" });

        [Fact]
        public void Suggest_Finds_Length_Flip_And_Name_But_Not_Sheet()
        {
            SectionCutBlockMap map = Map();

            Assert.True(map.Enabled);
            Assert.Equal("Distance1", map.LengthParam);
            Assert.Equal("Flip state1", map.FlipParam);
            Assert.Equal("ky hieu", map.NameAttribute);
            Assert.Equal(string.Empty, map.NameEndAttribute);
            Assert.Contains("dài = Distance1", map.Describe());
        }

        [Fact]
        public void Values_Set_Length_And_Flip_By_Look_Side()
        {
            SectionCutBlockMap map = Map();
            var cut = new SectionCut { SectionId = "s1", Name = "B", Length = 7200, LookLeft = false };

            Dictionary<string, double> values = SectionCutBlocks.Values(cut, map);

            Assert.Equal(7200, values["Distance1"], 6);
            Assert.Equal(1, values["Flip state1"], 6); // chưa lật nhìn trái → nhìn phải phải lật
            Assert.Equal("B", SectionCutBlocks.Attributes(cut, map)["ky hieu"]);
        }

        [Fact]
        public void Read_Combines_Flip_Mirror_And_Scale()
        {
            SectionCutBlockMap map = Map();
            var parameters = new Dictionary<string, double> { ["distance1"] = 5000, ["Flip state1"] = 1 };

            (double length, bool lookLeft) = SectionCutBlocks.Read(map, parameters, -1, mirrored: false, fallbackLength: 1);
            Assert.Equal(5000, length, 6);
            Assert.False(lookLeft);

            (_, bool mirroredLook) = SectionCutBlocks.Read(map, parameters, 1, mirrored: true, fallbackLength: 1);
            Assert.True(mirroredLook);

            (double fallback, _) = SectionCutBlocks.Read(new SectionCutBlockMap { BlockName = "X" }, null, 2, false, 3000);
            Assert.Equal(6000, fallback, 6);
        }

        [Fact]
        public void Name_Attribute_Edit_Becomes_Cut_Name_Field()
        {
            SectionCutBlockMap map = Map();
            var fields = new[]
            {
                new FieldChange { Field = ChangeFields.AttributePrefix + "KY HIEU", Before = "A", After = "C" },
                new FieldChange { Field = ChangeFields.AttributePrefix + "BANVE", Before = "KT-01", After = "KT-05" },
            };

            List<FieldChange> cutFields = SectionCutBlocks.ToCutFields(map, fields);
            var cut = new SectionCut { SectionId = "s1", Name = "A" };

            Assert.Single(cutFields);
            Assert.Single(SectionCutBlocks.ToCutFields(map,
                new[] { new FieldChange { Field = ChangeFields.AttributePrefix + ViewSymbolAttributeTags.CutNameEnd, Before = "A", After = "D" } }));
            Assert.True(SymbolObjects.ApplyCutName(cut, cutFields).Changed);
            Assert.Equal("C", cut.Name);
        }

        [Fact]
        public void Project_Without_Block_Reads_As_Tool_Cut()
        {
            ProjectModel project = JsonCodec.Deserialize<ProjectModel>(JsonCodec.Serialize(new ProjectModel()));

            Assert.False(project.SectionCutBlock.Enabled);
            Assert.True(project.SectionCutBlock.LooksLeft);
        }
    }
}
