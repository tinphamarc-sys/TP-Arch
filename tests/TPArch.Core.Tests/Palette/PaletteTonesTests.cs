using TPArch.Core.Feedback;
using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class PaletteTonesTests
    {
        public static TheoryData<string, string> ThemesAndTones()
        {
            var data = new TheoryData<string, string>();
            foreach (string theme in ThemeIds.Cycle)
            {
                foreach (string tone in PaletteTones.All)
                {
                    data.Add(theme, tone);
                }
            }

            return data;
        }

        /// <summary>Tên nhóm là chữ theo màu nhóm → đọc được (≥ 4,5:1) trên nền palette và trên ô dịu của chính nó.</summary>
        [Theory]
        [MemberData(nameof(ThemesAndTones))]
        public void Tone_Text_Is_Readable_On_Background_And_Soft(string themeId, string tone)
        {
            ThemeColors theme = ThemeColors.For(themeId);
            ThemeColor color = PaletteTones.Color(theme, tone);

            Assert.True(ThemeColor.Contrast(color, theme.Background) >= 4.5, themeId + "/" + tone + " trên nền");
            Assert.True(ThemeColor.Contrast(color, PaletteTones.Soft(theme, tone)) >= 3.0, themeId + "/" + tone + " trên ô dịu");
        }

        [Fact]
        public void Unknown_Tone_Falls_Back_To_Accent()
        {
            Assert.Equal(PaletteTones.Accent, PaletteTones.NormalizeId("xyz"));
            Assert.Equal(ThemeColors.GitHub.Accent, PaletteTones.Color(ThemeColors.GitHub, null));
            Assert.Equal(PaletteTones.Wall, PaletteTones.NormalizeId(" WALL "));
        }

        [Fact]
        public void GitHub_Draw_Tones_Match_Approved_Demo()
        {
            Assert.Equal("#39C5CF", PaletteTones.Color(ThemeColors.GitHub, PaletteTones.Wall).ToHex());
            Assert.Equal("#4493F8", PaletteTones.Color(ThemeColors.GitHub, PaletteTones.Door).ToHex());
            Assert.Equal("#F85149", PaletteTones.Color(ThemeColors.GitHub, PaletteTones.Structure).ToHex());
            Assert.Equal("#4CB872", PaletteTones.Color(ThemeColors.GitHub, PaletteTones.Interior).ToHex());
            Assert.Equal("#A371F7", PaletteTones.Color(ThemeColors.GitHub, PaletteTones.Ceiling).ToHex());
            Assert.Equal("#E3B341", PaletteTones.Color(ThemeColors.GitHub, PaletteTones.Normalize).ToHex());
        }

        [Fact]
        public void Mix_Blends_Between_Colors()
        {
            ThemeColor a = ThemeColor.Parse("#000000");
            ThemeColor b = ThemeColor.Parse("#FF8040");

            Assert.Equal("#000000", ThemeColor.Mix(a, b, 0).ToHex());
            Assert.Equal("#FF8040", ThemeColor.Mix(a, b, 1).ToHex());
            Assert.Equal("#804020", ThemeColor.Mix(a, b, 0.5).ToHex());
            Assert.Equal("#FF8040", ThemeColor.Mix(a, b, 2).ToHex());
        }
    }
}
