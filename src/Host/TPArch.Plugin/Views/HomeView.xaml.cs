using System.Windows.Controls;

namespace TPArch.Plugin.Views
{
    /// <summary>Tab "Tổng quan". Không có logic trong code-behind (rule wpf-mvvm).</summary>
    public partial class HomeView : UserControl
    {
        public HomeView(HomeViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }
    }
}
