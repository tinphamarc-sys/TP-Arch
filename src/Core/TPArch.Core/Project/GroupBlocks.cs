using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;

namespace TPArch.Core.Project
{
    /// <summary>Nhóm của block nhóm (ADR-0022, spec room-deploy "Workflow v3"): mỗi tầng 3 block.</summary>
    public static class GroupBlockGroups
    {
        /// <summary>Tường, cửa, cột, dầm, sàn.</summary>
        public const string Walls = "TUONG";

        /// <summary>Hệ trục (lưới trục, trục, bóng trục).</summary>
        public const string Grid = "TRUC";

        /// <summary>Vật dụng (đồ nội thất).</summary>
        public const string Furniture = "VATDUNG";

        public static readonly IReadOnlyList<string> All = new[] { Walls, Grid, Furniture };

        /// <summary>
        /// Nhóm của một đối tượng BIM theo loại vân tay (<see cref="BimKinds"/>); null = chú thích / khung nhìn → ở NGOÀI block (dim, tag, cos, ký hiệu, khung, bảng…).
        /// </summary>
        public static string? Of(string? kind)
        {
            switch (kind)
            {
                case BimKinds.Wall:
                case BimKinds.WallLine:
                case BimKinds.WallRegion:
                case BimKinds.Door:
                case BimKinds.Column:
                case BimKinds.Beam:
                case BimKinds.Slab:
                    return Walls;
                case BimKinds.Grid:
                case BimKinds.GridAxis:
                case BimKinds.GridBubble:
                    return Grid;
                case BimKinds.Furniture:
                    return Furniture;
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// Tên block nhóm (người dùng chốt 11/11): mẫu chỉnh được ở ⚙ Đặt tên, mặc định <see cref="DefaultPattern"/> → KIMTON-MBT1-TUONG. Chữ không dấu, hoa, chỉ chữ số
    /// và <c>-</c> <c>_</c> <c>.</c> (tên block AutoCAD đọc được mọi máy).
    /// </summary>
    public static class GroupBlockNames
    {
        public const string DefaultPattern = "{DA}-{VITRI}-{NHOM}";

        /// <summary>Mã dự án khi không có tên lẫn mã.</summary>
        public const string FallbackCode = "DA";

        private const int MaxCodeLength = 12;

        /// <summary>Mã dự án: ô "Mã dự án" nếu có, không thì rút từ tên (bỏ dấu, hoa, bỏ khoảng trắng, tối đa 12 ký tự), trống → <see cref="FallbackCode"/>.</summary>
        public static string ProjectCode(ProjectInfo? info)
        {
            string code = Clean(info?.Code);
            if (code.Length > 0)
            {
                return code;
            }

            code = Clean(info?.Name);
            if (code.Length > MaxCodeLength)
            {
                code = code.Substring(0, MaxCodeLength);
            }

            return code.Length > 0 ? code : FallbackCode;
        }

        /// <summary>
        /// Vị trí của mặt bằng tầng: "MB" + mã tầng. Tên tầng bắt đầu bằng "Tầng" → "T" + phần sau (số giữ nguyên, chữ lấy chữ đầu): Tầng 1 → MBT1, Tầng hầm 1 → MBTH1,
        /// Tầng lửng → MBTL; tên khác → bỏ dấu, viết liền: Mái → MBMAI, Tum → MBTUM.
        /// </summary>
        public static string LevelLocation(string? levelName) => "MB" + LevelCode(levelName);

        /// <summary>Vị trí của mặt cắt / mặt đứng phòng: "MC" + hướng (A, B…) + "-" + mã phòng → MCA-P1.</summary>
        public static string SectionLocation(string? viewKey, string? roomCode)
        {
            string key = Clean(viewKey);
            string room = Clean(roomCode);
            return "MC" + key + (room.Length > 0 ? "-" + room : string.Empty);
        }

        /// <summary>Ghép tên theo mẫu; mẫu trống → mặc định. Ký tự cấm trong tên block bị bỏ, dấu nối thừa (phần trống) bị gộp.</summary>
        public static string Compose(string? pattern, string code, string location, string group)
        {
            string text = string.IsNullOrWhiteSpace(pattern) ? DefaultPattern : pattern!;
            text = Replace(text, "{DA}", Clean(code));
            text = Replace(text, "{VITRI}", Clean(location));
            text = Replace(text, "{NHOM}", Clean(group));
            string name = Clean(text);
            while (name.Contains("--") || name.Contains("__"))
            {
                name = name.Replace("--", "-").Replace("__", "_");
            }

            name = name.Trim('-', '_', '.');
            return name.Length > 0 ? name : FallbackCode + "-" + Clean(group);
        }

        /// <summary>Bỏ dấu tiếng Việt, viết hoa, chỉ giữ chữ / số và <c>- _ .</c> (khoảng trắng và ký tự khác bị bỏ).</summary>
        public static string Clean(string? text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            foreach (char raw in text!.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                char c = char.ToUpperInvariant(raw);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.')
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        private static string LevelCode(string? levelName)
        {
            string[] words = Words(levelName);
            if (words.Length == 0)
            {
                return string.Empty;
            }

            if (words[0] != "TANG")
            {
                return string.Concat(words);
            }

            var builder = new StringBuilder("T");
            foreach (string word in words.Skip(1))
            {
                builder.Append(char.IsDigit(word[0]) ? word : word.Substring(0, 1));
            }

            return builder.ToString();
        }

        private static string[] Words(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return Array.Empty<string>();
            }

            return text!.Split(new[] { ' ', '\t', '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(Clean)
                .Where(w => w.Length > 0)
                .ToArray();
        }

        private static string Replace(string text, string token, string value)
        {
            int index;
            while ((index = text.IndexOf(token, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                text = text.Substring(0, index) + value + text.Substring(index + token.Length);
            }

            return text;
        }
    }

    /// <summary>Gốc block nhóm (ADR-0022): giao trục đầu của hai nhóm trục đầu tiên (vd. 1-A).</summary>
    public static class GroupBlockOrigin
    {
        /// <summary>
        /// Điểm (toạ độ thật) giao của trục ĐẦU nhóm thứ nhất với trục ĐẦU nhóm đầu tiên cắt nó; không có nút đó (lưới một nhóm, trục lẻ) → góc trái dưới khung bao
        /// lưới; lưới trống → gốc đặt lưới.
        /// </summary>
        public static Vector2 Of(PlacedGrid placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            GridSystem system = placed.System;
            GridLayoutResult layout = GridLayout.Compute(system);
            foreach (GridGroup first in system.Groups)
            {
                GridAxisDef? a = system.AxesOf(first.Id).FirstOrDefault();
                if (a is null)
                {
                    continue;
                }

                foreach (GridGroup second in system.Groups.Where(g => g.Id != first.Id))
                {
                    GridAxisDef? b = system.AxesOf(second.Id).FirstOrDefault();
                    LaidOutNode? node = b is null ? null : layout.Nodes.FirstOrDefault(n => n.AxisIds.Contains(a.Id) && n.AxisIds.Contains(b.Id));
                    if (node != null)
                    {
                        return placed.ToWorld(node.Point);
                    }
                }

                break;
            }

            if (layout.Bounds is GridBounds bounds)
            {
                return placed.ToWorld(bounds.Corners()[0]);
            }

            return placed.Origin;
        }
    }
}
