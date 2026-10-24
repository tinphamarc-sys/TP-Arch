using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace TPArch.UI.Shell
{
    /// <summary>Trang "sắp có" cho ô chưa làm (dựng bằng code, màu theo theme).</summary>
    public static class ShellPlaceholder
    {
        public static FrameworkElement Create(string title, IEnumerable<string> lines)
        {
            var panel = new StackPanel { Margin = new Thickness(12) };
            var badge = new TextBlock { Text = "SẮP CÓ", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
            badge.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.Accent");
            panel.Children.Add(badge);
            foreach (string line in lines)
            {
                var text = new TextBlock { Text = "• " + line, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 0, 0, 5) };
                text.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.TextMuted");
                panel.Children.Add(text);
            }

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel };
            scroll.SetResourceReference(Control.BackgroundProperty, "Tpa.Background");
            return scroll;
        }
    }
}
