using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Diagnostics;
using TPArch.UI.Shell;

namespace TPArch.Robot.Probe
{
    /// <summary>
    /// Chuột + phím ẢO (ADR-0034, chế độ mặc định): tin nhắn chuột / phím gửi thẳng vào khung bản vẽ của AutoCAD thử, nút / ô trên bảng WPF gọi trực tiếp. Con trỏ, bàn phím, cửa sổ đang dùng
    /// của người dùng giữ nguyên. Chạy trên luồng giao diện AutoCAD.
    /// </summary>
    internal static class VirtualHands
    {
        private static readonly List<UIElement> Hovered = new List<UIElement>();
        private static readonly List<(int Message, IntPtr W, IntPtr L, int[] Held, int Sent)> Ours = new List<(int, IntPtr, IntPtr, int[], int)>();
        private static readonly HashSet<int> Held = new HashSet<int>(); // Ctrl, Shift, Alt kịch bản đang giữ
        private static Rect _home = new Rect(SystemParameters.PrimaryScreenWidth / 2, 0, SystemParameters.PrimaryScreenWidth / 2, SystemParameters.PrimaryScreenHeight); // chỗ người dùng nhường
        private static bool _down;
        private static bool _overPanel;
        private static int _dropped;
        private static bool _watching;

        /// <summary>Tay run: cứ Enter là chuột nhích một điểm ảnh, đúng lúc số vừa gõ còn đang trên đường tới lệnh (bước <c>rung</c> của kịch bản).</summary>
        public static bool Shaky { get; set; }

        /// <summary>Số lần AutoCAD thấy chuột ảo đi trong khung nhìn (0 = nó đang bỏ qua chuột ảo).</summary>
        public static int Seen { get; private set; }

        /// <summary>Trạng thái để dò lỗi robot: cửa sổ khung nhìn, tin nhắn chưa tới nơi, tin nhắn thật đã bỏ.</summary>
        public static string State()
        {
            var name = new StringBuilder(80);
            IntPtr view = View();
            GetClassName(view, name, name.Capacity);
            GetClientRect(view, out NativeRect r);
            string keys = string.Join(" < ", Parents(Keyboard.FocusedElement as DependencyObject).Take(12).Select(p => p.GetType().Assembly.GetName().Name + ":" + p.GetType().Name));
            return $"khung nhìn {view} {name} {r.Right}x{r.Bottom} · chờ {Ours.Count} · bỏ {_dropped} · ở trước {GetForegroundWindow() == Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle} · con trỏ {VirtualMouse.At} · bàn phím ở {(keys.Length > 0 ? keys : "bản vẽ")} · Win32 {FocusName()}";
        }

        private static string FocusName()
        {
            IntPtr focus = GetFocus();
            var name = new StringBuilder(80);
            GetClassName(focus, name, name.Capacity);
            return $"{focus} {name}";
        }

        private static IEnumerable<DependencyObject> Parents(DependencyObject? at)
        {
            for (; at != null; at = (at is Visual ? VisualTreeHelper.GetParent(at) : null) ?? LogicalTreeHelper.GetParent(at))
            {
                yield return at;
            }
        }

        /// <summary>Ô gõ chữ của bảng TP-Arch đang giữ bàn phím. Dòng lệnh của AutoCAD cũng có thể là ô WPF: gõ ở đó phải đi như gõ trên bản vẽ (Ctrl+Z là lùi bản vẽ).</summary>
        private static UIElement? ToolBox() => Keyboard.FocusedElement is UIElement box && (box is TextBoxBase || box is ComboBox)
            && !Parents(box).Any(p => p.GetType().Assembly.GetName().Name is string of && (of.StartsWith("Ac", StringComparison.Ordinal) || of.StartsWith("Ad", StringComparison.Ordinal) || of.StartsWith("Autodesk", StringComparison.Ordinal))) ? box : null;

        /// <summary>Bàn phím đang ở một ô gõ chữ của tool.</summary>
        public static bool Typing => ToolBox() != null;

