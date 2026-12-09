using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel Bộ dim (V8a).</summary>
    public partial class DimSetQuickPanel : UserControl
    {
        public DimSetQuickPanel(DimSetQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
