using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Ô thiết lập lúc đặt cửa (Bước kéo, Hút giữa, Bản lề sát nách, ▸ Cách nách). Chọn xong → trả phím về bản vẽ.</summary>
    public partial class DoorPlaceOptions : UserControl
    {
        private readonly DoorPlaceViewModel _viewModel;

        public DoorPlaceOptions(DoorPlaceViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnNachLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitNachCommand.Execute(null);
    }
}
