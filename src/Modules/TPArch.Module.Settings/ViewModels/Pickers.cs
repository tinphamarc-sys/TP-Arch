namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Mở hộp chọn màu (bản thật dùng hộp màu AutoCAD). Trả về null nếu người dùng hủy.</summary>
    public interface IColorPicker
    {
        short? Pick(short current);
    }

    /// <summary>
    /// Mở bảng chọn mẫu hatch có ảnh xem trước (bản thật: HatchPickerWindow qua AutoCAD).
    /// Trả về tên mẫu đã chọn ("" = không hatch), hoặc null nếu người dùng hủy.
    /// </summary>
    public interface IHatchPicker
    {
        string? Pick(string current);

        /// <summary>Máy có mẫu hatch này (đọc được định nghĩa) — chưa đọc được danh sách thì coi như có.</summary>
        bool IsAvailable(string pattern);
    }
}
