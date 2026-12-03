using System;
using System.Collections.Generic;

namespace TPArch.Module.Project.Services
{
    /// <summary>Một bộ dữ liệu của tab đang mở để gán cho file (câu 4 — bộ giống nhau gộp một dòng).</summary>
    internal sealed class ShareCandidate
    {
        public ShareCandidate(string key, string label)
        {
            Key = key;
            Label = label;
        }

        /// <summary>Khóa gộp (<c>ProjectShareRules.GroupKey</c>).</summary>
        public string Key { get; }

        public string Label { get; }
    }

    /// <summary>
    /// Trạng thái icon Đồng bộ ở đầu palette (spec project-share câu 2, 4) — không dùng API AutoCAD (ViewModel đọc được); bộ theo dõi ghi. Chọn trong danh sách → lệnh đọc
    /// <see cref="Choice"/>.
    /// </summary>
    internal static class ShareUiState
    {
        /// <summary>Bản vẽ đang mở đã có bộ.</summary>
        public static bool HasShare { get; private set; }

        /// <summary>Tên file chính của bộ.</summary>
        public static string MainName { get; private set; } = string.Empty;

        /// <summary>Dòng thay đổi bản vẽ đang chờ bấm (rỗng = không có).</summary>
        public static IReadOnlyList<string> Pending { get; private set; } = Array.Empty<string>();

        /// <summary>File đang có thay đổi chờ.</summary>
        public static string PendingFrom { get; private set; } = string.Empty;

        /// <summary>Bộ của tab đang mở khác (gán / đổi bộ).</summary>
        public static IReadOnlyList<ShareCandidate> Candidates { get; private set; } = Array.Empty<ShareCandidate>();

        /// <summary>Lựa chọn chờ lệnh gán: khóa ứng viên, hoặc <see cref="NewSet"/>.</summary>
        public static string Choice { get; set; } = string.Empty;

        public const string NewSet = "*new";

        /// <summary>Icon sáng: chưa có bộ mà có tab đang mở có bộ, hoặc có thay đổi chờ bấm.</summary>
        public static bool Lit => Pending.Count > 0 || (!HasShare && Candidates.Count > 0);

        public static event EventHandler? Changed;

        public static void Set(bool hasShare, string mainName, IReadOnlyList<string> pending, string pendingFrom, IReadOnlyList<ShareCandidate> candidates)
        {
            HasShare = hasShare;
            MainName = mainName ?? string.Empty;
            Pending = pending ?? Array.Empty<string>();
            PendingFrom = pendingFrom ?? string.Empty;
            Candidates = candidates ?? Array.Empty<ShareCandidate>();
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}
