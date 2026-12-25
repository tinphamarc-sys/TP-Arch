using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Trang tab của module Công trình. Logic ở <see cref="ProjectViewModel"/> (dùng chung cho các tab của module).</summary>
    public partial class ProjectInfoView : UserControl
    {
        public ProjectInfoView(ProjectViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        /// <summary>Enter trong ô khung tên = sang ô kế (ô Ghi chú: xuống dòng).</summary>
        private void OnTitleKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && e.OriginalSource is TextBox box && !ReferenceEquals(box, NoteCell))
            {
                box.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                e.Handled = true;
            }
        }
    }
}
