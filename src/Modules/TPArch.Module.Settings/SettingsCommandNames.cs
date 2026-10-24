namespace TPArch.Module.Settings
{
    /// <summary>Tên lệnh của module Cài đặt — nguồn duy nhất.</summary>
    public static class SettingsCommandNames
    {
        /// <summary>Ghi bản nháp trên tab Cài đặt vào bản vẽ (NOD TPA_SETTINGS) + tạo / cập nhật layer.</summary>
        public const string Save = "TPA_SETTINGS_SAVE";

        /// <summary>Xóa cài đặt riêng của bản vẽ → dùng lại mặc định standards/.</summary>
        public const string Reset = "TPA_SETTINGS_RESET";

        /// <summary>Bảng Ký hiệu tag (tags-v2 T3 / T4): chọn / thiết kế ký hiệu tag tường, cửa, cửa sổ; lưu vào bản vẽ + vẽ lại tag.</summary>
        public const string TagSymbols = "TPA_TAG_SYMBOLS";
    }
}
