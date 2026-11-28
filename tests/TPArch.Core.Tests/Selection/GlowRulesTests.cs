using TPArch.Core.Selection;
using Xunit;

namespace TPArch.Core.Tests.Selection
{
    public class GlowRulesTests
    {
        [Fact]
        public void Width_Is_Pixels_Converted_To_Drawing_Units()
        {
            // Khung nhìn cao 10 000 mm trên 1 000 điểm ảnh → 1 điểm ảnh = 10 mm; 5 điểm ảnh (mặc định) = 50 mm.
            Assert.Equal(50, GlowRules.Width(10000, 1000), 6);
            Assert.Equal(20, GlowRules.Width(10000, 1000, 2), 6);
        }

        [Fact]
        public void Width_Invalid_Input_Falls_Back_To_Thin()
        {
            Assert.Equal(0, GlowRules.Width(0, 1000), 6);
            Assert.Equal(0, GlowRules.Width(10000, 0), 6);
            Assert.Equal(0, GlowRules.Width(10000, 1000, -1), 6);
        }

        [Fact]
        public void Allowed_Only_For_Small_Non_Empty_Selections()
        {
            Assert.False(GlowRules.Allowed(0));
            Assert.True(GlowRules.Allowed(1));
            Assert.True(GlowRules.Allowed(GlowRules.MaxEntities));
            Assert.False(GlowRules.Allowed(GlowRules.MaxEntities + 1));
        }
    }
}
