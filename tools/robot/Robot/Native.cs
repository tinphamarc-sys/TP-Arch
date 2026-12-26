using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TPArch.Robot
{
    /// <summary>Người dùng vừa chạm máy, hoặc cửa sổ khác lên trước: dừng ngay, không gửi thêm phím / chuột nào.</summary>
    internal sealed class HandsOffException : Exception
    {
        public HandsOffException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// Chuột + phím thật, có chốt an toàn: trước MỖI thao tác phải chắc (1) người dùng không chạm máy từ thao tác trước, (2) cửa sổ đang nhận phím / nằm dưới con trỏ là của AutoCAD THỬ.
    /// </summary>
    internal class Hands
    {
        private readonly uint _pid;
        private readonly HashSet<ushort> _held = new HashSet<ushort>();
        private bool _pressed;
        private uint _own;

        public Hands(int pid)
        {
            _pid = (uint)pid;
            _own = LastInput();
        }

        public static double IdleSeconds() => Math.Max(0, unchecked(Environment.TickCount - (int)LastInput())) / 1000.0; // có dấu: giờ của phím vừa bấm có thể đi trước TickCount vài ms

        /// <summary>Màn hình đang khóa / đăng xuất: không gửi được chuột phím.</summary>
        public static bool Locked()
        {
            IntPtr desktop = OpenInputDesktop(0, false, 0x0001);
            if (desktop == IntPtr.Zero)
            {
                return true;
            }

            var name = new StringBuilder(64);
            GetUserObjectInformation(desktop, 2, name, name.Capacity, out _);
            CloseDesktop(desktop);
            return !name.ToString().Equals("Default", StringComparison.OrdinalIgnoreCase);
        }

        public static void KeepAwake(bool on) => SetThreadExecutionState(on ? 0x80000003 : 0x80000000);

        /// <summary>Gọi trước mỗi bước kịch bản; trả về lời ghi vào kết quả (rỗng = không có gì).</summary>
        public virtual string BeforeStep() => string.Empty;

        /// <summary>Con trỏ đang ở đâu (vòng tròn hồng trong ảnh).</summary>
        protected virtual (int X, int Y) Cursor
        {
            get
            {
                GetCursorPos(out POINT at);
                return (at.X, at.Y);
            }
        }

        public virtual void Show(IntPtr window)
        {
            ShowWindow(window, 3);
            SetForegroundWindow(window);
        }

        public static void Minimize(IntPtr window) => ShowWindow(window, 7); // không giành cửa sổ đang dùng

        /// <summary>
        /// Lần trước AutoCAD bị tắt ngang khi đang mở một tệp bản vẽ: lần này nó hiện hộp "Drawing Recovery" rồi đứng chờ, không nạp gì thêm. Bấm nút duy nhất của hộp (Close); true = có hộp đó.
        /// </summary>
        public static bool CloseRecovery(int pid)
        {
            bool found = false;
            EnumWindows((h, _) =>
            {
                if (IsWindowVisible(h) && Owner(h) == (uint)pid && Read(h, GetClassName) == "#32770" && Read(h, GetWindowText) == "Drawing Recovery")
                {
                    found = true;
                    IntPtr button = IntPtr.Zero;
                    EnumChildWindows(h, (c, _) =>
                    {
                        button = IsWindowVisible(c) && Read(c, GetClassName) == "Button" ? c : IntPtr.Zero;
                        return button == IntPtr.Zero;
                    }, IntPtr.Zero);
                    PostMessage(button == IntPtr.Zero ? h : button, button == IntPtr.Zero ? 0x0010u : 0x00F5u, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE | BM_CLICK
                }

                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static string Read(IntPtr window, Func<IntPtr, StringBuilder, int, int> what)
        {
            var text = new StringBuilder(128);
            what(window, text, text.Capacity);
            return text.ToString();
        }

        /// <summary>
        /// Đặt cửa sổ vào chỗ người dùng nhường (<see cref="Area"/>), không giành cửa sổ người dùng đang dùng. Chỗ được chỉ định thì đưa lên trên các cửa sổ khác ở đó để người dùng xem được.
        /// </summary>
        protected static void Put(IntPtr window, string place)
        {
            Rectangle at = Area(place);
            ShowWindow(window, 4); // hiện, không kích hoạt
            if (place.Length == 0)
            {
                SetWindowPos(window, IntPtr.Zero, at.Left, at.Top, at.Width, at.Height, 0x0010 | 0x0004);
                return;
            }

            foreach (int layer in new[] { -1, -2 }) // ghim lên trên cùng rồi thôi ghim: nổi lên mà không kích hoạt
            {
                SetWindowPos(window, new IntPtr(layer), at.Left, at.Top, at.Width, at.Height, 0x0010);
            }
        }

        /// <summary>Chỗ đặt: <c>phai</c> (mặc định), <c>trai</c>, <c>tren</c>, <c>duoi</c> = nửa màn hình chính; <c>x,y,rộng,cao</c> = đúng khung đó, màn hình nào cũng được.</summary>
        private static Rectangle Area(string place)
        {
            Rectangle work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
            int w = work.Width / 2, h = work.Height / 2;
            switch (place)
            {
                case "":
                case "phai":
                    return new Rectangle(work.Left + w, work.Top, w, work.Height);
                case "trai":
                    return new Rectangle(work.Left, work.Top, w, work.Height);
                case "tren":
                    return new Rectangle(work.Left, work.Top, work.Width, h);
                case "duoi":
                    return new Rectangle(work.Left, work.Top + h, work.Width, h);
                default:
                    int[] box = place.Split(',').Select(t => int.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    return new Rectangle(box[0], box[1], box[2], box[3]);
            }
        }

        /// <summary>Đưa AutoCAD thử lên trước.</summary>
        public virtual void Focus(IntPtr window)
        {
            Untouched();
            if (Owner(GetForegroundWindow()) == _pid)
            {
                return;
            }

            SetForegroundWindow(window);
            Thread.Sleep(300);
            if (Owner(GetForegroundWindow()) != _pid)
            {
                throw new InvalidOperationException("Windows không cho đưa AutoCAD thử lên trước");
            }
        }

        public virtual void Move(int x, int y)
        {
            Untouched();
            GetCursorPos(out POINT from);
            int steps = Math.Max(3, Math.Min(12, (Math.Abs(x - from.X) + Math.Abs(y - from.Y)) / 60));
            for (int i = 1; i <= steps; i++)
            {
                int px = from.X + (x - from.X) * i / steps, py = from.Y + (y - from.Y) * i / steps;
                Send(Mouse(px, py, 0x8001 | 0x4000));
                Thread.Sleep(12);
                GetCursorPos(out POINT now);
                if (Math.Abs(now.X - px) > 3 || Math.Abs(now.Y - py) > 3)
                {
                    throw new HandsOffException("có người rê chuột");
                }
            }

            Thread.Sleep(60);
        }

        public virtual void Button(bool down)
        {
            Untouched();
            GetCursorPos(out POINT at);
            uint owner = Owner(WindowFromPoint(at));
            if (down && owner != _pid)
            {
                throw new HandsOffException("dưới con trỏ không phải AutoCAD thử");
            }

            _pressed = down;
            Send(Mouse(at.X, at.Y, down ? 0x0002u : 0x0004u));
            Thread.Sleep(60);
        }

        /// <summary>Một phím, có thể kèm CTRL+ / SHIFT+ / ALT+.</summary>
        public virtual void Press(string name)
        {
            Front();
            string[] parts = name.ToUpperInvariant().Split('+');
            ushort[] codes = parts.Select(Code).ToArray();
            foreach (ushort code in codes)
            {
                _held.Add(code);
                Send(Key(code, false));
                Thread.Sleep(20);
            }

            foreach (ushort code in Enumerable.Reverse(codes))
            {
                Send(Key(code, true));
                _held.Remove(code);
                Thread.Sleep(20);
            }

            Thread.Sleep(80);
        }

        public virtual void Hold(string name, bool down)
        {
            Front();
            ushort code = Code(name.ToUpperInvariant());
            _ = down ? _held.Add(code) : _held.Remove(code);
            Send(Key(code, !down));
            Thread.Sleep(40);
        }

        /// <summary>Gõ chữ bằng phím thật (VK) — bộ bắt phím một chạm của tool nhận được.</summary>
        public virtual void Type(string text)
        {
            foreach (char c in text)
            {
                Front();
                short scan = VkKeyScan(c);
                if (scan == -1)
                {
                    Send(Unicode(c, false), Unicode(c, true));
                }
                else
                {
                    bool shift = (scan & 0x100) != 0;
                    ushort code = (ushort)(scan & 0xFF);
                    if (shift)
                    {
                        Send(Key(0x10, false), Key(code, false), Key(code, true), Key(0x10, true));
                    }
                    else
                    {
                        Send(Key(code, false), Key(code, true));
                    }
                }

                Thread.Sleep(35);
            }
        }

        /// <summary>Nhả đúng những phím / nút robot còn giữ — không đụng phím người dùng đang giữ.</summary>
        public virtual void Release()
        {
            INPUT[] ups = _held.Select(k => Key(k, true)).Concat(_pressed ? new[] { new INPUT { type = 0, mi = new MOUSEINPUT { dwFlags = 0x0004 } } } : Array.Empty<INPUT>()).ToArray();
            if (ups.Length > 0)
            {
                SendInput((uint)ups.Length, ups, Marshal.SizeOf<INPUT>());
            }

            _held.Clear();
            _pressed = false;
        }

        /// <summary>Giữa nút / ô (một dòng của câu hỏi "ui"); <paramref name="along"/> = tỷ lệ theo chiều ngang.</summary>
        public static (int X, int Y) Middle(string[] row, double along = 0.5)
        {
            double[] r = row.Skip(3).Take(4).Select(t => double.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            return ((int)Math.Round(r[0] + (r[2] - r[0]) * along), (int)Math.Round((r[1] + r[3]) / 2));
        }

        public virtual void ClickControl(string[] row)
        {
            HoverControl(row);
            Button(true);
            Button(false);
        }

        public virtual void HoverControl(string[] row)
        {
            (int x, int y) = Middle(row);
            Move(x, y);
        }

        public virtual void FillControl(string[] row, string text)
        {
            ClickControl(row);
            Press("CTRL+A");
            Type(text);
            Press("ENTER");
        }

        /// <summary>Ảnh ghép CHỈ các cửa sổ của AutoCAD thử (PrintWindow) — không chụp thứ khác trên màn hình.</summary>
        public void Capture(string path)
        {
            var windows = new List<IntPtr>();
            EnumWindows((h, _) =>
            {
                if (IsWindowVisible(h) && Owner(h) == _pid && !IsIconic(h))
                {
                    windows.Add(h);
                }

                return true;
            }, IntPtr.Zero);
            Rectangle screen = Rectangle.Empty;
            foreach (IntPtr h in windows)
            {
                GetWindowRect(h, out RECT r);
                Rectangle one = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                screen = screen.IsEmpty ? one : one.Width > 1 && one.Height > 1 ? Rectangle.Union(screen, one) : screen;
            }

            screen.Intersect(System.Windows.Forms.SystemInformation.VirtualScreen);
            if (screen.Width < 1 || screen.Height < 1)
            {
                throw new InvalidOperationException("AutoCAD thử không có cửa sổ nào đang hiện");
            }

            using var canvas = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.DimGray);
                foreach (IntPtr h in Enumerable.Reverse(windows)) // EnumWindows đi từ trên xuống
                {
                    GetWindowRect(h, out RECT r);
                    int w = r.Right - r.Left, t = r.Bottom - r.Top;
                    if (w < 2 || t < 2)
                    {
                        continue;
                    }

                    using var one = new Bitmap(w, t, PixelFormat.Format32bppArgb);
                    using (Graphics own = Graphics.FromImage(one))
                    {
                        IntPtr dc = own.GetHdc();
                        PrintWindow(h, dc, 2);
                        own.ReleaseHdc(dc);
                    }

                    g.DrawImageUnscaled(one, r.Left - screen.Left, r.Top - screen.Top);
                }

                (int cx, int cy) = Cursor;
                g.DrawEllipse(new Pen(Color.Magenta, 2), cx - screen.Left - 9, cy - screen.Top - 9, 18, 18); // chỗ con trỏ
            }

            canvas.Save(path, ImageFormat.Png);
        }

        private void Front()
        {
            Untouched();
            if (Owner(GetForegroundWindow()) != _pid)
            {
                throw new HandsOffException("cửa sổ khác đang ở trước AutoCAD thử");
            }
        }

        private void Untouched()
        {
            if (unchecked((int)(LastInput() - _own)) > 40)
            {
                throw new HandsOffException("có người chạm chuột / phím");
            }
        }

        private void Send(params INPUT[] inputs)
        {
            if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) != inputs.Length)
            {
                throw new HandsOffException("Windows không cho gửi chuột / phím (màn hình khóa?)");
            }

            Thread.Sleep(2);
            _own = Math.Max(LastInput(), (uint)Environment.TickCount);
        }

        protected static ushort Code(string name) => name switch
        {
            "ENTER" => 0x0D, "ESC" => 0x1B, "SPACE" => 0x20, "TAB" => 0x09, "CTRL" => 0x11, "SHIFT" => 0x10, "ALT" => 0x12, "DEL" => 0x2E, "BACK" => 0x08, "HOME" => 0x24, "END" => 0x23,
            _ when name.Length == 1 => (ushort)(VkKeyScan(char.ToLowerInvariant(name[0])) & 0xFF),
            _ when name[0] == 'F' && int.TryParse(name.Substring(1), out int n) => (ushort)(0x6F + n),
            _ => throw new ArgumentException("phím lạ: " + name),
        };

        private static INPUT Key(ushort code, bool up) => new INPUT { type = 1, ki = new KEYBDINPUT { wVk = code, wScan = (ushort)MapVirtualKey(code, 0), dwFlags = up ? 2u : 0u } };

        private static INPUT Unicode(char c, bool up) => new INPUT { type = 1, ki = new KEYBDINPUT { wScan = c, dwFlags = up ? 6u : 4u } };

        private static INPUT Mouse(int x, int y, uint flags)
        {
            Rectangle all = System.Windows.Forms.SystemInformation.VirtualScreen;
            return new INPUT
            {
                type = 0,
                mi = new MOUSEINPUT
                {
                    dx = (int)Math.Round((x - all.Left) * 65535.0 / Math.Max(1, all.Width - 1)),
                    dy = (int)Math.Round((y - all.Top) * 65535.0 / Math.Max(1, all.Height - 1)),
                    dwFlags = flags,
                },
            };
        }

        private static uint LastInput()
        {
            var info = new LASTINPUTINFO { cbSize = 8 };
            GetLastInputInfo(ref info);
            return info.dwTime;
        }

        protected bool InFront(out IntPtr window)
        {
            window = GetForegroundWindow();
            return Owner(window) == _pid;
        }

        private static uint Owner(IntPtr window)
        {
            GetWindowThreadProcessId(window, out uint pid);
            return pid;
        }

        private delegate bool EnumProc(IntPtr h, IntPtr l);

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Explicit, Size = 40)] private struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public MOUSEINPUT mi; [FieldOffset(8)] public KEYBDINPUT ki; }

        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint n, INPUT[] inputs, int size);

        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);

        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT p);

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);

        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint flags);

        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);

        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr l);

        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr l);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder text, int length);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int length);

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint message, IntPtr w, IntPtr l);

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);

        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);

        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern short VkKeyScan(char c);

        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

        [DllImport("user32.dll")] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);

        [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr h);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetUserObjectInformation(IntPtr h, int index, StringBuilder text, int length, out int needed);

        [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint state);
    }
}
