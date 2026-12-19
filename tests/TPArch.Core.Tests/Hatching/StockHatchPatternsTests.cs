using System;
using TPArch.Core.Hatching;
using Xunit;

namespace TPArch.Core.Tests.Hatching
{
    public class StockHatchPatternsTests
    {
        [Theory]
        [InlineData("ANSI31", true)]
        [InlineData("ar-parq1", true)]
        [InlineData(" SOLID ", true)]
        [InlineData("YQ13_600_300", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsStock_Knows_AutoCAD_Patterns(string? name, bool expected)
        {
            Assert.Equal(expected, StockHatchPatterns.IsStock(name));
        }

        [Fact]
        public void ToCopy_Skips_Empty_Stock_Library_And_Duplicates()
        {
            string[] hatches = { "ANSI31", "", null!, "YQ13_600_300", "yq13_600_300", "WOOD7", "GO-01" };

            var result = StockHatchPatterns.ToCopy(hatches, name => string.Equals(name, "GO-01", StringComparison.OrdinalIgnoreCase));

            Assert.Equal(new[] { "YQ13_600_300", "WOOD7" }, result);
        }

        [Fact]
        public void ToCopy_Rejects_Null_Arguments()
        {
            Assert.Throws<ArgumentNullException>(() => StockHatchPatterns.ToCopy(null!, _ => false));
            Assert.Throws<ArgumentNullException>(() => StockHatchPatterns.ToCopy(new string[0], null!));
        }
    }
}
