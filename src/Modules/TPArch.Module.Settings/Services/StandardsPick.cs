using System;
using System.Collections.Generic;
using TPArch.Core.Hatching;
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

        /// <summary>Lệnh hút layer vừa đọc được layer của đối tượng (19/12: tab thêm ô layer nếu chưa có).</summary>
        public static event Action<PickedLayer>? LayerPicked;

        /// <summary>Lệnh hút vật liệu vừa đọc được một hatch (19/12: tab thêm ô vật liệu nếu mẫu chưa có).</summary>
        public static event Action<PickedHatch>? MaterialPicked;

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

        /// <summary>"Áp dim chọn" (mục KIỂU DIM, 19/12): thông số trên tab + các ô đã đổi so với bộ đã lưu — lệnh TPA_DIM_APPLY đọc rồi xóa.</summary>
        public static DimApplyRequest? PendingDimApply { get; set; }

        /// <summary>Mẫu dim hút về chưa lưu — lệnh Lưu ghi vào <c>TP Arch\Thư viện\Dim</c> rồi xóa (người dùng chốt 19/12: chờ bấm Lưu).</summary>
        public static List<DimStyleSpec> PendingDimSamples { get; } = new List<DimStyleSpec>();

        /// <summary>Lệnh hút mẫu dim vừa đọc được một dim (tab đổi ra số giấy theo tỷ lệ đang chọn).</summary>
        public static event Action<DimReading>? DimPicked;

        /// <summary>Lệnh Áp dim chọn xong (đã đổi ít nhất một dim) — tab trả các ô về bộ đã lưu (người dùng chốt 19/12).</summary>
        public static event Action? DimApplied;

        public static void RaiseDimPicked(DimReading reading) => DimPicked?.Invoke(reading);

        public static void RaiseDimApplied() => DimApplied?.Invoke();

        /// <summary>
        /// Mẫu hatch hút được mà máy chưa có (dựng lại từ nét hatch) — chờ bấm Lưu bộ chuẩn để chép vào thư viện TP Arch (người dùng chốt 19/12: "khi được bấm lưu").
        /// Có mẫu chờ → icon Lưu sáng; bảng chọn / ô vật liệu vẽ được hình mẫu này.
        /// </summary>
        private static readonly Dictionary<string, HatchPattern> PendingPatterns = new Dictionary<string, HatchPattern>(StringComparer.OrdinalIgnoreCase);

        public static bool HasPendingPatterns => PendingPatterns.Count > 0;

        public static IReadOnlyCollection<HatchPattern> PendingPatternList => new List<HatchPattern>(PendingPatterns.Values);

        public static void AddPendingPattern(HatchPattern pattern) => PendingPatterns[pattern.Name] = pattern;

        public static HatchPattern? PendingPattern(string name) => PendingPatterns.TryGetValue(name ?? string.Empty, out HatchPattern? pattern) ? pattern : null;

        public static void ClearPendingPatterns() => PendingPatterns.Clear();

        public static void RaiseLayerPicked(PickedLayer layer) => LayerPicked?.Invoke(layer);

        public static void RaiseMaterialPicked(PickedHatch hatch) => MaterialPicked?.Invoke(hatch);
    }

    /// <summary>Yêu cầu "Áp dim chọn": thông số trên tab, các ô cần áp, tỷ lệ bản vẽ trên tab (dim vẽ cỡ thật nhân theo tỷ lệ này).</summary>
    public sealed class DimApplyRequest
    {
        public DimApplyRequest(DimStyleSpec spec, IReadOnlyList<DimField> fields, double drawingScale)
        {
            Spec = spec;
            Fields = fields;
            DrawingScale = drawingScale;
        }

        public DimStyleSpec Spec { get; }

        public IReadOnlyList<DimField> Fields { get; }

        public double DrawingScale { get; }
    }

    /// <summary>Layer của đối tượng vừa hút: tên + kiểu trong bảng layer của bản vẽ.</summary>
    public sealed class PickedLayer
    {
        public string Name { get; set; } = string.Empty;

        public short Color { get; set; } = 7;

        public string TrueColor { get; set; } = string.Empty;

        public string Linetype { get; set; } = string.Empty;

        public int LineWeight { get; set; } = LayerStyles.DefaultLineWeight;

        public int Transparency { get; set; }
    }

    /// <summary>Hatch vừa hút: mẫu, tỉ lệ, góc (độ), màu (256 = ByLayer), layer, khoảng nét gốc của mẫu (null = không đọc được) + mẫu chờ Lưu để chép vào thư viện TP Arch.</summary>
    public sealed class PickedHatch
    {
        public string Pattern { get; set; } = string.Empty;

        public double Scale { get; set; } = 1;

        public double AngleDegrees { get; set; }

        public short Color { get; set; } = MaterialColors.ByLayer;

        public string Layer { get; set; } = string.Empty;

        public double? NativeSpacing { get; set; }

        /// <summary>Máy chưa có mẫu → đã dựng lại từ nét hatch, chờ Lưu để chép vào thư viện TP Arch.</summary>
        public bool PatternPending { get; set; }
    }

    /// <summary>Biến AutoCAD đưa đối tượng mới vào một layer cố định: DIMLAYER (dim) / HPLAYER (hatch).</summary>
    public enum LayerRouteKind
    {
        Dim,
        Hatch,
    }
}
