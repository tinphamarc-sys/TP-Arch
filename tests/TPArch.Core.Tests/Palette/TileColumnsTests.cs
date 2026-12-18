using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class TileColumnsTests
    {
        [Theory]
        [InlineData(2, 3, 2)]
        [InlineData(5, 3, 5)]
        [InlineData(4.4, 3, 4)]
        [InlineData(3.5, 2, 4)]
        [InlineData(1, 3, 3)]
        [InlineData(6, 2, 2)]
        [InlineData(0, 3, 3)]
        [InlineData(-4, 2, 2)]
        public void Normalize_Keeps_2_To_5_Else_Fallback(double stored, int fallback, int expected)
        {
            Assert.Equal(expected, TileColumns.Normalize(stored, fallback));
        }

        [Fact]
        public void Normalize_Rejects_Not_A_Number()
        {
            Assert.Equal(3, TileColumns.Normalize(double.NaN, 3));
            Assert.Equal(2, TileColumns.Normalize(double.PositiveInfinity, 2));
        }

        [Fact]
        public void Options_Are_2_To_5_And_Defaults_Match_Old_Layout()
        {
            Assert.Equal(new[] { 2, 3, 4, 5 }, TileColumns.Options);
            Assert.Equal(3, TileColumns.LayerDefault);
            Assert.Equal(2, TileColumns.MaterialDefault);
            Assert.Contains(TileColumns.LayerDefault, TileColumns.Options);
            Assert.Contains(TileColumns.MaterialDefault, TileColumns.Options);
        }
    }
}
