using System;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Những gì Host cung cấp cho module lúc khởi tạo.
    /// </summary>
    public interface ITpaHost
    {
        /// <summary>Phiên bản TP-Arch đang chạy, vd. "0.1.0".</summary>
        string Version { get; }

        /// <summary>Thư mục chứa TPArch.Plugin.dll và các module.</summary>
        string PluginDirectory { get; }

        ITpaLogger Logger { get; }

        /// <summary>Gửi lệnh TPA_* — dùng cho nút trên palette (truyền vào ViewModel).</summary>
        ICommandSender Commands { get; }

        /// <summary>Thêm một tab vào palette TP-Arch.</summary>
        void AddPaletteTab(PaletteTabRegistration tab);

        /// <summary>
        /// Thêm một phần tử vào đầu khung palette, cạnh logo — hiện ở MỌI tab (vd. ô "tầng đang vẽ" của module Công trình).
        /// <paramref name="createView"/> trả về WPF UIElement, gọi một lần khi tạo palette.
        /// </summary>
        void AddPaletteHeaderItem(Func<object> createView);

        /// <summary>
        /// Thêm một nút vào THANH ICON DỌC, ngay dưới các ô tab (dưới Đối tác — người dùng 15/12: Bộ dữ liệu dự án, Ghi xref). <paramref name="createView"/> trả về WPF
        /// UIElement rộng 52 (style <c>Tpa.RailAction</c>, tên dưới icon: <c>Tpa.RailLabel</c>), gọi một lần khi tạo palette; thứ tự = thứ tự đăng ký.
        /// </summary>
        void AddRailItem(Func<object> createView);

        /// <summary>Góp một khối vào tab ghép Vẽ / Triển khai / Thống kê (V2 — phần có trạng thái; nút lệnh thường khai ở bảng Core CommandPlacements).</summary>
        void AddPaletteSection(PaletteSectionRegistration section);

        /// <summary>Báo trạng thái bật / tắt (+ ghi chú) cho một nút lệnh của tab ghép (V2).</summary>
        void AddCommandState(PaletteCommandState state);

        /// <summary>Mở palette (nếu chưa mở) và chọn tab theo mã <see cref="PaletteTabIds"/> — vd. bấm một bước quy trình trên tab Dự án.</summary>
        void ShowPaletteTab(string tabId);

        /// <summary>Thêm một nút vào tab ribbon "TP-Arch".</summary>
        void AddRibbonButton(RibbonButtonRegistration button);

        /// <summary>
        /// Đăng ký dịch vụ dùng chung cho module khác (vd. module Settings đăng ký <see cref="ISettingsService"/>).
        /// Gọi trong <see cref="ITpaModule.Initialize"/>; module cung cấp dịch vụ phải có Order nhỏ hơn module dùng.
        /// </summary>
        void RegisterService<T>(T service)
            where T : class;

        /// <summary>Lấy dịch vụ đã đăng ký; null nếu chưa có (module cung cấp không được nạp).</summary>
        T? GetService<T>()
            where T : class;
    }
}
