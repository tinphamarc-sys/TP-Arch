using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    public partial class XrefRailButton : UserControl
    {
        public XrefRailButton(XrefRailViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
