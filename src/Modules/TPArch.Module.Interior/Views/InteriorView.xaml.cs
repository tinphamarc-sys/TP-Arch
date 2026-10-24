using System.Windows.Controls;
using TPArch.Module.Interior.ViewModels;

namespace TPArch.Module.Interior.Views
{
    /// <summary>Tab "Nội thất". Logic ở <see cref="InteriorViewModel"/>.</summary>
    public partial class InteriorView : UserControl
    {
        public InteriorView(InteriorViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
