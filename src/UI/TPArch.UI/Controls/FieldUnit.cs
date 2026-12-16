using System.Windows;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Đơn vị mờ nằm TRONG ô nhập, bên phải số (kiểu C, demo duyệt 15/12: "3 600 mm", "0 °"): <c>&lt;TextBox Style="{StaticResource Tpa.Panel.Num}" c:FieldUnit.Text="mm" /&gt;</c>.
    /// Tpa.TextBox tự vẽ chữ này (cột riêng — số căn phải không đè đơn vị).
    /// </summary>
    public static class FieldUnit
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
            "Text", typeof(string), typeof(FieldUnit), new PropertyMetadata(null));

        public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

        public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);
    }
}
