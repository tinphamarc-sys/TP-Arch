using System;
using System.Collections.Generic;

namespace TPArch.Core.Hatching
{
    /// <summary>
    /// Một mẫu hatch đọc từ file .pat của AutoCAD (acad.pat / acadiso.pat). Dùng để vẽ ảnh xem trước trong bảng chọn mẫu.
    /// </summary>
    public sealed class HatchPattern
    {
        public HatchPattern(string name, string description, IReadOnlyList<HatchLineFamily> families)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Thiếu tên mẫu hatch.", nameof(name));
            }

            Name = name.Trim().ToUpperInvariant();
            Description = description ?? string.Empty;
            Families = families ?? throw new ArgumentNullException(nameof(families));
        }

        /// <summary>Tên mẫu, chữ HOA: ANSI31, AR-CONC...</summary>
        public string Name { get; }

        public string Description { get; }

        public IReadOnlyList<HatchLineFamily> Families { get; }

        /// <summary>SOLID = tô đặc (định nghĩa trong .pat chỉ là hình thức).</summary>
        public bool IsSolid => string.Equals(Name, "SOLID", StringComparison.Ordinal);
    }

    /// <summary>
    /// Một dòng định nghĩa trong .pat: <c>góc, gốc X, gốc Y, dời X, dời Y [, nét, khoảng hở, ...]</c>.
    /// Dời X đo DỌC theo hướng đường, dời Y đo VUÔNG GÓC (khoảng cách giữa các đường song song).
    /// Nét &gt; 0 = đoạn vẽ, &lt; 0 = khoảng hở, = 0 = chấm.
    /// </summary>
    public sealed class HatchLineFamily
    {
        public HatchLineFamily(double angleDegrees, double originX, double originY, double deltaX, double deltaY, IReadOnlyList<double> dashes)
        {
            AngleDegrees = angleDegrees;
            OriginX = originX;
            OriginY = originY;
            DeltaX = deltaX;
            DeltaY = deltaY;
            Dashes = dashes ?? Array.Empty<double>();
        }

        public double AngleDegrees { get; }

        public double OriginX { get; }

        public double OriginY { get; }

        public double DeltaX { get; }

        public double DeltaY { get; }

        public IReadOnlyList<double> Dashes { get; }
    }
}
