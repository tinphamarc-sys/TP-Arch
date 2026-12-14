using System.Windows;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Bảng "Thiết lập tầng &amp; cao độ". Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/>.</summary>
    public partial class LevelsDialog : Window
    {
        private readonly LevelsDialogViewModel _viewModel;

        public LevelsDialog(LevelsDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            if (viewModel.SetMode)
            {
                // Bộ trục cos riêng (14/12): chỉ tên + cos — bỏ phần dầm / cao tường / tầng đang vẽ của Bảng cao độ dự án.
                Title = "Bảng cao độ — bộ trục cos này";
                BeamColumn.Visibility = Visibility.Collapsed;
                WallColumn.Visibility = Visibility.Collapsed;
                BeamDefault.Visibility = Visibility.Collapsed;
                WorkingLegend.Visibility = Visibility.Collapsed;
                FooterNote.Text = "Chỉ các trục cos của bộ này đổi — Bảng cao độ dự án giữ nguyên.";
            }
        }

        public ProjectModel? Result { get; private set; }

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
