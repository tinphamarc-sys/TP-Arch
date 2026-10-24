using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Trang tab của module Công trình. Logic ở <see cref="ProjectViewModel"/> (dùng chung cho các tab của module).</summary>
    public partial class AnnotateView : UserControl
    {
        public AnnotateView(ProjectViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
