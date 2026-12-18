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

        /// <summary>Layer riêng của vật liệu chờ gán / vẽ (null = theo layer hatch HPLAYER) — ViewModel tra từ bảng layer đang sửa (Core <c>LayerGroups.Find</c>).</summary>
        public static LayerDefinition? PendingMaterialLayer { get; set; }

        /// <summary>
        /// Bản vẽ đang có vùng chọn sẵn không (module gắn hàm đọc pickfirst). Không có → ô layer: layer hiện hành; ô vật liệu: lệnh HATCH (không gửi lệnh gán rỗng — lệnh rỗng vẫn thành một bước UNDO, quy tắc 20).
        /// </summary>
        public static Func<bool> HasSelection { get; set; } = () => true;

        /// <summary>Lệnh hút layer vừa đọc được tên layer của đối tượng.</summary>
        public static event Action<string>? LayerPicked;

        /// <summary>Lệnh hút vật liệu vừa đọc được tên mẫu hatch.</summary>
        public static event Action<string>? MaterialPicked;

        /// <summary>Layer dim / hatch chờ đặt (lệnh TPA_LAYER_ROUTE đọc rồi xóa); <see cref="PendingRouteLayer"/> null = theo layer hiện hành.</summary>
        public static LayerRouteKind? PendingRoute { get; set; }

        public static LayerDefinition? PendingRouteLayer { get; set; }

        /// <summary>Layer hiện hành (CLAYER) của bản vẽ đang mở — module cập nhật khi biến đổi / đổi bản vẽ; tab tô ô layer hiện hành.</summary>
        public static string CurrentLayer { get; private set; } = string.Empty;

        public static event Action? CurrentLayerChanged;

        /// <summary>
        /// Hệ số độ giãn nét của ô layer theo tên layer, đúng số đang hiện trên tab (kể cả chưa lưu / chưa Áp chuẩn — người dùng 18/12: "thông số phải theo nút"); layer không có
        /// ô → 1. ViewModel tab gắn hàm đọc; lệnh gán layer + theo dõi CELTSCALE dùng.
        /// </summary>
        public static Func<string, double> LayerFactor { get; set; } = _ => 1;

        public static void SetCurrentLayer(string? layer)
        {
            layer ??= string.Empty;
            if (string.Equals(layer, CurrentLayer, StringComparison.Ordinal))
            {
                return;
            }

            CurrentLayer = layer;
            CurrentLayerChanged?.Invoke();
        }

        /// <summary>Lệnh gán layer vừa đưa đối tượng vào layer này (tên layer) — tab cho ô sáng xanh thoáng qua (kiểu D 18/12).</summary>
        public static event Action<string>? LayerAssigned;

        /// <summary>Lệnh gán vật liệu vừa đổi hatch sang vật liệu này (Id) — tab cho ô sáng xanh thoáng qua.</summary>
        public static event Action<string>? MaterialAssigned;

        public static void RaiseLayerAssigned(string layer) => LayerAssigned?.Invoke(layer ?? string.Empty);

        public static void RaiseMaterialAssigned(string id) => MaterialAssigned?.Invoke(id ?? string.Empty);

        public static void RaiseLayerPicked(string layer) => LayerPicked?.Invoke(layer ?? string.Empty);

        public static void RaiseMaterialPicked(string pattern) => MaterialPicked?.Invoke(pattern ?? string.Empty);
    }

    /// <summary>Biến AutoCAD đưa đối tượng mới vào một layer cố định: DIMLAYER (dim) / HPLAYER (hatch).</summary>
    public enum LayerRouteKind
    {
        Dim,
        Hatch,
    }
}
