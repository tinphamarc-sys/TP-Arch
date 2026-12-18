using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Project;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Tên block tool vẽ theo MÃ DỰ ÁN (người dùng chốt 27/11: "các block đổi tên TPA thành mã kí hiệu dự án" — mọi block, kể cả thư viện; block cũ tự đổi tên khi ⟳ / đổi Mã
    /// dự án). Code vẫn viết tên "gốc" bắt đầu <see cref="LegacyPrefix"/> (vd. <c>TPA_TRUC_3_…</c>); ra bản vẽ thì <see cref="Apply"/> thay <c>TPA</c> bằng mã
    /// (<c>KIMTON_TRUC_3_…</c>); đọc tên trên bản vẽ thì <see cref="Canonical"/> trả về tên gốc.
    /// <para>
    /// Chỉ nhận là block tool khi phần trước dấu <c>_</c> đầu tiên là <c>TPA</c> hoặc một mã ĐÃ BIẾT (<see cref="Remember"/>: mã hiện tại + mã cũ của các bản vẽ đã mở) VÀ phần sau
    /// thuộc <see cref="Kinds"/> — block riêng của người dùng / đối tác (vd. <c>CAY_TRUC_DAO</c>, <c>GACH_SAN_01</c>) không bao giờ bị đổi tên / dọn.
    /// </para>
    /// </summary>
    public static class ToolBlockNames
    {
        public const string Legacy = "TPA";

        public const string LegacyPrefix = Legacy + "_";

        /// <summary>Tiền tố gốc của mọi loại block tool vẽ (tên gốc). Loại block mới → thêm vào đây.</summary>
        public static readonly IReadOnlyList<string> Kinds = new[]
        {
            "TPA_TRUC_", "TPA_BONG_TRUC_", "TPA_LUOI_",
            "TPA_TUONG_", "TPA_HOC_", "TPA_CUA_", "TPA_DOOR_",
            "TPA_COT_", "TPA_DAM_", "TPA_SAN_",
            "TPA_PHONG_", "TPA_NT_", "TPA_NTF_",
            "TPA_TAG_", "TPA_COS_", "TPA_KHCOS_", "TPA_TEN_BV_",
            "TPA_DUONG_CAT_", "TPA_MAT_CAT_", "TPA_VUNG_TD_", "TPA_TRICH_DOAN_",
            "TPA_KHUNG_", "TPA_TK_",
        };

        private static readonly object Gate = new object();

        private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Mã dùng trong tên block: mã dự án (ô "Mã dự án" / rút từ tên / "DA" — <see cref="GroupBlockNames.ProjectCode"/>), dấu <c>_</c> đổi thành <c>-</c> để tên đọc ngược
        /// được một nghĩa (mã <c>NHA_SAN</c> + <c>_TRUC_</c> không lẫn với loại <c>SAN_</c>).
        /// </summary>
        public static string CodeOf(ProjectInfo? info) => GroupBlockNames.ProjectCode(info).Replace('_', '-');

        /// <summary>Mã hiện tại + các mã cũ (<see cref="ProjectInfo.PastCodes"/>) của một dự án.</summary>
        public static List<string> KnownCodes(ProjectInfo? info)
        {
            var codes = new List<string> { CodeOf(info) };
            foreach (string past in info?.PastCodes ?? new List<string>())
            {
                string code = (past ?? string.Empty).Replace('_', '-');
                if (code.Length > 0 && !codes.Contains(code, StringComparer.OrdinalIgnoreCase))
                {
                    codes.Add(code);
                }
            }

            return codes;
        }

        /// <summary>Nhớ các mã để <see cref="Canonical"/> nhận ra (gọi khi đọc khung công trình của bản vẽ). Nhớ trong tiến trình AutoCAD.</summary>
        public static void Remember(IEnumerable<string>? codes)
        {
            lock (Gate)
            {
                foreach (string code in codes ?? Enumerable.Empty<string>())
                {
                    if (!string.IsNullOrWhiteSpace(code) && code.IndexOf('_') < 0)
                    {
                        Known.Add(code.Trim());
                    }
                }
            }
        }

        /// <summary>Mã đã nhớ (kể cả <c>TPA</c>).</summary>
        public static bool IsKnownCode(string? code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }

            if (string.Equals(code, Legacy, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            lock (Gate)
            {
                return Known.Contains(code!);
            }
        }

        /// <summary>Tên gốc <c>TPA_…</c> → tên trên bản vẽ theo <paramref name="code"/>. Tên không bắt đầu <c>TPA_</c> (block nhóm, block thư viện ngoài tool…) giữ nguyên.</summary>
        public static string Apply(string name, string? code)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(code) || !name.StartsWith(LegacyPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name ?? string.Empty;
            }

            return code + "_" + name.Substring(LegacyPrefix.Length);
        }

        /// <summary>
        /// Tên trên bản vẽ → tên gốc <c>TPA_…</c>: <c>&lt;mã đã biết&gt;_&lt;loại&gt;…</c> (<see cref="IsKnownCode"/>, loại thuộc <see cref="Kinds"/>). Không phải tên block tool → giữ
        /// nguyên.
        /// </summary>
        public static string Canonical(string name)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith(LegacyPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return name ?? string.Empty;
            }

            int split = name.IndexOf('_');
            if (split <= 0 || split >= name.Length - 1 || !IsKnownCode(name.Substring(0, split)))
            {
                return name;
            }

            string candidate = LegacyPrefix + name.Substring(split + 1);
            return IsKind(candidate) ? candidate : name;
        }

        /// <summary>Tên trên bản vẽ (mã đã biết) là block loại <paramref name="canonicalPrefix"/> (tiền tố gốc, vd. <c>TPA_TRUC_</c>).</summary>
        public static bool HasPrefix(string? name, string canonicalPrefix) =>
            !string.IsNullOrEmpty(name) && Canonical(name!).StartsWith(canonicalPrefix, StringComparison.OrdinalIgnoreCase);

        /// <summary>Block tool (tên gốc <c>TPA_…</c>, hoặc mã đã biết + loại của tool).</summary>
        public static bool IsTool(string? name) =>
            !string.IsNullOrEmpty(name) && (name!.StartsWith(LegacyPrefix, StringComparison.OrdinalIgnoreCase) || IsKind(Canonical(name)));

        /// <summary>Hai tên cùng một block tool (khác mã — so tên gốc, không phân biệt hoa thường); tên không phải block tool so đúng nguyên chữ.</summary>
        public static bool Same(string? a, string? b)
        {
            if (IsTool(a) && IsTool(b))
            {
                return string.Equals(Canonical(a!), Canonical(b!), StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.Ordinal);
        }

        /// <summary>Tên block tool (loại thuộc <see cref="Kinds"/>) cần đổi để mang mã <paramref name="code"/> (tên mới), không cần → null.</summary>
        public static string? Renamed(string name, string? code)
        {
            if (string.IsNullOrEmpty(name) || !IsKind(Canonical(name)))
            {
                return null;
            }

            string target = Apply(Canonical(name), code);
            return string.Equals(target, name, StringComparison.Ordinal) ? null : target;
        }

        private static bool IsKind(string canonical) => Kinds.Any(k => canonical.StartsWith(k, StringComparison.OrdinalIgnoreCase));
    }
}
