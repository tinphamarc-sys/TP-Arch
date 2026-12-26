using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    /// <summary>Ký hiệu tag theo công ty (spec docs/specs/project/tags-v2.md T3 / T4).</summary>
    public class TagSymbolTests
    {
        private static readonly Dictionary<string, string> Door =
            TagSymbolRules.OpeningValues("D1", 1200, 1500, 900, "Cửa đi");

        private static List<TagRowContent> Rows(params string[] texts) =>
            texts.Select((t, i) => new TagRowContent(t, 1, "DONG" + (i + 1), "Dòng")).ToList();

        [Fact]
        public void Fill_Replaces_Tokens_Case_Insensitive()
        {
            Assert.Equal("D1 1200x1500", TagSymbolRules.Fill("{ma} {RONG}x{Cao}", Door));
            Assert.Equal("cos ", TagSymbolRules.Fill("cos {khong}", Door));
            Assert.Equal("abc {", TagSymbolRules.Fill("abc {", Door));
        }

        [Fact]
        public void Company_Circle_Preset_Gives_Three_Rows_Like_Sample()
        {
            TagSymbol symbol = TagSymbolRules.Preset(TagSymbolRules.PresetCircleDoor3);

            List<string> rows = TagSymbolRules.FillLines(symbol, Door);

            Assert.Equal(new[] { "D1", "1200x1500", "900" }, rows);
            Assert.Equal(TagShapes.Circle, symbol.Shape);
            Assert.True(symbol.Dividers);
        }

        [Fact]
        public void Missing_Size_Line_Is_Dropped()
        {
            TagSymbol symbol = TagSymbolRules.Preset(TagSymbolRules.PresetCircleDoor3);

            List<string> rows = TagSymbolRules.FillLines(symbol, TagSymbolRules.WallValues("T110", 110, null));

            Assert.Equal(new[] { "T110" }, rows);
        }

        [Fact]
        public void Circle_Contains_Every_Row_Corner_And_Has_Dividers()
        {
            TagSymbol symbol = TagSymbolRules.Preset(TagSymbolRules.PresetCircleDoor3);
            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, TagSymbolRules.Rows(symbol, Door), 250);

            Assert.Equal(3, layout.Rows.Count);
            Assert.True(layout.Rows[0].Center.Y > layout.Rows[1].Center.Y && layout.Rows[1].Center.Y > layout.Rows[2].Center.Y);
            double r = layout.CircleRadius;
            foreach (TagRowLayout row in layout.Rows)
            {
                double halfW = TagSymbolRules.EstimateWidth(row.Text, 250) / 2;
                double x = halfW, y = System.Math.Abs(row.Center.Y) + 125;
                Assert.True((x * x) + (y * y) <= (r * r) + 1);
            }

            Assert.Equal(2, layout.Dividers.Count);
            foreach (var line in layout.Dividers)
            {
                Assert.Equal(r * r, (line.End.X * line.End.X) + (line.End.Y * line.End.Y), 3); // đầu vạch nằm trên đường tròn
            }
        }

        [Fact]
        public void Rect_Wraps_Text_With_Padding()
        {
            TagSymbol symbol = TagSymbolRules.Preset(TagSymbolRules.PresetRectCode);

            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, Rows("T110"), 100);

            Assert.Equal(4, layout.Outline.Count);
            Assert.Equal((4 * 80 / 2.0) + 40, layout.HalfWidth, 6);
            Assert.Equal(50 + 40, layout.HalfHeight, 6);
            Assert.All(layout.Bulges, b => Assert.Equal(0, b));
        }

        [Fact]
        public void Capsule_Has_Round_Ends_And_Hexagon_Has_Tips()
        {
            TagSymbolLayout capsule = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetCapsuleCodeSize), Rows("D1", "900x2200"), 100);
            TagSymbolLayout hexagon = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetHexagonCode), Rows("D1"), 100);
            TagSymbolLayout ellipse = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetEllipseCode), Rows("W12"), 100);

            Assert.Equal(new[] { 0.0, 1.0, 0.0, 1.0 }, capsule.Bulges);
            Assert.Single(capsule.Dividers);
            Assert.Equal(6, hexagon.Outline.Count);
            Assert.Equal(hexagon.HalfWidth, hexagon.Outline.Max(p => p.X), 6);
            Assert.True(ellipse.EllipseA >= ellipse.EllipseB && ellipse.EllipseA > (3 * 80 / 2.0));
            // Viên thuốc: hai đầu nửa tròn LỒI ra ngoài — điểm xa nhất mỗi bên = đoạn thẳng + bán kính (ảnh thử 25/10: cung bị lõm vào trong).
            double straight = capsule.Outline[1].X;
            Assert.Equal(straight + capsule.HalfHeight, capsule.HalfWidth, 6);
            Assert.True(straight >= 0);
        }

        [Theory]
        [InlineData("{ma}", 0, "MA", "Mã")]
        [InlineData("{rong}x{cao}", 1, "KICHTHUOC", "Kích thước")]
        [InlineData("{caodo}", 2, "CAODO", "Cao độ")]
        [InlineData("Cửa {ma} ({ten})", 0, "DONG1", "Dòng 1")]
        [InlineData("chữ cố định", 2, "DONG3", "Dòng 3")]
        public void Each_Line_Becomes_A_Named_Attribute(string template, int index, string tag, string prompt)
        {
            Assert.Equal((tag, prompt), TagSymbolRules.AttributeFor(template, index));
        }

        [Fact]
        public void Duplicate_Attribute_Names_Get_Line_Number()
        {
            var symbol = new TagSymbol { Lines = new List<string> { "{ma}", "{ma}" } }.Normalize();

            List<TagRowContent> rows = TagSymbolRules.Rows(symbol, Door);

            Assert.Equal(new[] { "MA", "MA2" }, rows.Select(r => r.Tag));
        }

        [Fact]
        public void Each_Line_Has_Its_Own_Text_Size()
        {
            TagSymbol symbol = TagSymbolRules.Preset(TagSymbolRules.PresetCircleDoor3);
            symbol.LineScales = new List<double> { 1.5, 0.8, 0.8 };

            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, TagSymbolRules.Rows(symbol, Door), 100);

            Assert.Equal(new[] { 150.0, 80.0, 80.0 }, layout.Rows.Select(r => r.Height));
            double gap01 = (layout.Rows[0].Center.Y - 75) - (layout.Rows[1].Center.Y + 40);
            Assert.Equal(0.7 * 150, gap01, 6); // khe theo dòng cao hơn
        }

        [Fact]
        public void Old_Common_Text_Scale_Moves_Into_Line_Sizes()
        {
            TagSymbol old = JsonCodec.Deserialize<TagSymbol>("{\"shape\":\"rect\",\"lines\":[\"{ma}\",\"{ten}\"],\"textScale\":1.5}");

            Assert.Equal(new[] { 1.5, 1.5 }, old.LineScales);
            Assert.Equal(1, old.TextScale);
        }

        [Fact]
        public void Triangle_Contains_Every_Row_Corner()
        {
            TagSymbol symbol = TagSymbolRules.Preset(TagSymbolRules.PresetTriangleCode);
            symbol.Lines = new List<string> { "{ma}", "{rong}x{cao}" };
            symbol.Normalize();

            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, TagSymbolRules.Rows(symbol, Door), 100);

            Assert.Equal(3, layout.Outline.Count);
            double apex = layout.Outline[2].Y;
            double baseY = layout.Outline[0].Y;
            foreach (TagRowLayout row in layout.Rows)
            {
                double x = TagSymbolRules.EstimateWidth(row.Text, row.Height) / 2;
                double top = row.Center.Y + (row.Height / 2);
                Assert.True(x <= ((apex - top) / System.Math.Sqrt(3)) + 1e-6);
                Assert.True(row.Center.Y - (row.Height / 2) > baseY);
            }
        }

        [Fact]
        public void Block_Name_Depends_On_Shape_Not_On_Text_Value()
        {
            TagSymbol rect = TagSymbolRules.Preset(TagSymbolRules.PresetRectCode);

            string t110 = TagSymbolRules.BlockName(TagSymbolRules.Layout(rect, Rows("T110"), 100));
            string t220 = TagSymbolRules.BlockName(TagSymbolRules.Layout(rect, Rows("T220"), 100));
            string longer = TagSymbolRules.BlockName(TagSymbolRules.Layout(rect, Rows("T1100"), 100));
            string scale = TagSymbolRules.BlockName(TagSymbolRules.Layout(rect, Rows("T110"), 250));

            Assert.StartsWith(TagSymbolRules.BlockPrefix, t110);
            Assert.Equal(t110, t220); // cùng hình → cùng block, chữ là thuộc tính
            Assert.NotEqual(t110, longer);
            Assert.NotEqual(t110, scale);
        }

        [Fact]
        public void Window_And_Glass_Use_Window_Symbol()
        {
            Assert.Equal(TagKinds.Window, TagSymbolRules.OpeningKind(DoorSymbol.Window));
            Assert.Equal(TagKinds.Window, TagSymbolRules.OpeningKind(DoorSymbol.Glass));
            Assert.Equal(TagKinds.Door, TagSymbolRules.OpeningKind(DoorSymbol.Door2));
        }

        [Fact]
        public void Defaults_Match_Tags_Before_T3()
        {
            var settings = new ProjectSettings();

            Assert.Equal(TagShapes.Rect, settings.TagSymbols.Wall.Shape);
            Assert.Equal(TagShapes.None, settings.TagSymbols.Door.Shape);
            Assert.Equal(TagShapes.None, settings.TagSymbols.For(TagKinds.Window).Shape);
        }

        [Fact]
        public void Old_Settings_Json_Without_Symbols_Gets_Defaults_And_Bad_Values_Normalize()
        {
            ProjectSettings old = JsonCodec.Deserialize<ProjectSettings>("{\"drawingScale\":100}");
            TagSymbolSettings parsed = JsonCodec.Deserialize<TagSymbolSettings>(
                "{\"door\":{\"shape\":\"star\",\"lines\":[\"{ma}\",\"a\",\"b\",\"c\"],\"textScale\":-1}}");

            Assert.Equal(TagShapes.Rect, old.TagSymbols.Wall.Shape);
            Assert.Equal(TagShapes.None, parsed.Door.Shape);
            Assert.Equal(3, parsed.Door.Lines.Count);
            Assert.Equal(new[] { 1.0, 1.0, 1.0 }, parsed.Door.LineScales);
            Assert.Equal(TagShapes.Rect, parsed.Wall.Shape);
        }

        [Fact]
        public void Set_Stores_Copy_And_Round_Trips()
        {
            var settings = new TagSymbolSettings();
            TagSymbol company = TagSymbolRules.Preset(TagSymbolRules.PresetCircleDoor3);
            company.Name = "Cửa công ty";
            company.LineScales = new List<double> { 1.2, 1, 0.9 };

            settings.Set(TagKinds.Door, company);
            company.Lines.Clear();
            TagSymbolSettings back = JsonCodec.Deserialize<TagSymbolSettings>(JsonCodec.Serialize(settings));

            Assert.Equal(3, back.Door.Lines.Count);
            Assert.Equal("Cửa công ty", back.Door.Name);
            Assert.Equal(new[] { 1.2, 1, 0.9 }, back.Door.LineScales);
        }

        [Fact]
        public void Repo_Standards_File_Parses()
        {
            ProjectSettings settings = TestStandards.Load();

            Assert.Equal(TagShapes.Rect, settings.TagSymbols.Wall.Shape);
            Assert.Equal(new[] { "{ma}" }, settings.TagSymbols.Door.Lines);
        }

        [Fact]
        public void Frame_Keeps_Its_Size_For_Codes_And_Grows_For_Long_Capital_Names()
        {
            Assert.Equal(4 * 200, TagSymbolRules.EstimateWidth("T100", 250), 6); // mã kiểu: khung như trước giờ
            Assert.Equal(10 * 200, TagSymbolRules.EstimateWidth("D1200x2200", 250), 6);
            Assert.Equal(2 * 200, TagSymbolRules.EstimateWidth("D1", 250), 6);
            TagSymbolLayout wide = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetRectCode), new[] { new TagRowContent("TUONG NGAN", 1, "MA", "Mã") }, 250);
            Assert.True(wide.HalfWidth > ((9.46 / 2) + 0.2) * 250); // chữ thật (Arial) dài 9,46 × cao: khung còn hở hai đầu
            Assert.Equal(TagSymbolRules.EstimateWidth("TUONG NGAN DO", 250), TagSymbolRules.EstimateWidth("TƯỜNG NGĂN ĐỎ", 250), 6);
            Assert.Equal(0, TagSymbolRules.EstimateWidth(string.Empty, 250));
            Assert.True(TagSymbolRules.EstimateWidth("\uD83D", 250) > 0); // ký tự hỏng: không văng lỗi
        }

        [Fact]
        public void Safe_File_Name_Replaces_Spaces_And_Invalid_Chars()
        {
            Assert.Equal("Ky_hieu_cua", SymbolFiles.SafeFileName("Ky hieu cua"));
            Assert.Equal("a_b", SymbolFiles.SafeFileName("a;b"));
            Assert.Equal("KYHIEU", SymbolFiles.SafeFileName(""));
        }
    }
}
