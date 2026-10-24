using System.Windows.Controls;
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
    }
}
