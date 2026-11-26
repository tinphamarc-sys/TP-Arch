using System.Windows;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Bảng "Thông tin cửa / lỗ mở". Mở bằng Application.ShowModalWindow (giữa cửa sổ AutoCAD).
    /// Kết quả ở <see cref="Result"/> khi DialogResult = true.
    /// </summary>
    public partial class OpeningDialog : Window
    {
        private readonly OpeningDialogViewModel _viewModel;

        public OpeningDialog(OpeningDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            Loaded += (sender, args) => FirstField.Focus();
        }

        public OpeningTemplate? Result { get; private set; }

        /// <summary>Mở Thư viện cửa (không có nút bấm trong bản vẽ vì bảng này đang mở), đóng lại thì nạp lại danh sách model.</summary>
        private void OnOpenLibrary(object sender, RoutedEventArgs e)
        {
            var library = new DoorLibraryViewModel(
                WallsRuntime.Settings.GetCurrent(), WallsRuntime.Library, DoorLibraryMode.Embedded, _viewModel.ModelId);
            var window = new DoorLibraryWindow(library) { Owner = this };
            window.ShowDialog();
            _viewModel.ReloadModels();
        }

        private void OnOk(object sender, RoutedEventArgs e)
        {
            // Đẩy giá trị ô đang gõ vào ViewModel trước khi kiểm tra: ô Cao độ đỉnh cửa nhận khi rời ô — Enter (nút OK mặc định) không rời ô, số vừa gõ sẽ mất.
            (System.Windows.Input.Keyboard.FocusedElement as System.Windows.Controls.TextBox)?.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
            Result = _viewModel.TryBuild();
            if (Result != null)
            {
                DialogResult = true;
            }
        }
    }
}
