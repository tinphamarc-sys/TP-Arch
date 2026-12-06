using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Khối "Mặt bằng theo kịch bản" của tab ghép Triển khai (V2). Logic ở <see cref="ProjectViewModel"/>.</summary>
    public partial class ScenarioSection : UserControl
    {
        public ScenarioSection(ProjectViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
