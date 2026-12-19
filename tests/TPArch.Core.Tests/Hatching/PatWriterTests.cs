using System;
using System.Linq;
using TPArch.Core.Hatching;
using Xunit;

namespace TPArch.Core.Tests.Hatching
{
    public class PatWriterTests
    {
        private static HatchLineFamily Drawn(HatchLineFamily f, double scale, double angleDeg)
        {
            // Như AutoCAD ghi vào hatch: góc + góc hatch, gốc xoay theo góc hatch × tỉ lệ, khoảng dời thành véc tơ bản vẽ theo góc nét.
            double a = angleDeg * Math.PI / 180;
            double w = (f.AngleDegrees + angleDeg) * Math.PI / 180;
            double ox = (f.OriginX * Math.Cos(a) - f.OriginY * Math.Sin(a)) * scale;
            double oy = (f.OriginX * Math.Sin(a) + f.OriginY * Math.Cos(a)) * scale;
            double dx = (f.DeltaX * Math.Cos(w) - f.DeltaY * Math.Sin(w)) * scale;
            double dy = (f.DeltaX * Math.Sin(w) + f.DeltaY * Math.Cos(w)) * scale;
            return new HatchLineFamily(f.AngleDegrees + angleDeg, ox, oy, dx, dy, f.Dashes.Select(d => d * scale).ToArray());
        }

        [Fact]
        public void FromDrawnLines_Recovers_Base_Pattern()
        {
            var family = new HatchLineFamily(45, 1, 2, 0.5, 3.175, new[] { 6.0, -2.0 });
            HatchPattern back = PatWriter.FromDrawnLines("MYPAT", new[] { Drawn(family, 20, 30) }, 20, 30);

            HatchLineFamily f = Assert.Single(back.Families);
            Assert.Equal(45, f.AngleDegrees, 6);
            Assert.Equal(1, f.OriginX, 6);
            Assert.Equal(2, f.OriginY, 6);
            Assert.Equal(0.5, f.DeltaX, 6);
            Assert.Equal(3.175, f.DeltaY, 6);
            Assert.Equal(6, f.Dashes[0], 6);
            Assert.Equal(-2, f.Dashes[1], 6);
        }

        [Fact]
        public void Write_Then_Parse_Gives_Same_Pattern()
        {
            var pattern = new HatchPattern("parq-x", "Sàn gỗ", new[]
            {
                new HatchLineFamily(0, 0, 0, 0, 10, Array.Empty<double>()),
                new HatchLineFamily(90, 0, 0, 10, 30, new[] { 10.0, -20.0 }),
            });

            string text = PatWriter.Write(pattern);
            HatchPattern parsed = Assert.Single(PatFileParser.Parse(text));

            Assert.StartsWith("*PARQ-X, Sàn gỗ\r\n", text);
            Assert.EndsWith("\r\n\r\n", text);
            Assert.Equal("PARQ-X", parsed.Name);
            Assert.Equal(2, parsed.Families.Count);
            Assert.Equal(30, parsed.Families[1].DeltaY, 6);
            Assert.Equal(-20, parsed.Families[1].Dashes[1], 6);
        }

        [Fact]
        public void FileName_Is_Upper_Pattern_Name()
        {
            Assert.Equal("AR-PARQX.pat", PatWriter.FileName(" ar-parqx "));
        }
    }
}
