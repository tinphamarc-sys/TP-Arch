using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;

namespace TPArch.Core.Project
{
    /// <summary>Ba ô của bảng Vẽ cao độ gọn: cao các tầng (dưới → trên), cos tầng dưới cùng, tên tầng dưới cùng.</summary>
    public sealed class LevelQuickInput
    {
        /// <summary>Cao từng tầng từ dưới lên, vd. "3600 3x3300"; rỗng = một vạch cos.</summary>
        public string Heights { get; set; } = string.Empty;

        /// <summary>Cos tầng dưới cùng ("±0.000", "-0.450", "3600"…); rỗng = ±0.000.</summary>
        public string FirstCos { get; set; } = string.Empty;

        /// <summary>Tên tầng dưới cùng; các tầng sau đánh tiếp (Tầng 1 → Tầng 2…), tầng trên cùng = Mái.</summary>
        public string FirstName { get; set; } = "Tầng 1";
    }

    /// <summary>
    /// Bảng Vẽ cao độ GỌN (13/12, người dùng: "đồng bộ bố trí giao diện và các nút chức năng vẽ nhanh và quét của cao độ giống như lưới trục" — spec free-drawing "Cao độ như
    /// lưới trục"): như bảng Vẽ lưới gọn — Cao tầng + Cos đầu + Tên đầu → các tầng của MỘT bộ trục cos Riêng (không đổi Bảng cao độ). Thuần — test <c>LevelQuickTests</c>.
    /// </summary>
    public static class LevelQuick
    {
        /// <summary>Tầng từ ba ô (dưới → trên, chưa có mã); ô sai → null + câu lỗi tiếng Việt.</summary>
        public static List<BuildingLevel>? Build(LevelQuickInput input, out string error)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (!GridSpacing.TryParse(input.Heights, out List<double> heights, out error))
            {
                error = "Cao tầng: " + error;
                return null;
            }

            string cosText = (input.FirstCos ?? string.Empty).Trim();
            double first = 0;
            if (cosText.Length > 0 && !ProjectRules.TryParseCos(cosText, out first))
            {
                error = $"Cos đầu: \"{cosText}\" không phải cos (vd. ±0.000, -0.450)";
                return null;
            }

            List<string> names = Names(input.FirstName, heights.Count + 1);
            var levels = new List<BuildingLevel>();
            double elevation = first;
            for (int i = 0; i < names.Count; i++)
            {
                levels.Add(new BuildingLevel(names[i], elevation) { Id = string.Empty });
                if (i < heights.Count)
                {
                    elevation += heights[i];
                }
            }

            error = string.Empty;
            return levels;
        }

        /// <summary>
        /// Tên các tầng: tên đầu (rỗng = "Tầng 1"), các tầng sau đánh tiếp đuôi số / chữ (<see cref="GridNameSequence.Next"/>), tầng trên cùng = "Mái" (như Bảng cao độ gõ nhanh —
        /// <see cref="ProjectRules.Generate"/>) khi có từ 2 tầng.
        /// </summary>
        public static List<string> Names(string? firstName, int count)
        {
            string first = (firstName ?? string.Empty).Trim();
            if (first.Length == 0)
            {
                first = "Tầng 1";
            }

            var names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                names.Add(i == 0 ? first : GridNameSequence.Next(names[i - 1]));
            }

            if (count > 1)
            {
                names[count - 1] = ProjectRules.RoofName;
            }

            return names;
        }

        /// <summary>
        /// Các tầng (Bảng cao độ / cao độ đã lưu ★) → ba ô, nếu ba ô dựng lại ĐÚNG các tầng đó (cos + tên). Không đúng dạng (tên tự đặt, tầng hầm…) → null: bảng vẽ nguyên mẫu,
        /// ba ô mờ.
        /// </summary>
        public static LevelQuickInput? Describe(IEnumerable<BuildingLevel>? levels)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels ?? Enumerable.Empty<BuildingLevel>());
            if (sorted.Count == 0)
            {
                return null;
            }

            var heights = new List<double>();
            for (int i = 1; i < sorted.Count; i++)
            {
                heights.Add(Math.Round(sorted[i].Elevation - sorted[i - 1].Elevation, 3));
            }

            var input = new LevelQuickInput
            {
                Heights = GridSpacing.Format(heights),
                FirstCos = ProjectRules.FormatCos(sorted[0].Elevation),
                FirstName = sorted[0].Name ?? string.Empty,
            };
            List<BuildingLevel>? rebuilt = Build(input, out _);
            bool same = rebuilt != null && rebuilt.Count == sorted.Count && rebuilt.Zip(sorted, (a, b) =>
                Math.Abs(a.Elevation - b.Elevation) < Tolerance.Length && string.Equals(a.Name, (b.Name ?? string.Empty).Trim(), StringComparison.Ordinal)).All(x => x);
            return same ? input : null;
        }
    }
}
