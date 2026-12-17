using System;
using Autodesk.AutoCAD.ApplicationServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Trả HPLAYER về giá trị cũ sau lệnh HATCH mà ô vật liệu có layer riêng đã mở (spec settings/material-tiles.md; AGENTS mục 20 — đổi biến hệ thống phải trả lại).
    /// Chỉ nghe sự kiện lệnh của MỘT bản vẽ trong lúc chờ (gỡ ngay sau khi trả), sự kiện chỉ so tên lệnh (mục 33). Lệnh trong suốt giữa HATCH ('ZOOM, 'PAN) không trả sớm;
    /// HATCH không chạy được (lệnh khác chạy trước) → trả ngay khi lệnh đó xong.
    /// </summary>
    internal static class HatchLayerRestore
    {
        private const string HatchCommand = "HATCH";

        private static Document? _doc;
        private static string? _saved;
        private static bool _hatchStarted;

        /// <summary>Ghi nhớ giá trị HPLAYER cũ và chờ HATCH (thay lần chờ trước nếu có — trả lần trước ngay).</summary>
        public static void Arm(Document doc, string saved)
        {
            RestoreNow();
            _doc = doc;
            _saved = saved;
            _hatchStarted = false;
            doc.CommandWillStart += OnWillStart;
            doc.CommandEnded += OnEnded;
            doc.CommandCancelled += OnEnded;
            doc.CommandFailed += OnEnded;
            doc.BeginDocumentClose += OnClosing;
        }

        /// <summary>Trả HPLAYER ngay (lỗi giữa chừng / chờ lần mới) và thôi nghe sự kiện.</summary>
        public static void RestoreNow()
        {
            Document? doc = _doc;
            string? saved = _saved;
            Disarm();
            if (doc is null || saved is null)
            {
                return;
            }

            try
            {
                if (doc == AcApp.DocumentManager.MdiActiveDocument)
                {
                    AcApp.SetSystemVariable("HPLAYER", saved);
                }
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Không trả lại được HPLAYER sau lệnh HATCH.", ex);
            }
        }

        private static void OnWillStart(object sender, CommandEventArgs e)
        {
            if (string.Equals(e.GlobalCommandName, HatchCommand, StringComparison.OrdinalIgnoreCase))
            {
                _hatchStarted = true;
            }
        }

        private static void OnEnded(object sender, CommandEventArgs e)
        {
            string name = e.GlobalCommandName ?? string.Empty;
            if (string.Equals(name, SettingsCommandNames.MaterialHatch, StringComparison.OrdinalIgnoreCase))
            {
                return; // lệnh của ô vật liệu kết thúc trước khi HATCH (đã xếp hàng) bắt đầu
            }

            if (string.Equals(name, HatchCommand, StringComparison.OrdinalIgnoreCase) || !_hatchStarted)
            {
                RestoreNow();
            }
        }

        private static void OnClosing(object sender, DocumentBeginCloseEventArgs e) => Disarm();

        private static void Disarm()
        {
            if (_doc != null)
            {
                _doc.CommandWillStart -= OnWillStart;
                _doc.CommandEnded -= OnEnded;
                _doc.CommandCancelled -= OnEnded;
                _doc.CommandFailed -= OnEnded;
                _doc.BeginDocumentClose -= OnClosing;
            }

            _doc = null;
            _saved = null;
            _hatchStarted = false;
        }
    }
}
