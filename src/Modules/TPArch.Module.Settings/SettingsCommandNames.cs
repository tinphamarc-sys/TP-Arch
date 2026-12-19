using TPArch.Core.Abstractions;

namespace TPArch.Module.Settings
{
    /// <summary>Tên lệnh của module Cài đặt — nguồn duy nhất.</summary>
    public static class SettingsCommandNames
    {
        /// <summary>Nút Bộ chuẩn › Lưu: ghi bản nháp trên tab Tiêu chuẩn vào bộ tiêu chuẩn chung (thư mục TP Arch, ADR-0031). KHÔNG đụng bản vẽ (người dùng chốt 17/12) — bản vẽ đổi khi bấm Áp chuẩn.</summary>
        public const string Save = "TPA_SETTINGS_SAVE";

        /// <summary>Nút Bộ chuẩn › bấm một bộ: đổi bộ đang dùng (tab nạp lại các bảng). Không đụng bản vẽ.</summary>
        public const string Load = "TPA_SETTINGS_LOAD";

        /// <summary>Nút Áp chuẩn (đầu tab): áp bộ chuẩn ĐÃ LƯU lên bản vẽ đang mở — layer, chữ dim, ghi dấu; bộ khác lần áp trước → vẽ lại đối tượng. Một lệnh = một bước UNDO.</summary>
        public const string Apply = TpaCommandNames.SettingsApply;

        /// <summary>Bảng Ký hiệu tag (tags-v2 T3 / T4): chọn / thiết kế ký hiệu tag tường, cửa, cửa sổ; lưu vào bản vẽ + vẽ lại tag.</summary>
        public const string TagSymbols = TpaCommandNames.TagSymbols;

        /// <summary>Bảng Loại cửa (chuyển khỏi tab Tiêu chuẩn 02/11): tên loại, mã tiền tố, cách vẽ — mở từ tab Cửa.</summary>
        public const string DoorCategories = TpaCommandNames.DoorCategories;

        /// <summary>Gán layer đang bấm trên tab ⚙ Tiêu chuẩn cho đối tượng đang chọn (kiểu C 15/12).</summary>
        public const string LayerAssign = "TPA_LAYER_ASSIGN";

        /// <summary>Bấm ô layer khi chưa chọn đối tượng → layer đó thành layer hiện hành (tạo nếu bản vẽ chưa có; người dùng chốt 17/12).</summary>
        public const string LayerCurrent = "TPA_LAYER_CURRENT";

        /// <summary>Chuột phải ô layer › Làm layer dim / hatch → đặt DIMLAYER / HPLAYER của bản vẽ (bộ chuẩn nhớ lựa chọn, Áp chuẩn đặt lại).</summary>
        public const string LayerRoute = "TPA_LAYER_ROUTE";

        /// <summary>Hút layer: bấm một đối tượng → tab ⚙ Tiêu chuẩn chọn đúng dòng layer của nó.</summary>
        public const string LayerPick = "TPA_LAYER_PICK";

        /// <summary>Gán vật liệu (mẫu + tỉ lệ hatch) đang bấm trên tab ⚙ Tiêu chuẩn cho hatch đang chọn.</summary>
        public const string MaterialAssign = "TPA_MATERIAL_ASSIGN";

        /// <summary>Bấm ô vật liệu khi chưa chọn gì → lệnh HATCH của AutoCAD đặt sẵn mẫu / tỉ lệ / góc / layer của vật liệu (người dùng chốt 17/12, spec material-tiles).</summary>
        public const string MaterialHatch = "TPA_MATERIAL_HATCH";

        /// <summary>Hút vật liệu: bấm một hatch → tab ⚙ Tiêu chuẩn chọn đúng vật liệu theo mẫu.</summary>
        public const string MaterialPick = "TPA_MATERIAL_PICK";

        /// <summary>Icon hút cạnh Mẫu (mục KIỂU DIM, 19/12): bấm một dim → tab lấy thông số của nó làm mẫu mới (chờ Lưu).</summary>
        public const string DimSamplePick = "TPA_DIM_SAMPLE_PICK";

        /// <summary>Nút Áp dim chọn (mục KIỂU DIM, 19/12): các ô đã đổi trên tab → đặt riêng lên dim chọn / quét (kiểu dim giữ nguyên); một lệnh = một bước UNDO.</summary>
        public const string DimApply = "TPA_DIM_APPLY";
    }
}
