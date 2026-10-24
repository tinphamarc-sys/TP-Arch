using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Hatching;
using Xunit;

namespace TPArch.Core.Tests.Hatching
{
    public class HatchPatternTests
    {
        private const string Sample = @";; Mẫu thử giống acad.pat
*SOLID, Solid fill
45, 0,0, 0,.125
*ANSI31, ANSI Iron, Brick, Stone masonry
45, 0,0, 0,.125
*CROSS,Series of crosses
0, 0,0, .25,.25, .125,-.375
90, .0625,-.0625, .25,.25, .125,-.375
*BROKEN
bad, line, here
0, 0,0, 0,1
";

        [Fact]
        public void Parse_Reads_Names_Descriptions_And_Families()
        {
            List<HatchPattern> patterns = PatFileParser.Parse(Sample);

            Assert.Equal(new[] { "SOLID", "ANSI31", "CROSS", "BROKEN" }, patterns.Select(p => p.Name));
            Assert.Equal("ANSI Iron, Brick, Stone masonry", patterns[1].Description);
            Assert.Equal(2, patterns[2].Families.Count);
            Assert.Equal(new[] { 0.125, -0.375 }, patterns[2].Families[1].Dashes);
            Assert.Single(patterns[3].Families); // dòng lỗi bị bỏ qua
        }

        [Fact]
        public void Solid_Has_No_Segments()
        {
            HatchPattern solid = PatFileParser.Parse(Sample)[0];

            Assert.True(solid.IsSolid);
            Assert.Empty(HatchPreviewGeometry.Generate(solid, 1));
        }

        [Fact]
        public void Ansi31_Gives_Diagonal_Lines_Inside_Window()
        {
            HatchPattern ansi31 = PatFileParser.Parse(Sample)[1];
            double size = HatchPreviewGeometry.SuggestWindow(ansi31);
            List<Segment2> segments = HatchPreviewGeometry.Generate(ansi31, size);

            Assert.Equal(1, size, 9); // 8 × 0.125
            Assert.Equal(11, segments.Count);
            Assert.All(segments, s =>
            {
                Assert.InRange(s.Start.X, -1e-9, size + 1e-9);
                Assert.InRange(s.End.Y, -1e-9, size + 1e-9);
            });
        }

        [Fact]
        public void Dashed_Family_Produces_Short_Segments()
        {
            HatchPattern cross = PatFileParser.Parse(Sample)[2];
            List<Segment2> segments = HatchPreviewGeometry.Generate(cross, 1);

            Assert.NotEmpty(segments);
            Assert.All(segments, s => Assert.True(s.Length <= 0.125 + 1e-9));
        }
    }
}
