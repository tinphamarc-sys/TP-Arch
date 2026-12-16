using TPArch.Core.Abstractions;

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
        public const string TagSymbols = TpaCommandNames.TagSymbols;

        /// <summary>Bảng Loại cửa (chuyển khỏi tab Tiêu chuẩn 02/11): tên loại, mã tiền tố, cách vẽ — mở từ tab Cửa.</summary>
        public const string DoorCategories = TpaCommandNames.DoorCategories;

        /// <summary>Gán layer đang bấm trên tab ⚙ Tiêu chuẩn cho đối tượng đang chọn (kiểu C 15/12).</summary>
        public const string LayerAssign = "TPA_LAYER_ASSIGN";

        /// <summary>Hút layer: bấm một đối tượng → tab ⚙ Tiêu chuẩn chọn đúng dòng layer của nó.</summary>
        public const string LayerPick = "TPA_LAYER_PICK";

        /// <summary>Gán vật liệu (mẫu + tỉ lệ hatch) đang bấm trên tab ⚙ Tiêu chuẩn cho hatch đang chọn.</summary>
        public const string MaterialAssign = "TPA_MATERIAL_ASSIGN";

        /// <summary>Hút vật liệu: bấm một hatch → tab ⚙ Tiêu chuẩn chọn đúng vật liệu theo mẫu.</summary>
        public const string MaterialPick = "TPA_MATERIAL_PICK";
    }
}
