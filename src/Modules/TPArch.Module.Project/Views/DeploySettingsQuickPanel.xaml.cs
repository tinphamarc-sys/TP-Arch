using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Panel "Thiết lập bộ" triển khai phòng (V6-8). Ô chữ / số: Enter hoặc rời ô = áp (bảng nhỏ không lấy focus).</summary>
    public partial class DeploySettingsQuickPanel : UserControl
    {
        public DeploySettingsQuickPanel(RoomDeployDialogViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            PreviewKeyDown += OnPreviewKeyDown;
        }

        private void OnDropDownClosed(object sender, System.EventArgs e) => QuickPanelWindow.FocusDrawing();

        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || !(e.OriginalSource is TextBox box) || box.AcceptsReturn)
            {
                return;
            }

            BindingExpression? binding = box.GetBindingExpression(TextBox.TextProperty);
            if (binding != null)
            {
                binding.UpdateSource();
                e.Handled = true;
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
