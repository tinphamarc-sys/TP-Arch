using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Khối "Mẫu phòng" của tab ghép Bản vẽ. Logic ở <see cref="DeployTabViewModel"/>.</summary>
    public partial class DeployPresetsSection : UserControl
    {
        public DeployPresetsSection(DeployTabViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            HeaderTools.DataContext = viewModel; // nằm ở đầu khối (khung ngoài), không thừa hưởng DataContext của view
        }
    }
}
