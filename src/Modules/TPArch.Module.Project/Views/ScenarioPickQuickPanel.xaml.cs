using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel Mặt bằng (V6-6): tick kịch bản trong lúc hỏi điểm đặt.</summary>
    public partial class ScenarioPickQuickPanel : UserControl
    {
        public ScenarioPickQuickPanel(ScenarioPickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
