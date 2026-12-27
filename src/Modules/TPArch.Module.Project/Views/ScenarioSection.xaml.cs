using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Khối "Mặt bằng" của tab Bản vẽ: mỗi nội dung một thẻ hình. Logic ở <see cref="ProjectViewModel"/>.</summary>
    public partial class ScenarioSection : UserControl
    {
        public ScenarioSection(ProjectViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
