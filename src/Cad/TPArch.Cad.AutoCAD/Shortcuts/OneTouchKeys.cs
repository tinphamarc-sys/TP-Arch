using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Shortcuts;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Shortcuts
{
    /// <summary>
    /// Phím một chạm trong lúc lệnh vẽ đang hỏi điểm (như Revit / CAD, spec docs/specs/ui/shortcuts.md): phím lấy từ bảng Phím tắt (<see cref="ToolShortcuts"/>, mặc định ở vùng
    /// tay trái: Tab, F, V, G, T). Space / Enter KHÔNG bị chặn → AutoCAD coi là xong (như mọi lệnh CAD). Phím bị chặn ở PreTranslateMessage rồi dịch con trỏ 1 điểm ảnh để hình xem
    /// trước vẽ lại NGAY (không phải rê chuột). Không chặn khi đang gõ trong ô của mini panel, và khi người dùng đang gõ dở ở dòng lệnh / Dynamic Input (Tab của AutoCAD chuyển ô
    /// dài ↔ góc). Dùng chung mọi module (tường / cửa / hốc — <c>KeyHook</c> của module Tường; chỉ trần — 21/12). Luôn dùng trong <c>using</c>.
    /// </summary>
    public sealed class OneTouchKeys : IDisposable
    {
        private const int WmKeyDown = 0x0100;
        private const int WmMouseMove = 0x0200;
        private const int WmLButtonDown = 0x0201;
        private const int VkBack = 0x08;
        private const int VkReturn = 0x0D;
        private const int VkEscape = 0x1B;
        private const int VkSpace = 0x20;

        private readonly Dictionary<int, Action> _keys = new Dictionary<int, Action>();

        /// <summary>
        /// Những gì người dùng đang gõ dở ở dòng lệnh / Dynamic Input (chiều dài, góc, toạ độ, từ khóa). Đang gõ dở → KHÔNG chặn phím nào: Tab về AutoCAD
        /// (chuyển ô dài ↔ góc của Dynamic Input), chữ F / V / G / T vào ô đang gõ (lỗi 28/10 — AGENTS.md mục 20). Hết gõ khi Enter / Space / Esc / bấm chuột.
        /// </summary>
        private readonly TypedPoint _point = new TypedPoint();
        private bool _disposed;

        public OneTouchKeys()
        {
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
        }

        /// <summary>Điểm vừa nhận là số / toạ độ người dùng GÕ rồi Enter (không phải bấm chuột) → jig giữ đúng số đó, không hút.</summary>
        public bool Typed => _point.IsTyped;

        /// <summary>Tạm không chặn phím nào (vd. đang hỏi điểm phụ trong lệnh, người dùng có thể gõ số / toạ độ).</summary>
        public bool Paused { get; set; }

        /// <summary>Gán việc cho phím của <paramref name="action"/> (<c>ToolActions.*</c>) theo bảng Phím tắt đang dùng; phím chưa gán → bỏ qua.</summary>
        public OneTouchKeys Bind(string action, Action handler)
        {
            int key = ToolShortcuts.KeyOf(action);
            if (key != 0)
            {
                _keys[key] = handler;
            }

            return this;
        }

        /// <summary>Gán việc cho mã phím ảo cố định (vd. mũi tên — phím phụ, không đổi được).</summary>
        public OneTouchKeys BindKey(int virtualKey, Action handler)
        {
            _keys[virtualKey] = handler;
            return this;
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

        /// <summary>Gửi từ khóa vào dòng lệnh (lượt hỏi điểm / jig đang chờ nhận như người dùng gõ).</summary>
        public static void SendKeyword(string keyword)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            doc?.SendStringToExecute("_" + keyword + " ", true, false, false);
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
            if (e.Handled)
            {
                return; // nơi khác đã giữ tin nhắn này lại: AutoCAD không nhận nó
            }

            int message = e.Message.message;
            if (message == WmMouseMove)
            {
                _point.Move(Environment.TickCount);
                return;
            }

            if (message == WmLButtonDown)
            {
                _point.Clear(); // bấm điểm = lượt nhập mới
                return;
            }

            if (message != WmKeyDown || Paused)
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
            if (key == VkEscape)
            {
                _point.Clear();
                return;
            }

            if (key == VkReturn || key == VkSpace)
            {
                _point.Enter(Environment.TickCount);
                return;
            }

            if (key == VkBack)
            {
                _point.Remove();
                return;
            }

            if (!_point.IsTyping && _keys.TryGetValue(key, out Action? action))
            {
                e.Handled = true;
                action();
                CursorNudge.Nudge();
                return;
            }

            if (IsTypingKey(key))
            {
                _point.Add();
            }
        }

        /// <summary>Phím tạo ký tự ở dòng lệnh: chữ, số, bàn phím số, dấu (. , - @ &lt; …).</summary>
        private static bool IsTypingKey(int key) =>
            (key >= 0x30 && key <= 0x39) || (key >= 0x41 && key <= 0x5A) || (key >= 0x60 && key <= 0x6F)
            || (key >= 0xBA && key <= 0xC0) || (key >= 0xDB && key <= 0xDE);
    }
}
