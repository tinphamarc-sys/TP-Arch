using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TPArch.Core.Hatching
{
    /// <summary>
    /// Ghi mẫu hatch ra file .pat (người dùng chốt 19/12, spec settings/harvest.md: hút hatch có mẫu riêng chưa cài → lưu .pat vào thư mục TP Arch chung).
    /// </summary>
    public static class PatWriter
    {
        /// <summary>
        /// Dựng lại định nghĩa GỐC của mẫu từ các dòng nét của một hatch đã vẽ (<paramref name="worldLines"/>: góc / gốc / khoảng dời / nét theo bản vẽ — như DXF:
        /// đã nhân tỉ lệ, đã xoay theo góc hatch, khoảng dời là véc tơ trong bản vẽ). Bỏ tỉ lệ <paramref name="scale"/> và góc <paramref name="angleDegrees"/>
        /// của hatch, đưa khoảng dời về dạng .pat (dọc đường, vuông góc đường).
        /// </summary>
        public static HatchPattern FromDrawnLines(string name, IEnumerable<HatchLineFamily> worldLines, double scale, double angleDegrees)
        {
            double s = scale > 1e-12 && !double.IsNaN(scale) && !double.IsInfinity(scale) ? scale : 1;
            var families = new List<HatchLineFamily>();
            foreach (HatchLineFamily line in worldLines)
            {
                double worldAngle = line.AngleDegrees * Math.PI / 180;
                double hatchAngle = angleDegrees * Math.PI / 180;
                (double ox, double oy) = Rotate(line.OriginX, line.OriginY, -hatchAngle);
                (double dx, double dy) = Rotate(line.DeltaX, line.DeltaY, -worldAngle);
                families.Add(new HatchLineFamily(
                    NormalizeDegrees(line.AngleDegrees - angleDegrees),
                    ox / s,
                    oy / s,
                    dx / s,
                    dy / s,
                    line.Dashes.Select(d => d / s).ToArray()));
            }

            return new HatchPattern(name, name, families);
        }

        /// <summary>Nội dung file .pat (một mẫu): <c>*TÊN, mô tả</c> rồi mỗi dòng một họ nét, số kiểu dấu chấm, kết thúc bằng dòng trống.</summary>
        public static string Write(HatchPattern pattern)
        {
            var text = new StringBuilder();
            text.Append('*').Append(pattern.Name);
            text.Append(", ").Append(string.IsNullOrWhiteSpace(pattern.Description) ? pattern.Name : pattern.Description.Replace("\r", " ").Replace("\n", " "));
            text.Append("\r\n");
            foreach (HatchLineFamily family in pattern.Families)
            {
                var numbers = new List<double> { family.AngleDegrees, family.OriginX, family.OriginY, family.DeltaX, family.DeltaY };
                numbers.AddRange(family.Dashes);
                text.Append(string.Join(", ", numbers.Select(Number))).Append("\r\n");
            }

            return text.Append("\r\n").ToString(); // dòng trống cuối như file tách của PatLibrary (AutoCAD cần)
        }

        /// <summary>Tên file của mẫu: &lt;TÊN&gt;.pat (AutoCAD tìm mẫu riêng theo tên file).</summary>
        public static string FileName(string patternName) => patternName.Trim().ToUpperInvariant() + ".pat";

        private static string Number(double value)
        {
            double rounded = Math.Round(value, 8);
            if (Math.Abs(rounded) < 1e-10)
            {
                rounded = 0;
            }

            return rounded.ToString("0.########", CultureInfo.InvariantCulture);
        }

        private static (double X, double Y) Rotate(double x, double y, double radians)
        {
            double c = Math.Cos(radians);
            double sn = Math.Sin(radians);
            return (x * c - y * sn, x * sn + y * c);
        }

        private static double NormalizeDegrees(double degrees)
        {
            double d = degrees % 360;
            if (d < 0)
            {
                d += 360;
            }

            return Math.Abs(d - 360) < 1e-9 ? 0 : d;
        }
    }
}
