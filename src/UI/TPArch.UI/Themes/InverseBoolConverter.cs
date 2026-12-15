using System;
using System.Globalization;
using System.Windows.Data;

namespace TPArch.UI.Themes
{
    /// <summary>true ↔ false — cho nút gạt hai ô cùng một ô bool (vd. "Tự do | Áp tường" của mini panel đồ nội thất, kiểu C).</summary>
    public sealed class InverseBoolConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => !(value is bool b && b);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => !(value is bool b && b);
    }
}
