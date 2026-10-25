using System.Windows.Controls;
using TPArch.Module.Partner.ViewModels;

namespace TPArch.Module.Partner.Views
{
    public partial class PartnerView : UserControl
    {
        public PartnerView(PartnerViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
