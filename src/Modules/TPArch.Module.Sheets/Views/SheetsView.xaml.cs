using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TPArch.Module.Sheets.ViewModels;

namespace TPArch.Module.Sheets.Views
{
    /// <summary>Tab Xuất bản. Bấm dòng = zoom (gọi ViewModel); danh sách nhóm theo KT / NT / KC / ĐN / Khác.</summary>
    public partial class SheetsView : UserControl
    {
        private readonly SheetsViewModel _viewModel;

        public SheetsView(SheetsViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;

            ICollectionView view = new CollectionViewSource { Source = viewModel.Rows }.View;
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SheetRowViewModel.Group)));
            SheetList.ItemsSource = view;
        }

        private void OnRowClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBoxItem item && item.DataContext is SheetRowViewModel row && e.ClickCount == 1)
            {
                _viewModel.Goto(row);
            }
        }

        private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBoxItem item && item.DataContext is SheetRowViewModel row)
            {
                e.Handled = true;
                _viewModel.Edit(row);
            }
        }
    }
}
