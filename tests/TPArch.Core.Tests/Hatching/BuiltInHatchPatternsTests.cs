using System.Linq;
using TPArch.Core.Hatching;
using Xunit;

namespace TPArch.Core.Tests.Hatching
{
    public class BuiltInHatchPatternsTests
    {
        [Theory]
        [InlineData("ANSI31", 1)]
        [InlineData("cross", 2)]
        [InlineData("NET3", 3)]
        [InlineData("AR-B816", 2)]
        [InlineData(" ar-conc ", 3)]
        public void Find_Returns_Common_Patterns_Ignoring_Case(string name, int families)
        {
            HatchPattern? pattern = BuiltInHatchPatterns.Find(name);

            Assert.NotNull(pattern);
            Assert.Equal(families, pattern!.Families.Count);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("KHONG_CO")]
        public void Find_Unknown_Or_Empty_Returns_Null(string? name)
        {
            Assert.Null(BuiltInHatchPatterns.Find(name));
        }

        [Fact]
        public void Every_Pattern_Draws_Segments()
        {
            Assert.NotEmpty(BuiltInHatchPatterns.All);
            foreach (HatchPattern pattern in BuiltInHatchPatterns.All)
            {
                double size = HatchPreviewGeometry.SuggestWindow(pattern);
                Assert.True(HatchPreviewGeometry.Generate(pattern, size).Count > 0, pattern.Name);
            }

            Assert.Equal(BuiltInHatchPatterns.All.Count, BuiltInHatchPatterns.All.Select(p => p.Name).Distinct().Count());
        }
    }
}
