using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Standards;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Bản vẽ khác theo bộ tiêu chuẩn chung (spec tp-arch-folder.md câu 7): một lệnh TP-Arch vừa xong mà ĐÃ SỬA bản vẽ, và dấu bộ đã áp của bản vẽ khác bộ chung → gửi
    /// <c>TPA_SETTINGS_SYNC</c> theo sau (Ctrl+Z lùi chung). Mở / xem bản vẽ, mở palette, TPA_DIAG… không ghi gì. Sự kiện chỉ GHI NHỚ bản vẽ (mục 33); đọc dấu một lần lúc
    /// rảnh, rồi nhớ trong phiên.
    /// </summary>
    internal static class StandardsSyncWatcher
    {
        private static readonly string[] UndoCommands = { "U", "UNDO", "REDO", "MREDO" };

        /// <summary>Dấu đã biết của từng bản vẽ (đọc / vừa áp / vừa thử) — so trong bộ nhớ, không đọc lại bản vẽ mỗi lệnh.</summary>
        private static readonly Dictionary<Database, string> Applied = new Dictionary<Database, string>();

        private static readonly HashSet<Database> ToCheck = new HashSet<Database>();
        private static bool _started;
        private static bool _idleHooked;

        public static void Start()
        {
            if (_started)
            {
                return;
            }

            _started = true;
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
        }

        public static void Stop()
        {
            if (!_started)
            {
                return;
            }

            _started = false;
            try
            {
                foreach (Document doc in AcApp.DocumentManager)
                {
                    Detach(doc);
                }

                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                if (_idleHooked)
                {
                    AcApp.Idle -= OnIdle;
                    _idleHooked = false;
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng
            }

            Applied.Clear();
            ToCheck.Clear();
        }

        /// <summary>
        /// Lệnh Lưu / Nạp / Đồng bộ / bảng Loại cửa / Ký hiệu tag vừa áp (hoặc vừa thử áp) bộ <paramref name="stamp"/> lên <paramref name="db"/> — không gửi đồng bộ lại cho
        /// tới khi bộ chung đổi (lỗi áp không lặp mỗi lệnh).
        /// </summary>
        public static void MarkApplied(Database db, string? stamp)
        {
            if (db != null && !string.IsNullOrEmpty(stamp))
            {
                Applied[db] = stamp!;
                ToCheck.Remove(db);
            }
        }

        private static void Attach(Document doc)
        {
            Detach(doc);
            doc.CommandEnded += OnCommandEnded;
            doc.CommandCancelled += OnCommandEnded; // Esc giữa chừng mà lệnh đã ghi một phần
            doc.CommandFailed += OnCommandEnded;
        }

        private static void Detach(Document doc)
        {
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.CommandFailed -= OnCommandEnded;
        }

        private static void OnDocumentCreated(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Attach(e.Document);
            }
        }

        private static void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Applied.Remove(e.Document.Database);
                ToCheck.Remove(e.Document.Database);
            }
        }

        private static void OnCommandEnded(object sender, CommandEventArgs e)
        {
            try
            {
                if (!(sender is Document doc))
                {
                    return;
                }

                string name = (e.GlobalCommandName ?? string.Empty).ToUpperInvariant();
                if (Array.IndexOf(UndoCommands, name) >= 0)
                {
                    Applied.Remove(doc.Database); // U có thể lùi cả bước áp tiêu chuẩn → đọc lại dấu ở lần sau
                    return;
                }

                if (!name.StartsWith("TPA_", StringComparison.Ordinal) || name == SettingsCommandNames.Sync || name == SettingsCommandNames.Save
                    || name == SettingsCommandNames.Load || EditSync.IsNoUndoCommand(name) || EditSync.LastCommandChanged(doc.Database) == false)
                {
                    return; // không phải lệnh TP-Arch / lệnh không sửa gì trong bản vẽ (mở palette, TPA_DIAG…) — mở / xem bản vẽ không ghi gì (spec câu 7)
                }

                ToCheck.Add(doc.Database);
                if (!_idleHooked)
                {
                    AcApp.Idle += OnIdle;
                    _idleHooked = true;
                }
            }
            catch (System.Exception)
            {
                // sự kiện không bao giờ làm hỏng lệnh của người dùng
            }
        }

        private static void OnIdle(object? sender, EventArgs e)
        {
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc != null && !string.IsNullOrEmpty(doc.CommandInProgress))
                {
                    return; // đang có lệnh (lời nhắc) → chờ lần rảnh sau
                }

                AcApp.Idle -= OnIdle;
                _idleHooked = false;
                if (doc is null || !ToCheck.Remove(doc.Database))
                {
                    return;
                }

                string? stamp = SettingsRuntime.Service?.CurrentStamp;
                if (stamp is null)
                {
                    return; // chưa có bộ tiêu chuẩn lưu: dùng tiêu chuẩn gốc như trước, không áp gì
                }

                if (!Applied.TryGetValue(doc.Database, out string? known))
                {
                    known = doc.ReadOnly(tr => DrawingSettingsStore.ReadStamp(tr, doc.Database));
                    Applied[doc.Database] = known;
                }

                if (!string.Equals(known, stamp, StringComparison.Ordinal))
                {
                    EditSync.SendFollowUp(doc, SettingsCommandNames.Sync);
                }
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Warn("Không kiểm được dấu tiêu chuẩn của bản vẽ: " + ex.Message);
            }
        }
    }
}
