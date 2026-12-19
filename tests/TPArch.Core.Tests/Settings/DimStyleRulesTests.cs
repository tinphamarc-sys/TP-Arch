using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public sealed class DimStyleRulesTests
    {
        [Theory]
        [InlineData("M-Dim_1.{0}", "M-Dim")]
        [InlineData("KT_1.{0}", "KT")]
        [InlineData("DIM{0}", "DIM")]
        [InlineData("", "M-Dim")]
        [InlineData(null, "M-Dim")]
        public void BaseName_Strips_Scale_Suffix(string? pattern, string expected)
        {
            Assert.Equal(expected, DimStyleRules.BaseName(pattern));
        }

        [Theory]
        [InlineData("KT", "KT_1.{0}")]
        [InlineData("  KT:DIM ", "KTDIM_1.{0}")]
        [InlineData("", "M-Dim_1.{0}")]
        public void Pattern_Cleans_Name_And_Adds_Suffix(string baseName, string expected)
        {
            Assert.Equal(expected, DimStyleRules.Pattern(baseName));
        }

        [Fact]
        public void Pattern_Round_Trips_Through_NameFor()
        {
            var spec = new DimStyleSpec { Name = DimStyleRules.Pattern("KT-DIM") };
            Assert.Equal("KT-DIM_1.50", spec.NameFor(50));
            Assert.Equal("KT-DIM", DimStyleRules.BaseName(spec.Name));
        }

        [Theory]
        [InlineData("M-Dim_1.100", "M-Dim")]
        [InlineData("KT-DIM", "KT-DIM")]
        [InlineData("NCD_1.abc", "NCD_1.abc")]
        [InlineData("ISO-25", "ISO-25")]
        [InlineData("", "M-Dim")]
        public void SampleName_Drops_Numeric_Scale_Suffix(string style, string expected)
        {
            Assert.Equal(expected, DimStyleRules.SampleName(style));
        }

        [Fact]
        public void ScalesToApply_Adds_Drawing_Scale_Sorted_Without_Duplicates()
        {
            var spec = new DimStyleSpec { Scales = new List<double> { 100, 20, 50, 50, -1 } };
            Assert.Equal(new double[] { 20, 50, 75, 100 }, DimStyleRules.ScalesToApply(spec, 75));
            Assert.Equal(new double[] { 20, 50, 100 }, DimStyleRules.ScalesToApply(spec, 100));
        }

        [Fact]
        public void Defaults_Have_Common_Scales_And_Fixed_Extension()
        {
            var spec = new DimStyleSpec();
            Assert.Equal(new double[] { 20, 25, 50, 100, 200 }, spec.Scales);
            Assert.True(spec.TextAbove);
            Assert.Equal(0, spec.Decimals);
            Assert.Equal(7, spec.FixedExtension);
            Assert.Equal(string.Empty, spec.Sample);
        }

        [Fact]
        public void Old_Json_Without_New_Fields_Gets_Defaults()
        {
            DimStyleSpec spec = JsonCodec.Deserialize<DimStyleSpec>("{\"name\":\"M-Dim_1.{0}\",\"textHeight\":3}");
            Assert.Equal(3, spec.TextHeight);
            Assert.Equal(new double[] { 20, 25, 50, 100, 200 }, spec.Scales);
            Assert.True(spec.TextAbove);
            Assert.Equal(string.Empty, spec.Sample);
        }

        [Fact]
        public void WithLook_Takes_Sample_Look_Keeps_Name_And_Scales()
        {
            var draft = new DimStyleSpec { Name = "KT_1.{0}", Scales = new List<double> { 50 }, TextHeight = 2.5 };
            var sample = new DimStyleSpec { Sample = "NCD", Name = "NCD_1.{0}", TextHeight = 3, Arrow = "_DOT", Scales = new List<double> { 100 } };

            DimStyleSpec spec = DimStyleRules.WithLook(draft, sample);

            Assert.Equal("KT_1.{0}", spec.Name);
            Assert.Equal(new double[] { 50 }, spec.Scales);
            Assert.Equal(3, spec.TextHeight, 6);
            Assert.Equal("_DOT", spec.Arrow);
            Assert.Equal("NCD", spec.Sample);
            Assert.Equal(new double[] { 100 }, sample.Scales);
        }

        [Fact]
        public void Changes_Empty_When_Same()
        {
            var saved = new DimStyleSpec();
            Assert.Empty(DimStyleRules.Changes(saved, DimStyleRules.Clone(saved)));
        }

        [Fact]
        public void Changes_Lists_Edited_Fields_Only()
        {
            var saved = new DimStyleSpec();
            DimStyleSpec draft = DimStyleRules.Clone(saved);
            draft.Arrow = "_DOT";
            draft.ExtensionColor = 2;
            draft.BaselineSpacing = 10;
            draft.Scales = new List<double> { 100 };
            draft.Name = "KT_1.{0}";

            List<DimField> changes = DimStyleRules.Changes(saved, draft);

            Assert.Equal(new[] { DimField.Arrow, DimField.BaselineSpacing, DimField.LineColor }, changes);
            Assert.Equal("kiểu mũi tên, khoảng lớp, màu nét", DimStyleRules.Describe(changes));
        }

        [Fact]
        public void Changes_Font_Counts_As_Text_Style()
        {
            var saved = new DimStyleSpec();
            DimStyleSpec draft = DimStyleRules.Clone(saved);
            draft.Font = "romans.shx";
            Assert.Equal(new[] { DimField.TextStyle }, DimStyleRules.Changes(saved, draft));
        }

        [Fact]
        public void FromDimension_Paper_Values_Kept_When_DimScale_Used()
        {
            var current = new DimStyleSpec { Name = "M-Dim_1.{0}", Scales = new List<double> { 50, 100 } };
            var reading = new DimReading
            {
                StyleName = "KT-DIM_1.100", DimScale = 100, TextHeight = 2, Arrow = "_DOT", ArrowSize = 1.2, FixedExtensionOn = true, FixedExtension = 5,
                BaselineSpacing = 8, Decimals = 1, LineColor = 3, ExtensionColor = 3, TextColor = 7, TextAbove = false, TextGap = 0.8,
                DimLineExtend = 0, ExtensionExtend = 1.5, ExtensionOffset = 2, Rounding = 5, TextStyle = "romans", Font = "romans.shx", TextWidth = 0.9,
            };

            DimStyleSpec spec = DimStyleRules.FromDimension(reading, current, 100);

            Assert.Equal("KT-DIM", spec.Sample);
            Assert.Equal("M-Dim_1.{0}", spec.Name);
            Assert.Equal(new double[] { 50, 100 }, spec.Scales);
            Assert.Equal(2, spec.TextHeight, 6);
            Assert.Equal("_DOT", spec.Arrow);
            Assert.Equal(1.2, spec.ArrowSize, 6);
            Assert.Equal(5, spec.FixedExtension, 6);
            Assert.Equal(8, spec.BaselineSpacing, 6);
            Assert.Equal(1, spec.Decimals);
            Assert.Equal(3, spec.LineColor);
            Assert.Equal(7, spec.TextColor);
            Assert.False(spec.TextAbove);
            Assert.Equal(0.8, spec.TextGap, 6);
            Assert.Equal(1.5, spec.ExtensionExtend, 6);
            Assert.Equal(2, spec.ExtensionOffset, 6);
            Assert.Equal(5, spec.Rounding, 6);
            Assert.Equal("romans", spec.TextStyle);
            Assert.Equal("romans.shx", spec.Font);
            Assert.Equal(0.9, spec.TextWidth, 6);
        }

        [Fact]
        public void FromDimension_Model_Size_Dim_Divided_By_Drawing_Scale()
        {
            var reading = new DimReading { StyleName = "ISO-25", DimScale = 1, TextHeight = 250, ArrowSize = 100, BaselineSpacing = 700, FixedExtensionOn = false };

            DimStyleSpec spec = DimStyleRules.FromDimension(reading, new DimStyleSpec(), 100);

            Assert.Equal(2.5, spec.TextHeight, 6);
            Assert.Equal(1, spec.ArrowSize, 6);
            Assert.Equal(7, spec.BaselineSpacing, 6);
            Assert.Equal(7, spec.FixedExtension, 6);
            Assert.Equal(string.Empty, spec.Arrow);
        }

        [Fact]
        public void FromDimension_Tick_Size_Becomes_Oblique()
        {
            var reading = new DimReading { StyleName = "A", DimScale = 50, TextHeight = 2.5, TickSize = 1.5, ArrowSize = 3 };
            DimStyleSpec spec = DimStyleRules.FromDimension(reading, new DimStyleSpec(), 50);
            Assert.Equal("_OBLIQUE", spec.Arrow);
            Assert.Equal(1.5, spec.ArrowSize, 6);
        }

        [Fact]
        public void FromDimension_Does_Not_Change_Current()
        {
            var current = new DimStyleSpec();
            DimStyleRules.FromDimension(new DimReading { StyleName = "X", DimScale = 100, TextHeight = 4 }, current, 100);
            Assert.Equal(2.5, current.TextHeight, 6);
        }

        [Theory]
        [InlineData("_archtick", false, "_ARCHTICK")]
        [InlineData("", false, "")]
        [InlineData("_ClosedFilled", false, "")]
        [InlineData("_DOT", true, "_OBLIQUE")]
        public void NormalizeArrow_Maps_Block_Names(string name, bool tick, string expected)
        {
            Assert.Equal(expected, DimStyleRules.NormalizeArrow(name, tick));
        }

        [Theory]
        [InlineData(100, 2.5, 100, 1)]
        [InlineData(1, 250, 100, 100)]
        [InlineData(1, 2.5, 100, 1)]
        [InlineData(0, 250, 50, 50)]
        public void ModelFactor_Detects_Model_Size_Dims(double dimScale, double text, double drawingScale, double expected)
        {
            Assert.Equal(expected, DimStyleRules.ModelFactor(dimScale, text, drawingScale), 6);
        }

        [Theory]
        [InlineData(0, "0")]
        [InlineData(2, "0.00")]
        public void DecimalsLabel_Shows_Zeros(int decimals, string expected)
        {
            Assert.Equal(expected, DimStyleRules.DecimalsLabel(decimals));
        }

        [Fact]
        public void ScaleLabel_Formats_Ratio()
        {
            Assert.Equal("1:50", DimStyleRules.ScaleLabel(50));
            Assert.Equal("1:12.5", DimStyleRules.ScaleLabel(12.5));
        }
    }

    public sealed class DimRowsTests
    {
        [Fact]
        public void Respace_Moves_Outer_Rows_To_Spacing()
        {
            // Ba hàng dim ngang phía trên hình (gốc gióng y = 0): đường dim ở 500, 1300, 2000 → khoảng 1000.
            var items = new List<DimRowItem>
            {
                new DimRowItem(0, 0, 500, 0),
                new DimRowItem(1, 0, 1300, 0),
                new DimRowItem(2, Math.PI, 2000, 0),
                new DimRowItem(3, 0, 510, 0),
            };

            Dictionary<int, double> moves = DimRows.Respace(items, 1000);

            Assert.False(moves.ContainsKey(0));
            Assert.Equal(-10, moves[3], 6);
            Assert.Equal(200, moves[1], 6);
            Assert.Equal(500, moves[2], 6);
        }

        [Fact]
        public void Respace_Below_Side_Moves_Negative()
        {
            var items = new List<DimRowItem> { new DimRowItem(0, 0, -500, 0), new DimRowItem(1, 0, -900, 0) };
            Dictionary<int, double> moves = DimRows.Respace(items, 700);
            Assert.Equal(-300, moves[1], 6);
            Assert.False(moves.ContainsKey(0));
        }

        [Fact]
        public void Respace_Separates_Directions()
        {
            var items = new List<DimRowItem> { new DimRowItem(0, 0, 500, 0), new DimRowItem(1, Math.PI / 2, 900, 0) };
            Assert.Empty(DimRows.Respace(items, 700));
        }

        [Fact]
        public void Respace_Nothing_For_Bad_Spacing()
        {
            Assert.Empty(DimRows.Respace(new List<DimRowItem> { new DimRowItem(0, 0, 1, 0) }, 0));
        }
    }

    public sealed class DimSampleLibraryTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "tpa-dim-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [Fact]
        public void Missing_Folder_Is_Empty()
        {
            Assert.Empty(DimSampleLibrary.ReadAll(_folder));
        }

        [Fact]
        public void Write_Then_Read_Sorted_And_Overwrites_Same_Name()
        {
            DimSampleLibrary.Write(_folder, new DimStyleSpec { Sample = "NCD", TextHeight = 3 });
            DimSampleLibrary.Write(_folder, new DimStyleSpec { Sample = "KT:DIM", TextHeight = 2 });
            DimSampleLibrary.Write(_folder, new DimStyleSpec { Sample = "NCD", TextHeight = 3.5 });

            IReadOnlyList<DimStyleSpec> all = DimSampleLibrary.ReadAll(_folder);

            Assert.Equal(new[] { "KT DIM", "NCD" }, all.Select(s => s.Sample));
            Assert.Equal(3.5, all[1].TextHeight, 6);
            Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
        }

        [Fact]
        public void Empty_Name_Not_Written()
        {
            Assert.Null(DimSampleLibrary.Write(_folder, new DimStyleSpec { Sample = " " }));
            Assert.False(Directory.Exists(_folder));
        }

        [Fact]
        public void Broken_File_Skipped()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Path.Combine(_folder, "hong.json"), "{not json");
            DimSampleLibrary.Write(_folder, new DimStyleSpec { Sample = "A" });
            Assert.Single(DimSampleLibrary.ReadAll(_folder));
        }
    }
}
