using System;
using TPArch.Core.Shortcuts;
using Xunit;

namespace TPArch.Core.Tests.Shortcuts
{
    public class KeywordLabelsTests
    {
        [Theory]
        [InlineData("S", "Cửa sổ", "S Cửa sổ")]
        [InlineData("K", "Không phải cửa", "K Không phải cửa")]
        [InlineData("X", "  Xoay 90° ", "X Xoay 90°")]
        [InlineData("Q", "", "Q")]
        public void Display_Puts_Letter_First(string letter, string label, string expected) => Assert.Equal(expected, KeywordLabels.Display(letter, label));

        [Theory]
        [InlineData("S", "Cửa sổ")]
        [InlineData("D", "Đồng ý")]
        [InlineData("T", "Trục (mọi nhịp trong khung)")]
        [InlineData("B", "Bỏ qua")]
        public void Click_Sends_The_Letter(string letter, string label) => Assert.Equal(letter, KeywordLabels.ClickToken(KeywordLabels.Display(letter, label)));

        [Theory]
        [InlineData("Cửa sổ (S)", "C")] // kiểu cũ — bấm menu gửi "C", sai từ khóa (thử 28/11)
        [InlineData("(S) Cửa sổ", "")]  // gửi rỗng = Enter → chọn mục mặc định
        [InlineData("S-Cửa sổ", "S")]
        [InlineData("Đồng ý", "")]
        public void ClickToken_Matches_AutoCAD(string display, string expected) => Assert.Equal(expected, KeywordLabels.ClickToken(display));

        [Theory]
        [InlineData("")]
        [InlineData("Đ")]
        [InlineData("ABCD")]
        [InlineData("S ")]
        public void Display_Rejects_Bad_Letter(string letter) => Assert.Throws<ArgumentException>(() => KeywordLabels.Display(letter, "x"));
    }
}
