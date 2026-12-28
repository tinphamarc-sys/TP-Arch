using System.Windows;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Công cụ nhỏ ở bên phải tên khối <c>Tpa.Section</c> (demo duyệt 15/12 — vd. đầu khối LAYER: "(1/100) 22 [hút] [+]"): bấm không thu gọn khối. Khối module góp vào tab ghép
    /// đặt nó trên chính view, khung (<c>CommandBar</c>) đưa lên tên khối. <c>&lt;Expander Style="{StaticResource Tpa.Section}"&gt;&lt;c:SectionTools.Content&gt;…&lt;/c:SectionTools.Content&gt;</c>.
    /// </summary>
    public static class SectionTools
    {
        public static readonly DependencyProperty ContentProperty = DependencyProperty.RegisterAttached(
            "Content", typeof(object), typeof(SectionTools), new PropertyMetadata(null));

        public static object? GetContent(DependencyObject element) => element.GetValue(ContentProperty);

        public static void SetContent(DependencyObject element, object? value) => element.SetValue(ContentProperty, value);
    }
}
