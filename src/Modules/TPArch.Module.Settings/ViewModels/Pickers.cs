namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Mở hộp chọn màu (bản thật dùng hộp màu AutoCAD). Trả về null nếu người dùng hủy.</summary>
    public interface IColorPicker
    {
        short? Pick(short current);

        /// <summary>
        /// Hộp màu có thêm nút ByLayer / ByBlock (màu riêng ô vật liệu — người dùng chốt 17/12 lượt 5): trả 256 = ByLayer, 0 = ByBlock, 1–255 = Index; null = hủy.
        /// </summary>
        short? PickWithByLayer(short current);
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
