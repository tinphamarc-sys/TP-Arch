using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class SettingsRulesTests
    {
        [Fact]
        public void TextHeight_Is_Paper_Height_Times_Scale()
        {
            var settings = new ProjectSettings { DrawingScale = 50, PaperTextHeightMm = 2.5 };
            Assert.Equal(125, SettingsRules.TextHeight(settings), 9);
        }

        [Theory]
        [InlineData(50, 100, 400)]
        [InlineData(50, 25, 100)]
        [InlineData(50, 50, 200)]
        public void HatchScale_Follows_Drawing_Scale(double fromScale, double toScale, double expected)
        {
            double perUnit = 200 / fromScale;
            Assert.Equal(expected, SettingsRules.HatchScaleFor(perUnit, toScale), 9);
        }

        [Fact]
        public void WallHeight_Auto_Is_Slab_Minus_Base_Minus_Beam()
        {
            var settings = new ProjectSettings();
            settings.Levels.WallBaseElevation = 0;
            settings.Levels.UpperSlabElevation = 3600;
            settings.Levels.BeamDepth = 400;

            Assert.Equal(3200, SettingsRules.WallHeight(settings), 9);
        }

        [Fact]
        public void WallHeight_Manual_Uses_Manual_Value()
        {
            var settings = new ProjectSettings();
            settings.WallHeight.Manual = true;
            settings.WallHeight.ManualValue = 2800;

            Assert.Equal(2800, SettingsRules.WallHeight(settings), 9);
        }

        [Fact]
        public void BeamBottom_Is_Slab_Minus_Beam()
        {
            var levels = new LevelSettings { UpperSlabElevation = 7200, BeamDepth = 500 };
            Assert.Equal(6700, SettingsRules.BeamBottomElevation(levels), 9);
        }
    }
}
