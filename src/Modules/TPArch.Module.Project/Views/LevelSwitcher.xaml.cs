using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    public partial class LevelSwitcher : UserControl
    {
        public LevelSwitcher(LevelSwitcherViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
