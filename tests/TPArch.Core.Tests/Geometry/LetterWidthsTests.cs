using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class LetterWidthsTests
    {
        [Theory]
        [InlineData("TUONG NGAN", 9.46)] // đo bằng phông Arial thật, đơn vị = chiều cao chữ hoa
        [InlineData("MẶT BẰNG TẦNG 1", 12.7)]
        [InlineData("T100", 3.18)]
        [InlineData("1200x1500", 6.9)]
        [InlineData("mm", 2.327)]
        [InlineData("w", 1.008)]
        [InlineData("(m²)", 2.558)]
        [InlineData("+0.000", 4.311)]
        public void Width_Is_Close_To_Arial_And_Never_Short(string text, double real)
        {
            double width = LetterWidths.Of(text, 1);

            Assert.InRange(width, real - 0.01, real * 1.08);
            Assert.Equal(width * 250, LetterWidths.Of(text, 250), 6);
        }

        [Fact]
        public void Accents_Do_Not_Change_The_Width_And_Broken_Letters_Do_Not_Throw()
        {
            Assert.Equal(LetterWidths.Of("TUONG NGAN DO", 100), LetterWidths.Of("TƯỜNG NGĂN ĐỎ", 100), 9);
            Assert.Equal(0, LetterWidths.Of(null, 100));
            Assert.True(LetterWidths.Of("\uD83D", 100) > 0);
        }

        [Theory]
        [InlineData("MẶT BẰNG TẦNG 1")]
        [InlineData("MẶT CẮT A-A")]
        [InlineData("Mặt bằng tầng trệt nhà anh")]
        [InlineData("111")]
        public void Title_Underline_Covers_The_Whole_Title(string title)
        {
            Assert.True(ViewRules.UnderlineWidth(title, 500) > LetterWidths.Of(title, 500));
            Assert.True(ViewRules.UnderlineWidth(title, 500) >= ViewRules.EstimateWidth(title, 500)); // không ngắn hơn trước
            Assert.True(ViewRules.UnderlineWidth(title, 500) < (LetterWidths.Of(title, 500) * 1.12) + 750);
        }
    }
}
