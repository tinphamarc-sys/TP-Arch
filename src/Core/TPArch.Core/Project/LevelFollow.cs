using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Tầng đang vẽ đi theo khung mặt bằng đang xem (như Revit: mở mặt bằng tầng nào là vẽ ở tầng đó — người dùng yêu cầu 27/10).
    /// Chỉ đổi khi tâm màn hình BƯỚC VÀO khung của một tầng khác; chọn tay một tầng thì giữ cho tới lần bước vào khung kế tiếp;
    /// ra vùng trống thì giữ tầng đang vẽ. Mỗi bản vẽ một đối tượng.
    /// </summary>
    public sealed class LevelFollow
    {
        private string? _lastFrameLevel;
        private bool _started;

        /// <summary>
        /// Tâm màn hình vừa đổi chỗ: <paramref name="frameLevelId"/> = tầng của khung chứa tâm (null = ngoài mọi khung).
        /// Trả về tầng cần chuyển sang, hoặc null nếu giữ nguyên.
        /// </summary>
        public string? Update(string? frameLevelId, string? currentLevelId)
        {
            string? frame = string.IsNullOrEmpty(frameLevelId) ? null : frameLevelId;
            if (_started && string.Equals(frame, _lastFrameLevel, StringComparison.Ordinal))
            {
                return null;
            }

            _started = true;
            _lastFrameLevel = frame;
            return frame != null && !string.Equals(frame, currentLevelId, StringComparison.Ordinal) ? frame : null;
        }

        /// <summary>Quên khung trước (đổi bản vẽ, bật lại chế độ theo khung) — lần cập nhật sau tính như bước vào khung.</summary>
        public void Reset()
        {
            _started = false;
            _lastFrameLevel = null;
        }
    }

    /// <summary>Danh sách tầng cho ô chọn tầng đang vẽ: cao xuống thấp (như mặt đứng), chữ cos ±0.000.</summary>
    public static class LevelChoices
    {
        public static IReadOnlyList<(string Id, string Name, string Cos)> TopDown(IEnumerable<BuildingLevel> levels) =>
            ProjectRules.Sorted(levels).AsEnumerable().Reverse()
                .Select(l => (l.Id, l.Name ?? string.Empty, ProjectRules.FormatCos(l.Elevation)))
                .ToList();

        /// <summary>Tầng kề trên (<paramref name="step"/> = +1) / dưới (−1) của tầng hiện tại; hết tầng → null.</summary>
        public static string? Step(IEnumerable<BuildingLevel> levels, string? currentLevelId, int step)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels);
            int index = sorted.FindIndex(l => l.Id == currentLevelId);
            int next = index < 0 ? -1 : index + Math.Sign(step);
            return next >= 0 && next < sorted.Count && step != 0 ? sorted[next].Id : null;
        }
    }
}
