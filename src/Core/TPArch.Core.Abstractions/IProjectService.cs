using System;
using TPArch.Core.Project;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Khung công trình của bản vẽ đang mở (ADR-0006): tầng / cao độ, lưới trục chung. Module Công trình cung cấp;
    /// module khác chỉ ĐỌC qua interface này. Ghi vào bản vẽ chỉ qua lệnh TPA_PROJECT_SAVE / TPA_GRID_FORM.
    /// </summary>
    public interface IProjectService
    {
        /// <summary>
        /// Khung công trình đã lưu trong bản vẽ (bản vẽ chưa có → tạo từ cao độ ở Cài đặt, chưa ghi), kèm "tầng đang vẽ"
        /// người dùng vừa chọn. Trả về BẢN SAO.
        /// </summary>
        ProjectModel GetCurrent();

        /// <summary>Bản vẽ đang mở đã có khung công trình lưu riêng.</summary>
        bool CurrentDrawingHasProject { get; }

        /// <summary>Chọn tầng đang vẽ (có hiệu lực ngay cho tường mới; ghi vào bản vẽ ở lần Lưu sau).</summary>
        void SetWorkingLevel(string levelId);

        /// <summary>Khung đổi (vừa lưu, đổi tầng đang vẽ) hoặc chuyển bản vẽ. Gọi trên luồng giao diện.</summary>
        event EventHandler? Changed;
    }
}
