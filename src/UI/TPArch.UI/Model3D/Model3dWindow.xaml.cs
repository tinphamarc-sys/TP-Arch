using System.Windows;

namespace TPArch.UI.Model3D
{
    /// <summary>Cửa sổ mô hình 3D (chặng M2, ADR-0014) — modeless, mở bằng lệnh TPA_3D_WINDOW; logic ở <see cref="Model3dViewModel"/> + <see cref="BimViewport"/>.</summary>
    public partial class Model3dWindow : Window
    {
        public Model3dWindow(Model3dViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
