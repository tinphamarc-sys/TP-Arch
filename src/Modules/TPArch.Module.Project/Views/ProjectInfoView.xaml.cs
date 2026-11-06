using System.Windows.Controls;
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
            IsVisibleChanged += (sender, args) => viewModel.Workflow?.SetShown(IsVisible); // chỉ đếm quy trình khi tab đang hiện
        }
    }
}
