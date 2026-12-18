using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using TPArch.UI.Hatching;

namespace TPArch.Module.Settings.Views
{
    /// <summary>
    /// Ô hình hatch của vật liệu: [tên mẫu, màu ACI] → ảnh xem trước vẽ đúng màu sẽ ra trên bản vẽ (người dùng chốt 18/12: "mặc định theo by layer, người dùng
    /// chỉnh màu thì theo màu") — màu = <c>MaterialRowViewModel.SwatchColor</c> (ByLayer → màu layer hatch sẽ vào). Màu ngoài 1–255 (ByBlock, chưa biết) → nét sáng mặc định.
    /// </summary>
    public sealed class MaterialHatchConverter : IMultiValueConverter
    {
        public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            string? name = values.Length > 0 ? values[0] as string : null;
            Color? ink = values.Length > 1 ? AciBrushConverter.ToColor(values[1]) : null;
            return HatchPreviewCache.GetBrush(name, ink);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
