using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel trục + lưới (G3, V4). Rời ô = áp (như mini panel cột); chọn xong → trả focus về bản vẽ.</summary>
    public partial class GridAxisQuickPanel : UserControl
    {
        private readonly GridAxisQuickViewModel _viewModel;

        public GridAxisQuickPanel(GridAxisQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnNameLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitNameCommand.Execute(null);

        private void OnGapLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitGapCommand.Execute(null);

        private void OnOverhangLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitOverhangCommand.Execute(null);

        private void OnScaleLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitScaleCommand.Execute(null);

        /// <summary>Chọn một tỷ lệ trong danh sách → áp ngay (không cần Enter).</summary>
        private void OnScaleDropDownClosed(object sender, System.EventArgs e) => _viewModel.CommitScaleCommand.Execute(null);
    }
}
