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
        [InlineData(ThemeIds.Dark)]
        [InlineData(ThemeIds.Light)]
        [InlineData(ThemeIds.AutoCad)]
        public void Text_Is_Readable_On_Every_Surface(string id)
        {
            ThemeColors t = ThemeColors.For(id);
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
        [InlineData(ThemeIds.Dark)]
        [InlineData(ThemeIds.Light)]
        [InlineData(ThemeIds.AutoCad)]
        public void Accent_And_Status_Colors_Stand_Out(string id)
        {
            ThemeColors t = ThemeColors.For(id);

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
    
        [Fact]
        public void AutoCad_Theme_Uses_AutoCad_Dark_Ui_Tones()
        {
            ThemeColors t = ThemeColors.AutoCad;

            // Đo từ ảnh ribbon AutoCAD người dùng gửi (15/12).
            Assert.Equal("#3B4453", t.Background.ToHex());
            Assert.Equal("#222933", t.Rail.ToHex());
            Assert.Equal("#4E5A6E", t.SurfaceAlt.ToHex());
            Assert.True(t.IsDark);
            Assert.True(t.Rail.Luminance < t.Background.Luminance);
            Assert.True(t.Background.Luminance < t.Surface.Luminance);
            Assert.True(t.Surface.Luminance < t.SurfaceAlt.Luminance);
            // Nhấn vẫn là cam (đỏ trội hơn xanh lá, xanh lá trội hơn xanh dương).
            Assert.True(t.Accent.R > t.Accent.G && t.Accent.G > t.Accent.B);
        }

        [Fact]
        public void Theme_Ids_Cycle_And_Normalize()
        {
            Assert.Equal(ThemeIds.AutoCad, ThemeIds.Next(ThemeIds.Dark));
            Assert.Equal(ThemeIds.Light, ThemeIds.Next(ThemeIds.AutoCad));
            Assert.Equal(ThemeIds.Dark, ThemeIds.Next(ThemeIds.Light));
            Assert.Equal(ThemeIds.Dark, ThemeIds.Normalize(""));
            Assert.Equal(ThemeIds.AutoCad, ThemeIds.Normalize(" AutoCAD "));
            Assert.Same(ThemeColors.AutoCad, ThemeColors.For("autocad"));
            Assert.Same(ThemeColors.Dark, ThemeColors.For("lạ"));
            Assert.Equal("AutoCAD", ThemeIds.Title(ThemeIds.AutoCad));
            Assert.Equal("Sáng", ThemeIds.Title(ThemeIds.Light));
        }
    }
}
