using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.Views
{
    /// <summary>Mini panel chỉ trần. Rời ô = áp như Enter; bấm nút gạt / chọn xong ô chọn → trả focus về bản vẽ.</summary>
    public partial class MoldingQuickPanel : UserControl
    {
        private readonly MoldingQuickViewModel _viewModel;

        public MoldingQuickPanel(MoldingQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnPickedClosed(object sender, EventArgs e)
        {
            if (_viewModel.NewSetVisible && sender is ComboBox box)
            {
                // "＋ Bộ mới…" không phải một bộ: ô chọn quay về bộ đang xem, con trỏ sang ô tên bộ.
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => box.SelectedValue = _viewModel.SelectedSet));
                return;
            }

            QuickPanelWindow.FocusDrawing();
        }

        private void OnWidthLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitWidthCommand.Execute(null);

        private void OnHeightLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitHeightCommand.Execute(null);

        private void OnCosLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitCosCommand.Execute(null);

        private void OnSupplierLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitSupplierCommand.Execute(null);

        private void OnPriceLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitPriceCommand.Execute(null);

        private void OnInfoLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitInfoCommand.Execute(null);

        /// <summary>"＋ Bộ mới…": ô tên hiện ra → con trỏ vào ô (người dùng vừa bấm chọn trong panel, không phải lúc đang vẽ).</summary>
        private void OnNewSetVisible(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is bool visible && visible && sender is TextBox box)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => box.Focus()));
            }
        }
    }
}
