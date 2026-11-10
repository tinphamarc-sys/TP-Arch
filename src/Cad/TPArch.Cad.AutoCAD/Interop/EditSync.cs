using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Đồng bộ sau khi người dùng sửa đối tượng của tool bằng lệnh AutoCAD thường (MOVE, COPY, ERASE, MIRROR, Properties, EATTEDIT…) — dùng
    /// chung cho mọi module (ADR-0011: I3 cửa, I4 tường, I5 cột / dầm / sàn). Nhớ handle block reference có dữ liệu (hoặc block chứa thuộc
    /// tính vừa sửa) bị đổi NGOÀI lệnh TPA_*; lúc AutoCAD rảnh, với mỗi đăng ký (<see cref="Register"/>) hỏi "trong số đó có cái cần đồng bộ
    /// không" → gửi lệnh của đăng ký đó; lệnh lấy phạm vi bằng <see cref="TakeScope"/> (không còn phạm vi = lệnh gửi trùng → bỏ qua).
    /// <list type="bullet">
    /// <item>Sau U / UNDO / REDO: bỏ danh sách (U lùi được cả bước đồng bộ, không bị đồng bộ lại).</item>
    /// <item>Chỉ sửa TRONG PHIÊN: mở file đối tác sửa sẵn không tự áp — tab Đối tác › "Quét file đang mở".</item>
    /// </list>
    /// Chỉ chạy trên luồng chính của AutoCAD.
    /// </summary>
    public static class EditSync
    {
        private static readonly string[] UndoCommands = { "U", "UNDO", "REDO", "MREDO", "OOPS" };

        /// <summary>Lệnh gửi rồi mà quá lâu chưa chạy (bị hủy?) → cho gửi lại.</summary>
        private static readonly TimeSpan QueueTimeout = TimeSpan.FromSeconds(10);

        private static readonly List<Registration> Registrations = new List<Registration>();
        private static readonly Dictionary<Database, HashSet<long>> Pending = new Dictionary<Database, HashSet<long>>();
        private static readonly HashSet<Document> Attached = new HashSet<Document>();
        private static bool _running;

        /// <summary>
        /// Đăng ký: <paramref name="needsSync"/>(transaction đọc, bản vẽ, handle vừa sửa) → true thì gửi <paramref name="commandName"/>
        /// (lệnh TPA_*_AUTO của module). Đăng ký lại cùng tên lệnh = thay.
        /// </summary>
        public static void Register(string commandName, Func<Transaction, Database, ICollection<long>, bool> needsSync, Action<string, Exception>? onError = null)
        {
            if (string.IsNullOrEmpty(commandName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(commandName));
            }

            Registrations.RemoveAll(r => string.Equals(r.Command, commandName, StringComparison.OrdinalIgnoreCase));
            Registrations.Add(new Registration(commandName, needsSync ?? throw new ArgumentNullException(nameof(needsSync)), onError));
            Start();
        }

        public static void Unregister(string commandName)
        {
            Registrations.RemoveAll(r => string.Equals(r.Command, commandName, StringComparison.OrdinalIgnoreCase));
            if (Registrations.Count == 0)
            {
                Stop();
            }
        }

        /// <summary>Lấy (và xóa) phạm vi đã gửi cho <paramref name="commandName"/> trên <paramref name="db"/>; null = không có (lệnh gửi trùng).</summary>
        public static HashSet<long>? TakeScope(Database db, string commandName)
        {
            Registration? registration = Registrations.FirstOrDefault(r => string.Equals(r.Command, commandName, StringComparison.OrdinalIgnoreCase));
            if (db is null || registration is null || !registration.Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) entry))
            {
                return null;
            }

            registration.Queued.Remove(db);
            return entry.Scope;
        }

        private static void Start()
        {
            if (_running)
            {
                return;
            }

            _running = true;
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            AcApp.Idle += OnIdle;
        }

        private static void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            try
            {
                AcApp.Idle -= OnIdle;
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                foreach (Document doc in Attached.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            Attached.Clear();
            Pending.Clear();
        }

        private static void Attach(Document? doc)
        {
            if (doc is null || !Attached.Add(doc))
            {
                return;
            }

            doc.Database.ObjectModified += OnObjectChanged;
            doc.Database.ObjectAppended += OnObjectChanged;
            doc.Database.ObjectErased += OnObjectErased;
            doc.CommandEnded += OnCommandEnded;
        }

        private static void Detach(Document doc)
        {
            if (!Attached.Remove(doc))
            {
                return;
            }

            doc.Database.ObjectModified -= OnObjectChanged;
            doc.Database.ObjectAppended -= OnObjectChanged;
            doc.Database.ObjectErased -= OnObjectErased;
            doc.CommandEnded -= OnCommandEnded;
            Pending.Remove(doc.Database);
            foreach (Registration registration in Registrations)
            {
                registration.Queued.Remove(doc.Database);
            }
        }

        private static void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private static void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Detach(e.Document);
            }
        }

        private static void OnObjectChanged(object sender, ObjectEventArgs e) => SafeMark(sender as Database, e.DBObject);

        private static void OnObjectErased(object sender, ObjectErasedEventArgs e) => SafeMark(sender as Database, e.DBObject);

        /// <summary>Sự kiện của AutoCAD: không bao giờ để lỗi thoát ra (đọc đối tượng lúc COPY / UNDO có thể ném lỗi).</summary>
        private static void SafeMark(Database? db, DBObject? obj)
        {
            try
            {
                Mark(db, obj);
            }
            catch (System.Exception)
            {
                // Bỏ qua — lần sửa sau / gõ lệnh đồng bộ tay vẫn bắt được.
            }
        }

        /// <summary>Chỉ ghi handle (rẻ) — kiểm tra thật lúc rảnh. Bỏ qua thay đổi do lệnh TP-Arch và block không có dữ liệu.</summary>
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
                    return; // block thường
                }

                id = obj.ObjectId;
            }
            else if (obj is AttributeReference)
            {
                id = obj.OwnerId;
            }
            else if (obj is Curve && IsWallCarrier(obj))
            {
                id = obj.ObjectId; // nét tim tường nét rời mang dữ liệu (ADR-0021): MOVE / COPY / ERASE bằng lệnh AutoCAD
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

        /// <summary>Chỉ nét tim (XData mốc <see cref="Walls.WallEntities.CarrierApp"/>) — không theo dõi mọi polyline có dictionary (nhẹ, AGENTS.md mục 20).</summary>
        private static bool IsWallCarrier(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(Walls.WallEntities.CarrierApp))
            {
                return data != null;
            }
        }

        private static void OnCommandEnded(object sender, CommandEventArgs e)
        {
            try
            {
                if (sender is Document doc && UndoCommands.Contains((e.GlobalCommandName ?? string.Empty).ToUpperInvariant()))
                {
                    Pending.Remove(doc.Database);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        private static void OnIdle(object sender, EventArgs e)
        {
            try
            {
                CheckPending();
            }
            catch (System.Exception)
            {
                // Không để lỗi thoát ra AutoCAD (lỗi của từng đăng ký đã ghi log ở trong).
            }
        }

        private static void CheckPending()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || !Pending.TryGetValue(doc.Database, out HashSet<long>? scope) || scope.Count == 0
                || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            Database db = doc.Database;
            Pending.Remove(db);
            foreach (Registration registration in Registrations.ToList())
            {
                if (registration.Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) waiting))
                {
                    waiting.Scope.UnionWith(scope); // lệnh đã gửi, chưa chạy → gộp, không gửi trùng
                    if (DateTime.UtcNow - waiting.SentAt < QueueTimeout)
                    {
                        continue;
                    }

                    registration.Queued.Remove(db);
                }

                var mine = new HashSet<long>(scope);
                if (waiting.Scope != null)
                {
                    mine.UnionWith(waiting.Scope);
                }

                try
                {
                    bool needed;
                    // Chỉ đọc: KHÔNG khóa document (khóa lúc rảnh tạo bước UNDO rỗng → Ctrl+Z phải bấm nhiều lần — AGENTS.md mục 20).
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        needed = registration.NeedsSync(tr, db, mine); // chỉ đọc
                        tr.Commit();
                    }

                    if (needed)
                    {
                        registration.Queued[db] = (mine, DateTime.UtcNow);
                        doc.SendStringToExecute("_" + registration.Command + " ", true, false, false);
                    }
                }
                catch (System.Exception ex)
                {
                    registration.OnError?.Invoke("Lỗi khi kiểm tra đối tượng cần đồng bộ (" + registration.Command + ").", ex);
                }
            }
        }

        private sealed class Registration
        {
            public Registration(string command, Func<Transaction, Database, ICollection<long>, bool> needsSync, Action<string, Exception>? onError)
            {
                Command = command;
                NeedsSync = needsSync;
                OnError = onError;
            }

            public string Command { get; }

            public Func<Transaction, Database, ICollection<long>, bool> NeedsSync { get; }

            public Action<string, Exception>? OnError { get; }

            /// <summary>Phạm vi đã gửi lệnh mà lệnh chưa chạy + lúc gửi.</summary>
            public Dictionary<Database, (HashSet<long> Scope, DateTime SentAt)> Queued { get; } =
                new Dictionary<Database, (HashSet<long> Scope, DateTime SentAt)>();
        }
    }
}
