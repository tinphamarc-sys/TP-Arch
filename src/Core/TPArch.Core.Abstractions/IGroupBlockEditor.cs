namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Block nhóm (ADR-0022, chặng B3 — module Công trình đăng ký): lệnh vẽ / đặt của module khác gọi ĐẦU lệnh để tầng đang vẽ đã đóng block được mở ra sửa (người dùng
    /// chốt 11/11: "tự mở khi sửa"). Gọi TRONG lệnh, NGOÀI transaction.
    /// </summary>
    public interface IGroupBlockEditor
    {
        /// <summary>Tầng đang vẽ đã đóng block và chưa mở → mở (tường / trục / đồ về đối tượng rời, giữ mã) + báo "✓ Lưu"; trả true khi vừa mở.</summary>
        bool OpenWorkingLevel();
    }
}
