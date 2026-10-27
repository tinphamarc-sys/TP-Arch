using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Shortcuts;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Phím một chạm trong lúc lệnh vẽ đang hỏi điểm (như Revit / CAD, spec docs/specs/ui/shortcuts.md): phím lấy từ bảng Phím tắt (mặc định ở vùng
    /// tay trái: Tab, F, V, G, T). Space / Enter KHÔNG bị chặn → AutoCAD coi là xong (như mọi lệnh CAD). Phím bị chặn ở PreTranslateMessage rồi dịch
    /// con trỏ 1 điểm ảnh để hình xem trước vẽ lại NGAY (không phải rê chuột). Không chặn khi đang gõ trong ô của mini panel. Luôn dùng trong <c>using</c>.
    /// </summary>
    internal sealed class KeyHook : IDisposable
    {
        private const int WmKeyDown = 0x0100;
        private const int VkLeft = 0x25;
        private const int VkUp = 0x26;
        private const int VkRight = 0x27;
        private const int VkDown = 0x28;

        private readonly Dictionary<int, Action> _keys = new Dictionary<int, Action>();
        private bool _disposed;

        private KeyHook()
        {
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
        }

        /// <summary>Vẽ tường: đổi đường vẽ (mặc định Tab), lật phía (mặc định F).</summary>
        public static KeyHook ForWall(Action cycle, Action flip)
        {
            var hook = new KeyHook();
            hook.Bind(ToolActions.Cycle, cycle);
            hook.Bind(ToolActions.Flip, flip);
            return hook;
        }

        /// <summary>
        /// Đặt / sửa cửa: lật bản lề (F, ← →), vào / ra (V, ↑ ↓), hút giữa (G), gõ khoảng cách trên dim (Tab), thông số riêng (T).
        /// Khoảng cách / thông số cần thoát lượt rê → gửi từ khóa vào dòng lệnh (jig nhận như người dùng gõ).
        /// </summary>
        public static KeyHook ForDoor(OpeningPlacementJig jig)
        {
            var hook = new KeyHook();
            hook._keys[VkLeft] = hook._keys[VkRight] = jig.FlipHinge;
            hook._keys[VkUp] = hook._keys[VkDown] = jig.FlipSwing;
            hook.Bind(ToolActions.Flip, jig.FlipHinge);
            hook.Bind(ToolActions.Swing, jig.FlipSwing);
            hook.Bind(ToolActions.Center, () =>
            {
                jig.CenterSnap = !jig.CenterSnap;
                jig.Invalidate();
            });
            hook.Bind(ToolActions.Distance, () => SendKeyword(OpeningPlacementJig.KeyDistance));
            hook.Bind(ToolActions.Params, () => SendKeyword(OpeningPlacementJig.KeyParams));
            return hook;
        }

        /// <summary>Chữ nhắc phím hiện tại, vd. "F lật · V vào / ra" — theo bảng Phím tắt.</summary>
        public static string Hint(params (string Action, string Text)[] items)
        {
            var parts = new List<string>();
            foreach ((string action, string text) in items)
            {
                parts.Add(ToolShortcuts.KeyName(action) + " " + text);
            }

            return string.Join(" · ", parts);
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

        private void Bind(string action, Action handler)
        {
            int key = ToolShortcuts.KeyOf(action);
            if (key != 0)
            {
                _keys[key] = handler;
            }
        }

        private static void SendKeyword(string keyword)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            doc?.SendStringToExecute("_" + keyword + " ", true, false, false);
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
            CursorNudge.Nudge();
        }
    }
}
