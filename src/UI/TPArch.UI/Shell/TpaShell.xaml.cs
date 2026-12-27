using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.UI.Controls;
using TPArch.UI.Feedback;

namespace TPArch.UI.Shell
{
    /// <summary>Khung palette. Logic ở <see cref="ShellViewModel"/>; code-behind chỉ lo hiệu ứng (đổi tab, thông báo nhỏ).</summary>
    public partial class TpaShell : UserControl
    {
        public TpaShell(ShellViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            viewModel.PropertyChanged += OnViewModelChanged;
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ShellViewModel.Selected))
            {
                Motion.FadeIn(Page);
            }
        }

        private void OnToastLoaded(object sender, RoutedEventArgs e) => Motion.SlideUp((FrameworkElement)sender);

        private void OnToastsMouseEnter(object sender, MouseEventArgs e) => Toasts.Pause();

        private void OnToastsMouseLeave(object sender, MouseEventArgs e) => Toasts.Resume();
    }
}
