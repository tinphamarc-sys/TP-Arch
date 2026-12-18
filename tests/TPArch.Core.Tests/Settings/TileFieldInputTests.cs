using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class TileFieldInputTests
    {
        [Theory]
        [InlineData("2", 2)]
        [InlineData("2.5", 2.5)]
        [InlineData("2,5", 2.5)]
        [InlineData(" 3 mm", 3)]
        [InlineData("45°", 45)]
        [InlineData("45 độ", 45)]
        [InlineData("30%", 30)]
        [InlineData("-30", -30)]
        public void Number_Accepts_Comma_Decimal_And_Units(string text, double expected)
        {
            Assert.True(TileFieldInput.TryNumber(text, out double value));
            Assert.Equal(expected, value, 6);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("abc")]
        [InlineData("1,2,3")]
        [InlineData("1.2,5")]
        [InlineData("mm")]
        public void Number_Rejects_Text_And_Ambiguous_Separators(string? text)
        {
            Assert.False(TileFieldInput.TryNumber(text, out _));
        }

        [Fact]
        public void Spacing_Must_Be_Positive()
        {
            Assert.True(TileFieldInput.TrySpacing("1,5", out double spacing));
            Assert.Equal(1.5, spacing, 6);
            Assert.False(TileFieldInput.TrySpacing("0", out _));
            Assert.False(TileFieldInput.TrySpacing("-2", out _));
        }

        [Fact]
        public void Angle_Wraps_Full_Turns()
        {
            Assert.True(TileFieldInput.TryAngle("405", out double angle));
            Assert.Equal(45, angle, 6);
            Assert.True(TileFieldInput.TryAngle("-45", out angle));
            Assert.Equal(-45, angle, 6);
        }

        [Theory]
        [InlineData("30", 30)]
        [InlineData("29,6", 30)]
        [InlineData("120", 90)]
        [InlineData("-5", 0)]
        public void Transparency_Rounds_And_Clamps(string text, int expected)
        {
            Assert.True(TileFieldInput.TryTransparency(text, out int percent));
            Assert.Equal(expected, percent);
        }

        [Fact]
        public void Format_Uses_Dot_And_Trims_Zeros()
        {
            Assert.Equal("2.5", TileFieldInput.Format(2.5));
            Assert.Equal("45", TileFieldInput.Format(45.0));
            Assert.Equal("0.333", TileFieldInput.Format(1.0 / 3));
        }

        [Theory]
        [InlineData("0,5", 0.5)]
        [InlineData("2", 2)]
        [InlineData(" x2 ", 2)]
        [InlineData("×0.25", 0.25)]
        [InlineData("0.5x", 0.5)]
        [InlineData("0.001", LayerStyles.MinLinetypeFactor)]
        [InlineData("5000", LayerStyles.MaxLinetypeFactor)]
        public void TryLinetypeFactor_Reads_Positive_Factor(string text, double expected)
        {
            Assert.True(TileFieldInput.TryLinetypeFactor(text, out double factor));
            Assert.Equal(expected, factor, 9);
        }

        [Theory]
        [InlineData("")]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("abc")]
        [InlineData("1,2,3")]
        public void TryLinetypeFactor_Rejects_Zero_Negative_And_Text(string text)
        {
            Assert.False(TileFieldInput.TryLinetypeFactor(text, out double factor));
            Assert.Equal(1, factor);
        }
    }
}
