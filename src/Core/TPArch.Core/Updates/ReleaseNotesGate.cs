using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Updates
{
    /// <summary>
    /// Bảng "Có gì mới" hiện MỘT lần sau khi cài bản mới (Quy chuẩn UI v2 — F2): chỉ khi ghi chú đúng là của bản đang chạy, chưa xem, có chữ.
    /// Thuần — Host đọc state.json (update.notesVersion / update.notesSeen) rồi hỏi đây. Test <c>ReleaseNotesGateTests</c>.
    /// </summary>
    public static class ReleaseNotesGate
    {
        public static bool ShouldShow(string? notesVersion, ReleaseVersion current, string? seenVersion, string? notes)
        {
            if (current is null || string.IsNullOrWhiteSpace(notes)
                || !ReleaseVersion.TryParse(notesVersion, out ReleaseVersion forVersion) || forVersion.CompareTo(current) != 0)
            {
                return false;
            }

            return !ReleaseVersion.TryParse(seenVersion, out ReleaseVersion seen) || seen.CompareTo(current) < 0;
        }

        /// <summary>Ghi chú (đã qua <see cref="UpdateRules.FormatNotes"/>) → các mục gạch đầu dòng; dòng tiêu đề / dòng trống bỏ qua.</summary>
        public static IReadOnlyList<string> Bullets(string? notes)
        {
            if (string.IsNullOrWhiteSpace(notes))
            {
                return new string[0];
            }

            var items = new List<string>();
            foreach (string raw in notes!.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("•", StringComparison.Ordinal))
                {
                    items.Add(line.Substring(1).Trim());
                }
                else if (line.Length > 0 && items.Count > 0 && raw.StartsWith(" ", StringComparison.Ordinal))
                {
                    items[items.Count - 1] += " " + line;
                }
            }

            return items.Where(i => i.Length > 0).ToList();
        }
    }
}
