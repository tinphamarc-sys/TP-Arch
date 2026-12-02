using System;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Trạng thái nút "Cập nhật xref" của tab Triển khai (người dùng 02/12 "thêm nút sáng nếu xref cần cập nhật"): số sửa cửa chờ ghi vào file xref của bản vẽ đang mở. Không dùng
    /// API AutoCAD (ViewModel đọc được); bộ theo dõi triển khai và lệnh cập nhật ghi.
    /// </summary>
    internal static class XrefUiState
    {
        public static int Pending { get; private set; }

        public static event EventHandler? Changed;

        public static void Set(int pending)
        {
            if (Pending != pending)
            {
                Pending = pending;
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }
    }
}
