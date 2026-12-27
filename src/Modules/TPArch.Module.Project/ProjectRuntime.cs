using TPArch.Core.Abstractions;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project
{
    /// <summary>Dịch vụ dùng chung cho lệnh (AutoCAD tự tạo instance lớp lệnh). Gán trong <see cref="ProjectModule.Initialize"/>.</summary>
    internal static class ProjectRuntime
    {
        public static ProjectService? Service { get; set; }

        public static ISettingsService? Settings { get; set; }

        public static ITpaLogger? Logger { get; set; }

        /// <summary>Host — lấy dịch vụ của module nạp SAU (vd. <see cref="ISheetPlacer"/> của Bộ bản vẽ) lúc chạy lệnh.</summary>
        public static ITpaHost? Host { get; set; }

        /// <summary>Mini panel trục (G3) — bấm chọn lưới trục khi không có lệnh.</summary>
        public static GridAxisPanelHost? AxisPanel { get; set; }

        /// <summary>Thư viện ký hiệu cos cá nhân (%AppData%\TPArch\Symbols).</summary>
        public static LevelMarkLibrary MarkLibrary { get; } = new LevelMarkLibrary();

        /// <summary>Thư viện mẫu ký hiệu mặt bằng gốc tự vẽ (hướng nhìn, trích đoạn — V4).</summary>
        public static DeploySymbolLibrary DeploySymbols { get; } = new DeploySymbolLibrary();

        /// <summary>Sửa block tầng (B3): thanh "Đang sửa", gợi ý mở, tự mở cho lệnh vẽ.</summary>
        public static GroupBlockEditService? GroupEdit { get; set; }

        /// <summary>Mini panel ký hiệu mặt bằng gốc của bộ triển khai (V4).</summary>
        public static DeployMarkupPanelHost? MarkupPanel { get; set; }

        /// <summary>Panel "Thiết lập bộ" triển khai phòng (V6-8 — thay bảng).</summary>
        public static DeploySettingsPanelHost? SettingsPanel { get; set; }

        /// <summary>Mini panel ghi chú vật liệu trên mặt cắt (25/11).</summary>
        public static DeployNotePanelHost? NotePanel { get; set; }

        /// <summary>Mini panel ký hiệu cao độ trên mặt cắt phòng (25/11).</summary>
        public static DeployLevelPanelHost? LevelPanel { get; set; }

        /// <summary>Mini panel trục cos (V4 06/12).</summary>
        public static LevelAxisPanelHost? LevelAxisPanel { get; set; }

        /// <summary>Mini panel lanh tô (R5 — bấm lanh tô trên mặt cắt triển khai).</summary>
        public static DeployLintelPanelHost? LintelPanel { get; set; }

        /// <summary>Mini panel cấu kiện trên mặt cắt triển khai (sàn / trần / lớp sàn / tường nền — C1c).</summary>
        public static DeployPartPanelHost? PartPanel { get; set; }

        /// <summary>Mini panel Bộ dim (V8a — bấm dim của bộ dim quét chọn).</summary>
        public static DimRegionPanelHost? DimPanel { get; set; }

        /// <summary>Mini panel cửa nền đối tác (đợt 2b — bấm cửa trên hình triển khai nền đối tác).</summary>
        public static PartnerOpeningPanelHost? PartnerOpeningPanel { get; set; }

        /// <summary>Mini panel Ký hiệu cửa (V8b).</summary>
        public static DoorTagPanelHost? DoorTagPanel { get; set; }

        /// <summary>Bảng nhỏ "Khung nhìn": đường cắt, mặt cắt, mặt đứng, vùng trích, trích đoạn.</summary>
        public static ViewPanelHost? ViewPanel { get; set; }
    }
}
