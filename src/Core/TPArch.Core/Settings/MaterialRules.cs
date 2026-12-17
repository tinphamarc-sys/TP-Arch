using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TPArch.Core.Settings
{
    /// <summary>Luật ô vật liệu trên tab ⚙ Tiêu chuẩn (spec settings/material-tiles.md).</summary>
    public static class MaterialRules
    {
        private static readonly Regex CopySuffix = new Regex(@"\s*\((\d+)\)\s*$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Tên bản sao khi Nhân bản: "Tên (2)", "Tên (3)"… chưa trùng vật liệu nào (không phân biệt hoa thường). Nhân bản "Tên (2)" → "Tên (3)", không thành "Tên (2) (2)".
        /// Giữ nguyên ký tự trong tên (vd. "Tấm tường / panel") — tên vật liệu không phải tên file.
        /// </summary>
        public static string CopyName(string? name, IEnumerable<string?>? taken)
        {
            string baseName = CopySuffix.Replace((name ?? string.Empty).Trim(), string.Empty).Trim();
            if (baseName.Length == 0)
            {
                baseName = "Vật liệu";
            }

            var used = new HashSet<string>((taken ?? Enumerable.Empty<string?>()).Select(n => (n ?? string.Empty).Trim()), StringComparer.OrdinalIgnoreCase);
            for (int i = 2; ; i++)
            {
                string candidate = $"{baseName} ({i})";
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>Bản sao đủ thông số (mẫu, mật độ, góc, layer riêng) với id + tên mới.</summary>
        public static MaterialDefinition Copy(MaterialDefinition source, string newId, string newName)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            return new MaterialDefinition(newId, newName, source.Code, source.Hatch, source.HatchScale)
            {
                HatchSpacing = source.HatchSpacing,
                HatchAngle = source.HatchAngle,
                LayerId = source.LayerId,
                Color = source.Color,
            };
        }
    }
}
