using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TPArch.UI.QuickPanel;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Menu chuột phải CÓ Ô GÕ SỐ / CHỮ (người dùng 17/12 lượt 7: "nhập trực tiếp trong bảng luôn"). <see cref="ContextMenu"/> / Popup của WPF không nhận phím trong AutoCAD
    /// (phím đi về dòng lệnh — <c>docs/api-cheatsheet/pitfalls.md</c>); menu này là CỬA SỔ riêng tự <see cref="Window.Activate"/> như ô đổi tên của mini panel, nên ô gõ nhận phím.
    /// Trông như <c>Tpa.ContextMenu</c> (dòng <c>Tpa.MenuRow</c>, ô <c>Tpa.MenuField</c>).
    /// <list type="bullet">
    /// <item>Bấm ra ngoài / Esc = đóng; nút thường bấm xong đóng menu (lệnh của nút vẫn chạy);</item>
    /// <item>nút có <see cref="FrameworkElement.ContextMenu"/> = menu con: bấm → mở bên phải dòng, chọn một dòng → đóng cả menu;</item>
    /// <item>ô gõ: view tự ghi khi Enter / rời ô (WPF gửi LostKeyboardFocus cả khi cửa sổ mất focus vì bấm ra ngoài) — gọi <see cref="CloseOpen"/> sau Enter / Esc.</item>
    /// </list>
    /// </summary>
    public sealed class MenuWindow : Window
    {
        private static MenuWindow? _open;
        private bool _closing;

        private MenuWindow(ResourceDictionary resources, object item, DataTemplate template)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            Left = -10000;
            Top = -10000;
            Title = "TP-Arch";
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 11.5;
            Resources.MergedDictionaries.Add(resources);
            SetResourceReference(ForegroundProperty, "Tpa.Text");

            var panel = new Border
            {
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3),
                MinWidth = 230,
                SnapsToDevicePixels = true,
                CornerRadius = TryFindResource("Tpa.Radius.Md") is CornerRadius radius ? radius : new CornerRadius(6),
                Child = new ContentPresenter { Content = item, ContentTemplate = template },
            };
            panel.SetResourceReference(Border.BackgroundProperty, "Tpa.Overlay");
            panel.SetResourceReference(Border.BorderBrushProperty, "Tpa.Border");
            Content = panel;

            AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnRowClick));
            PreviewKeyDown += OnPreviewKey;
            Deactivated += (sender, args) => CloseMenu();
        }

        /// <summary>Menu đang mở (null = không có).</summary>
        public static MenuWindow? Open => _open;

        /// <summary>
        /// Mở menu tại con trỏ chuột, chủ = cửa sổ gốc chứa <paramref name="source"/> (AutoCAD hoặc palette nổi). <paramref name="item"/> + <paramref name="template"/> = nội dung;
        /// <paramref name="resources"/> = tài nguyên của view (style, converter, theme); <paramref name="tag"/> = Tag của cửa sổ (vd. ViewModel của tab cho lệnh chung — <c>{Binding Tag.X, RelativeSource={RelativeSource AncestorType=Window}}</c>). Menu cũ đang mở thì đóng trước.
        /// </summary>
        public static MenuWindow Show(FrameworkElement source, object item, DataTemplate template, ResourceDictionary resources, object? tag = null)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            CloseOpen(focusDrawing: false);
            var menu = new MenuWindow(resources, item, template);
            menu.Tag = tag;
            if (PresentationSource.FromVisual(source) is HwndSource host)
            {
                new WindowInteropHelper(menu).Owner = GetAncestor(host.Handle, GaRoot);
            }

            _open = menu;
            (int x, int y) = QuickPanelWindow.CursorPosition();
            menu.Show();
            menu.UpdateLayout();
            menu.PlaceAt(x, y);
            menu.Activate(); // menu hiện phải giữ focus bàn phím thì ô gõ mới nhận phím
            return menu;
        }

        /// <summary>Đóng menu đang mở (nếu có); <paramref name="focusDrawing"/> = trả phím về bản vẽ (sau Enter / Esc / bấm một dòng).</summary>
        public static void CloseOpen(bool focusDrawing)
        {
            _open?.CloseMenu();
            if (focusDrawing)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void CloseMenu()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            if (ReferenceEquals(_open, this))
            {
                _open = null;
            }

            // Đóng SAU sự kiện đang chạy (Deactivated / Click): lệnh của nút vừa bấm chạy xong trước, ô đang gõ ghi xong trước.
            Dispatcher.BeginInvoke(new Action(Close));
        }

        /// <summary>Đặt góc trên trái ở con trỏ như menu chuột phải; tràn mép màn hình (vùng làm việc của màn hình đó) thì lật sang trái / lên trên.</summary>
        private void PlaceAt(int screenX, int screenY)
        {
            Matrix fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            Point at = fromDevice.Transform(new Point(screenX, screenY));
            Rect area = WorkArea(screenX, screenY, fromDevice);
            double left = at.X + 1;
            double top = at.Y + 1;
            if (left + ActualWidth > area.Right)
            {
                left = at.X - ActualWidth - 1;
            }

            if (top + ActualHeight > area.Bottom)
            {
                top = Math.Max(area.Top, area.Bottom - ActualHeight);
            }

            Left = Math.Max(area.Left, left);
            Top = Math.Max(area.Top, top);
        }

        private void OnRowClick(object sender, RoutedEventArgs e)
        {
            if (!(e.OriginalSource is ButtonBase button))
            {
                return;
            }

            if (button.ContextMenu is ContextMenu submenu)
            {
                // Menu con: mở bên phải dòng; chọn một dòng → đóng cả menu (Click của MenuItem chạy trước lệnh của nó — đóng trễ một nhịp).
                submenu.PlacementTarget = button;
                submenu.Placement = PlacementMode.Right;
                submenu.HorizontalOffset = 2;
                submenu.RemoveHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnSubmenuClick));
                submenu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnSubmenuClick));
                submenu.IsOpen = true;
                return;
            }

            CloseOpen(focusDrawing: true);
        }

        private void OnSubmenuClick(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource is MenuItem item && !item.HasItems)
            {
                CloseOpen(focusDrawing: true);
            }
        }

        private void OnPreviewKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && !e.Handled)
            {
                e.Handled = true;
                CloseOpen(focusDrawing: true);
            }
        }

        private static Rect WorkArea(int screenX, int screenY, Matrix fromDevice)
        {
            IntPtr monitor = MonitorFromPoint(new NativePoint { X = screenX, Y = screenY }, MonitorDefaultToNearest);
            var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
            {
                return SystemParameters.WorkArea;
            }

            Point topLeft = fromDevice.Transform(new Point(info.Work.Left, info.Work.Top));
            Point bottomRight = fromDevice.Transform(new Point(info.Work.Right, info.Work.Bottom));
            return new Rect(topLeft, bottomRight);
        }

        private const uint GaRoot = 2;
        private const uint MonitorDefaultToNearest = 2;

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }
    }
}
