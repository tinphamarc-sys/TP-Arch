using System;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Trạng thái nhóm "Vẽ trần" của tab Triển khai (người dùng 29/11 "khi mặt bằng trần chưa có sự thay đổi thì nút cập nhật tối"): có nét trần chưa cập nhật không + đang vẽ
    /// loại nào. Không dùng API AutoCAD (ViewModel đọc được); bộ theo dõi và lệnh vẽ trần ghi.
    /// </summary>
    internal static class CeilingUiState
    {
        public static bool Pending { get; private set; }

        public static string Mode { get; private set; } = string.Empty;

        public static event EventHandler? Changed;

        public static void SetPending(bool pending)
        {
            if (Pending != pending)
            {
                Pending = pending;
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        public static void SetMode(string mode)
        {
            if (!string.Equals(Mode, mode ?? string.Empty, StringComparison.Ordinal))
            {
                Mode = mode ?? string.Empty;
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }
    }
}
