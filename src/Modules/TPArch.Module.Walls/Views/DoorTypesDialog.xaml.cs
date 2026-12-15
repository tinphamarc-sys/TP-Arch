using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.QuickPanel;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Bảng Mã cửa (spec docs/specs/walls/door-codes.md). Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/> + <see cref="DoorTypesDialogViewModel.Removals"/>.</summary>
    public partial class DoorTypesDialog : Window
    {
        private readonly DoorTypesDialogViewModel _viewModel;

        public DoorTypesDialog(DoorTypesDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        /// <summary>Kiểu đang chọn (kiểu của đối tượng vừa bấm trên mini panel) luôn hiện trong danh sách, không phải cuộn tìm.</summary>
        private void OnListLoaded(object sender, RoutedEventArgs e)
        {
            if (TypeList.SelectedItem != null)
            {
                TypeList.ScrollIntoView(TypeList.SelectedItem);
            }
        }

        public List<DoorType>? Result { get; private set; }

        /// <summary>Mở bảng "Thông tin cửa" (dùng lại của lúc đặt cửa) cho kiểu đang chọn.</summary>
        private void OnEditParams(object sender, RoutedEventArgs e)
        {
            DoorTypeRowViewModel? row = _viewModel.Selected;
            if (row is null)
            {
                return;
            }

            var dialog = new OpeningDialog(new OpeningDialogViewModel(_viewModel.Settings, row.Template, isEdit: true)) { Owner = this };
            if (dialog.ShowDialog() == true && dialog.Result != null)
            {
                row.SetTemplate(dialog.Result);
            }
        }

        /// <summary>Bấm ô mẫu MB / MD / MC (spec walls/door-folder-library.md câu 4): ô chọn nhanh thư viện cạnh ô, bấm hình = áp mặt đó cho mã.</summary>
        private void OnSampleCell(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement cell && cell.Tag is string view)
            {
                OpenPicker(view, cell);
            }
        }

        /// <summary>Nút Bộ cửa (câu 6): áp 3 mặt + vị trí trong tường của một bộ trong thư viện.</summary>
        private void OnPickSet(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement button)
            {
                OpenPicker(DoorLibrarySection.Set, button);
            }
        }

        private void OpenPicker(string section, FrameworkElement near)
        {
            DoorTypeRowViewModel? row = _viewModel.Selected;
            if (row is null || !row.IsEditable)
            {
                return;
            }

            var service = new DoorLibraryService(WallsRuntime.Library);
            DoorLibraryPickerModel model;
            try
            {
                model = new DoorLibraryPickerModel(section, service.Items(section), service.Groups(section)) { HintText = "Bấm hình để áp cho mã " + row.Code };
            }
            catch (System.Exception ex) // thư mục thư viện lỗi — bảng giữ nguyên, không sập AutoCAD
            {
                TPArch.UI.Feedback.Toasts.Error("Không đọc được thư viện cửa: " + ex.Message, "door.library");
                return;
            }

            model.Chosen = entry =>
            {
                if (section == DoorLibrarySection.Set)
                {
                    if (service.StyleOf(entry.Id) is OpeningStyle style)
                    {
                        row.ApplySet(style);
                    }
                }
                else if ((section == DoorViewKind.Plan ? entry.Plan : section == DoorViewKind.Section ? entry.Cut : entry.Elevation) is DoorSample sample)
                {
                    row.SetSample(section, sample);
                }

                DoorLibraryPicker.CloseCurrent();
            };
            model.OpenLibrary = () =>
            {
                DoorLibraryPicker.CloseCurrent();
                var library = new DoorLibraryWindow(new DoorLibraryViewModel(_viewModel.Settings, WallsRuntime.Library, DoorLibraryMode.Embedded, null, section)) { Owner = this };
                library.ShowDialog();
                OpenPicker(section, near); // thư viện vừa sửa → ô chọn đọc lại
            };

            Point topLeft = near.PointToScreen(new Point(0, 0));
            Point bottomRight = near.PointToScreen(new Point(near.ActualWidth, near.ActualHeight));
            Matrix fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var anchor = new Rect(fromDevice.Transform(topLeft), fromDevice.Transform(bottomRight));
            DoorLibraryPicker.Open(model, new WindowInteropHelper(this).Handle, anchor);
        }

        private void OnOk(object sender, RoutedEventArgs e)
        {
            Result = _viewModel.TryBuild();
            if (Result != null)
            {
                DialogResult = true;
            }
        }
    }
}
