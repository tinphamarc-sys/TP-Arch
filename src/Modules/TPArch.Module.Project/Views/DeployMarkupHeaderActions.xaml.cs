using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Nút ⚙ trên dòng tên mini panel nét đứt (V4b) — mở / đóng phần "Nét".</summary>
    public partial class DeployMarkupHeaderActions : UserControl
    {
        public DeployMarkupHeaderActions(DeployMarkupQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
