using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Tab "Triển khai" (TK3). Logic ở <see cref="DeployTabViewModel"/>.</summary>
    public partial class DeployView : UserControl
    {
        public DeployView(DeployTabViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
