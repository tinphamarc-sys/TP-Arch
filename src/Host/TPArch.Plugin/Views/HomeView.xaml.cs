using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using TPArch.UI.Controls;

namespace TPArch.Plugin.Views
{
    /// <summary>Tab "Thiết lập" (bánh răng). Code-behind chỉ mở hộp chọn thư mục (cần cửa sổ cha) rồi giao ViewModel (rule wpf-mvvm).</summary>
    public partial class HomeView : UserControl
    {
        private readonly HomeViewModel _viewModel;

        public HomeView(HomeViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        /// <summary>Icon thư mục: chọn thư mục TP Arch (mở sẵn thư mục đang dùng).</summary>
        private void OnPickFolder(object sender, RoutedEventArgs e)
        {
            Window? window = Window.GetWindow(this);
            IntPtr owner = window is null ? Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle : new WindowInteropHelper(window).Handle;
            string? folder = FolderPicker.Pick(owner, _viewModel.FolderPath, "Chọn thư mục TP Arch");
            if (folder != null)
            {
                _viewModel.ChooseFolder(folder);
            }
        }
    }
}
