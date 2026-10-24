using System.Windows.Controls;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Tab "Tường". Logic ở <see cref="ShopWallViewModel"/> (rule wpf-mvvm).</summary>
    public partial class WallsPaletteView : UserControl
    {
        public WallsPaletteView(ShopWallViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
