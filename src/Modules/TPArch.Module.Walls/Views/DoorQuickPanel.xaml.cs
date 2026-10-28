using System;
using System.Windows;
using System.Windows.Controls;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Mini panel cửa. Chọn kiểu xong → trả focus về bản vẽ (đang rê cửa thì rê tiếp được ngay).</summary>
    public partial class DoorQuickPanel : UserControl
    {
        public DoorQuickPanel(DoorQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
