using System;
using TPArch.Core.Feedback;
using Xunit;

namespace TPArch.Core.Tests.Feedback
{
    /// <summary>Độ tương phản bảng màu (Quy chuẩn UI v2): chữ ≥ 4,5:1, icon / màu báo ≥ 3:1 trên nền nơi chúng hiện.</summary>
    public class ThemeColorsTests
    {
        [Fact]
        public void Parse_And_Hex_Round_Trip()
        {
            ThemeColor c = ThemeColor.Parse("#F2603D");

            Assert.Equal(0xF2, c.R);
            Assert.Equal(0x60, c.G);
            Assert.Equal(0x3D, c.B);
            Assert.Equal("#F2603D", c.ToHex());
            Assert.Throws<FormatException>(() => ThemeColor.Parse("F26"));
        }

        [Fact]
        public void Contrast_Matches_Wcag_Extremes()
        {
            Assert.Equal(21, ThemeColor.Contrast(ThemeColor.Parse("#000000"), ThemeColor.Parse("#FFFFFF")), 1);
            Assert.Equal(1, ThemeColor.Contrast(ThemeColor.Parse("#777777"), ThemeColor.Parse("#777777")), 6);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Text_Is_Readable_On_Every_Surface(bool dark)
        {
            ThemeColors t = ThemeColors.For(dark);
            foreach (ThemeColor bg in new[] { t.Background, t.Surface, t.SurfaceAlt, t.Overlay })
            {
                Assert.True(ThemeColor.Contrast(t.Text, bg) >= 4.5, $"Text trên {bg}");
            }

            foreach (ThemeColor bg in new[] { t.Background, t.Surface, t.SurfaceAlt })
            {
                Assert.True(ThemeColor.Contrast(t.TextMuted, bg) >= 4.5, $"TextMuted trên {bg}");
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Accent_And_Status_Colors_Stand_Out(bool dark)
        {
            ThemeColors t = ThemeColors.For(dark);

            Assert.True(ThemeColor.Contrast(t.OnAccent, t.Accent) >= 4.5);
            Assert.True(ThemeColor.Contrast(t.Accent, t.Background) >= 4.5);
            foreach (ThemeColor status in new[] { t.Good, t.Warn, t.Danger, t.Info })
            {
                Assert.True(ThemeColor.Contrast(status, t.Surface) >= 3, $"{status} trên Surface");
                Assert.True(ThemeColor.Contrast(status, t.Overlay) >= 3, $"{status} trên Overlay");
            }

            foreach (ThemeColor soft in new[] { t.GoodSoft, t.WarnSoft, t.DangerSoft, t.InfoSoft, t.AccentSoft })
            {
                Assert.True(ThemeColor.Contrast(t.Text, soft) >= 4.5, $"Text trên {soft}");
            }
        }

        [Fact]
        public void Surfaces_Step_In_Lightness_In_Dark_Theme()
        {
            ThemeColors t = ThemeColors.Dark;

            Assert.True(t.Rail.Luminance < t.Background.Luminance);
            Assert.True(t.Background.Luminance < t.Surface.Luminance);
            Assert.True(t.Surface.Luminance < t.SurfaceAlt.Luminance);
            Assert.True(t.SurfaceAlt.Luminance < t.Overlay.Luminance);
        }
    }
}
