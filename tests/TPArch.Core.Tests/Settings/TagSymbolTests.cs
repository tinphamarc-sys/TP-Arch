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
            List<string> rows = TagSymbolRules.FillLines(symbol, Door);

            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, rows, 250);

            Assert.Equal(3, layout.Rows.Count);
            Assert.True(layout.Rows[0].Center.Y > layout.Rows[1].Center.Y && layout.Rows[1].Center.Y > layout.Rows[2].Center.Y);
            double r = layout.CircleRadius;
            foreach ((var center, string text) in layout.Rows)
            {
                double halfW = TagSymbolRules.EstimateWidth(text, 250) / 2;
                double x = halfW, y = System.Math.Abs(center.Y) + 125;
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

            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, new[] { "T110" }, 100);

            Assert.Equal(4, layout.Outline.Count);
            Assert.Equal((4 * 75 / 2.0) + 40, layout.HalfWidth, 6);
            Assert.Equal(50 + 40, layout.HalfHeight, 6);
            Assert.All(layout.Bulges, b => Assert.Equal(0, b));
        }

        [Fact]
        public void Capsule_Has_Round_Ends_And_Hexagon_Has_Tips()
        {
            TagSymbolLayout capsule = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetCapsuleCodeSize), new[] { "D1", "900x2200" }, 100);
            TagSymbolLayout hexagon = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetHexagonCode), new[] { "D1" }, 100);
            TagSymbolLayout ellipse = TagSymbolRules.Layout(TagSymbolRules.Preset(TagSymbolRules.PresetEllipseCode), new[] { "W12" }, 100);

            Assert.Equal(new[] { 0.0, 1.0, 0.0, 1.0 }, capsule.Bulges);
            Assert.Single(capsule.Dividers);
            Assert.Equal(6, hexagon.Outline.Count);
            Assert.Equal(hexagon.HalfWidth, hexagon.Outline.Max(p => p.X), 6);
            Assert.True(ellipse.EllipseA >= ellipse.EllipseB && ellipse.EllipseA > (3 * 75 / 2.0));
        }

        [Theory]
        [InlineData("Kyhieucua", "{ma}")]
        [InlineData("Kich thuoc", "{rong}x{cao}")]
        [InlineData("Cao do", "{caodo}")]
        [InlineData("Kích thước", "{rong}x{cao}")]
        [InlineData("MA", "{ma}")]
        [InlineData("RONG", "{rong}")]
        [InlineData("CAO", "{cao}")]
        [InlineData("TEN", "{ten}")]
        [InlineData("GHICHU", null)]
        public void Attribute_Tag_Maps_To_Content(string tag, string? expected)
        {
            Assert.Equal(expected, TagSymbolRules.AttributeTemplate(tag));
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
            Assert.Equal(1, parsed.Door.TextScale);
            Assert.Equal(TagShapes.Rect, parsed.Wall.Shape);
        }

        [Fact]
        public void Set_Stores_Copy_And_Round_Trips()
        {
            var settings = new TagSymbolSettings();
            TagSymbol company = TagSymbolRules.Preset(TagSymbolRules.PresetCircleDoor3);
            company.Block = "Ky hieu cua";
            company.DrawnScale = 100;

            settings.Set(TagKinds.Door, company);
            company.Lines.Clear();
            TagSymbolSettings back = JsonCodec.Deserialize<TagSymbolSettings>(JsonCodec.Serialize(settings));

            Assert.Equal(3, back.Door.Lines.Count);
            Assert.True(back.Door.UsesBlock);
            Assert.Equal("Ky hieu cua", back.Door.Block);
            Assert.Equal(100, back.Door.DrawnScale);
        }

        [Fact]
        public void Repo_Standards_File_Parses()
        {
            ProjectSettings settings = TestStandards.Load();

            Assert.Equal(TagShapes.Rect, settings.TagSymbols.Wall.Shape);
            Assert.Equal(new[] { "{ma}" }, settings.TagSymbols.Door.Lines);
        }

        [Fact]
        public void Simplify_Removes_Vietnamese_Marks_And_Spaces()
        {
            Assert.Equal("KICHTHUOC", TagSymbolRules.Simplify("Kích thước"));
            Assert.Equal("DODAY", TagSymbolRules.Simplify("độ dày"));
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
