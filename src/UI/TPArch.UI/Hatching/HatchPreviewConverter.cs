using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace TPArch.UI.Hatching
{
    /// <summary>
    /// Tên mẫu hatch (string) → ảnh xem trước. Gán vào thuộc tính kiểu Brush (vd. Rectangle.Fill) thì trả về ImageBrush
    /// phủ kín khung — cách nên dùng cho ô nhỏ (ảnh không tràn, không lệch).
    /// </summary>
    public sealed class HatchPreviewConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string? name = value as string;
            return typeof(Brush).IsAssignableFrom(targetType)
                ? HatchPreviewCache.GetBrush(name)
                : (object?)HatchPreviewCache.Get(name);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
