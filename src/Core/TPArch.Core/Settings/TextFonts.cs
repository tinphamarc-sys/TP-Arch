using System;
using System.IO;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Font của kiểu chữ có hiện được tiếng Việt Unicode không (thử file đối tác 27/11: kiểu chữ hiện hành gắn font VNI → chữ tool "MẶT CẮT" ra "M?T C?T"). Thuần — test
    /// <c>TextFontsTests</c>.
    /// </summary>
    public static class TextFonts
    {
        /// <summary>Font SHX chỉ có chữ Latin (không có dấu tiếng Việt).</summary>
        private static readonly string[] LatinOnlyShx =
        {
            "txt", "simplex", "romans", "romand", "romanc", "romant", "isocp", "isocp2", "isocp3", "isoct", "isoct2", "isoct3", "isocpeur", "iso", "monotxt", "complex",
            "italic", "italicc", "italict", "scripts", "scriptc", "gothice", "gothicg", "gothici", "greekc", "greeks", "syastro", "symap", "symath", "symeteo", "symusic",
        };

        /// <param name="typeface">Tên font TrueType của kiểu chữ (rỗng = kiểu dùng file SHX).</param>
        /// <param name="fileName">Tên file font (vd. arial.ttf, romans.shx, VNI-Avo).</param>
        public static bool ShowsVietnamese(string? typeface, string? fileName)
        {
            string face = (typeface ?? string.Empty).Trim();
            string file = (fileName ?? string.Empty).Trim();
            string name = face.Length > 0 ? face : Path.GetFileNameWithoutExtension(file);
            string lower = name.ToLowerInvariant();
            if (lower.StartsWith("vn", StringComparison.Ordinal) || lower.StartsWith(".vn", StringComparison.Ordinal) || lower.Contains("tcvn"))
            {
                return false; // VNI / .VnTime / VnArial / TCVN3: bảng mã cũ — chữ Unicode ra "?"
            }

            if (face.Length > 0)
            {
                return true; // TrueType Unicode
            }

            string extension = Path.GetExtension(file).ToLowerInvariant();
            if (extension == ".ttf" || extension == ".otf" || extension == ".ttc")
            {
                return true;
            }

            return !LatinOnlyShx.Contains(lower);
        }
    }
}
