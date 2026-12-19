using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Hatching
{
    /// <summary>
    /// Mẫu hatch AutoCAD cài sẵn ở MỌI máy (acad.pat / acadiso.pat gốc). Mẫu ngoài danh sách này (mẫu công ty, mẫu đối tác chép thêm vào acadiso.pat…) máy khác có thể
    /// không có → Lưu bộ chuẩn chép vào thư viện TP Arch (người dùng chốt 19/12, spec settings/harvest.md).
    /// </summary>
    public static class StockHatchPatterns
    {
        private static readonly HashSet<string> Names = new HashSet<string>(new[]
        {
            "SOLID", "ANGLE", "ANSI31", "ANSI32", "ANSI33", "ANSI34", "ANSI35", "ANSI36", "ANSI37", "ANSI38",
            "AR-B816", "AR-B816C", "AR-B88", "AR-BRELM", "AR-BRSTD", "AR-CONC", "AR-HBONE", "AR-PARQ1", "AR-RROOF", "AR-RSHKE", "AR-SAND",
            "BOX", "BRASS", "BRICK", "BRSTONE", "CLAY", "CORK", "CROSS", "DASH", "DOLMIT", "DOTS", "EARTH", "ESCHER", "FLEX",
            "GOST_GLASS", "GOST_WOOD", "GOST_GROUND", "GRASS", "GRATE", "GRAVEL", "HEX", "HONEY", "HOUND", "INSUL",
            "ACAD_ISO02W100", "ACAD_ISO03W100", "ACAD_ISO04W100", "ACAD_ISO05W100", "ACAD_ISO06W100", "ACAD_ISO07W100", "ACAD_ISO08W100",
            "ACAD_ISO09W100", "ACAD_ISO10W100", "ACAD_ISO11W100", "ACAD_ISO12W100", "ACAD_ISO13W100", "ACAD_ISO14W100", "ACAD_ISO15W100",
            "JIS_LC_20", "JIS_LC_20A", "JIS_LC_8", "JIS_LC_8A", "JIS_RC_10", "JIS_RC_15", "JIS_RC_18", "JIS_RC_30", "JIS_STN_1E", "JIS_STN_2.5", "JIS_WOOD",
            "LINE", "MUDST", "NET", "NET3", "PLAST", "PLASTI", "SACNCR", "SQUARE", "STARS", "STEEL", "SWAMP", "TRANS", "TRIANG", "ZIGZAG",
        }, StringComparer.OrdinalIgnoreCase);

        /// <summary>Mẫu có sẵn trong AutoCAD gốc (không phân biệt hoa thường).</summary>
        public static bool IsStock(string? name) => !string.IsNullOrWhiteSpace(name) && Names.Contains(name!.Trim());

        /// <summary>
        /// Mẫu cần chép vào thư viện TP Arch khi Lưu: tên mẫu của các vật liệu, bỏ trống / mẫu AutoCAD gốc / mẫu đã có trong thư viện (<paramref name="inLibrary"/>),
        /// mỗi tên một lần (giữ thứ tự gặp đầu).
        /// </summary>
        public static IReadOnlyList<string> ToCopy(IEnumerable<string?> hatches, Func<string, bool> inLibrary)
        {
            if (hatches is null)
            {
                throw new ArgumentNullException(nameof(hatches));
            }

            if (inLibrary is null)
            {
                throw new ArgumentNullException(nameof(inLibrary));
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return hatches
                .Where(h => !string.IsNullOrWhiteSpace(h))
                .Select(h => h!.Trim())
                .Where(h => !IsStock(h) && seen.Add(h) && !inLibrary(h))
                .ToList();
        }
    }
}
