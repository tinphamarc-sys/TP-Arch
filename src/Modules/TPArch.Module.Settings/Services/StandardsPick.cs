using System;
using TPArch.Core.Settings;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Cầu nối tab ⚙ Tiêu chuẩn ↔ lệnh gán / hút (kiểu C 15/12, ADR-0028): ViewModel đặt layer / vật liệu chờ gán rồi gửi lệnh; lệnh hút báo lại tên layer / mẫu hatch
    /// để tab chọn đúng dòng. Không gọi AutoCAD API (dùng được trong ViewModel).
    /// </summary>
    public static class StandardsPick
    {
        /// <summary>Layer chờ gán (lệnh TPA_LAYER_ASSIGN đọc rồi xóa).</summary>
        public static LayerDefinition? PendingLayer { get; set; }

        /// <summary>Vật liệu chờ gán (lệnh TPA_MATERIAL_ASSIGN đọc rồi xóa) + tỷ lệ bản vẽ đang thấy trên tab (tính tỉ lệ hatch).</summary>
        public static MaterialDefinition? PendingMaterial { get; set; }

        public static double PendingScale { get; set; } = 100;

        /// <summary>
        /// Bản vẽ đang có vùng chọn sẵn không (module gắn hàm đọc pickfirst). Không có → bấm ô chỉ chọn dòng, KHÔNG gửi lệnh gán (lệnh rỗng vẫn thành một bước UNDO — quy tắc 20).
        /// </summary>
        public static Func<bool> HasSelection { get; set; } = () => true;

        /// <summary>Lệnh hút layer vừa đọc được tên layer của đối tượng.</summary>
        public static event Action<string>? LayerPicked;

        /// <summary>Lệnh hút vật liệu vừa đọc được tên mẫu hatch.</summary>
        public static event Action<string>? MaterialPicked;

        public static void RaiseLayerPicked(string layer) => LayerPicked?.Invoke(layer ?? string.Empty);

        public static void RaiseMaterialPicked(string pattern) => MaterialPicked?.Invoke(pattern ?? string.Empty);
    }
}
