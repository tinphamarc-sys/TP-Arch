using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Autodesk.AutoCAD.Colors;

namespace TPArch.Module.Settings.Views
{
    /// <summary>Số màu ACI (1–255) → Brush để tô ô màu trong bảng Layer.</summary>
    public sealed class AciBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            System.Windows.Media.Color? color = ToColor(value);
            if (color is null)
            {
                return Brushes.Transparent;
            }

            var brush = new SolidColorBrush(color.Value);
            brush.Freeze();
            return brush;
        }

        /// <summary>Số màu ACI (1–255) → màu RGB như AutoCAD hiện; ngoài khoảng (ByBlock 0, ByLayer 256) / không phải số → null.</summary>
        internal static System.Windows.Media.Color? ToColor(object? value)
        {
            short index;
            try
            {
                index = System.Convert.ToInt16(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return null;
            }

            if (index < 1 || index > 255)
            {
                return null;
            }

            System.Drawing.Color rgb = Autodesk.AutoCAD.Colors.Color.FromColorIndex(ColorMethod.ByAci, index).ColorValue;
            return System.Windows.Media.Color.FromRgb(rgb.R, rgb.G, rgb.B);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
