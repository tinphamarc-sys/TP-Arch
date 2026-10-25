using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    public class AttributeValuesTests
    {
        [Theory]
        [InlineData("900", 900)]
        [InlineData(" 900mm ", 900)]
        [InlineData("1.200", 1200)]
        [InlineData("1,200", 1200)]
        [InlineData("1200.5", 1200.5)]
        [InlineData("1200,5", 1200.5)]
        [InlineData("1.200.000", 1200000)]
        public void Number_Reads_Vietnamese_Formats(string text, double expected)
        {
            Assert.True(AttributeValues.TryParseNumber(text, out double value));
            Assert.Equal(expected, value, 6);
        }

        [Theory]
        [InlineData("")]
        [InlineData("cửa")]
        [InlineData(null)]
        public void Number_Rejects_Text(string? text)
        {
            Assert.False(AttributeValues.TryParseNumber(text, out _));
        }

        [Theory]
        [InlineData("900x2200", 900, 2200)]
        [InlineData("1200 X 1500", 1200, 1500)]
        [InlineData("800×2200", 800, 2200)]
        [InlineData("1.200*2.200", 1200, 2200)]
        public void Size_Reads_Width_And_Height(string text, double width, double height)
        {
            Assert.True(AttributeValues.TryParseSize(text, out double w, out double h));
            Assert.Equal(width, w, 6);
            Assert.Equal(height, h, 6);
        }

        [Theory]
        [InlineData("900")]
        [InlineData("x2200")]
        [InlineData("0x2200")]
        [InlineData("900x2200x3")]
        public void Size_Rejects_Bad_Text(string text)
        {
            Assert.False(AttributeValues.TryParseSize(text, out _, out _));
        }

        [Theory]
        [InlineData("±0.000", 0)]
        [InlineData("%%p0.000", 0)]
        [InlineData("+3.600", 3600)]
        [InlineData("-0.450", -450)]
        [InlineData("3,600", 3600)]
        [InlineData("7.2m", 7200)]
        public void Level_Reads_Metres_As_Millimetres(string text, double expected)
        {
            Assert.True(AttributeValues.TryParseLevel(text, out double mm));
            Assert.Equal(expected, mm, 6);
        }

        [Fact]
        public void Level_Rejects_Name()
        {
            Assert.False(AttributeValues.TryParseLevel("TẦNG 1", out _));
        }
    }
}
