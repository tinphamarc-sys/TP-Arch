using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Hatching
{
    /// <summary>
    /// Định nghĩa dự phòng cho các mẫu hatch thông dụng (chép từ acadiso.pat) — dùng khi chưa đọc được file .pat của AutoCAD (lúc AutoCAD vừa mở, máy
    /// thiếu đường dẫn hỗ trợ…), để hình mẫu kiểu tường / vật liệu vẫn vẽ ĐÚNG hoa văn thay vì gạch chéo chung (lỗi 28/10).
    /// </summary>
    public static class BuiltInHatchPatterns
    {
        private const string Pat = @"
*ANSI31, ANSI Iron, Brick, Stone masonry
45, 0,0, 0,3.175
*ANSI32, ANSI Steel
45, 0,0, 0,9.525
45, 4.49013,0, 0,9.525, 3.175,-1.5875
*ANSI33, ANSI Bronze, Brass, Copper
45, 0,0, 0,6.35
45, 4.49013,0, 0,6.35, 3.175,-1.5875
*ANSI37, ANSI Lead, Zinc, Magnesium, Sound/Heat/Elec Insulation
45, 0,0, 0,3.175
135, 0,0, 0,3.175
*ANSI38, ANSI Aluminum
45, 0,0, 0,3.175
135, 0,0, 6.35,3.175, 7.9375,-4.7625
*CROSS, Series of crosses
0, 0,0, 6.35,6.35, 3.175,-9.525
90, 1.5875,-1.5875, 6.35,6.35, 3.175,-9.525
*NET, Horizontal / vertical grid
0, 0,0, 0,3.175
90, 0,0, 0,3.175
*NET3, Network pattern 0-60-120
0, 0,0, 0,3.175
60, 0,0, 0,3.175
120, 0,0, 0,3.175
*LINE, Parallel horizontal lines
0, 0,0, 0,3.175
*SQUARE, Small aligned squares
0, 0,0, 0,3.175, 3.175,-3.175
90, 0,0, 0,3.175, 3.175,-3.175
*DOTS, Series of dots
0, 0,0, 0.79375,1.5875, 0,-1.5875
*BRICK, Brick or masonry-type surface
0, 0,0, 0,6.35
90, 0,0, 0,12.7, 6.35,-6.35
90, 6.35,0, 0,12.7, -6.35,6.35
*AR-B816, 8x16 Block elevation stretcher bond
0, 0,0, 0,203.2
90, 0,0, 203.2,203.2, 203.2,-203.2
*AR-B88, 8x8 Block elevation stretcher bond
0, 0,0, 0,203.2
90, 0,0, 203.2,101.6, 203.2,-203.2
*AR-BRSTD, Standard brick elevation stretcher bond
0, 0,0, 0,67.7
90, 0,0, 67.7,101.6, 67.7,-67.7
*AR-CONC, Random dot and stone pattern
50, 0,0, 104.896,-149.807, 19.05,-209.55
355, 0,0, -51.7604,187.258, 15.24,-167.64
100.4514, 15.182,-1.32825, 145.92,-176.27, 16.19,-178.09
*AR-SAND, Random dot pattern
37.5, 0,0, 28.5242,-31.0254, 0,-38.1, 0,-48.26, 0,-29.21
7.5, 0,0, 50.2799,-29.2042, 0,-19.05, 0,-48.26, 0,-31.75
*GRAVEL, Gravel pattern
228.0128, 18.288,25.4, 305.85,-5.6796, 4.7, -332.71
*HONEY, Honeycomb pattern
0, 0,0, 4.7625,2.74963, 3.175,-6.35
120, 0,0, 4.7625,2.74963, 3.175,-6.35
60, 0,0, 4.7625,2.74963, -6.35,3.175
*INSUL, Insulation material
0, 0,0, 0,9.525
0, 0,3.175, 0,9.525, 3.175,-3.175
0, 0,6.35, 0,9.525, 3.175,-3.175
";

        private static readonly Lazy<IReadOnlyList<HatchPattern>> Parsed =
            new Lazy<IReadOnlyList<HatchPattern>>(() => PatFileParser.Parse(Pat));

        /// <summary>Mọi mẫu dự phòng (không có SOLID — SOLID tô đặc, không cần định nghĩa nét).</summary>
        public static IReadOnlyList<HatchPattern> All => Parsed.Value;

        /// <summary>Mẫu dự phòng theo tên (không phân biệt hoa thường); null nếu không có.</summary>
        public static HatchPattern? Find(string? name) => string.IsNullOrWhiteSpace(name)
            ? null
            : All.FirstOrDefault(p => string.Equals(p.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
