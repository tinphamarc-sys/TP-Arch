using System;
using TPArch.Core.Settings;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Cài đặt dự án của bản vẽ đang mở (ADR-0005). Module Settings cung cấp; module khác chỉ ĐỌC qua interface này,
    /// không đọc standards/*.json hay NOD trực tiếp.
    /// </summary>
    public interface ISettingsService
    {
        /// <summary>
        /// Cài đặt của bản vẽ đang mở (đã lưu trong bản vẽ) hoặc mặc định nếu bản vẽ chưa có / không có bản vẽ nào.
        /// Trả về BẢN SAO — sửa thoải mái, không ảnh hưởng nơi khác.
        /// </summary>
        ProjectSettings GetCurrent();

        /// <summary>Mặc định từ thư mục standards/ (bản sao).</summary>
        ProjectSettings GetDefaults();

        /// <summary>Bản vẽ đang mở có cài đặt riêng (đã lưu) không.</summary>
        bool CurrentDrawingHasSettings { get; }

        /// <summary>Cài đặt đổi (vừa lưu / về mặc định) hoặc người dùng chuyển sang bản vẽ khác. Gọi trên luồng giao diện.</summary>
        event EventHandler? Changed;

        /// <summary>Báo cài đặt của bản vẽ đã đổi từ bên ngoài tab Cài đặt (vd. nạp hồ sơ dự án / về mặc định) → tab + kho kiểu nạp lại. Gọi trên luồng giao diện.</summary>
        void RaiseChanged();
    }
}
