using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class TextFontsTests
    {
        [Theory]
        [InlineData("Arial", "arial.ttf", true)]
        [InlineData("", "arial.ttf", true)]
        [InlineData("Times New Roman", "", true)]
        [InlineData("VNI-Avo", "", false)]
        [InlineData("", "VNI-Avo", false)]
        [InlineData(".VnTime", "", false)]
        [InlineData("VnArial", "", false)]
        [InlineData("", "TCVN3.shx", false)]
        [InlineData("", "romans.shx", false)]
        [InlineData("", "txt", false)]
        [InlineData("", "vhelve.shx", true)]
        public void ShowsVietnamese_By_Font(string typeface, string file, bool expected) =>
            Assert.Equal(expected, TextFonts.ShowsVietnamese(typeface, file));
    }
}
