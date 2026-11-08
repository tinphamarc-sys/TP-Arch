using System;
using System.Linq;
using TPArch.Core.Hatching;
using Xunit;

namespace TPArch.Core.Tests.Hatching
{
    public class HatchDensityTests
    {
        private static HatchPattern Pattern(string text) => PatFileParser.Parse(text).Single();

        private static readonly HatchPattern Ansi31Iso = Pattern("*ANSI31, iso\n45, 0,0, 0,3.175\n");

        private static readonly HatchPattern Ansi31Inch = Pattern("*ANSI31, inch\n45, 0,0, 0,.125\n");

        [Fact]
        public void NativeSpacing_Continuous_Lines_Is_Line_Gap()
        {
            Assert.Equal(3.175, HatchDensity.NativeSpacing(Ansi31Iso)!.Value, 6);
        }

        [Fact]
        public void NativeSpacing_Two_Families_Is_Denser()
        {
            double spacing = HatchDensity.NativeSpacing(BuiltInHatchPatterns.Find("ANSI37"))!.Value;

            Assert.Equal(3.175 / Math.Sqrt(2), spacing, 6);
        }

        [Fact]
        public void NativeSpacing_Dots_Uses_Repeat_Cell()
        {
            Assert.Equal(1.5875, HatchDensity.NativeSpacing(BuiltInHatchPatterns.Find("DOTS"))!.Value, 6);
        }

        [Fact]
        public void NativeSpacing_Random_Pattern_Is_Grain_Size_Not_Family_Offset()
        {
            HatchPattern conc = BuiltInHatchPatterns.Find("AR-CONC")!;
            double spacing = HatchDensity.NativeSpacing(conc)!.Value;

            Assert.True(spacing < conc.Families.Min(f => Math.Abs(f.DeltaY)), $"AR-CONC cỡ hạt {spacing} phải nhỏ hơn mọi |dời Y|.");
            Assert.True(spacing > 3.175);
        }

        [Fact]
        public void NativeSpacing_Solid_Or_Empty_Is_Null()
        {
            Assert.Null(HatchDensity.NativeSpacing(new HatchPattern("SOLID", "", Array.Empty<HatchLineFamily>())));
            Assert.Null(HatchDensity.NativeSpacing(new HatchPattern("X", "", new[] { new HatchLineFamily(0, 0, 0, 0, 0, Array.Empty<double>()) })));
            Assert.Null(HatchDensity.NativeSpacing(null));
        }

        [Theory]
        [InlineData(50, 31)]
        [InlineData(100, 63)]
        [InlineData(20, 13)]
        public void Scale_Follows_Drawing_Scale(double drawingScale, double expected)
        {
            Assert.Equal(expected, HatchDensity.Scale(Ansi31Iso, 2, drawingScale, 200), 6);
        }

        [Fact]
        public void Scale_Gives_Same_Paper_Spacing_For_Inch_And_Metric_Pat()
        {
            double iso = HatchDensity.Scale(Ansi31Iso, 2, 50, 200);
            double inch = HatchDensity.Scale(Ansi31Inch, 2, 50, 200);

            // Khoảng nét khi in = tỉ lệ × khoảng gốc ÷ tỷ lệ bản vẽ — như nhau (sai số làm tròn 2 chữ số có nghĩa).
            Assert.Equal(iso * 3.175 / 50, inch * 0.125 / 50, 1);
            Assert.Equal(800, inch, 6);
        }

        [Fact]
        public void Scale_Without_Definition_Uses_Fallback()
        {
            Assert.Equal(200, HatchDensity.Scale(null, 2, 50, 200), 6);
            Assert.Equal(1, HatchDensity.Scale(null, 2, 50, 0), 6);
        }

        [Fact]
        public void Scale_Solid_Is_One()
        {
            Assert.Equal(1, HatchDensity.Scale(new HatchPattern("SOLID", "", Array.Empty<HatchLineFamily>()), 2, 50, 200), 6);
        }

        [Fact]
        public void Scale_Bad_Spacing_Uses_Default()
        {
            Assert.Equal(HatchDensity.Scale(Ansi31Iso, HatchDensity.DefaultPaperSpacing, 50, 1), HatchDensity.Scale(Ansi31Iso, 0, 50, 1), 6);
            Assert.Equal(HatchDensity.Scale(Ansi31Iso, HatchDensity.DefaultPaperSpacing, 50, 1), HatchDensity.Scale(Ansi31Iso, double.NaN, 50, 1), 6);
        }

        [Fact]
        public void Scale_Is_Clamped()
        {
            HatchPattern tiny = Pattern("*TINY, x\n0, 0,0, 0,1e-6\n");

            Assert.Equal(HatchDensity.MaxScale, HatchDensity.Scale(tiny, 10, 1000, 1), 6);
        }
    }
}
