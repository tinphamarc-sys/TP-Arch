namespace TPArch.Core.Abstractions
{
    /// <summary>Chặng của một tab trên thanh tab (ADR-0007) — xếp theo chặng rồi theo Order = thứ tự làm một bộ hồ sơ (ADR-0037, spec docs/specs/ui/icon-tabs.md).</summary>
    public enum PaletteStage
    {
        /// <summary>THIẾT LẬP: Dự án, Trục &amp; Cos.</summary>
        Setup = 0,

        /// <summary>DỰNG HÌNH: Vẽ.</summary>
        Model = 1,

        /// <summary>BẢN VẼ: Bản vẽ, Ghi chú, Thống kê, Tiêu chuẩn.</summary>
        Drawings = 2,

        /// <summary>HỒ SƠ: Hồ sơ, Đối tác.</summary>
        Publish = 3,

        /// <summary>Đáy thanh tab: Thiết lập.</summary>
        Footer = 4,
    }

    /// <summary>
    /// Mã các ô trên thanh tab (ADR-0037, spec docs/specs/ui/icon-tabs.md): Dự án · Trục &amp; Cos | Vẽ | Bản vẽ · Ghi chú · Thống kê · Tiêu chuẩn | Hồ sơ · Đối tác, đáy Thiết lập.
    /// Vẽ / Bản vẽ / Ghi chú / Thống kê là tab GHÉP: Host dựng nút từ bảng Core <c>CommandPlacements</c>, module góp thêm khối (<see cref="PaletteSectionRegistration"/>). Icon dùng
    /// cùng mã (TPArch.UI.Shell.ShellIcons). Mã tab cũ (walls, doors, interior…) → <c>CommandPlacements.CurrentTab</c>.
    /// </summary>
    public static class PaletteTabIds
    {
        public const string Project = "project";
        public const string Levels = "levels";

        /// <summary>Vẽ: tường, cửa, kết cấu, nội thất, sàn, trần, chuẩn hóa nét CAD, hàng Sửa.</summary>
        public const string Draw = "draw";

        /// <summary>Bản vẽ: mặt bằng, mặt cắt, mặt đứng, trích đoạn, triển khai phòng, 3D (tab Triển khai cũ).</summary>
        public const string Deploy = "deploy";

        /// <summary>Ghi chú: dim, cos, tag, ký hiệu (24/12 tách khỏi tab Triển khai).</summary>
        public const string Notes = "notes";
        public const string Schedules = "schedules";

        /// <summary>Hồ sơ: khung tên, danh sách tờ, danh mục, đánh số (tab Xuất bản cũ).</summary>
        public const string Publish = "publish";

        /// <summary>Đối tác: quét file đối tác gửi lại, bảng thay đổi, nhật ký (ADR-0011).</summary>
        public const string Partner = "partner";
        public const string Standards = "standards";
        public const string Help = "help";
    }
}
