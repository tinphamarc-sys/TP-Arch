using System.Collections.Generic;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    /// <summary>Danh sách "dùng gần đây" cho hàng ô hình trên mini panel (mã cửa, mẫu chỉ trần / len).</summary>
    public class RecentListTests
    {
        private sealed class Item
        {
            public Item(string code) => Code = code;

            public string Code { get; }
        }

        [Fact]
        public void Touch_Moves_Key_To_Front_Without_Duplicates_And_Caps()
        {
            List<string> list = RecentList.Touch(new[] { "D1", "D2", "d3", "D4", "D5" }, "D3", 5);

            Assert.Equal(new[] { "D3", "D1", "D2", "D4", "D5" }, list);
            Assert.Equal(new[] { "D9", "D3", "D1" }, RecentList.Touch(list, "D9", 3));
        }

        [Fact]
        public void Pick_Recent_First_Then_Fills_In_Library_Order_Skipping_Missing()
        {
            var all = new[] { new Item("D1"), new Item("D2"), new Item("S1"), new Item("S2"), new Item("DD1"), new Item("X") };

            List<Item> picked = RecentList.Pick(all, new[] { "s2", "gone", "D2" }, i => i.Code, 5);

            Assert.Equal(new[] { "S2", "D2", "D1", "S1", "DD1" }, picked.ConvertAll(i => i.Code));
        }

        /// <summary>Hàng ô kiểu của bảng nhỏ: dùng món nào thì món đó có mặt, nhưng các ô không đảo chỗ — tay bấm quen chỗ cũ.</summary>
        [Fact]
        public void PickInOrder_Keeps_Library_Order_And_Swaps_In_The_Recent_One()
        {
            var all = new[] { new Item("T100"), new Item("T110"), new Item("T200"), new Item("T220"), new Item("T330") };

            Assert.Equal(new[] { "T100", "T110", "T200" }, RecentList.PickInOrder(all, null, i => i.Code, 3).ConvertAll(i => i.Code));
            Assert.Equal(new[] { "T100", "T110", "T200" }, RecentList.PickInOrder(all, new[] { "T200", "T100" }, i => i.Code, 3).ConvertAll(i => i.Code));
            Assert.Equal(new[] { "T100", "T110", "T330" }, RecentList.PickInOrder(all, new[] { "T330" }, i => i.Code, 3).ConvertAll(i => i.Code));
        }

        [Fact]
        public void Parse_And_Format_Round_Trip()
        {
            Assert.Equal(new[] { "D1", "S2" }, RecentList.Parse(" D1;;S2 ;"));
            Assert.Equal("D1;S2", RecentList.Format(new[] { "D1", "S2" }));
            Assert.Empty(RecentList.Parse(null));
        }
    }
}
