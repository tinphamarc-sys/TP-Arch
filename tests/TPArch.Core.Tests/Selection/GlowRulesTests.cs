using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Selection;
using Xunit;

namespace TPArch.Core.Tests.Selection
{
    public class GlowRulesTests
    {
        [Fact]
        public void Width_Is_Pixels_Converted_To_Drawing_Units()
        {
            // Khung nhìn cao 10 000 mm trên 1 000 điểm ảnh → 1 điểm ảnh = 10 mm.
            Assert.Equal(10, GlowRules.Width(10000, 1000), 6);
            Assert.Equal(50, GlowRules.Width(10000, 1000, 5), 6);
        }

        [Fact]
        public void Width_Invalid_Input_Falls_Back_To_Zero()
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

        [Fact]
        public void Dash_Is_Thin_Dashed_Outline_In_Pixels()
        {
            // 28/11 lượt 3: "nét demo đổi thành nét đứt mảnh" — hình vuông 1300 mm, 1 điểm ảnh = 10 mm: nét 80, khe 50 → chu vi 5200 / 130 = 40 nét.
            var box = new List<Vector2> { new Vector2(0, 0), new Vector2(1300, 0), new Vector2(1300, 1300), new Vector2(0, 1300) };

            List<Segment2> dashes = GlowRules.Dash(box, true, 10);

            Assert.InRange(dashes.Count, 39, 41);
            Assert.All(dashes, d => Assert.True(d.Length <= 80 + 1e-6));
        }

        [Fact]
        public void Dash_Long_Outline_Is_Capped()
        {
            // Đường rất dài khi phóng to: không đẻ hàng nghìn nét (nhẹ — "không gây giật lag").
            var line = new List<Vector2> { new Vector2(0, 0), new Vector2(1000000, 0) };

            List<Segment2> dashes = GlowRules.Dash(line, false, 1);

            Assert.InRange(dashes.Count, 1, GlowRules.MaxDashesPerOutline + 1);
            Assert.Empty(GlowRules.Dash(line, false, 0));
        }
    }
}
