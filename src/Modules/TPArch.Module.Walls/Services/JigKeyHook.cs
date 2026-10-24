using System;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.ApplicationServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bắt phím trong lúc rê cửa (giống Revit): Space / ← → lật bản lề, ↑ ↓ đổi mở vào / ra.
    /// Bình thường AutoCAD coi Space = Enter (kết thúc) → chặn phím ở PreTranslateMessage, rồi dịch con trỏ 1 điểm ảnh
    /// để jig vẽ lại ngay. Luôn dùng trong <c>using</c> để gỡ hook khi lệnh kết thúc.
    /// </summary>
    internal sealed class JigKeyHook : IDisposable
    {
        private const int WmKeyDown = 0x0100;
        private const int VkSpace = 0x20;
        private const int VkLeft = 0x25;
        private const int VkUp = 0x26;
        private const int VkRight = 0x27;
        private const int VkDown = 0x28;

        private readonly Action _flipHinge;
        private readonly Action _flipSwing;
        private bool _nudgeRight = true;
        private bool _disposed;

        public JigKeyHook(Action flipHinge, Action flipSwing)
        {
            _flipHinge = flipHinge ?? throw new ArgumentNullException(nameof(flipHinge));
            _flipSwing = flipSwing ?? throw new ArgumentNullException(nameof(flipSwing));
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            AcApp.PreTranslateMessage -= OnPreTranslateMessage;
            _disposed = true;
        }

        private void OnPreTranslateMessage(object sender, PreTranslateMessageEventArgs e)
        {
            if (e.Message.message != WmKeyDown)
            {
                return;
            }

            int key = e.Message.wParam.ToInt32();
            switch (key)
            {
                case VkSpace:
                case VkLeft:
                case VkRight:
                    _flipHinge();
                    break;
                case VkUp:
                case VkDown:
                    _flipSwing();
                    break;
                default:
                    return;
            }

            e.Handled = true;
            Nudge();
        }

        /// <summary>Dịch con trỏ 1 điểm ảnh (luân phiên trái / phải) để AutoCAD gọi lại jig.</summary>
        private void Nudge()
        {
            if (GetCursorPos(out Point p))
            {
                SetCursorPos(p.X + (_nudgeRight ? 1 : -1), p.Y);
                _nudgeRight = !_nudgeRight;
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
