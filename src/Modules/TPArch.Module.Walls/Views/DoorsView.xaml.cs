using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Tab "Cửa". Logic ở <see cref="ShopWallViewModel"/> (dùng chung với tab Tường).</summary>
    public partial class DoorsView : UserControl
    {
        public DoorsView(ShopWallViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        /// <summary>Bấm một kiểu = đặt cửa ngay theo kiểu đó (<see cref="ShopWallViewModel.PlaceDoorTypeCommand"/>).</summary>
        private void OnTypeClicked(object sender, MouseButtonEventArgs e) => TypeListClick.Forward(sender, e, ((ShopWallViewModel)DataContext).PlaceDoorTypeCommand);
    }
}
