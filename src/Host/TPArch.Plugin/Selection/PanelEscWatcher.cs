using System;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Plugin.Infrastructure;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin.Selection
{
    /// <summary>
    /// Esc trong bản vẽ đóng mini panel đang mở (người dùng 28/11: "điều chỉnh đối tượng xong, esc không thoát lệnh"): sau khi sửa ở panel, lệnh vẽ lại thay đối tượng → vùng chọn
    /// rỗng, panel được GIỮ để sửa tiếp; Esc lúc đó không đổi vùng chọn nên AutoCAD không báo gì. Chỉ NGHE phím (không chặn — Esc vẫn tới AutoCAD, AGENTS.md mục 20), chỉ khi không
    /// có lệnh đang chạy và có mini panel hiện. Đóng = như bấm × của từng panel (bỏ chọn + ẩn, nét sáng tắt theo).
    /// </summary>
    internal static class PanelEscWatcher
    {
        private const int WmKeyDown = 0x0100;
        private const int VkEscape = 0x1B;
        private static TpaHost? _host;
        private static bool _queued;

        public static void Start(TpaHost host)
        {
            _host = host;
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
        }

        private static void OnPreTranslateMessage(object sender, PreTranslateMessageEventArgs e)
        {
            try
            {
                if (e.Message.message != WmKeyDown || e.Message.wParam.ToInt32() != VkEscape || _queued || !QuickPanelWindow.AnyVisible)
                {
                    return;
                }

                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress))
                {
                    return; // Esc của một lệnh (kể cả lệnh của panel) — để lệnh tự xử lý
                }

                // Đóng lúc rảnh, SAU khi AutoCAD xử lý Esc (bỏ chọn của chính nó) — không đụng vào vòng thông điệp đang chạy.
                _queued = true;
                AcApp.Idle += OnIdle;
            }
            catch (System.Exception ex)
            {
                _host?.Logger.Warn("Esc đóng mini panel: " + ex.Message);
            }
        }

        private static void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _queued = false;
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc != null && string.IsNullOrEmpty(doc.CommandInProgress))
                {
                    QuickPanelWindow.CloseAll();
                }
            }
            catch (System.Exception ex)
            {
                _host?.Logger.Warn("Esc đóng mini panel: " + ex.Message);
            }
        }
    }
}
