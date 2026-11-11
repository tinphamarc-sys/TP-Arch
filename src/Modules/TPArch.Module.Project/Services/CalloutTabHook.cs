using System;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Shortcuts;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Phím một chạm "Đến / về bản vẽ" (<see cref="ToolActions.SheetToggle"/>, chỉ Tab — người dùng chốt 10/11) khi mini panel ký hiệu trích đoạn đang mở (người dùng đang sửa
    /// đối tượng của tool — ngoại lệ của AGENTS.md mục 20). Chỉ chặn Tab TRẦN (không Ctrl / Shift / Alt — Ctrl+Tab chuyển bản vẽ), không lặp khi giữ phím, phím đến vùng vẽ
    /// của đúng bản vẽ có panel (<paramref name="canHandle"/> — Tab trong Properties / palette Win32 để nguyên), không lệnh / LISP / script nào đang chạy, người dùng chưa gõ dở ở dòng
    /// lệnh (Tab của AutoCAD tự hoàn tất tên lệnh), không đang gõ trong ô của mini panel. Gắn khi panel trích đoạn hiện, gỡ khi panel ẩn / đổi loại.
    /// </summary>
    internal sealed class CalloutTabHook : IDisposable
    {
        private const int WmKeyDown = 0x0100;
        private const int WmKeyUp = 0x0101;
        private const int WmLButtonDown = 0x0201;
        private const int VkBack = 0x08;
        private const int VkReturn = 0x0D;
        private const int VkShift = 0x10;
        private const int VkControl = 0x11;
        private const int VkMenu = 0x12;
        private const int VkEscape = 0x1B;
        private const int VkSpace = 0x20;

        private readonly Action _toggle;
        private readonly Func<IntPtr, bool> _canHandle;

        /// <summary>Số ký tự đang gõ dở ở dòng lệnh (&gt; 0 → để phím cho AutoCAD). Về 0 khi Enter / Space / Esc / bấm chuột.</summary>
        private int _typed;
        private bool _attached;

        /// <summary>
        /// Đã xử lý Tab, chưa thấy nhả phím — giữ Tab không lặp đến / về. KHÔNG dùng cờ lặp (bit 30 lParam) của Windows: đo 10/11 trong AutoCAD, Tab tới đây
        /// với cờ đó luôn bật kể cả lần nhấn đầu (lỗi "bấm Tab chỉ sáng dòng lệnh"). Không thấy nhả phím (phím nhả ở cửa sổ khác) → sau <see cref="HeldTimeout"/> nhận lại.
        /// </summary>
        private bool _held;
        private DateTime _heldAt;

        private static readonly TimeSpan HeldTimeout = TimeSpan.FromSeconds(1);

        /// <param name="toggle">Đến / về bản vẽ.</param>
        /// <param name="canHandle">Cửa sổ nhận phím thuộc vùng vẽ của bản vẽ có panel đang mở.</param>
        public CalloutTabHook(Action toggle, Func<IntPtr, bool> canHandle)
        {
            _toggle = toggle ?? throw new ArgumentNullException(nameof(toggle));
            _canHandle = canHandle ?? throw new ArgumentNullException(nameof(canHandle));
        }

        public void Attach()
        {
            if (_attached)
            {
                return;
            }

            _typed = 0;
            _held = false;
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
            _attached = true;
        }

        public void Detach()
        {
            if (!_attached)
            {
                return;
            }

            AcApp.PreTranslateMessage -= OnPreTranslateMessage;
            _attached = false;
        }

        public void Dispose() => Detach();

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int key);

        private void OnPreTranslateMessage(object sender, PreTranslateMessageEventArgs e)
        {
            try
            {
                Handle(e);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Phím đến / về bản vẽ", ex); // không để lỗi thoát vào vòng thông điệp của AutoCAD
            }
        }

        private void Handle(PreTranslateMessageEventArgs e)
        {
            int message = e.Message.message;
            if (message == WmKeyUp && e.Message.wParam.ToInt32() == ToolShortcuts.KeyOf(ToolActions.SheetToggle))
            {
                _held = false;
                return;
            }

            if (message == WmLButtonDown)
            {
                _typed = 0;
                return;
            }

            if (message != WmKeyDown
                || System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase
                || System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.ComboBox)
            {
                return; // đang gõ trong ô của mini panel / palette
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

            if (IsTypingKey(key))
            {
                _typed++;
                return; // chữ / số luôn để cho dòng lệnh
            }

            if (_typed == 0 && key == ToolShortcuts.KeyOf(ToolActions.SheetToggle) && !Pressed(VkControl) && !Pressed(VkShift) && !Pressed(VkMenu)
                && _canHandle(e.Message.hwnd) && Idle())
            {
                e.Handled = true; // Tab của tool: không để AutoCAD nhảy vào dòng lệnh
                if (_held && DateTime.UtcNow - _heldAt < HeldTimeout)
                {
                    return; // đang giữ Tab: không đến / về liên tục
                }

                _held = true;
                _heldAt = DateTime.UtcNow;
                _toggle();
            }
        }

        private static bool Pressed(int key) => GetKeyState(key) < 0;

        /// <summary>Không lệnh nào chạy (kể cả LISP đang hỏi / script / chuỗi lệnh chờ).</summary>
        private static bool Idle()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            return doc != null && Convert.ToInt32(AcApp.GetSystemVariable("CMDACTIVE"), System.Globalization.CultureInfo.InvariantCulture) == 0 && doc.Editor.IsQuiescent;
        }

        /// <summary>Phím tạo ký tự ở dòng lệnh: chữ, số, bàn phím số, dấu.</summary>
        private static bool IsTypingKey(int key) =>
            (key >= 0x30 && key <= 0x39) || (key >= 0x41 && key <= 0x5A) || (key >= 0x60 && key <= 0x6F)
            || (key >= 0xBA && key <= 0xC0) || (key >= 0xDB && key <= 0xDE);
    }
}
