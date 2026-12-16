using System;
using TPArch.Core.Settings;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Bộ tiêu chuẩn CHUNG trong thư mục TP Arch (ADR-0031 — trước 16/12: cài đặt riêng từng bản vẽ, ADR-0005). Module Settings cung cấp; module khác chỉ ĐỌC qua interface này,
    /// không đọc standards/*.json hay NOD trực tiếp.
    /// </summary>
    public interface ISettingsService
    {
        /// <summary>
        /// Bộ tiêu chuẩn đang dùng (thư mục TP Arch — mọi bản vẽ như nhau) hoặc tiêu chuẩn gốc của tool nếu chưa lưu bộ nào.
        /// Trả về BẢN SAO — sửa thoải mái, không ảnh hưởng nơi khác.
        /// </summary>
        ProjectSettings GetCurrent();

        /// <summary>Mặc định từ thư mục standards/ (bản sao).</summary>
        ProjectSettings GetDefaults();

        /// <summary>Đã có bộ tiêu chuẩn lưu trong thư mục TP Arch (false = đang dùng tiêu chuẩn gốc của tool). Tên cũ giữ cho module đang dùng.</summary>
        bool CurrentDrawingHasSettings { get; }

        /// <summary>
        /// Ghi đè bộ tiêu chuẩn đang dùng (chưa có → tạo "Tiêu chuẩn chung") — vd. nạp template / hồ sơ dự án có nhóm ⚙ Tiêu chuẩn. Bản vẽ đang mở nhận layer / chữ dim
        /// mới ở lệnh đồng bộ theo sau. Trả về tên bộ; lỗi đĩa ném ra.
        /// </summary>
        string SaveShared(ProjectSettings settings);

        /// <summary>Cài đặt đổi (vừa lưu / về mặc định) hoặc người dùng chuyển sang bản vẽ khác. Gọi trên luồng giao diện.</summary>
        event EventHandler? Changed;

        /// <summary>Báo cài đặt của bản vẽ đã đổi từ bên ngoài tab Cài đặt (vd. nạp hồ sơ dự án / về mặc định) → tab + kho kiểu nạp lại. Gọi trên luồng giao diện.</summary>
        void RaiseChanged();
    }
}
