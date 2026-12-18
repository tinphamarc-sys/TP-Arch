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
    /// con trỏ 1 điểm ảnh để hình xem trước vẽ lại NGAY (không phải rê chuột). Không chặn khi đang gõ trong ô của mini panel, và khi người dùng đang gõ
    /// dở ở dòng lệnh / Dynamic Input (Tab của AutoCAD chuyển ô dài ↔ góc). Luôn dùng trong <c>using</c>.
    /// </summary>
    internal sealed class KeyHook : IDisposable
    {
        private const int WmKeyDown = 0x0100;
        private const int WmLButtonDown = 0x0201;
        private const int VkBack = 0x08;
        private const int VkReturn = 0x0D;
        private const int VkEscape = 0x1B;
        private const int VkSpace = 0x20;
        private const int VkLeft = 0x25;
        private const int VkUp = 0x26;
        private const int VkRight = 0x27;
        private const int VkDown = 0x28;

        private readonly Dictionary<int, Action> _keys = new Dictionary<int, Action>();

        /// <summary>
        /// Số ký tự người dùng đang gõ dở ở dòng lệnh / Dynamic Input (chiều dài, góc, toạ độ, từ khóa). &gt; 0 → KHÔNG chặn phím nào: Tab về AutoCAD
        /// (chuyển ô dài ↔ góc của Dynamic Input), chữ F / V / G / T vào ô đang gõ (lỗi 28/10 — AGENTS.md mục 20). Về 0 khi Enter / Space / Esc / bấm chuột.
        /// </summary>
        private int _typed;
        private bool _disposed;

        private KeyHook()
        {
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
        }

        /// <summary>
        /// Vẽ tường: đổi đường vẽ mép trái → tim → mép phải (mặc định F), gõ số trên dim tạm tới tường bên cạnh / dài (mặc định Tab). Góp ý 29/10: Tab và F cũ
        /// (đường vẽ / lật phía) làm cùng một việc → gộp vào F, Tab dành cho dim tạm như đặt cửa.
        /// </summary>
        public static KeyHook ForWall(Action cycle, Action dim)
        {
            var hook = new KeyHook();
            hook.Bind(ToolActions.Cycle, cycle);
            hook.Bind(ToolActions.Distance, dim);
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

        /// <summary>Đặt hốc tường: lật mặt khoét (F), gõ khoảng hở trên dim tạm (Tab) — như đặt cửa.</summary>
        public static KeyHook ForNiche(Action flip)
        {
            var hook = new KeyHook();
            hook.Bind(ToolActions.Flip, flip);
            hook.Bind(ToolActions.Distance, () => SendKeyword(NicheJig.KeyDistance));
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

        /// <summary>Gửi từ khóa vào dòng lệnh (lượt hỏi điểm / jig đang chờ nhận như người dùng gõ).</summary>
        internal static void SendKeyword(string keyword)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            doc?.SendStringToExecute("_" + keyword + " ", true, false, false);
        }

        private void OnPreTranslateMessage(object sender, PreTranslateMessageEventArgs e)
        {
            int message = e.Message.message;
            if (message == WmLButtonDown)
            {
                _typed = 0; // bấm điểm = lượt nhập mới
                return;
            }

            if (message != WmKeyDown)
            {
                return;
            }

            // Đang gõ trong ô của mini panel / palette / ô số → để phím cho ô đó.
            if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase
                || System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.ComboBox)
            {
                return;
            }

            int key = e.Message.wParam.ToInt32();
            if (key == VkReturn || key == VkSpace || key == VkEscape)
            {
                _typed = 0;
                return;
            }

            if (key == VkBack)
            {
                _typed = Math.Max(0, _typed - 1);
                return;
            }

            if (_typed == 0 && _keys.TryGetValue(key, out Action? action))
            {
                e.Handled = true;
                action();
                CursorNudge.Nudge();
                return;
            }

            if (IsTypingKey(key))
            {
                _typed++;
            }
        }

        /// <summary>Phím tạo ký tự ở dòng lệnh: chữ, số, bàn phím số, dấu (. , - @ &lt; …).</summary>
        private static bool IsTypingKey(int key) =>
            (key >= 0x30 && key <= 0x39) || (key >= 0x41 && key <= 0x5A) || (key >= 0x60 && key <= 0x6F)
            || (key >= 0xBA && key <= 0xC0) || (key >= 0xDB && key <= 0xDE);
    }
}
