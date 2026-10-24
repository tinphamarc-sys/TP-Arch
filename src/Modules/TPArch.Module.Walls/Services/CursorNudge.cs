using System.Runtime.InteropServices;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Dịch con trỏ 1 điểm ảnh rồi trả lại — để AutoCAD gọi lại jig (vẽ lại hình xem trước) sau khi đổi thông số từ mini panel.</summary>
    internal static class CursorNudge
    {
        public static void Nudge()
        {
            if (GetCursorPos(out Point p))
            {
                SetCursorPos(p.X + 1, p.Y);
                SetCursorPos(p.X, p.Y);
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
