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
            short index;
            try
            {
                index = System.Convert.ToInt16(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return Brushes.Transparent;
            }

            if (index < 1 || index > 255)
            {
                return Brushes.Transparent;
            }

            System.Drawing.Color rgb = Autodesk.AutoCAD.Colors.Color.FromColorIndex(ColorMethod.ByAci, index).ColorValue;
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(rgb.R, rgb.G, rgb.B));
            brush.Freeze();
            return brush;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
