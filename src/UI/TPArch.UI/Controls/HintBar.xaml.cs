using System;
using System.Windows;
using System.Windows.Controls;
using TPArch.UI.State;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Gợi ý lần đầu, tắt được, nhớ trên máy (Quy chuẩn UI v2 — F1; quy tắc 22). Khóa: <c>hints.&lt;HintId&gt;.dismissed</c>.
    /// </summary>
    public partial class HintBar : UserControl
    {
        public const string KeyPrefix = "hints.";

        public static readonly DependencyProperty HintIdProperty =
            DependencyProperty.Register(nameof(HintId), typeof(string), typeof(HintBar), new PropertyMetadata(string.Empty, (d, e) => ((HintBar)d).Refresh()));

        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(HintBar), new PropertyMetadata(string.Empty));

        public HintBar()
        {
            InitializeComponent();
            Loaded += (sender, args) =>
            {
                ResetRequested += OnReset;
                Refresh();
            };
            Unloaded += (sender, args) => ResetRequested -= OnReset;
        }

        /// <summary>"Hiện lại gợi ý" (tab Trợ giúp) → mọi gợi ý đang mở hiện lại.</summary>
        private static event EventHandler? ResetRequested;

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

        /// <summary>Khóa state.json của một gợi ý.</summary>
        public static string KeyFor(string hintId) => KeyPrefix + hintId + ".dismissed";

        /// <summary>Hiện lại mọi gợi ý đã tắt.</summary>
        public static void ResetAll()
        {
            ToolState.RemoveWhere(KeyPrefix);
            ResetRequested?.Invoke(null, EventArgs.Empty);
        }

        private void OnReset(object? sender, EventArgs e) => Refresh();

        private void Refresh()
        {
            Visibility = string.IsNullOrEmpty(HintId) || ToolState.GetFlag(KeyFor(HintId), false) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void OnDismiss(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(HintId))
            {
                ToolState.SetFlag(KeyFor(HintId), true);
            }

            Visibility = Visibility.Collapsed;
        }
    }
}
