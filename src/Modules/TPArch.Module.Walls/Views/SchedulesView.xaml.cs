using System.Windows.Controls;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Tab Thống kê. Logic ở <see cref="ShopWallViewModel"/> (dùng chung với tab Tường, Cửa).</summary>
    public partial class SchedulesView : UserControl
    {
        public SchedulesView(ShopWallViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
