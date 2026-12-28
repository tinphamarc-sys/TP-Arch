using System.Linq;
using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class DrawViewsTests
    {
        [Theory]
        [InlineData(null, "plan")]
        [InlineData("", "plan")]
        [InlineData("lạ", "plan")]
        [InlineData("SECTION", "section")]
        [InlineData("elevation", "elevation")]
        public void Unknown_View_Is_The_Plan(string? stored, string expected) => Assert.Equal(expected, DrawViews.Normalize(stored));

        /// <summary>Từ khóa đổi hình trên dòng lệnh: M Mặt bằng · C Mặt cắt · D Mặt đứng (người dùng 28/12: tab không chia ba hình nữa).</summary>
        [Fact]
        public void Every_View_Has_Its_Own_Letter_And_Name()
        {
            Assert.Equal(new[] { "M", "C", "D" }, DrawViews.All.Select(DrawViews.Letter));
            Assert.Equal(new[] { "Mặt bằng", "Mặt cắt", "Mặt đứng" }, DrawViews.All.Select(DrawViews.Name));
            Assert.Equal(new[] { true, false, false }, DrawViews.All.Select(DrawViews.IsPlan));
        }
    }
}
