using System;
using Autodesk.AutoCAD.ApplicationServices;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Kéo cửa từ MỌI nơi (người dùng 14/12: "nâng cấp phần đặt cửa có thể lấy cửa từ bất cứ chỗ nào, hiện tại chỉ có thể kéo cửa từ bên trong file xref" — spec walls/door-views.md
    /// "Kéo cửa từ mọi nơi"): chỗ gặp nhau của module Công trình (panel cửa xref ở file tổng, hình triển khai) và module Tường (lệnh <c>TPA_DOOR_DRAG</c>, mini panel cửa).
    /// </summary>
    public static class DoorDrags
    {
        private static (string OpeningId, string View)? _xref;

        private static Func<Document, string, bool>? _showPanel;

        /// <summary>Panel cửa xref: nhấn giữ ô mẫu <paramref name="view"/> của cửa xref <paramref name="openingId"/> (mã ở file tổng) kéo ra → lệnh kéo lấy một lần.</summary>
        public static void RequestXref(string openingId, string view) => _xref = (openingId ?? string.Empty, view ?? string.Empty);

        /// <summary>Yêu cầu kéo cửa xref đang chờ (lấy một lần); null = kéo cửa đang chọn trên mini panel cửa tool.</summary>
        public static (string OpeningId, string View)? TakeXref()
        {
            (string OpeningId, string View)? request = _xref;
            _xref = null;
            return request;
        }

        /// <summary>Module Tường đăng ký: mở mini panel cửa cho cửa tool mã <c>openingId</c> ở bất kỳ đâu trong bản vẽ (kể cả nằm trong block) — không đổi vùng chọn.</summary>
        public static void RegisterPanel(Func<Document, string, bool> show) => _showPanel = show;

        /// <summary>
        /// Mở mini panel cửa (kéo ô mẫu ra được) cho cửa tool <paramref name="openingId"/> của <paramref name="doc"/> — dùng khi cửa gốc nằm trong block (block tầng đã đóng, block đối
        /// tác…) nên không chọn thẳng được. Gọi NGOÀI lệnh (bộ theo dõi chọn). false = không tìm thấy / module Tường chưa nạp.
        /// </summary>
        public static bool ShowPanel(Document doc, string openingId)
        {
            try
            {
                return doc != null && !string.IsNullOrEmpty(openingId) && (_showPanel?.Invoke(doc, openingId) ?? false);
            }
            catch (System.Exception)
            {
                return false; // không mở được panel: giữ cách cũ (thông báo có nút Sửa)
            }
        }
    }
}
