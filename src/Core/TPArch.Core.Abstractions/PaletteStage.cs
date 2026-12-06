namespace TPArch.Core.Abstractions
{
    /// <summary>Chặng quy trình của một tab trên thanh icon (ADR-0007) — thanh icon xếp theo chặng rồi theo Order. V2 (06/12): 7 ô (spec free-drawing câu 1).</summary>
    public enum PaletteStage
    {
        /// <summary>THIẾT LẬP: Dự án, Trục &amp; Cos.</summary>
        Setup = 0,

        /// <summary>DỰNG HÌNH: Vẽ.</summary>
        Model = 1,

        /// <summary>BẢN VẼ: Triển khai, Thống kê.</summary>
        Drawings = 2,

        /// <summary>XUẤT BẢN: Xuất bản, Đối tác.</summary>
        Publish = 3,

        /// <summary>Đáy thanh icon: Tiêu chuẩn, Trợ giúp.</summary>
        Footer = 4,
    }

    /// <summary>
    /// Mã các ô trên thanh icon (V2 06/12 — spec docs/specs/ui/free-drawing.md câu 1): Dự án · Trục &amp; Cos · Vẽ · Triển khai · Thống kê · Xuất bản · Đối tác,
    /// đáy ⚙ Tiêu chuẩn · Trợ giúp. Vẽ / Triển khai / Thống kê là tab GHÉP: Host dựng nút từ bảng Core <c>CommandPlacements</c>, module góp thêm khối
    /// (<see cref="PaletteSectionRegistration"/>). Icon dùng cùng mã (TPArch.UI.Shell.ShellIcons). Mã tab cũ (walls, doors…) → <c>CommandPlacements.CurrentTab</c>.
    /// </summary>
    public static class PaletteTabIds
    {
        public const string Project = "project";
        public const string Levels = "levels";

        /// <summary>Vẽ: tường, cửa, kết cấu, nội thất, trần, chuẩn hóa + hàng Sửa chung (gộp tab Tường, Cửa, Cấu kiện, Nội thất cũ).</summary>
        public const string Draw = "draw";

        /// <summary>Triển khai: mặt cắt, mặt đứng, trích đoạn, triển khai phòng, 3D, chú thích (gộp Khung nhìn + Chú thích cũ).</summary>
        public const string Deploy = "deploy";
        public const string Schedules = "schedules";
        public const string Publish = "publish";

        /// <summary>Đối tác: quét file đối tác gửi lại, bảng thay đổi, nhật ký (ADR-0011).</summary>
        public const string Partner = "partner";
        public const string Standards = "standards";
        public const string Help = "help";
    }
}
