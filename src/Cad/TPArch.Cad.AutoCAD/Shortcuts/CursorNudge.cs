using System;
using System.Runtime.InteropServices;

namespace TPArch.Cad.AutoCAD.Shortcuts
{
    /// <summary>
    /// Dịch con trỏ 1 điểm ảnh để AutoCAD gọi lại jig / bộ theo dõi con trỏ (vẽ lại hình xem trước) sau khi đổi thông số bằng phím / mini panel.
    /// Lỗi 29/10 ("nút trên bảng đã đổi mà hình lúc nhảy lúc không"): bản cũ dịch đi rồi trả lại ngay, và phím gọi hai lần liền → con trỏ về đúng chỗ cũ,
    /// Windows gộp tin nhắn chuột nên AutoCAD không thấy con trỏ đổi chỗ → không vẽ lại. Nay con trỏ ĐỨNG ở chỗ mới (lần sau dịch ngược lại, không trôi), và
    /// các lần gọi sát nhau (&lt; 40 ms) chỉ tính một. Dùng chung mọi module (tường, cửa, hốc, chỉ trần — 21/12).
    /// </summary>
    public static class CursorNudge
    {
        private static int _step = 1;
        private static int _last = Environment.TickCount - 1000;

        public static void Nudge()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _last) < 40)
            {
                return;
            }

            _last = now;
            if (TPArch.Core.Diagnostics.VirtualMouse.Nudge is Action robot)
            {
                robot();
                return;
            }

            if (GetCursorPos(out Point p))
            {
                SetCursorPos(p.X + _step, p.Y);
                _step = -_step;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);
    }
}
