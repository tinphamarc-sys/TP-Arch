using System;
using System.Globalization;
using System.Windows.Data;

namespace TPArch.UI.Themes
{
    /// <summary>Chữ → CHỮ HOA (tiếng Việt) — tên nhóm trong <c>Tpa.Section</c>, <c>Tpa.Section.Row</c> (kiểu F, ADR-0037). Không phải chữ → giữ nguyên.</summary>
    public sealed class UpperCaseConverter : IValueConverter
    {
        private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string text ? text.ToUpper(Vietnamese) : value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value;
    }
}
