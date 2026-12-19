using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Hatching;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Hút trên bản vẽ để thêm nhanh ô layer / vật liệu (người dùng chốt 19/12, spec settings/harvest.md): đối tượng có layer chưa có ô → ô layer mới mang màu / kiểu nét /
    /// độ dày / trong suốt của layer trong bản vẽ; hatch có mẫu chưa có vật liệu → ô vật liệu mới mang mẫu / góc / mật độ / màu / layer của hatch. Đã có → null (không thêm trùng).
    /// </summary>
    public static class StandardsHarvest
    {
        /// <summary>Ô layer mới cho layer <paramref name="layerName"/> của bản vẽ; null khi tên trống hoặc bảng đã có layer cùng tên (không phân biệt hoa / thường).</summary>
        public static LayerDefinition? NewLayer(
            string id,
            string layerName,
            short color,
            string? trueColor,
            string? linetype,
            int lineWeight,
            int transparency,
            IEnumerable<LayerDefinition> existing)
        {
            string name = (layerName ?? string.Empty).Trim();
            if (name.Length == 0 || existing.Any(l => string.Equals(l.Layer, name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            string lt = (linetype ?? string.Empty).Trim();
            return new LayerDefinition(id, name, name, color >= 1 && color <= 255 ? color : (short)7)
            {
                TrueColor = (trueColor ?? string.Empty).Trim(),
                Linetype = string.Equals(lt, "Continuous", StringComparison.OrdinalIgnoreCase) ? string.Empty : lt,
                LineWeight = lineWeight,
                Transparency = Math.Max(0, Math.Min(90, transparency)),
                StyleSet = true, // Áp chuẩn đặt đủ kiểu nét / độ dày / trong suốt như layer đã hút
            };
        }

        /// <summary>
        /// Ô vật liệu mới cho hatch mẫu <paramref name="pattern"/>; null khi mẫu trống hoặc bảng đã có vật liệu dùng mẫu này. Mật độ khi in (ADR-0018) tính ngược từ tỉ lệ hatch:
        /// tỉ lệ × khoảng nét gốc ÷ tỷ lệ bản vẽ (không có khoảng nét gốc → mật độ mặc định, giữ tỉ lệ hatch làm số dự phòng).
        /// </summary>
        public static MaterialDefinition? NewMaterial(
            string id,
            string pattern,
            double scale,
            double angleDegrees,
            short color,
            string? layerId,
            double? nativeSpacing,
            double viewScale,
            IEnumerable<MaterialDefinition> existing)
        {
            string name = (pattern ?? string.Empty).Trim();
            if (name.Length == 0 || existing.Any(m => string.Equals(m.Hatch, name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            double hatchScale = scale > 0 && !double.IsNaN(scale) && !double.IsInfinity(scale) ? scale : 1;
            return new MaterialDefinition(id, name, string.Empty, name, hatchScale)
            {
                HatchSpacing = PaperSpacing(hatchScale, nativeSpacing, viewScale),
                HatchAngle = Math.Round(NormalizeDegrees(angleDegrees), 2),
                Color = color,
                LayerId = layerId ?? string.Empty,
            };
        }

        /// <summary>Khoảng nét khi in (mm) của hatch tỉ lệ <paramref name="scale"/> ở bản vẽ 1:<paramref name="viewScale"/>, làm tròn 2 chữ số có nghĩa.</summary>
        public static double PaperSpacing(double scale, double? nativeSpacing, double viewScale)
        {
            if (nativeSpacing is null || !(nativeSpacing.Value > 0) || !(viewScale > 0) || !(scale > 0))
            {
                return HatchDensity.DefaultPaperSpacing;
            }

            double value = scale * nativeSpacing.Value / viewScale;
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
            return Math.Round(Math.Round(value / magnitude) * magnitude, 6);
        }

        private static double NormalizeDegrees(double degrees)
        {
            double d = degrees % 360;
            return d < 0 ? d + 360 : d;
        }
    }
}
