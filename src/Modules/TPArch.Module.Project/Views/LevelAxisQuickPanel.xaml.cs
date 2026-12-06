using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel trục cos (V4). Rời ô = áp (bảng nhỏ không lấy focus).</summary>
    public partial class LevelAxisQuickPanel : UserControl
    {
        private readonly LevelAxisQuickViewModel _viewModel;

        public LevelAxisQuickPanel(LevelAxisQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnNameLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitNameCommand.Execute(null);

        private void OnCosLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitCosCommand.Execute(null);
    }
}