        public static void Start()
        {
            VirtualMouse.Nudge = () =>
            {
                if (VirtualMouse.At is (int x, int y))
                {
                    Move(x + 1, y); // tin nhắn khác toạ độ cũ → AutoCAD gọi lại jig
                }
            };
            // Con trỏ / bàn phím thật lướt qua cửa sổ thử không được làm hỏng lượt thử: chỉ nhận tin nhắn do đầu dò gửi.
            Autodesk.AutoCAD.ApplicationServices.Application.PreTranslateMessage += (s, e) =>
            {
                int message = e.Message.message;
                if (message is < 0x0100 or > 0x020E and not 0x02A1 and not 0x02A3 or > 0x0109 and < 0x0200)
                {
                    return;
                }

                if (Shaky && message is 0x0100 or 0x0102 && e.Message.wParam == (IntPtr)0x0D && VirtualMouse.At is (int sx, int sy))
                {
                    Move(sx + (message == 0x0100 ? 1 : -1), sy);
                }

                int at = Ours.FindIndex(o => o.Message == message && o.W == e.Message.wParam && o.L == e.Message.lParam);
                if (at >= 0)
                {
                    SettleModifiers(Ours[at].Held); // đúng lúc AutoCAD nhận phím, không phải lúc gửi: chuột thật vừa lướt qua cửa sổ thử là Windows chép Ctrl, Shift, Caps Lock người dùng đang bấm vào luồng này
                    Ours.RemoveAt(at);
                    Ours.RemoveRange(0, Ours.Take(at).TakeWhile(o => unchecked(Environment.TickCount - o.Sent) > 10000).Count()); // gửi lâu rồi mà không tới: vòng chờ khác đã lấy mất
                }
                else if (message != 0x0102) // WM_CHAR sinh ra từ phím của mình
                {
                    _dropped++;
                    e.Handled = true;
                }
            };
            KeepPanelHome();

            // Bảng lớn của tool mở giữa AutoCAD, rộng hơn chỗ được nhường thì tràn sang chỗ người dùng → đẩy mép trái, mép trên về trong.
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) =>
                ((Window)s).Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (!(s is Window { WindowState: WindowState.Normal, IsVisible: true } window))
                    {
                        return;
                    }

                    if (window.Left < _home.Left)
                    {
                        window.Left = _home.Left;
                    }

