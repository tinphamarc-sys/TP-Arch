using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Grids;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Tự đánh tên trục cos trong một bộ (14/12, người dùng: "nút kiểm để tên tầng tự động nhảy lại, ví dụ thêm tầng tự do bằng cách copy" — chốt "như Bảng cao độ"):
    /// <list type="bullet">
    /// <item>trên mặt đất (từ "Nền" nếu có cos ≤ 0, không thì ±0.000): tầng thấp nhất giữ tên có số đang dùng (trống / trùng → "Tầng 1"), các tầng trên đánh tiếp đuôi số
    /// (<see cref="GridNameSequence.Next"/>); bộ có "Mái" → Mái là tầng đánh số trên cùng (thêm tầng trên Mái → Mái lên theo);</item>
    /// <item>dưới mặt đất: "Hầm 1", "Hầm 2"… từ trên xuống; "Nền" giữ tên;</item>
    /// <item>tên tự đặt không có số ở đuôi (Tầng lửng, Tum…) và không trùng tầng dưới → giữ, không chiếm số.</item>
    /// </list>
    /// Trục cùng cos dùng chung một tên. Thuần — test <c>LevelAutoNamesTests</c>.
    /// </summary>
    public static class LevelAutoNames
    {
        /// <summary>Tên mới cho từng trục (cùng thứ tự <paramref name="members"/>): (cos, tên đang có).</summary>
        public static List<string> For(IReadOnlyList<(double Cos, string Name)> members)
        {
            var result = new List<string>();
            if (members is null || members.Count == 0)
            {
                return result;
            }

            List<BuildingLevel> levels = LevelSets.Levels(members);
            List<string> names = Names(levels);
            foreach ((double cos, string _) in members)
            {
                int index = levels.FindIndex(l => Math.Abs(l.Elevation - Math.Round(cos, 3)) < Tolerance.Length);
                result.Add(index >= 0 ? names[index] : string.Empty);
            }

            return result;
        }

        /// <summary>Tên mới cho các tầng đã xếp cos tăng dần (mỗi cos một tầng).</summary>
        public static List<string> Names(IReadOnlyList<BuildingLevel> sorted)
        {
            int count = sorted?.Count ?? 0;
            var result = new string[count];
            if (count == 0)
            {
                return new List<string>();
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            double ground = ProjectRules.GroundElevation(sorted!);
            int baseIndex = -1;
            for (int i = 0; i < count; i++)
            {
                if (Is(sorted![i].Name, ProjectRules.BaseName))
                {
                    baseIndex = i; // "Nền" giữ tên (tầng nền đầu tiên)
                    result[i] = ProjectRules.BaseName;
                    used.Add(ProjectRules.BaseName);
                    break;
                }
            }

            List<int> above = Enumerable.Range(0, count).Where(i => i != baseIndex && sorted![i].Elevation >= ground - Tolerance.Length).ToList();
            List<int> below = Enumerable.Range(0, count).Where(i => i != baseIndex && sorted![i].Elevation < ground - Tolerance.Length).Reverse().ToList();

            // Bộ có "Mái" → Mái luôn là tầng đánh số trên cùng (thêm tầng trên Mái bằng COPY / bảng / Cos đơn → Mái lên theo, Mái cũ thành tầng); tên tự đặt trên đó (Tum…) giữ.
            int roof = -1;
            if (above.Any(i => Is(sorted![i].Name, ProjectRules.RoofName)))
            {
                for (int k = above.Count - 1; k >= 0 && roof < 0; k--)
                {
                    roof = IsCustom(Trim(sorted![above[k]].Name)) ? -1 : above[k];
                }
            }

            string? previous = null;
            for (int k = 0; k < above.Count; k++)
            {
                int i = above[k];
                string name = Trim(sorted![i].Name);
                if (i == roof)
                {
                    result[i] = ProjectRules.RoofName;
                    used.Add(ProjectRules.RoofName);
                    continue;
                }

                if (IsCustom(name) && !used.Contains(name))
                {
                    result[i] = name;
                    used.Add(name);
                    continue;
                }

                string next;
                if (previous is null)
                {
                    next = EndsWithDigit(name) && !IsBasement(name) && !used.Contains(name) ? name : FirstName;
                }
                else
                {
                    next = GridNameSequence.Next(previous);
                }

                while (used.Contains(next))
                {
                    next = GridNameSequence.Next(next);
                }

                result[i] = next;
                used.Add(next);
                previous = next;
            }

            int basement = 0;
            foreach (int i in below)
            {
                string name = Trim(sorted![i].Name);
                if (IsCustom(name) && !used.Contains(name))
                {
                    result[i] = name;
                    used.Add(name);
                    continue;
                }

                string next;
                do
                {
                    next = $"{ProjectRules.BasementPrefix} {++basement}";
                }
                while (used.Contains(next));

                result[i] = next;
                used.Add(next);
            }

            return result.ToList();
        }

        /// <summary>Tên tầng đầu khi chưa có tên có số.</summary>
        public const string FirstName = "Tầng 1";

        /// <summary>Tên tự đặt (giữ nguyên): không rỗng, không có số ở đuôi, không phải Mái / Nền / Hầm n.</summary>
        private static bool IsCustom(string name) =>
            name.Length > 0 && !EndsWithDigit(name) && !Is(name, ProjectRules.RoofName) && !Is(name, ProjectRules.BaseName) && !IsBasement(name);

        private static bool IsBasement(string name) =>
            name.StartsWith(ProjectRules.BasementPrefix + " ", StringComparison.OrdinalIgnoreCase) && EndsWithDigit(name);

        private static bool EndsWithDigit(string name) => name.Length > 0 && char.IsDigit(name[name.Length - 1]);

        private static bool Is(string? name, string value) => string.Equals(Trim(name), value, StringComparison.OrdinalIgnoreCase);

        private static string Trim(string? name) => (name ?? string.Empty).Trim();
    }
}
