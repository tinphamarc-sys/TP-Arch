using System.Windows.Controls;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Hàng 5 ô mã cửa gần đây trên mini panel lúc đặt cửa (spec door-free-place câu 4).</summary>
    public partial class DoorPlaceTiles : UserControl
    {
        public DoorPlaceTiles(DoorPlaceViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
