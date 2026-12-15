using System;
using System.Globalization;
using System.Windows.Data;

namespace TPArch.UI.Themes
{
    /// <summary>Chữ → CHỮ HOA (tiếng Việt) — tên nhóm kiểu C trong <c>Tpa.Section</c> (ADR-0028). Không phải chữ → giữ nguyên.</summary>
    public sealed class UpperCaseConverter : IValueConverter
    {
        private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string text ? text.ToUpper(Vietnamese) : value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value;
    }
}
