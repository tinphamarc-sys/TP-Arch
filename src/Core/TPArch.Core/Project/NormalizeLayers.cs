using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Layer mẫu "đã hút" của một bước chuẩn hóa (V7-2, spec docs/specs/project/normalize.md mục 2): người dùng bấm nét mẫu → layer của nét vào danh sách; bước sau chỉ
    /// xét đối tượng vừa quét chọn VÀ nằm trên một layer trong danh sách. So tên không phân biệt hoa / thường (như AutoCAD). Nhớ trên máy dạng "A|B|C".
    /// </summary>
    public static class NormalizeLayers
    {
        private const char Separator = '|';

        /// <summary>Chuỗi đã nhớ → danh sách layer (bỏ trống, bỏ trùng, giữ thứ tự).</summary>
        public static List<string> Parse(string? text)
        {
            var layers = new List<string>();
            foreach (string part in (text ?? string.Empty).Split(Separator))
            {
                Add(layers, part);
            }

            return layers;
        }

        /// <summary>Danh sách layer → chuỗi để nhớ.</summary>
        public static string Format(IEnumerable<string>? layers) => string.Join(Separator.ToString(), (layers ?? Enumerable.Empty<string>()).Where(l => !string.IsNullOrWhiteSpace(l)));

        public static bool Contains(IEnumerable<string>? layers, string? layer) =>
            !string.IsNullOrEmpty(layer) && (layers ?? Enumerable.Empty<string>()).Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase));

        /// <summary>Hút thêm một layer; đã có (không phân biệt hoa / thường) hoặc trống → false. Tên layer chứa dấu ngăn "|" (AutoCAD không cho) → bỏ.</summary>
        public static bool Add(ICollection<string> layers, string? layer)
        {
            if (layers is null)
            {
                throw new ArgumentNullException(nameof(layers));
            }

            string name = (layer ?? string.Empty).Trim();
            if (name.Length == 0 || name.IndexOf(Separator) >= 0 || Contains(layers, name))
            {
                return false;
            }

            layers.Add(name);
            return true;
        }

        /// <summary>Chữ trong lời nhắc: "chưa hút layer" / "đã hút: A, B".</summary>
        public static string Describe(IReadOnlyCollection<string>? layers) =>
            layers is null || layers.Count == 0 ? "chưa hút layer" : "đã hút: " + string.Join(", ", layers);
    }
}
