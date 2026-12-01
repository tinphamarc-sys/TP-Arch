using System;
using System.Windows.Controls;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Mini panel nét thấy. Chọn xong → trả focus về bản vẽ.</summary>
    public partial class SeenQuickPanel : UserControl
    {
        public SeenQuickPanel(SeenQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
