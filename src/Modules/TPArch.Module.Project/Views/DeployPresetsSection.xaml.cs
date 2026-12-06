using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Khối "Mẫu phòng" của tab ghép Triển khai (V2). Logic ở <see cref="DeployTabViewModel"/>.</summary>
    public partial class DeployPresetsSection : UserControl
    {
        public DeployPresetsSection(DeployTabViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
