using System.Collections.Generic;
using System.Windows;

namespace TPArch.Plugin.Updates
{
    /// <summary>Bảng "Có gì mới" sau khi cài bản mới (Quy chuẩn UI v2 — F2). Chỉ hiển thị; Host quyết định khi nào mở.</summary>
    public partial class WhatsNewDialog : Window
    {
        public WhatsNewDialog(string version, IReadOnlyList<string> items)
        {
            InitializeComponent();
            TitleText.Text = "Có gì mới · " + version;
            Items.ItemsSource = items;
        }

        private void OnClose(object sender, RoutedEventArgs e) => Close();
    }
}
