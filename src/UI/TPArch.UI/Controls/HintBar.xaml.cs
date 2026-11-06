using System;
using System.Windows;
using System.Windows.Controls;
using TPArch.UI.State;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Gợi ý lần đầu, tắt được, nhớ trên máy (Quy chuẩn UI v2 — F1; quy tắc 22). Trạng thái ở <see cref="Hints"/>.
    /// </summary>
    public partial class HintBar : UserControl
    {
        public static readonly DependencyProperty HintIdProperty =
            DependencyProperty.Register(nameof(HintId), typeof(string), typeof(HintBar), new PropertyMetadata(string.Empty, (d, e) => ((HintBar)d).Refresh()));

        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(HintBar), new PropertyMetadata(string.Empty));

        public HintBar()
        {
            InitializeComponent();
            Loaded += (sender, args) =>
            {
                Hints.Reset += OnReset;
                Refresh();
            };
            Unloaded += (sender, args) => Hints.Reset -= OnReset;
        }

        public string HintId
        {
            get => (string)GetValue(HintIdProperty);
            set => SetValue(HintIdProperty, value);
        }

        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        private void OnReset(object? sender, EventArgs e) => Refresh();

        private void Refresh() => Visibility = Hints.IsDismissed(HintId) ? Visibility.Collapsed : Visibility.Visible;

        private void OnDismiss(object sender, RoutedEventArgs e)
        {
            Hints.Dismiss(HintId);
            Visibility = Visibility.Collapsed;
        }
    }
}
