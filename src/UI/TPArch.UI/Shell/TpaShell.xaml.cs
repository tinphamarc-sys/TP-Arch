using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using TPArch.UI.Controls;
using TPArch.UI.Feedback;

namespace TPArch.UI.Shell
{
    /// <summary>Khung palette. Logic ở <see cref="ShellViewModel"/>; code-behind chỉ lo hiệu ứng (thanh mở rộng, đổi tab, thông báo nhỏ).</summary>
    public partial class TpaShell : UserControl
    {
        private const double CompactWidth = 44;
        private const double WideWidth = 158;
        private ShellViewModel? _viewModel;

        public TpaShell(ShellViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            DataContext = viewModel;
            viewModel.PropertyChanged += OnViewModelChanged;
            PreviewKeyDown += (sender, args) =>
            {
                if (args.Key == Key.Escape && viewModel.IsExpanded)
                {
                    viewModel.IsExpanded = false;
                    args.Handled = true;
                }
            };
        }

        private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ShellViewModel.Selected))
            {
                Motion.FadeIn(Page);
                return;
            }

            if (e.PropertyName != nameof(ShellViewModel.IsExpanded) || _viewModel is null)
            {
                return;
            }

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (_viewModel.IsExpanded)
            {
                Wide.Visibility = Visibility.Visible;
                Wide.BeginAnimation(WidthProperty, new DoubleAnimation(CompactWidth, WideWidth, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
            }
            else
            {
                var close = new DoubleAnimation(Wide.ActualWidth > 0 ? Wide.ActualWidth : WideWidth, CompactWidth, TimeSpan.FromMilliseconds(120)) { EasingFunction = ease };
                close.Completed += (s, a) =>
                {
                    if (_viewModel != null && !_viewModel.IsExpanded)
                    {
                        Wide.Visibility = Visibility.Collapsed;
                    }
                };
                Wide.BeginAnimation(WidthProperty, close);
            }
        }

        private void OnToastLoaded(object sender, RoutedEventArgs e) => Motion.SlideUp((FrameworkElement)sender);

        private void OnToastsMouseEnter(object sender, MouseEventArgs e) => Toasts.Pause();

        private void OnToastsMouseLeave(object sender, MouseEventArgs e) => Toasts.Resume();

        private void OnScrimMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.IsExpanded = false;
                e.Handled = true;
            }
        }
    }
}
