using System.Globalization;
using System.Linq;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Sheets
{
    /// <summary>Dòng tổng theo số đang thấy trên bảng.</summary>
    public class TableTotalsTests
    {
        [Theory]
        [InlineData("9", true, "9", 0)]
        [InlineData(" 12.50 ", false, "12.50", 2)]
        [InlineData("12,5", false, "12.5", 1)]
        [InlineData("-3", false, "-3", 0)]
        [InlineData("1 234 000", true, "1234000", 0)]
        [InlineData("1 234,5", false, "1234.5", 1)]
        [InlineData("1.234.567", true, "1234567", 0)]
        [InlineData("1,234,567.8", false, "1234567.8", 1)]
        [InlineData("1.500", true, "1500", 0)] // cột đếm chẵn: một nghìn rưỡi
        [InlineData("1.500", false, "1.500", 3)] // cột có số lẻ: một phẩy năm
        [InlineData("0.500", true, "0.500", 3)]
        [InlineData("12 m²", false, "12", 0)]
        [InlineData("9 cái", true, "9", 0)]
        [InlineData("20.00m²", false, "20.00", 2)]
        [InlineData("4 (tạm tính)", true, "4", 0)]
        [InlineData("", true, "0", 0)]
        [InlineData(" - ", true, "0", 0)]
        [InlineData("—", true, "0", 0)]
        public void Numbers_Are_Read_The_Way_People_Write_Them(string text, bool whole, string value, int decimals)
        {
            Assert.True(TableTotals.TryRead(text, whole, out decimal read, out int places));
            Assert.Equal((decimal.Parse(value, CultureInfo.InvariantCulture), decimals), (read, places));
        }

        [Theory]
        [InlineData("theo thực tế")]
        [InlineData("T100")]
        [InlineData("3x4")]
        [InlineData("600×600")]
        [InlineData("12.10.2026")]
        [InlineData("12 34")]
        [InlineData("2-3")]
        [InlineData("%%c12")]
        [InlineData("1.234,5.6")]
        [InlineData("1234567890123456")]
        [InlineData("99999999999999999999999999999999")]
        public void Other_Words_Are_Not_Numbers(string text) => Assert.False(TableTotals.TryRead(text, false, out _, out _));

        /// <summary>Mỗi ô "đang thấy=chữ của tool"; không có dấu = là dòng người dùng thêm.</summary>
        private static string Total(string tool, params string[] cells) => TableTotals.Of(tool, cells.Select(c => (c.Split('=')[0], c.Contains("=") ? c.Split('=')[1] : null)));

        [Fact]
        public void The_Total_Follows_What_Is_Shown()
        {
            Assert.Equal("6", Total("6", "4=4", "2=2"));
            Assert.Equal("11", Total("6", "9=4", "2=2"));
            Assert.Equal("14", Total("6", "9=4", "2=2", "3")); // dòng người dùng thêm có số
            Assert.Equal("6", Total("6", "4=4", "2=2", "")); // dòng ghi chú
            Assert.Equal("4", Total("6", "4=4", "=2")); // ô xóa trắng: không tính
            Assert.Equal("4", Total("6", "4=4", "-=2"));
            Assert.Equal("6", Total("6", "theo thực tế=4", "2=2")); // không phải số: tính theo tool
            Assert.Equal("0", Total("6", "=4", "0=2"));
        }

        [Fact]
        public void The_Total_Is_Written_Like_The_Column()
        {
            Assert.Equal("30.00", Total("20.01", "18=8.01"));
            Assert.Equal("20.01", Total("20.01", "8.010=8.01")); // cùng một số: giữ nguyên tổng của tool (đã làm tròn từ số đủ)
            Assert.Equal("22.125", Total("20.00", "10,125=8.00"));
            Assert.Equal("7.5", Total("6", "5.5=4"));
            Assert.Equal("21.235", Total("20.00", "9.23456=8.00"));
            Assert.Equal("2 234 000", Total("1 234 000", "1.500.000=500 000", "734 000=734 000"));
            Assert.Equal("1 500 500", Total("500", "500=500", "1 500 000"));
            Assert.Equal("1500", Total("500", "1500=500")); // số lượng: không tách nghìn
        }

        [Fact]
        public void A_Sum_That_Is_Still_Blank_Starts_With_The_First_Number()
        {
            Assert.Equal("500 000", TableTotals.Of("", new[] { ("500 000", (string?)""), ("", "") }, summed: true)); // THÀNH TIỀN khi chưa có đơn giá nào
            Assert.Equal("", TableTotals.Of("", new[] { ("", (string?)""), ("ghi chú", null) }, summed: true));
        }

        [Theory]
        [InlineData("")]
        [InlineData("TỔNG (2 phòng)")]
        [InlineData("—")]
        public void A_Column_Without_A_Sum_Stays_As_It_Is(string tool) => Assert.Equal(tool, Total(tool, "9=4", "3"));

        [Theory]
        [InlineData(true, "", "Cộng tầng 1", "12")]
        [InlineData(true, "TỔNG CỘNG")]
        [InlineData(true, " tổng: ")]
        [InlineData(true, "", "Trong đó gạch đặc", "3")]
        [InlineData(true, "Trong đo\u0301:")]
        [InlineData(false, "Trong đồ")]
        [InlineData(false, "", "WC công cộng", "1")]
        [InlineData(true, "Co\u0323\u0302ng")] // bộ gõ tách rời dấu
        [InlineData(true, "Tô\u0309ng diện tích")]
        [InlineData(false, "Cộngxx")]
        [InlineData(false, "")]
        public void A_Row_That_Is_A_Sum_Itself_Is_Not_Added_Again(bool sum, params string[] row) => Assert.Equal(sum, TableTotals.IsSum(row));
    }
}
