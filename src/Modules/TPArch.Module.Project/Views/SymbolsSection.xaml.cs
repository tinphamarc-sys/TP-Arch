using System.Windows.Controls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Khối "Ký hiệu cos / tag" của tab ghép Triển khai (V2). Logic ở <see cref="ProjectViewModel"/>.</summary>
    public partial class SymbolsSection : UserControl
    {
        public SymbolsSection(ProjectViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
