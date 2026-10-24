using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bắt một số phím trong lúc lệnh đang hỏi điểm (R2b, như Revit): vd. Tab đổi "Vẽ từ", Space lật phía. Phím bị chặn ở
    /// PreTranslateMessage nên AutoCAD không nhận (Space bình thường = Enter). Chỉ chặn khi focus ở cửa sổ AutoCAD (không chặn
    /// khi đang gõ trong mini panel). Luôn dùng trong <c>using</c>.
    /// </summary>
    internal sealed class KeyHook : IDisposable
    {
        public const int VkTab = 0x09;
        public const int VkSpace = 0x20;

        private const int WmKeyDown = 0x0100;

        private readonly IReadOnlyDictionary<int, Action> _keys;
        private bool _disposed;

        public KeyHook(IReadOnlyDictionary<int, Action> keys)
        {
            _keys = keys ?? throw new ArgumentNullException(nameof(keys));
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
            if (e.Message.message != WmKeyDown || !_keys.TryGetValue(e.Message.wParam.ToInt32(), out Action? action))
            {
                return;
            }

            // Đang gõ trong ô của mini panel / palette → để phím cho ô đó.
            if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase
                || System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.ComboBox)
            {
                return;
            }

            e.Handled = true;
            action();
        }
    }
}
