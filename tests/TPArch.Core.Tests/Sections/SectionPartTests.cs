using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionPartTests
    {
        [Fact]
        public void Storage_KeepsEverything()
        {
            var part = new SectionPart
            {
                Id = "a1", Kind = SolidKinds.Beam, View = DrawViews.Elevation, TypeId = "t", Code = "D200x400", MaterialId = "concrete", Width = 200, Height = 400, Cover = 120, Align = -1,
                Along = true, Scale = 25,
            };
            part.SetLayer(SectionSides.Bottom, 15);
            SectionPart copy = SectionPartStorage.Serializer.Unwrap(SectionPartStorage.Serializer.Wrap(part));
            Assert.Equal(JsonCodec.Serialize(part), JsonCodec.Serialize(copy));
            Assert.Equal(15, copy.LayerAt(SectionSides.Bottom));
            Assert.Equal(0, copy.LayerAt(SectionSides.Top));
        }

        [Fact]
        public void BrokenData_FallsBackToUsableValues()
        {
            SectionPart part = JsonCodec.Deserialize<SectionPart>("{\"view\":\"x\",\"align\":7,\"layers\":[null,{\"side\":\"left\",\"t\":0}]}");
            Assert.True(part.IsWall);
            Assert.True(part.IsCut);
            Assert.Equal(1, part.Align);
            Assert.Empty(part.Layers);
            Assert.Equal(string.Empty, part.Id);
            Assert.Equal(50, part.Scale);
        }

        [Fact]
        public void SetLayer_ReplacesOrRemoves()
        {
            var part = new SectionPart();
            part.SetLayer(SectionSides.Left, 15);
            part.SetLayer(SectionSides.Left, 20);
            Assert.Single(part.Layers);
            Assert.Equal(20, part.LayerAt(SectionSides.Left));
            part.SetLayer(SectionSides.Left, 0);
            Assert.Empty(part.Layers);
        }

        [Fact]
        public void Title_SaysWhatAndWhere()
        {
            Assert.Equal("Dầm · mặt cắt", SectionPartNames.Title(new SectionPart { Kind = SolidKinds.Beam }));
            Assert.Equal("Tường · mặt đứng", SectionPartNames.Title(new SectionPart { View = DrawViews.Elevation }));
        }
    }
}
