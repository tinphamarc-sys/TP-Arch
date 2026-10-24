using System.Windows.Controls;
using TPArch.Module.Components.ViewModels;

namespace TPArch.Module.Components.Views
{
    /// <summary>Tab "Cấu kiện". Logic ở <see cref="ComponentsViewModel"/>.</summary>
    public partial class ComponentsView : UserControl
    {
        public ComponentsView(ComponentsViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
