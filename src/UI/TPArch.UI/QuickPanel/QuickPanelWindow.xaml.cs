using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TPArch.Core.Selection;
using TPArch.UI.Shell;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Mini panel dùng chung (R2b): khung bảng nhỏ cạnh con trỏ — đầu bảng (icon, tên, phụ đề, ×), nội dung (UserControl của module),
    /// dòng phím tắt. Không lấy focus khi hiện; module gọi <see cref="ReturnFocus"/> sau mỗi lần người dùng chọn để phím trở lại
    /// bản vẽ. Vị trí CỐ ĐỊNH (góp ý 27/10): mọi mini panel hiện ở chỗ người dùng kéo tới gần nhất (nhớ trong ui.json); chưa kéo lần nào → lần đầu
    /// hiện cạnh con trỏ rồi đứng yên ở đó suốt phiên; đang hiện thì không bao giờ tự dời.
    /// </summary>
    public partial class QuickPanelWindow : Window
    {
        public static readonly DependencyProperty PanelWidthProperty = DependencyProperty.Register(
            nameof(PanelWidth), typeof(double), typeof(QuickPanelWindow), new PropertyMetadata(236.0));

        /// <summary>Chỗ mini panel trong phiên (khi người dùng chưa kéo lần nào).</summary>
        private static Point? _sessionPosition;

        private static readonly HashSet<QuickPanelWindow> Open = new HashSet<QuickPanelWindow>();

        public QuickPanelWindow()
        {
            InitializeComponent();
            PreviewKeyDown += OnPreviewKeyDown;
            IsVisibleChanged += (sender, args) =>
            {
                // Chỉ nghe sự kiện tĩnh lúc đang hiện → bảng ẩn / đóng không bị giữ lại trong bộ nhớ.
                if (IsVisible)
                {
                    Open.Add(this);
                    MixChanged += OnMixChanged;
                    RefreshChips();
                }
                else
                {
                    Open.Remove(this);
                    EndSubtitleEdit(commit: false);
                    MixChanged -= OnMixChanged;
                }

                PublishContext();
                VisibilityChanged?.Invoke(this, EventArgs.Empty);
            };
        }

        /// <summary>Một mini panel vừa hiện / ẩn (sender = bảng đó) — Host làm mới nét sáng đối tượng đang sửa (28/11).</summary>
        public static event EventHandler? VisibilityChanged;

        private void OnMixChanged(object? sender, EventArgs e)
        {
            RefreshChips();
            PublishContext();
        }

        private static event EventHandler? MixChanged;

        /// <summary>Có mini panel nào đang hiện không (để bảng chip "chọn nhiều loại" biết có nên tự hiện).</summary>
        public static bool AnyVisible => Open.Count > 0;

        /// <summary>Khung mini panel đang hiện (đơn vị WPF) — ô chọn nhanh thư viện cửa đặt cạnh; không có → null.</summary>
        public static Rect? VisibleBounds => Open.FirstOrDefault(w => w.IsVisible) is QuickPanelWindow w ? new Rect(w.Left, w.Top, w.ActualWidth, w.ActualHeight) : (Rect?)null;

        /// <summary>Cửa sổ chủ (AutoCAD) của mini panel đang hiện; không có → 0.</summary>
        public static IntPtr VisibleOwner => Open.FirstOrDefault(w => w.IsVisible) is QuickPanelWindow w ? new WindowInteropHelper(w).Owner : IntPtr.Zero;

        /// <summary>
        /// Đóng mọi mini panel đang hiện như người dùng bấm × / Esc trong bảng (mỗi module tự bỏ chọn + ẩn) — Host gọi khi Esc trong BẢN VẼ lúc không có lệnh (28/11: "điều chỉnh
        /// đối tượng xong, esc không thoát" — panel giữ lại sau khi sửa, vùng chọn đã rỗng nên AutoCAD không báo đổi vùng chọn).
        /// </summary>
        public static void CloseAll()
        {
            foreach (QuickPanelWindow window in Open.ToList())
            {
                window.CloseRequested?.Invoke(window, EventArgs.Empty);
            }
        }

        /// <summary>Phân loại vùng chọn hiện tại (Host đặt khi vùng chọn đổi); null = không rõ / trống.</summary>
        public static SelectionMixResult? CurrentMix { get; private set; }

        /// <summary>Bấm chip loại: Host gán (lọc vùng chọn về loại dữ liệu đó, vd. "tpa.wall").</summary>
        public static Action<string>? FilterRequested { get; set; }

        /// <summary>Người dùng bấm × hoặc Esc trong bảng.</summary>
        public event EventHandler? CloseRequested;

        /// <summary>Hỏi nội dung bảng trước khi Esc đóng bảng: true = nội dung đã tự xử lý (đang gõ dở một ô số → trả số cũ).</summary>
        public Func<bool>? EscapePressed { get; set; }

        /// <summary>
        /// Một bảng nhỏ vừa hiện (sender = bảng đó). Mọi lúc chỉ MỘT bảng nhỏ: bảng của module khác (tường, cửa, cột…) nghe sự kiện
        /// này và tự ẩn.
        /// </summary>
        public static event EventHandler? AnyShown;

        /// <summary>Hàm đưa focus về vùng vẽ (module gán: Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView).</summary>
        public static Action? ReturnFocus { get; set; }

        public double PanelWidth
        {
            get => (double)GetValue(PanelWidthProperty);
            set => SetValue(PanelWidthProperty, value);
        }

        /// <summary>Loại bảng (vd. "wall.draw") — giữ để module cũ đặt, vị trí nay dùng chung mọi bảng.</summary>
        public string PositionKey { get; set; } = "default";

        /// <param name="accent">Dòng phụ là MÃ đối tượng đang chọn (vd. mã cửa D1) → chữ màu nhấn, đậm (người dùng 30/11: "Mã đúng của cửa đang được chọn, chữ màu cam").</param>
        public void SetHeader(string title, string subtitle, string iconData, bool accent = false)
        {
            TitleText.Text = title ?? string.Empty;
            SubtitleText.Text = subtitle ?? string.Empty;
            SubtitleText.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, accent ? "Tpa.Accent" : "Tpa.TextMuted");
            SubtitleText.FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal;
            SubtitleText.FontSize = accent ? 12.5 : 11.5;
            SubtitleText.ToolTip = _subtitleEditable ? "Bấm để đổi tên" : string.IsNullOrEmpty(subtitle) ? null : subtitle; // dài quá bề ngang bị "…"
            SubtitleText.Visibility = string.IsNullOrEmpty(subtitle) && !_subtitleEditable ? Visibility.Collapsed : Visibility.Visible;
            PublishContext();
            try
            {
                IconPath.Data = string.IsNullOrEmpty(iconData) ? null : Geometry.Parse(iconData);
            }
            catch (FormatException)
            {
                IconPath.Data = null;
            }

            IconChip.Visibility = IconPath.Data == null ? Visibility.Collapsed : Visibility.Visible; // không icon → không để ô cam trống
        }

        public void SetBody(object? content)
        {
            Body.Content = content;

            // Nút đầu bảng khai trong thân panel (PanelHeader.Actions) → lên cạnh ×, cùng DataContext với thân panel.
            // Khai ở thân UserControl hoặc ở phần tử gốc bên trong nó (Grid / StackPanel).
            // Thân ghép nhiều khối (StackPanel chứa vài UserControl — vd. panel cửa lúc đặt, 22/12) → lấy nút của khối con đầu tiên có khai.
            FrameworkElement? owner = content as FrameworkElement;
            FrameworkElement? actions = ActionsOf(owner);
            if (actions is null && content is System.Windows.Controls.Panel panel)
            {
                foreach (object child in panel.Children)
                {
                    if (child is FrameworkElement part && ActionsOf(part) is FrameworkElement found)
                    {
                        owner = part;
                        actions = found;
                        break;
                    }
                }
            }

            if (owner != null && actions != null)
            {
                actions.SetBinding(DataContextProperty, new System.Windows.Data.Binding(nameof(DataContext)) { Source = owner });
                HeaderActions.Content = actions;
            }
        }

        private static FrameworkElement? ActionsOf(FrameworkElement? root) =>
            root is null
                ? null
                : PanelHeader.GetActions(root) ?? ((root as System.Windows.Controls.ContentControl)?.Content is DependencyObject inner ? PanelHeader.GetActions(inner) : null);

        /// <summary>Nút riêng của bảng trên dòng tên, cạnh nút đóng (vd. ⚙ mở phần chỉnh chuyên sâu); null = không có.</summary>
        public void SetHeaderActions(object? content) => HeaderActions.Content = content;

        /// <summary>Host báo vùng chọn vừa đổi → mọi mini panel đang hiện cập nhật hàng chip + dòng ngữ cảnh palette.</summary>
        public static void SetSelectionMix(SelectionMixResult? mix)
        {
            CurrentMix = mix;
            MixChanged?.Invoke(null, EventArgs.Empty);
        }

        private void RefreshChips()
        {
            Chips.Children.Clear();
            SelectionMixResult? mix = CurrentMix;
            if (mix is null || !mix.IsMixed || FilterRequested is null)
            {
                ChipBar.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (KindCount kind in mix.Kinds)
            {
                Chips.Children.Add(MakeChip(kind, string.Equals(kind.Name, TitleText.Text, StringComparison.OrdinalIgnoreCase)));
            }

            ChipBar.Visibility = Visibility.Visible;
        }

        // Kiểu C (demo duyệt 15/12): viên bo tròn "Tường 3"; loại của bảng đang hiện = cam đặc.
        private static Button MakeChip(KindCount kind, bool current)
        {
            var chip = new Button
            {
                Content = kind.Name + " " + kind.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Tag = current,
                ToolTip = "Chỉ giữ " + kind.Text,
                Margin = new Thickness(0, 0, 6, 4),
            };
            chip.SetResourceReference(StyleProperty, "Tpa.FilterChip");
            string type = kind.DataType;
            chip.Click += (sender, args) =>
            {
                FilterRequested?.Invoke(type);
                FocusDrawing();
            };
            return chip;
        }

        /// <summary>Dòng ngữ cảnh dưới tên tab palette = tiêu đề mini panel (hoặc "5 tường · 2 cửa" khi chọn nhiều loại).</summary>
        private void PublishContext()
        {
            if (!IsVisible)
            {
                ShellContext.Clear(this);
                return;
            }

            SelectionMixResult? mix = CurrentMix;
            string text = mix != null && mix.IsMixed
                ? mix.Summary
                : string.IsNullOrWhiteSpace(SubtitleText.Text) ? TitleText.Text : TitleText.Text + " · " + SubtitleText.Text;
            ShellContext.Set(this, text);
        }

        /// <summary>Dòng phím tắt: mỗi mục (phím, việc) — phím rỗng = chỉ chữ.</summary>
        public void SetHints(IEnumerable<(string Key, string Text)> hints)
        {
            Hints.Children.Clear();
            foreach ((string key, string text) in hints ?? Enumerable.Empty<(string Key, string Text)>())
            {
                var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 3) };
                if (!string.IsNullOrEmpty(key))
                {
                    var kbd = new Border { Child = new TextBlock { Text = key, FontFamily = new FontFamily("Consolas"), FontSize = 10.5 } };
                    kbd.SetResourceReference(StyleProperty, "Tpa.Kbd");
                    ((TextBlock)kbd.Child).SetResourceReference(TextBlock.ForegroundProperty, "Tpa.Text");
                    item.Children.Add(kbd);
                }

                var label = new TextBlock { Text = Sentence(text), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.TextMuted");
                item.Children.Add(label);
                Hints.Children.Add(item);
            }

            HintBar.Visibility = Hints.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>
        /// Hiện bảng (không lấy focus), chủ = cửa sổ AutoCAD. Đặt cạnh điểm màn hình (pixel) <paramref name="screenX"/>,
        /// <paramref name="screenY"/> — hoặc chỗ người dùng đã kéo tới lần trước.
        /// </summary>
        public void ShowNear(IntPtr owner, int screenX, int screenY)
        {
            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(this).Owner = owner;
            }

            AnyShown?.Invoke(this, EventArgs.Empty);
            if (IsVisible)
            {
                return; // đang hiện: KHÔNG dời (đổi ô / bấm nút trên bảng không làm bảng nhảy)
            }

            Show();
            UpdateLayout();
            ShellPreferences preferences = ShellPreferences.Current;
            Point? saved = preferences.PanelLeft.HasValue && preferences.PanelTop.HasValue
                ? new Point(preferences.PanelLeft.Value, preferences.PanelTop.Value)
                : _sessionPosition;
            if (saved.HasValue)
            {
                // Giữ trong màn hình (đổi màn hình / độ phân giải).
                Left = Math.Min(Math.Max(saved.Value.X, SystemParameters.VirtualScreenLeft),
                    SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - ActualWidth);
                Top = Math.Min(Math.Max(saved.Value.Y, SystemParameters.VirtualScreenTop),
                    SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - ActualHeight);
                return;
            }

            Matrix fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            Point at = fromDevice.Transform(new Point(screenX, screenY));
            Rect area = SystemParameters.WorkArea;
            double left = at.X + 18;
            double top = at.Y + 18;
            if (left + ActualWidth > area.Right)
            {
                left = at.X - ActualWidth - 18;
            }

            if (top + ActualHeight > area.Bottom)
            {
                top = area.Bottom - ActualHeight;
            }

            Left = Math.Max(area.Left, left);
            Top = Math.Max(area.Top, top);
            _sessionPosition = new Point(Left, Top);
        }

        /// <summary>Viết hoa chữ cái đầu (chữ nhắc trên giao diện viết như câu: "Bỏ chọn", không "bỏ chọn" — góp ý 27/10).</summary>
        public static string Sentence(string? text)
        {
            string t = (text ?? string.Empty).Trim();
            return t.Length == 0 ? t : char.ToUpper(t[0], System.Globalization.CultureInfo.CurrentCulture) + t.Substring(1);
        }

        /// <summary>Vị trí con trỏ chuột (pixel màn hình).</summary>
        public static (int X, int Y) CursorPosition() => TPArch.Core.Diagnostics.VirtualMouse.At ?? (GetCursorPos(out NativePoint p) ? (p.X, p.Y) : (200, 200));

        public static void FocusDrawing()
        {
            try
            {
                ReturnFocus?.Invoke();
            }
            catch (Exception)
            {
                // Không trả được focus: người dùng bấm vào bản vẽ là xong.
            }
        }

        private void OnHeaderDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed)
            {
                return;
            }

            try
            {
                DragMove();
                _sessionPosition = new Point(Left, Top);
                ShellPreferences.Current.PanelLeft = Left;
                ShellPreferences.Current.PanelTop = Top;
                ShellPreferences.Current.Save();
            }
            catch (InvalidOperationException)
            {
                // DragMove chỉ chạy khi nút trái đang giữ.
            }

            FocusDrawing();
        }

        private void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (SubtitleBox.Visibility == Visibility.Visible)
                {
                    EndSubtitleEdit(commit: false); // Esc khi đang gõ tên = thôi gõ, bảng vẫn mở
                    FocusDrawing();
                    return;
                }

                if (EscapePressed?.Invoke() == true)
                {
                    FocusDrawing(); // Esc khi đang gõ số = thôi gõ, bảng vẫn mở
                    return;
                }

                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Dòng phụ sửa được (vd. mã cửa — người dùng 09/12 "chọn vào mã cửa góc trên bên phải có thể tự do đổi tên"): bấm chữ → ô gõ; Enter / rời ô → <see cref="SubtitleEdited"/>
        /// (chữ mới đã bỏ khoảng trắng, khác chữ cũ, không rỗng), Esc → thôi. Mặc định tắt.
        /// </summary>
        public bool SubtitleEditable
        {
            get => _subtitleEditable;
            set
            {
                _subtitleEditable = value;
                SubtitleText.Cursor = value ? Cursors.IBeam : null;
                SubtitleText.ToolTip = value ? "Bấm để đổi tên" : string.IsNullOrEmpty(SubtitleText.Text) ? null : SubtitleText.Text;
                if (!value)
                {
                    EndSubtitleEdit(commit: false);
                }
            }
        }

        private bool _subtitleEditable;

        /// <summary>Người dùng vừa đổi chữ dòng phụ (<see cref="SubtitleEditable"/>) — chữ mới.</summary>
        public event EventHandler<string>? SubtitleEdited;

        private void OnSubtitleDown(object sender, MouseButtonEventArgs e)
        {
            if (!_subtitleEditable)
            {
                return; // bấm chữ thường = kéo bảng như đầu bảng
            }

            e.Handled = true; // không kéo bảng
            SubtitleBox.Text = SubtitleText.Text;
            SubtitleText.Visibility = Visibility.Hidden;
            SubtitleBox.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Activate(); // bảng hiện không lấy focus — gõ chữ cần focus bàn phím
                SubtitleBox.Focus();
                Keyboard.Focus(SubtitleBox);
                SubtitleBox.SelectAll();
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void OnSubtitleKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                EndSubtitleEdit(commit: true);
                FocusDrawing();
            }
        }

        private void OnSubtitleLostFocus(object sender, KeyboardFocusChangedEventArgs e) => EndSubtitleEdit(commit: true);

        private void EndSubtitleEdit(bool commit)
        {
            if (SubtitleBox.Visibility != Visibility.Visible)
            {
                return;
            }

            string text = (SubtitleBox.Text ?? string.Empty).Trim();
            SubtitleBox.Visibility = Visibility.Collapsed;
            SubtitleText.Visibility = Visibility.Visible;
            if (commit && text.Length > 0 && text != SubtitleText.Text)
            {
                SubtitleText.Text = text; // hiện ngay; module nạp lại mã thật sau khi áp
                PublishContext();
                SubtitleEdited?.Invoke(this, text);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);
    }
}
