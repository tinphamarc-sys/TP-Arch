namespace TPArch.Core.Abstractions
{
    /// <summary>Chặng quy trình của một tab trên thanh icon (ADR-0007) — thanh icon xếp theo chặng rồi theo Order.</summary>
    public enum PaletteStage
    {
        /// <summary>THIẾT LẬP: Dự án, Trục &amp; Cos.</summary>
        Setup = 0,

        /// <summary>DỰNG HÌNH: Tường, Cửa, Cấu kiện, Nội thất.</summary>
        Model = 1,

        /// <summary>BẢN VẼ: Khung nhìn, Chú thích, Thống kê.</summary>
        Drawings = 2,

        /// <summary>XUẤT BẢN: Xuất bản.</summary>
        Publish = 3,

        /// <summary>Đáy thanh icon: Tiêu chuẩn, Trợ giúp.</summary>
        Footer = 4,
    }

    /// <summary>
    /// Mã các ô trên thanh icon (spec docs/specs/ui/README.md). Module đăng ký tab với đúng mã; ô chưa có module nào điền
    /// thì Host hiện trang "sắp có". Icon dùng cùng mã (TPArch.UI.Shell.ShellIcons).
    /// </summary>
    public static class PaletteTabIds
    {
        public const string Project = "project";
        public const string Levels = "levels";
        public const string Walls = "walls";
        public const string Doors = "doors";
        public const string Components = "components";
        public const string Interior = "interior";
        public const string Views = "views";

        /// <summary>Triển khai phòng: mặt bằng + mặt đứng nội thất từng phòng (TK3, ADR-0015).</summary>
        public const string Deploy = "deploy";
        public const string Annotate = "annotate";
        public const string Schedules = "schedules";
        public const string Publish = "publish";

        /// <summary>Đối tác: quét file đối tác gửi lại, bảng thay đổi, nhật ký (ADR-0011).</summary>
        public const string Partner = "partner";
        public const string Standards = "standards";
        public const string Help = "help";
    }
}
