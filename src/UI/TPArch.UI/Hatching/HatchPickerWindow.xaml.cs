using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using TPArch.Core.Hatching;

namespace TPArch.UI.Hatching
{
    /// <summary>
    /// Hộp thoại chọn mẫu hatch. Mở bằng Application.ShowModalWindow của AutoCAD (ở lớp module) để đúng cửa sổ cha.
    /// Kết quả: <see cref="SelectedName"/> (rỗng = không hatch) khi DialogResult = true.
    /// </summary>
    public partial class HatchPickerWindow : Window
    {
        private readonly HatchPickerViewModel _viewModel;

        public HatchPickerWindow(IEnumerable<HatchPattern> patterns, string? current, System.Func<HatchImportResult?>? importer = null)
        {
            InitializeComponent();
            _viewModel = new HatchPickerViewModel(patterns, current, importer);
            DataContext = _viewModel;
            Loaded += (sender, args) =>
            {
                if (_viewModel.Selected != null)
                {
                    PatternList.ScrollIntoView(_viewModel.Selected);
                }
            };
        }

        public string? SelectedName => _viewModel.Selected?.Name;

        private void OnOk(object sender, RoutedEventArgs e)
        {
            if (_viewModel.Selected is null)
            {
                return;
            }

            DialogResult = true;
        }

        private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.Selected != null)
            {
                DialogResult = true;
            }
        }
    }
}
