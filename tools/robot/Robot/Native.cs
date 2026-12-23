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
    internal sealed class Hands
    {
        private readonly uint _pid;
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

        public static void Place(IntPtr window, bool show)
        {
            ShowWindow(window, show ? 3 : 7); // phóng to / thu nhỏ không giành focus
            if (show)
            {
                SetForegroundWindow(window);
            }
        }

        /// <summary>Đưa AutoCAD thử lên trước (Windows chặn giành focus → bấm Alt rỗng một lần rồi gọi lại).</summary>
        public void Focus(IntPtr window)
        {
            Untouched();
            if (Owner(GetForegroundWindow()) == _pid)
            {
                return;
            }

            SetForegroundWindow(window);
            Thread.Sleep(150);
            if (Owner(GetForegroundWindow()) != _pid)
            {
                Send(Key(0x12, false), Key(0x12, true));
                SetForegroundWindow(window);
                Thread.Sleep(300);
            }
        }

        public void Move(int x, int y)
        {
            Untouched();
            GetCursorPos(out POINT from);
            int steps = Math.Max(3, Math.Min(12, (Math.Abs(x - from.X) + Math.Abs(y - from.Y)) / 60));
            for (int i = 1; i <= steps; i++)
            {
                int px = from.X + (x - from.X) * i / steps, py = from.Y + (y - from.Y) * i / steps;
                Send(Mouse(px, py, 0x8001 | 0x4000));
                Thread.Sleep(12);
            }

            Thread.Sleep(60);
        }

        public void Button(bool down)
        {
            Untouched();
            GetCursorPos(out POINT at);
            uint owner = Owner(WindowFromPoint(at));
            if (down && owner != _pid)
            {
                throw new HandsOffException("dưới con trỏ không phải AutoCAD thử");
            }

            Send(Mouse(at.X, at.Y, down ? 0x0002u : 0x0004u));
            Thread.Sleep(60);
        }

        /// <summary>Một phím, có thể kèm CTRL+ / SHIFT+ / ALT+.</summary>
        public void Press(string name)
        {
            Front();
            string[] parts = name.ToUpperInvariant().Split('+');
            ushort[] codes = parts.Select(Code).ToArray();
            foreach (ushort code in codes)
            {
                Send(Key(code, false));
                Thread.Sleep(20);
            }

            foreach (ushort code in Enumerable.Reverse(codes))
            {
                Send(Key(code, true));
                Thread.Sleep(20);
            }

            Thread.Sleep(80);
        }

        public void Hold(string name, bool down)
        {
            Front();
            Send(Key(Code(name.ToUpperInvariant()), !down));
            Thread.Sleep(40);
        }

        /// <summary>Gõ chữ bằng phím thật (VK) — bộ bắt phím một chạm của tool nhận được.</summary>
        public void Type(string text)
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

        /// <summary>Nhả mọi phím / nút có thể còn giữ.</summary>
        public static void Release()
        {
            SendInput(4, new[] { Key(0x10, true), Key(0x11, true), Key(0x12, true), new INPUT { type = 0, mi = new MOUSEINPUT { dwFlags = 0x0004 } } }, Marshal.SizeOf<INPUT>());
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
            Rectangle screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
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

                    g.DrawImageUnscaled(one, r.Left, r.Top);
                }

                GetCursorPos(out POINT at);
                g.DrawEllipse(new Pen(Color.Magenta, 2), at.X - 9, at.Y - 9, 18, 18); // chỗ con trỏ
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

        private static ushort Code(string name) => name switch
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

        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);

        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr l);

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
