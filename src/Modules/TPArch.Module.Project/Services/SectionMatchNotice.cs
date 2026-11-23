using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Feedback;

namespace TPArch.Module.Project.Services
{
    /// <summary>Báo mặt cắt phòng không khớp mặt bằng (B5): dòng lệnh + thông báo nhỏ có nút "Cho khớp" (<c>TPA_DEPLOY_MATCH</c>).</summary>
    internal static class SectionMatchNotice
    {
        public static void Show(IReadOnlyList<SectionMismatch> mismatches, ICollection<string> warnings)
        {
            if (mismatches is null || mismatches.Count == 0)
            {
                return;
            }

            foreach (SectionMismatch m in mismatches)
            {
                warnings.Add(m.Title + " không khớp mặt bằng — " + Describe(m) + ". Bấm \"Cho khớp\" (TPA_DEPLOY_MATCH).");
            }

            string text = mismatches.Count == 1 ? mismatches[0].Title + " không khớp mặt bằng" : mismatches.Count + " mặt cắt không khớp mặt bằng";
            TPArch.UI.Feedback.Toasts.Show(NoticeKind.Warning, text, "Mặt cắt", "Cho khớp", ProjectCommandNames.DeployMatch);
        }

        /// <summary>"cao trần 2800 → 2700; D1: rộng 900 → 1000" hoặc "mặt cắt đã sửa tay, mặt bằng đã đổi".</summary>
        public static string Describe(SectionMismatch m) =>
            m.Edits.IsEmpty ? "mặt cắt đã sửa tay, mặt bằng đã đổi" : "mặt cắt sửa: " + string.Join("; ", m.Edits.Changes); // giữ nguyên chữ hoa (mã cửa S1, D1)
    }
}
