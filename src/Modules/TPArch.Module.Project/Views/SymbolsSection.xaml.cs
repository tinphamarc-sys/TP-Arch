using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Khối "Ký hiệu cos" của tab ghép Ghi chú. Logic ở <see cref="ProjectViewModel"/>.</summary>
    public partial class SymbolsSection : UserControl
    {
        public SymbolsSection(ProjectViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            HeaderTools.DataContext = viewModel; // nằm ở đầu khối (khung ngoài), không thừa hưởng DataContext của view
        }
    }
}
