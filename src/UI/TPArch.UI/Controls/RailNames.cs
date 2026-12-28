using System.Windows;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Thanh tab dọc có hiện tên dưới icon không (kiểu F, ADR-0037): khung đặt một lần trên thanh, mọi nút trong đó thừa hưởng — kể cả nút module góp
    /// (style <c>Tpa.RailAction</c>, <c>Tpa.RailLabel</c>).
    /// </summary>
    public static class RailNames
    {
        public static readonly DependencyProperty ShownProperty = DependencyProperty.RegisterAttached(
            "Shown", typeof(bool), typeof(RailNames), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetShown(DependencyObject element) => (bool)element.GetValue(ShownProperty);

        public static void SetShown(DependencyObject element, bool value) => element.SetValue(ShownProperty, value);
    }
}
