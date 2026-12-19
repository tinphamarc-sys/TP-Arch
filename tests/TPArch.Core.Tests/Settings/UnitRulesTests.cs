using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class UnitRulesTests
    {
        [Theory]
        [InlineData(0, "0")]
        [InlineData(2, "0.00")]
        [InlineData(4, "0.0000")]
        [InlineData(-3, "0")]
        [InlineData(12, "0.00000000")]
        public void Label_Matches_Units_Dialog(int precision, string expected)
        {
            Assert.Equal(expected, UnitRules.Label(precision));
        }

        [Fact]
        public void Format_Uses_Dot_And_Precision()
        {
            Assert.Equal("1250", UnitRules.Format(1250, 0));
            Assert.Equal("1250.00", UnitRules.Format(1250, 2));
            Assert.Equal("1.5", UnitRules.Format(1.5, 1));
        }

        [Fact]
        public void PrecisionToApply_Null_When_Not_Following()
        {
            Assert.Null(UnitRules.PrecisionToApply(null, 4));
            Assert.Null(UnitRules.PrecisionToApply(new UnitsSettings { Follow = false, Precision = 0 }, 4));
        }

        [Fact]
        public void PrecisionToApply_Returns_Target_Only_When_Different()
        {
            var units = new UnitsSettings { Follow = true, Precision = 0 };
            Assert.Equal(0, UnitRules.PrecisionToApply(units, 4));
            Assert.Null(UnitRules.PrecisionToApply(units, 0));
        }

        [Fact]
        public void PrecisionToApply_Clamps_Broken_Value()
        {
            Assert.Equal(UnitRules.MaxPrecision, UnitRules.PrecisionToApply(new UnitsSettings { Follow = true, Precision = 20 }, 0));
        }

        [Fact]
        public void ToSettings_Keeps_Remembered_Precision_When_Off()
        {
            Assert.Null(UnitRules.ToSettings(false, 0));
            UnitsSettings? off = UnitRules.ToSettings(false, 2);
            Assert.NotNull(off);
            Assert.False(off!.Follow);
            Assert.Equal(2, off.Precision);
            Assert.True(UnitRules.ToSettings(true, 0)!.Follow);
        }

        [Fact]
        public void Units_Roundtrip_Through_Json_And_Old_Json_Has_No_Units()
        {
            var settings = new ProjectSettings();
            Assert.DoesNotContain("\"units\"", TPArch.Core.Persistence.JsonCodec.Serialize(settings));

            settings.Units = new UnitsSettings { Follow = true, Precision = 2 };
            ProjectSettings copy = SettingsStorage.Clone(settings);
            Assert.True(copy.Units!.Follow);
            Assert.Equal(2, copy.Units.Precision);
        }
    }
}
