using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Người dùng sửa block cửa / tường bằng lệnh AutoCAD thường (MOVE, COPY, ERASE, MIRROR, Properties, EATTEDIT…) → nhớ handle đối tượng vừa
    /// sửa; lúc AutoCAD rảnh, nếu trong số đó có block cửa / tường lệch dữ liệu (<see cref="OpeningRefScanner.NeedsSync"/>) thì gửi
    /// <c>TPA_OPENING_SYNC_AUTO</c> — lệnh chỉ đồng bộ đúng các đối tượng đó (<see cref="TakeScope"/>). ADR-0011 I3.
    /// <list type="bullet">
    /// <item>Không theo dõi khi đang chạy lệnh TP-Arch; sau U / UNDO / REDO thì bỏ qua (U lùi được từng bước).</item>
    /// <item>Chỉ sửa TRONG PHIÊN: mở file đối tác sửa sẵn KHÔNG tự áp — dùng tab Đối tác → "Quét file đang mở" (xem bảng, chọn áp).</item>
    /// </list>
    /// </summary>
    internal sealed class OpeningSyncWatcher : IDisposable
    {
        private static readonly string[] UndoCommands = { "U", "UNDO", "REDO", "MREDO", "OOPS" };

        /// <summary>Handle đối tượng sửa trong phiên, theo bản vẽ — lệnh đồng bộ lấy ra (chỉ dùng trên luồng chính của AutoCAD).</summary>
        private static readonly Dictionary<Database, HashSet<long>> Pending = new Dictionary<Database, HashSet<long>>();

        /// <summary>Phạm vi đã gửi lệnh mà lệnh chưa chạy (không gửi trùng; sửa thêm lúc chờ thì gộp vào) + lúc gửi.</summary>
        private static readonly Dictionary<Database, (HashSet<long> Scope, DateTime SentAt)> Queued =
            new Dictionary<Database, (HashSet<long> Scope, DateTime SentAt)>();

        /// <summary>Lệnh gửi rồi mà quá lâu chưa chạy (bị hủy?) → cho gửi lại.</summary>
        private static readonly TimeSpan QueueTimeout = TimeSpan.FromSeconds(10);

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public OpeningSyncWatcher()
        {
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            AcApp.Idle += OnIdle;
        }

        /// <summary>Lấy (và xóa) phạm vi bộ theo dõi đã gửi cho <paramref name="db"/>; null = không còn gì (lệnh gửi trùng → bỏ qua).</summary>
        public static HashSet<long>? TakeScope(Database db)
        {
            if (!Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) entry))
            {
                return null;
            }

            Queued.Remove(db);
            return entry.Scope;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                AcApp.Idle -= OnIdle;
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            _attached.Clear();
            Pending.Clear();
            Queued.Clear();
        }

        private void Attach(Document? doc)
        {
            if (doc is null || !_attached.Add(doc))
            {
                return;
            }

            doc.Database.ObjectModified += OnObjectChanged;
            doc.Database.ObjectAppended += OnObjectChanged;
            doc.Database.ObjectErased += OnObjectErased;
            doc.CommandEnded += OnCommandEnded;
        }

        private void Detach(Document doc)
        {
            if (!_attached.Remove(doc))
            {
                return;
            }

            doc.Database.ObjectModified -= OnObjectChanged;
            doc.Database.ObjectAppended -= OnObjectChanged;
            doc.Database.ObjectErased -= OnObjectErased;
            doc.CommandEnded -= OnCommandEnded;
            Pending.Remove(doc.Database);
            Queued.Remove(doc.Database);
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Detach(e.Document);
            }
        }

        private void OnObjectChanged(object sender, ObjectEventArgs e) => Mark(sender as Database, e.DBObject);

        private void OnObjectErased(object sender, ObjectErasedEventArgs e) => Mark(sender as Database, e.DBObject);

        /// <summary>
        /// Chỉ ghi handle (rẻ) — kiểm tra thật lúc rảnh. Block (dời / xóa / chép) hoặc thuộc tính (EATTEDIT → block chứa nó); bỏ qua thay đổi do
        /// lệnh TP-Arch.
        /// </summary>
        private static void Mark(Database? db, DBObject? obj)
        {
            if (db is null || obj is null)
            {
                return;
            }

            ObjectId id;
            if (obj is BlockReference)
            {
                if (obj.ExtensionDictionary.IsNull)
                {
                    return; // block thường (không phải tường / cửa TP-Arch)
                }

                id = obj.ObjectId;
            }
            else if (obj is AttributeReference)
            {
                id = obj.OwnerId;
            }
            else
            {
                return;
            }

            Document? doc = AcApp.DocumentManager.GetDocument(db);
            string command = doc?.CommandInProgress ?? string.Empty;
            if (id.IsNull || command.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!Pending.TryGetValue(db, out HashSet<long>? scope))
            {
                Pending[db] = scope = new HashSet<long>();
            }

            scope.Add(id.Handle.Value);
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (sender is Document doc && UndoCommands.Contains((e.GlobalCommandName ?? string.Empty).ToUpperInvariant()))
            {
                Pending.Remove(doc.Database); // U lùi lại cả bước đồng bộ → không đồng bộ lại ngay
            }
        }

        private void OnIdle(object sender, EventArgs e)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || !Pending.TryGetValue(doc.Database, out HashSet<long>? scope) || scope.Count == 0
                || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            Database db = doc.Database;
            if (Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) waiting))
            {
                waiting.Scope.UnionWith(scope); // lệnh đã gửi, chưa chạy → gộp, không gửi trùng
                Pending.Remove(db);
                if (DateTime.UtcNow - waiting.SentAt < QueueTimeout)
                {
                    return;
                }

                Queued.Remove(db);
                scope = waiting.Scope;
            }

            Pending.Remove(db);
            try
            {
                if (doc.RunLocked(tr => OpeningRefScanner.NeedsSync(tr, db, scope)))
                {
                    Queued[db] = (scope, DateTime.UtcNow);
                    doc.SendStringToExecute("_" + WallCommandNames.OpeningSyncAuto + " ", true, false, false);
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Lỗi khi kiểm tra block cửa cần đồng bộ.", ex);
            }
        }
    }
}
