using System.Windows;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Công cụ nhỏ ở đầu nhóm <c>Tpa.Section</c> (kiểu C, demo duyệt 15/12 — vd. đầu nhóm LAYER: "(1/100) 22 [hút] [+]"): nằm giữa vạch và mũi tên ▾,
    /// bấm không thu gọn nhóm. <c>&lt;Expander Style="{StaticResource Tpa.Section}"&gt;&lt;c:SectionTools.Content&gt;…&lt;/c:SectionTools.Content&gt;</c>.
    /// </summary>
    public static class SectionTools
    {
        public static readonly DependencyProperty ContentProperty = DependencyProperty.RegisterAttached(
            "Content", typeof(object), typeof(SectionTools), new PropertyMetadata(null));

        public static object? GetContent(DependencyObject element) => element.GetValue(ContentProperty);

        public static void SetContent(DependencyObject element, object? value) => element.SetValue(ContentProperty, value);
    }
}
