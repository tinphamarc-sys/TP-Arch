using System.Windows.Controls;
using TPArch.Module.Partner.ViewModels;

namespace TPArch.Module.Partner.Views
{
    /// <summary>Mini panel của bảng thống kê / danh mục.</summary>
    public partial class TableQuickPanel : UserControl
    {
        public TableQuickPanel(TableQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