                    if (window.Top < _home.Top)
                    {
                        window.Top = _home.Top;
                    }
                }))));
        }

        /// <summary>Cửa sổ AutoCAD thử vừa đứng vào chỗ người dùng nhường: từ giờ mọi bảng của tool nằm trong đó.</summary>
        public static void Settle()
        {
            if (GetWindowRect(Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle, out NativeRect r) && r.Right - r.Left > 300 && r.Bottom - r.Top > 300)
            {
                double unit = SystemParameters.PrimaryScreenWidth / GetSystemMetrics(0); // điểm ảnh → đơn vị WPF
                _home = new Rect(r.Left * unit, r.Top * unit, (r.Right - r.Left) * unit, (r.Bottom - r.Top) * unit);
                KeepPanelHome();
            }
        }

        private static void KeepPanelHome()
        {
            ShellPreferences.Current.PanelLeft = _home.Left + (_home.Width / 2);
            ShellPreferences.Current.PanelTop = _home.Top + Math.Min(290, _home.Height * 0.3);
        }

        public static void Move(int x, int y)
        {
            if (!_watching && Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument is Document doc)
            {
                _watching = true;
                doc.Editor.PointMonitor += (s, e) => Seen++;
            }

            if (_overPanel)
            {
                _overPanel = false;
                Hover(null); // rê ra bản vẽ = rời bảng
            }

            VirtualMouse.At = (x, y);
            Mouse(0x0200, _down ? 1 : 0);
        }

        public static void Button(bool down)
        {
            _down = down;
            Mouse(down ? 0x0201 : 0x0202, down ? 1 : 0);
        }

        /// <summary>Phím xuống / lên. Ctrl, Shift, Alt = đổi trạng thái phím của riêng luồng này.</summary>
        public static void Key(int code, bool down)
        {
            if (code is 0x10 or 0x11 or 0x12)
            {
                if (down)
                {
                    Held.Add(code);
                }
                else
                {
                    Held.Remove(code);
                }

                SettleModifiers(Held);
                return;
            }

            if (ToolBox() is UIElement focused)
            {
                if (down)
                {
                    Raise(focused, KeyInterop.KeyFromVirtualKey(code));
                }

                return;
            }

            SettleModifiers(Held);
            uint scan = MapVirtualKey((uint)code, 0);
            Post(View(), down ? 0x0100 : 0x0101, (IntPtr)code, (IntPtr)(int)(1 | (scan << 16) | (down ? 0u : 0xC0000000u)));
        }

        /// <summary>Ctrl, Shift, Alt đúng như kịch bản đang giữ. Người dùng giữ Shift ở ứng dụng khác lúc AutoCAD thử đổi trạng thái cửa sổ thì Windows để lại phím đó ở luồng này: gõ 0,300 thành )<#)).</summary>
        private static void SettleModifiers(ICollection<int> held)
        {
            var state = new byte[256];
            GetKeyboardState(state);
            foreach ((int code, int left, int right) in new[] { (0x10, 0xA0, 0xA1), (0x11, 0xA2, 0xA3), (0x12, 0xA4, 0xA5) })
            {
                state[code] = state[left] = (byte)(held.Contains(code) ? 0x80 : 0);
                state[right] = 0;
            }

            state[0x14] = 0; // Caps Lock: chữ gõ ảo ra đúng như kịch bản viết
            SetKeyboardState(state);
        }

        public static void Type(string text)
        {
            if (ToolBox() is TextBox box)
            {
                box.SelectedText = text;
                box.CaretIndex = box.SelectionStart + box.SelectionLength;
                return;
            }

            bool chars = text.Any(c => VkKeyScan(c) is short s && (s == -1 || (s & 0xFF00) != 0)); // có chữ hoa / dấu: gửi cả chuỗi dạng chữ, trộn với phím thì sai thứ tự
            foreach (char c in text)
            {
                short scan = VkKeyScan(c);
                if (chars)
                {
                    Post(View(), 0x0102, (IntPtr)c, (IntPtr)1);
                }
                else
                {
                    Key(scan & 0xFF, true);
                    Key(scan & 0xFF, false);
                }
            }
        }

        public static void Click(FrameworkElement e)
        {
            if (!e.IsEnabled)
            {
                throw new InvalidOperationException("nút đang mờ");
            }

            e.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => // không chờ: nút có thể mở bảng giữa màn hình
            {
                if (e is ButtonBase)
                {
                    typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(e, null);
                }
                else if (e is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                }
                else if (e is TextBox box)
                {
                    box.Focus();
                    box.SelectAll();
                }
                else
                {
                    foreach (RoutedEvent step in new[] { System.Windows.Input.Mouse.PreviewMouseDownEvent, System.Windows.Input.Mouse.MouseDownEvent, System.Windows.Input.Mouse.PreviewMouseUpEvent, System.Windows.Input.Mouse.MouseUpEvent })
                    {
                        e.RaiseEvent(new MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = step });
                    }
                }
            }));
        }

        /// <summary>Rê chuột lên một nút / thẻ: báo thẳng cho WPF chuột đang ở trên nó (IsMouseOver bật → nút ẩn trong thẻ hiện ra, như chuột thật).</summary>
        public static void Hover(FrameworkElement? e)
        {
            MethodInfo? over = typeof(MouseDevice).GetMethod("ChangeMouseOver", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(IInputElement), typeof(int) }, null);
            if (over != null)
            {
                _overPanel = e != null;
                over.Invoke(System.Windows.Input.Mouse.PrimaryDevice, new object?[] { e, Environment.TickCount });
                return;
            }

            foreach (UIElement old in Hovered)
            {
                old.RaiseEvent(new MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent });
            }

            Hovered.Clear();
            for (DependencyObject? at = e; at != null; at = VisualTreeHelper.GetParent(at)) // bản .NET không có hàm trên: chỉ báo sự kiện
            {
                if (at is UIElement element)
                {
                    Hovered.Add(element);
                }
            }

            foreach (UIElement now in Enumerable.Reverse(Hovered))
            {
                now.RaiseEvent(new MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
            }
        }

        /// <summary>Gõ vào ô rồi Enter, trả bàn phím về bản vẽ.</summary>
        public static void Fill(FrameworkElement e, string text)
        {
            if (!(e is TextBox box) || !box.IsEnabled)
            {
                throw new InvalidOperationException("không phải ô gõ chữ đang bật");
            }

            box.Focus();
            box.Text = text;
            Raise(box, System.Windows.Input.Key.Enter);
            BindingOperations.GetBindingExpression(box, TextBox.TextProperty)?.UpdateSource();
            Keyboard.ClearFocus();
            SetFocus(View()); // bảng nhỏ còn giữ bàn phím thì khi nó đóng, khung nhìn bỏ qua cú bấm (người thật bấm vào bản vẽ là tự trả)
        }

        private static void Raise(UIElement e, Key key)
        {
            if (!(PresentationSource.FromVisual(e) is PresentationSource source))
            {
                return;
            }

            var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            e.RaiseEvent(args);
            if (!args.Handled)
            {
                e.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.KeyDownEvent });
            }
        }

        private static void Mouse(int message, int keys)
        {
            if (!(VirtualMouse.At is (int x, int y)))
            {
                return;
            }

            IntPtr view = View();
            var p = new NativePoint { X = x, Y = y };
            ScreenToClient(view, ref p);
            keys |= (Held.Contains(0x10) ? 4 : 0) | (Held.Contains(0x11) ? 8 : 0);
            Post(view, message, (IntPtr)keys, (IntPtr)((p.Y << 16) | (p.X & 0xFFFF)));
        }

        private static void Post(IntPtr window, int message, IntPtr w, IntPtr l)
        {
            if (Ours.Count > 200)
            {
                Ours.RemoveRange(0, 100);
            }

            Ours.Add((message, w, l, Held.ToArray(), Environment.TickCount));
            PostMessage(window, message, w, l);
        }

        /// <summary>Trả cửa sổ đang dùng về cho người dùng (gọi từ chính AutoCAD thử — tiến trình đang ở trước mới được phép).</summary>
        public static void GiveBack(long window) => SetForegroundWindow(window == 0 ? GetShellWindow() : (IntPtr)window);

        /// <summary>
        /// AutoCAD bỏ qua mọi chuột ảo khi nó chưa từng được đứng trước (Windows chỉ cho đứng trước khi người dùng đang ở cửa sổ đã mở ra nó). Báo cho nó một nhịp "được dùng" ngay trong tiến trình
        /// của nó: cửa sổ, bàn phím của người dùng không bị đụng.
        /// </summary>
        public static void Wake()
        {
            IntPtr main = Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle;
            SendMessage(main, 0x001C, (IntPtr)1, IntPtr.Zero); // WM_ACTIVATEAPP
            SendMessage(main, 0x0086, (IntPtr)1, IntPtr.Zero); // WM_NCACTIVATE
            SendMessage(main, 0x0006, (IntPtr)1, IntPtr.Zero); // WM_ACTIVATE
            SetFocus(View());
        }

        /// <summary>Cửa sổ khung nhìn (con trong cùng) giữa bản vẽ đang mở.</summary>
        public static IntPtr View()
        {
            IntPtr at = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument.Window.Handle;
            while (true)
            {
                GetClientRect(at, out NativeRect r);
                IntPtr child = ChildWindowFromPointEx(at, new NativePoint { X = r.Right / 2, Y = r.Bottom / 2 }, 1);
                if (child == IntPtr.Zero || child == at)
                {
                    ScreenPoints.ViewWindow = at;
                    return at;
                }

                at = child;
            }
        }

        [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left; public int Top; public int Right; public int Bottom; }

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr h);

        [DllImport("user32.dll")] private static extern IntPtr GetFocus();

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder text, int size);

        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr h, ref NativePoint p);

        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out NativeRect r);

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out NativeRect r);

        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")] private static extern IntPtr ChildWindowFromPointEx(IntPtr h, NativePoint p, uint flags);

        [DllImport("user32.dll")] private static extern bool GetKeyboardState(byte[] state);

        [DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] state);

        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern short VkKeyScan(char c);
    }
}
