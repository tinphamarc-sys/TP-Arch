using System.Collections.Generic;
using System.Linq;
using System.Text;
using TPArch.Core.Hatching;
using Xunit;

namespace TPArch.Core.Tests.Hatching
{
    /// <summary>File .pat của người dùng: đọc đúng mã chữ, tách thư viện thành từng mẫu (02/11).</summary>
    public class PatLibraryTests
    {
        private static readonly Encoding Latin1 = Encoding.GetEncoding("iso-8859-1");

        private const string Library =
            ";; Thư viện mẫu\r\n" +
            "*GACH-VN, Gạch ốp\r\n" +
            "0, 0,0, 0,100\r\n" +
            "; chú thích giữa mẫu\r\n" +
            "90, 0,0, 0,200, 100,-100\r\n" +
            "\r\n" +
            "*ĐÁ-01, Đá rối\r\n" +
            "45, 0,0, 0,50\r\n" +
            "*GACH-VN, trùng tên\r\n" +
            "0, 0,0, 0,1\r\n" +
            "*BAD/NAME\r\n" +
            "0, 0,0, 0,1\r\n";

        [Fact]
        public void Utf8_Without_Bom_Is_Read_As_Utf8()
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(Library);

            string text = PatLibrary.Decode(bytes, Latin1, out Encoding used);

            Assert.Equal(Library, text);
            Assert.IsType<UTF8Encoding>(used);
            Assert.Contains("*ĐÁ-01", text);
        }

        [Fact]
        public void Utf8_Bom_Is_Stripped()
        {
            byte[] bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes("*A\r\n")).ToArray();

            Assert.Equal("*A\r\n", PatLibrary.Decode(bytes, Latin1, out _));
        }

        [Fact]
        public void Non_Utf8_Bytes_Fall_Back_To_Machine_Code_Page()
        {
            byte[] bytes = { (byte)'*', 0xC9, (byte)'T', (byte)'\r', (byte)'\n' };

            string text = PatLibrary.Decode(bytes, Latin1, out Encoding used);

            Assert.Equal("*ÉT\r\n", text);
            Assert.Same(Latin1, used);
        }

        [Fact]
        public void Split_Gives_One_File_Per_Pattern_Without_Comments_Or_Duplicates()
        {
            List<PatEntry> entries = PatLibrary.Split(Library);

            Assert.Equal(new[] { "GACH-VN", "ĐÁ-01" }, entries.Select(e => e.Name));
            Assert.Equal("GACH-VN.pat", entries[0].FileName);
            Assert.Equal("*GACH-VN, Gạch ốp\r\n0, 0,0, 0,100\r\n90, 0,0, 0,200, 100,-100\r\n\r\n", entries[0].Content);
            Assert.Equal("ĐÁ-01", PatFileParser.Parse(entries[1].Content).Single().Name);
        }

        [Fact]
        public void Split_Skips_Reserved_Names()
        {
            Assert.Empty(PatLibrary.Split("*ACAD\r\n0,0,0,0,1\r\n*acadiso\r\n0,0,0,0,1\r\n"));
            Assert.Empty(PatLibrary.Split(string.Empty));
        }

        [Fact]
        public void Single_Pattern_File_Must_Match_File_Name()
        {
            List<HatchPattern> one = PatFileParser.Parse("*GACH-VN\r\n0, 0,0, 0,100\r\n");

            Assert.True(PatLibrary.IsSinglePatternFile("gach-vn", one));
            Assert.False(PatLibrary.IsSinglePatternFile("other", one));
            Assert.False(PatLibrary.IsSinglePatternFile("GACH-VN", PatFileParser.Parse(Library)));
        }
    }
}
