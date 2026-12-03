using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    public partial class ShareChip : UserControl
    {
        public ShareChip(ShareChipViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
