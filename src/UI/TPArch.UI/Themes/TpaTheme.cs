using System;
using System.Windows;

namespace TPArch.UI.Themes
{
    /// <summary>Nạp theme TP-Arch vào một view (khi không khai báo được trong XAML).</summary>
    public static class TpaTheme
    {
        public static readonly Uri DarkUri =
            new Uri("pack://application:,,,/TPArch.UI;component/Themes/Dark.xaml", UriKind.Absolute);

        public static void Apply(FrameworkElement element)
        {
            if (element is null)
            {
                throw new ArgumentNullException(nameof(element));
            }

            element.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = DarkUri });
        }
    }
}
