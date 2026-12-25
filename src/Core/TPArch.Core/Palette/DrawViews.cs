using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Hình đang vẽ: mặt bằng / mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md, người dùng 24/12: "mọi công cụ đều có thể … vẽ tự do ở mọi diện của bản vẽ").
    /// Một lựa chọn chung cho tab Kiến trúc và Nội thất, nhớ trên máy (<see cref="StateKey"/>): cùng nút, cùng lệnh, vẽ theo hình đang chọn. Công cụ chưa có cách vẽ ở hình đó
    /// thì vẽ mặt bằng như cũ (không có nút chết).
    /// </summary>
    public static class DrawViews
    {
        public const string Plan = "plan";

        public const string Section = "section";

        public const string Elevation = "elevation";

        /// <summary>Khóa nhớ trên máy (ToolState).</summary>
        public const string StateKey = "draw.view";

        public static readonly IReadOnlyList<string> All = new[] { Plan, Section, Elevation };

        /// <summary>Tab có nút chọn hình.</summary>
        public static readonly IReadOnlyList<string> Tabs = new[] { CommandPlacements.DrawTab, CommandPlacements.InteriorTab };

        private static readonly string[] Both = { Section, Elevation };

        /// <summary>Lệnh vẽ được ở hình khác mặt bằng.</summary>
        private static readonly Dictionary<string, string[]> Supported = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["TPA_WALL_DRAW"] = Both,
            ["TPA_COLUMN_PLACE"] = Both,
            ["TPA_BEAM_DRAW"] = Both,
            ["TPA_SLAB_PICK"] = Both,
            ["TPA_OPENING_ADD"] = Both,
            ["TPA_NICHE_ADD"] = Both,
            ["TPA_CEILING_MOLDING"] = Both,
            ["TPA_SKIRTING"] = Both,
            ["TPA_FURNITURE_PLACE"] = Both,
            ["TPA_CEILING_STEP"] = Both,
            ["TPA_CEILING_CURTAIN"] = Both,
            ["TPA_CEILING_LED"] = Both,

            // Bảng, thư viện: không phụ thuộc hình đang vẽ → không mờ đi.
            ["TPA_DOORTYPES"] = Both,
            ["TPA_DOORLIB"] = Both,
        };

        public static string Normalize(string? view) => All.FirstOrDefault(v => string.Equals(v, view, StringComparison.OrdinalIgnoreCase)) ?? Plan;

        public static bool IsPlan(string? view) => Normalize(view) == Plan;

        /// <summary>
        /// Chữ của từ khóa đổi hình trong lệnh vẽ — cùng chữ với Chỉ trần (M Mặt bằng, C Mặt cắt). Không dùng phím một chạm: chữ E, C… sẽ nuốt chữ đầu của bắt điểm gõ tay (END, CEN).
        /// </summary>
        public static string Letter(string? view)
        {
            string current = Normalize(view);
            return current == Section ? "C" : current == Elevation ? "D" : "M";
        }

        public static string Name(string? view)
        {
            string current = Normalize(view);
            return current == Section ? "Mặt cắt" : current == Elevation ? "Mặt đứng" : "Mặt bằng";
        }

        /// <summary>Chữ trên nút chọn hình.</summary>
        public static string ShortName(string? view)
        {
            string current = Normalize(view);
            return current == Section ? "Cắt" : current == Elevation ? "Đứng" : "Bằng";
        }

        /// <summary>Icon <c>Tpa.Icon.*</c> trong Dark.xaml.</summary>
        public static string Icon(string? view)
        {
            string current = Normalize(view);
            return current == Section ? "ViewSection" : current == Elevation ? "ViewElevation" : "ViewPlan";
        }

        public static bool Supports(string? command, string? view)
        {
            string current = Normalize(view);
            return current == Plan || (command != null && Supported.TryGetValue(command, out string[]? views) && views.Contains(current));
        }

        /// <summary>Hình minh hoạ của nút theo hình đang vẽ: có hình riêng (<c>WallS</c>, <c>WallE</c>…) thì dùng, không thì hình mặt bằng.</summary>
        public static string Picture(CommandButton button, string? view)
        {
            if (button is null)
            {
                throw new ArgumentNullException(nameof(button));
            }

            string current = Normalize(view);
            if (current == Plan || !Supports(button.Command, current))
            {
                return button.Picture;
            }

            string key = button.Picture + (current == Section ? "S" : "E");
            return ToolPictures.Find(key) is null ? button.Picture : key;
        }
    }
}
