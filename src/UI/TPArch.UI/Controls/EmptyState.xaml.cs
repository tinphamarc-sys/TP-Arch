using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TPArch.UI.Controls
{
    /// <summary>Trạng thái trống dùng chung (Quy chuẩn UI v2 — B3). Xem ví dụ trong EmptyState.xaml.</summary>
    public partial class EmptyState : UserControl
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(Geometry), typeof(EmptyState));

        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(EmptyState), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(EmptyState), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty PrimaryTextProperty =
            DependencyProperty.Register(nameof(PrimaryText), typeof(string), typeof(EmptyState), new PropertyMetadata(string.Empty, OnButtonsChanged));

        public static readonly DependencyProperty PrimaryCommandProperty =
            DependencyProperty.Register(nameof(PrimaryCommand), typeof(ICommand), typeof(EmptyState), new PropertyMetadata(null, OnButtonsChanged));

        public static readonly DependencyProperty SecondaryTextProperty =
            DependencyProperty.Register(nameof(SecondaryText), typeof(string), typeof(EmptyState), new PropertyMetadata(string.Empty, OnButtonsChanged));

        public static readonly DependencyProperty SecondaryCommandProperty =
            DependencyProperty.Register(nameof(SecondaryCommand), typeof(ICommand), typeof(EmptyState), new PropertyMetadata(null, OnButtonsChanged));

        private static readonly DependencyPropertyKey HasPrimaryKey =
            DependencyProperty.RegisterReadOnly(nameof(HasPrimary), typeof(bool), typeof(EmptyState), new PropertyMetadata(false));

        private static readonly DependencyPropertyKey HasSecondaryKey =
            DependencyProperty.RegisterReadOnly(nameof(HasSecondary), typeof(bool), typeof(EmptyState), new PropertyMetadata(false));

        public static readonly DependencyProperty HasPrimaryProperty = HasPrimaryKey.DependencyProperty;

        public static readonly DependencyProperty HasSecondaryProperty = HasSecondaryKey.DependencyProperty;

        public EmptyState()
        {
            InitializeComponent();
        }

        public Geometry? Icon
        {
            get => (Geometry?)GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public string PrimaryText
        {
            get => (string)GetValue(PrimaryTextProperty);
            set => SetValue(PrimaryTextProperty, value);
        }

        public ICommand? PrimaryCommand
        {
            get => (ICommand?)GetValue(PrimaryCommandProperty);
            set => SetValue(PrimaryCommandProperty, value);
        }

        public string SecondaryText
        {
            get => (string)GetValue(SecondaryTextProperty);
            set => SetValue(SecondaryTextProperty, value);
        }

        public ICommand? SecondaryCommand
        {
            get => (ICommand?)GetValue(SecondaryCommandProperty);
            set => SetValue(SecondaryCommandProperty, value);
        }

        public bool HasPrimary => (bool)GetValue(HasPrimaryProperty);

        public bool HasSecondary => (bool)GetValue(HasSecondaryProperty);

        private static void OnButtonsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var self = (EmptyState)d;
            self.SetValue(HasPrimaryKey, self.PrimaryCommand != null && !string.IsNullOrEmpty(self.PrimaryText));
            self.SetValue(HasSecondaryKey, self.SecondaryCommand != null && !string.IsNullOrEmpty(self.SecondaryText));
        }
    }
}
