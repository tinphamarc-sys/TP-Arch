using System.Windows.Controls;
using System.Windows.Input;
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

        /// <summary>Bấm một kiểu = vẽ tường ngay theo kiểu đó (<see cref="ShopWallViewModel.DrawTypeCommand"/>).</summary>
        private void OnTypeClicked(object sender, MouseButtonEventArgs e) => TypeListClick.Forward(sender, e, ((ShopWallViewModel)DataContext).DrawTypeCommand);
    }
}
