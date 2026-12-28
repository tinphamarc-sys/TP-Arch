using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Hình đang vẽ: mặt bằng / mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md, người dùng 24/12: "mọi công cụ đều có thể … vẽ tự do ở mọi diện cắt, đứng, bằng").
    /// Cùng nút, cùng lệnh; đổi hình bằng từ khóa <see cref="Letter"/> trên dòng lệnh (người dùng 28/12: tab không chia ba hình nữa).
    /// </summary>
    public static class DrawViews
    {
        public const string Plan = "plan";

        public const string Section = "section";

        public const string Elevation = "elevation";

        public static readonly IReadOnlyList<string> All = new[] { Plan, Section, Elevation };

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
    }
}
