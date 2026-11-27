using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Người dùng chốt 27/11: khung xếp một hàng, thẳng đáy, cách đều "Khoảng cách khung"; khung trái nhất làm mốc; kể cả khung đã dời.</summary>
    public class SheetArrangeTests
    {
        [Fact]
        public void Row_Is_Bottom_Aligned_With_Equal_Gaps_From_Leftmost()
        {
            var boxes = new List<SheetBox>
            {
                new SheetBox(3, new Vector2(30000, 500), 10500, 7425), // đã dời lệch đáy
                new SheetBox(1, new Vector2(0, 0), 10500, 7425),
                new SheetBox(2, new Vector2(12000, 0), 5250, 3712), // khung vừa đổi khổ nhỏ hơn
            };

            Dictionary<long, Vector2> shifts = SheetRules.ArrangeRow(boxes, 2000).ToDictionary(s => s.Handle, s => s.Shift);
            Assert.False(shifts.ContainsKey(1)); // mốc đứng yên
            Assert.Equal(500, shifts[2].X, 6); // 0 + 10500 + 2000 = 12500
            Assert.Equal(0, shifts[2].Y, 6);
            Assert.Equal(12500 + 5250 + 2000 - 30000, shifts[3].X, 6);
            Assert.Equal(-500, shifts[3].Y, 6); // về thẳng đáy
        }

        [Fact]
        public void Already_Arranged_Row_Does_Not_Move_And_Single_Frame_Is_Ignored()
        {
            var boxes = new List<SheetBox> { new SheetBox(1, new Vector2(0, 0), 100, 50), new SheetBox(2, new Vector2(110, 0), 100, 80) };
            Assert.Empty(SheetRules.ArrangeRow(boxes, 10));
            Assert.Empty(SheetRules.ArrangeRow(boxes.Take(1), 10));
        }

        [Fact]
        public void Default_Gap_Uses_Largest_Scale()
        {
            Assert.Equal(1000, SheetRules.DefaultGap(new[] { 25.0, 50.0 }), 6);
            Assert.Equal(2000, SheetRules.DefaultGap(new double[0]), 6);
        }
    }
}
