using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using CommandFlags = Autodesk.AutoCAD.Runtime.CommandFlags;
using CommandMethodAttribute = Autodesk.AutoCAD.Runtime.CommandMethodAttribute;
using TPArch.Core.Interop;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Đồng bộ sau khi người dùng sửa đối tượng của tool bằng lệnh AutoCAD thường (MOVE, COPY, ERASE, MIRROR, Properties, EATTEDIT…) — dùng
    /// chung cho mọi module (ADR-0011: I3 cửa, I4 tường, I5 cột / dầm / sàn). Nhớ handle block reference có dữ liệu (hoặc block chứa thuộc
    /// tính vừa sửa) bị đổi NGOÀI lệnh TPA_*; lúc AutoCAD rảnh, với mỗi đăng ký (<see cref="Register"/>) hỏi "trong số đó có cái cần đồng bộ
    /// không" → gửi lệnh của đăng ký đó; lệnh lấy phạm vi bằng <see cref="TakeScope"/> (không còn phạm vi = lệnh gửi trùng → bỏ qua).
    /// <list type="bullet">
    /// <item>Sau U / UNDO / REDO: bỏ danh sách (U lùi được cả bước đồng bộ, không bị đồng bộ lại). OOPS: chỉ block vừa đưa lại được đồng bộ (<see cref="WasRestored"/>).</item>
    /// <item>Ctrl+Z / Ctrl+Y một lần = cả thao tác: lệnh tool tự chạy sau lệnh người dùng (lệnh đồng bộ, <see cref="SendFollowUp"/>) gộp vào thao tác đó
    /// (Core <see cref="UndoGroups"/>) — U lùi bước tự chạy thì gửi thêm U lùi lệnh người dùng; MREDO tương tự.</item>
    /// <item>Chỉ sửa TRONG PHIÊN: mở file đối tác sửa sẵn không tự áp — tab Đối tác › "Quét file đang mở".</item>
    /// </list>
    /// Chỉ chạy trên luồng chính của AutoCAD.
    /// </summary>
    public static class EditSync
    {
        private static readonly string[] UndoCommands = { "U", "UNDO", "REDO", "MREDO" };

        /// <summary>Lệnh XÓA thật (TRIM / EXTEND: xén mất cả nét); lệnh khác làm mất một đối tượng (EXPLODE, JOIN, BLOCK…) là BIẾN nó thành thứ khác. Rỗng = LISP xóa.</summary>
        private static readonly HashSet<string> EraseCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { string.Empty, "ERASE", "CUTCLIP", "CUTBASE", "TRIM", "EXTEND" };

        /// <summary>Lệnh BIẾN đối tượng thành thứ khác của người dùng: mảnh rời, block, miền, khúc của nét khác, phần tử của dãy.</summary>
        private static readonly HashSet<string> BreakUpCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "EXPLODE", "XPLODE", "BLOCK", "-BLOCK", "WBLOCK", "-WBLOCK", "REGION", "JOIN", "PEDIT", "ARRAY", "-ARRAY", "ARRAYRECT", "ARRAYPOLAR", "ARRAYPATH",
        };

        /// <summary>Lệnh đóng block: để lại bản chèn tại chỗ (hộp BLOCK / WBLOCK, "Convert to block") = biến thành block của người dùng; không để lại gì (-BLOCK, -WBLOCK) = xóa khỏi bản vẽ.</summary>
        private static readonly HashSet<string> BlockCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "BLOCK", "-BLOCK", "WBLOCK", "-WBLOCK" };

        /// <summary>Lệnh mà OOPS lấy lại được thứ nó làm mất.</summary>
        private static readonly HashSet<string> OopsCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ERASE", "BLOCK", "-BLOCK", "WBLOCK", "-WBLOCK" };

        /// <summary>Lệnh tool tự gửi mà quá lâu chưa chạy → không còn coi là lệnh theo sau.</summary>
        private static readonly TimeSpan FollowUpTimeout = TimeSpan.FromSeconds(10);

        /// <summary>Lệnh gửi rồi mà quá lâu chưa chạy (bị hủy?) → cho gửi lại.</summary>
        private static readonly TimeSpan QueueTimeout = TimeSpan.FromSeconds(10);

        private static readonly List<Registration> Registrations = new List<Registration>();

        /// <summary>Lệnh phải xong trước mọi đăng ký khác (<see cref="RegisterFirst"/>).</summary>
        private static readonly List<Registration> FirstSteps = new List<Registration>();

        /// <summary>Lệnh chạy sau cùng (<see cref="RegisterLast"/>).</summary>
        private static readonly List<LastStep> LastSteps = new List<LastStep>();
        private static readonly Dictionary<Database, HashSet<long>> Pending = new Dictionary<Database, HashSet<long>>();
        private static readonly Dictionary<Database, DocState> Attached = new Dictionary<Database, DocState>();

        /// <summary>Lệnh vẽ lại chú thích (tạo đối tượng mới) — hoãn khi đang REFEDIT / BEDIT (đối tượng mới lọt vào block đang sửa, thấy 16/11).</summary>
        private static readonly HashSet<string> BlockEditDeferred = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Phạm vi của đăng ký bị hoãn lúc đang sửa block — gộp lại vào <see cref="Pending"/> khi đóng.</summary>
        private static readonly Dictionary<Database, HashSet<long>> Deferred = new Dictionary<Database, HashSet<long>>();

        /// <summary>Lệnh tool gửi sau khi đóng Block Editor / REFEDIT (đọc ngược block bị sửa — DV4 block cửa theo mẫu).</summary>
        private static readonly HashSet<string> AfterBlockEditCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Đối tượng xét lại sau khi đóng BEDIT / REFEDIT (<see cref="AfterBlockEdit(Func{Transaction, Database, IEnumerable{long}})"/>).</summary>
        private static readonly List<Func<Transaction, Database, IEnumerable<long>>> AfterBlockEditTouched = new List<Func<Transaction, Database, IEnumerable<long>>>();

        /// <summary>Bản vẽ vừa đóng Block Editor / REFEDIT (BCLOSE / REFCLOSE xong) — lúc rảnh gửi <see cref="AfterBlockEditCommands"/>.</summary>
        private static readonly HashSet<Database> BlockEditClosed = new HashSet<Database>();
        /// <summary>Dấu XData của nét mang dữ liệu module tự khai (<see cref="TrackCurves"/>) — sửa nét có dấu này cũng vào phạm vi đồng bộ.</summary>
        private static readonly HashSet<string> CurveApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Dấu XData của nét mà module tự nhận lại sau OOPS (<see cref="TrackCurves"/> với restorable).</summary>
        private static readonly HashSet<string> RestorableCurveApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string>? _toolCommands;
        private static HashSet<string>? _noUndoCommands;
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

        /// <summary>
        /// Lệnh tool phải chạy xong TRƯỚC khi hỏi các đăng ký khác: người dùng dời, xoay cả một khối tầng đang đóng thì nội dung trong định nghĩa phải về đúng chỗ đã, rồi tường, cột, phòng
        /// mới đọc. Lượt rảnh đó chỉ gửi lệnh này; phạm vi để nguyên cho lượt sau, kèm những món lệnh khai bằng <see cref="Queue"/>. Mỗi lượt sửa lệnh chạy nhiều nhất một lần.
        /// </summary>
        public static void RegisterFirst(string commandName, Func<Transaction, Database, ICollection<long>, bool> needed, Action<string, Exception>? onError = null)
        {
            if (string.IsNullOrEmpty(commandName))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(commandName));
            }

            UnregisterFirst(commandName);
            FirstSteps.Add(new Registration(commandName, needed ?? throw new ArgumentNullException(nameof(needed)), onError));
            Start();
        }

        public static void UnregisterFirst(string commandName) => FirstSteps.RemoveAll(r => string.Equals(r.Command, commandName, StringComparison.OrdinalIgnoreCase));

        /// <summary>Lệnh tool vừa làm thay người dùng một phép sửa (dời nội dung khối tầng theo khối): các món này coi như người dùng vừa sửa, lượt rảnh tới các đăng ký xét tiếp.</summary>
        public static void Queue(Transaction tr, Database db, IEnumerable<long> handles)
        {
            if (!Pending.TryGetValue(db, out HashSet<long>? scope))
            {
                Pending[db] = scope = new HashSet<long>();
            }

            Attached.TryGetValue(db, out DocState? state);
            foreach (long handle in handles)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if ((obj is BlockReference || obj is Curve) && Watched(obj, false))
                {
                    scope.Add(handle);
                }

                if (obj is BlockReference || obj is Curve)
                {
                    state?.Touching.Add(handle);
                }
            }
        }

        /// <summary>
        /// Lệnh tool tự chạy SAU CÙNG: khi bản vẽ rảnh và mọi lệnh đồng bộ của lượt đó đã xong mà <paramref name="waiting"/> còn việc (vd. phòng tính lại theo tường vừa kéo). Lệnh đồng bộ nào làm
        /// luôn việc đó thì thôi, không thêm bước nào.
        /// </summary>
        /// <param name="waiting">Còn việc ghi sổ (<see cref="Session{T}"/>) — hỏi mỗi lần rảnh nên phải rất rẻ.</param>
        /// <param name="needed">Có gì phải sửa thật không (chỉ đọc). false → module tự xóa sổ, không gửi lệnh.</param>
        public static void RegisterLast(string commandName, Func<Database, bool> waiting, Func<Transaction, Database, bool> needed, Action<string, Exception>? onError = null)
        {
            LastSteps.RemoveAll(s => string.Equals(s.Command, commandName, StringComparison.OrdinalIgnoreCase));
            LastSteps.Add(new LastStep(commandName, waiting ?? throw new ArgumentNullException(nameof(waiting)), needed ?? throw new ArgumentNullException(nameof(needed)), onError));
            Start();
        }

        public static void UnregisterLast(string commandName) => LastSteps.RemoveAll(s => string.Equals(s.Command, commandName, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Khai báo lệnh tool tự chạy phải HOÃN khi đang REFEDIT / BEDIT (vẽ lại chú thích: đối tượng mới sẽ bị AutoCAD đưa vào block đang sửa). Lệnh khác (áp grip, đồng
        /// bộ tường…) vẫn chạy — sửa đúng đối tượng trong block.
        /// </summary>
        public static void DeferDuringBlockEdit(string commandName)
        {
            if (!string.IsNullOrEmpty(commandName))
            {
                BlockEditDeferred.Add(commandName);
            }
        }

        /// <summary>
        /// Khai báo lệnh tool gửi (theo sau, Ctrl+Z một lần lùi cả hai) mỗi khi người dùng đóng Block Editor (BCLOSE) / REFEDIT (REFCLOSE) — lệnh tự kiểm có block của mình bị
        /// sửa không (rẻ: chỉ đọc định nghĩa có dữ liệu tool). Sự kiện chỉ ghi nhớ bản vẽ, không đọc gì (AGENTS.md mục 33).
        /// </summary>
        public static void AfterBlockEdit(string commandName)
        {
            if (!string.IsNullOrEmpty(commandName))
            {
                AfterBlockEditCommands.Add(commandName);
                Start();
            }
        }

        /// <summary>
        /// Khai báo đối tượng phải xét lại sau khi người dùng đóng BEDIT / REFEDIT: nét trong khối đổi mà bản chèn không báo sửa. Handle trả về vào phạm vi như vừa sửa bằng lệnh AutoCAD, <c>NeedsSync</c> của
        /// module quyết định có phải đồng bộ không (chỉ đọc).
        /// </summary>
        public static void AfterBlockEdit(Func<Transaction, Database, IEnumerable<long>> touched)
        {
            if (touched != null)
            {
                AfterBlockEditTouched.Add(touched);
                Start();
            }
        }

        public static void StopAfterBlockEdit(Func<Transaction, Database, IEnumerable<long>> touched) => AfterBlockEditTouched.Remove(touched);

        /// <summary>
        /// Theo dõi thêm nét (Curve) và block mang dấu XData <paramref name="xdataApp"/> — vd. trục cos (06/12), thân cửa trên mặt cắt (25/12): grip / MOVE / STRETCH / COPY / ERASE → handle vào
        /// phạm vi. Sự kiện chỉ đọc XData (rẻ, AGENTS.md mục 33).
        /// </summary>
        /// <param name="restorable">Nét OOPS đưa lại cũng vào phạm vi (<see cref="WasRestored"/>) — module tự vẽ bù phần đi theo; mặc định nét đưa lại để yên như sau U.</param>
        public static void TrackCurves(string xdataApp, bool restorable = false)
        {
            if (!string.IsNullOrEmpty(xdataApp))
            {
                CurveApps.Add(xdataApp);
                if (restorable)
                {
                    RestorableCurveApps.Add(xdataApp);
                }
            }
        }

        /// <summary>Nét mang dấu <paramref name="xdataApp"/> được OOPS đưa lại cũng vào phạm vi (<see cref="WasRestored"/>) — cho nét bộ theo dõi đã tự nhận ra (vùng gộp tường).</summary>
        public static void RestoreCurves(string xdataApp)
        {
            if (!string.IsNullOrEmpty(xdataApp))
            {
                RestorableCurveApps.Add(xdataApp);
            }
        }

        /// <summary>Thay đổi của lệnh trước còn chờ, chưa tới lúc rảnh để đồng bộ (LISP / menu chạy nhiều lệnh liền nhau).</summary>
        public static bool HasPending(Database db) => Pending.TryGetValue(db, out HashSet<long>? scope) && scope.Count > 0;

        /// <summary>
        /// Người dùng vừa sửa mà còn lệnh đồng bộ đã gửi chưa chạy: dữ liệu của món vừa sửa (tường, cửa…) còn là số cũ. Kéo cả trục lẫn tường thì lệnh của trục chạy trước, lúc đó
        /// đừng so chỗ của thứ khác với tường.
        /// </summary>
        public static bool IsBehind(Database db) =>
            HasPending(db) || Registrations.Concat(FirstSteps).Any(r => r.Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) sent) && DateTime.UtcNow - sent.SentAt < QueueTimeout);

        /// <summary>
        /// Mọi nét và block (cả đồ của người dùng, không chỉ đồ của tool) vừa đổi cùng lượt với phạm vi đang đồng bộ — để biết người dùng chỉ sửa một món hay kéo cả cụm.
        /// </summary>
        public static IReadOnlyCollection<long> Touched(Database db) => Attached.TryGetValue(db, out DocState? state) ? state.Touched : (IReadOnlyCollection<long>)Array.Empty<long>();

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
            Registration? registration = Registrations.Concat(FirstSteps).FirstOrDefault(r => string.Equals(r.Command, commandName, StringComparison.OrdinalIgnoreCase));
            if (db is null || registration is null || !registration.Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) entry))
            {
                return null;
            }

            registration.Queued.Remove(db);
            KeepStep(db);
            return entry.Scope;
        }

        /// <summary>
        /// Lệnh tool tự chạy phải luôn để lại thay đổi trong bản vẽ: có lượt nó chỉ báo "giữ hình bạn sửa" hoặc lỗi giữa chừng, bước UNDO của nó rỗng thì sổ không phân biệt được với một lần
        /// cuộn chuột (Core <see cref="UndoGroups.Undo"/>) và người dùng phải bấm Ctrl+Z hai lần. Ghi một số đếm, không mang dữ liệu.
        /// </summary>
        private static void KeepStep(Database db)
        {
            if (!Attached.TryGetValue(db, out DocState? state) || state.KeptStep == state.Step)
            {
                return; // lệnh đang chạy đã ghi rồi
            }

            state.KeptStep = state.Step;
            try
            {
                db.Run(tr =>
                {
                    var named = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                    if (named.Contains(UndoGroups.StepKey) && tr.GetObject(named.GetAt(UndoGroups.StepKey), OpenMode.ForWrite) is Xrecord step)
                    {
                        using (ResultBuffer? last = step.Data)
                        {
                            int count = last?.AsArray().Where(v => v.Value is int).Select(v => (int)v.Value).FirstOrDefault() ?? 0;
                            using (var next = new ResultBuffer(new TypedValue((int)DxfCode.Int32, count == int.MaxValue ? 0 : count + 1)))
                            {
                                step.Data = next;
                            }
                        }

                        return;
                    }

                    named.UpgradeOpen();
                    using (var first = new ResultBuffer(new TypedValue((int)DxfCode.Int32, 1)))
                    {
                        var made = new Xrecord { Data = first };
                        named.SetAt(UndoGroups.StepKey, made);
                        tr.AddNewlyCreatedDBObject(made, true);
                    }
                });
            }
            catch (System.Exception)
            {
                // Không ghi được thì chỉ mất việc gộp bước Ctrl+Z.
            }
        }

        /// <summary>
        /// Gọi ở ĐẦU mọi lệnh của tool (khung <c>Run</c> của từng module). Lệnh đang chạy do tool tự gửi (<see cref="SendFollowUp"/>) thì để lại số đếm: có lượt nó xem xong thấy
        /// không phải sửa gì (bảng thống kê đã đúng), bước UNDO rỗng thì Ctrl+Z một lần chỉ lùi được chính nó. Lệnh người dùng tự bấm: không đụng gì.
        /// </summary>
        public static void KeepFollowUp(Document? doc)
        {
            if (doc != null && Attached.TryGetValue(doc.Database, out DocState? state)
                && state.Expected.Any(x => string.Equals(x.Command, state.Running, StringComparison.OrdinalIgnoreCase)))
            {
                KeepStep(doc.Database);
            }
        }

        /// <summary>
        /// Gửi lệnh tool tự chạy NGAY SAU thao tác của người dùng (cập nhật bảng, phòng, áp grip…) — Ctrl+Z / Ctrl+Y coi nó cùng thao tác vừa
        /// rồi (một lần bấm lùi / làm lại cả hai). Lệnh người dùng tự bấm (nút ⟳…) thì gửi như thường, KHÔNG qua đây. Lệnh gửi qua đây (và lệnh <see cref="Register"/>)
        /// PHẢI có <c>CommandFlags.UsePickSet | CommandFlags.Redraw</c> — không thì AutoCAD xóa lựa chọn của người dùng và mini panel tắt (lỗi 11/11).
        /// </summary>
        public static void SendFollowUp(Document doc, string commandName, bool activate = true)
        {
            if (doc is null || string.IsNullOrEmpty(commandName) || (BlockEditDeferred.Contains(commandName) && BlockEditState.IsEditing()))
            {
                return; // đang REFEDIT / BEDIT: nét tool vẽ lại sẽ lọt vào block đang sửa — bên gọi kiểm lại sau lệnh kế (REFCLOSE)
            }

            Attached.TryGetValue(doc.Database, out DocState? state);
            try
            {
                state?.Expected.Add((commandName, DateTime.UtcNow));
                doc.SendStringToExecute("_" + commandName + " ", activate, false, false);
            }
            catch (System.Exception)
            {
                state?.Expected.RemoveAll(x => string.Equals(x.Command, commandName, StringComparison.OrdinalIgnoreCase)); // AutoCAD đang đóng bản vẽ
            }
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
                foreach (DocState state in Attached.Values.ToList())
                {
                    Detach(state.Doc);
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
            if (doc is null || Attached.ContainsKey(doc.Database))
            {
                return;
            }

            Attached[doc.Database] = new DocState(doc);
            doc.Database.ObjectModified += OnObjectChanged;
            doc.Database.ObjectAppended += OnObjectChanged;
            doc.Database.ObjectErased += OnObjectErased;
            doc.Database.ObjectUnappended += OnObjectChanged;
            doc.Database.ObjectReappended += OnObjectChanged;
            doc.Editor.PromptedForInteger += OnPromptedForInteger;
            doc.Editor.PromptedForKeyword += OnPromptedForKeyword;
            doc.CommandWillStart += OnCommandWillStart;
            doc.CommandEnded += OnCommandEnded;
            doc.CommandCancelled += OnCommandEnded;
            doc.CommandFailed += OnCommandEnded;
            doc.LispWillStart += OnLispWillStart;
            doc.LispEnded += OnLispEnded;
            doc.LispCancelled += OnLispEnded;
        }

        private static void Detach(Document doc)
        {
            if (!Attached.Remove(doc.Database))
            {
                return;
            }

            BlockEditClosed.Remove(doc.Database);

            doc.Database.ObjectModified -= OnObjectChanged;
            doc.Database.ObjectAppended -= OnObjectChanged;
            doc.Database.ObjectErased -= OnObjectErased;
            doc.Database.ObjectUnappended -= OnObjectChanged;
            doc.Database.ObjectReappended -= OnObjectChanged;
            doc.Editor.PromptedForInteger -= OnPromptedForInteger;
            doc.Editor.PromptedForKeyword -= OnPromptedForKeyword;
            doc.CommandWillStart -= OnCommandWillStart;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.CommandFailed -= OnCommandEnded;
            doc.LispWillStart -= OnLispWillStart;
            doc.LispEnded -= OnLispEnded;
            doc.LispCancelled -= OnLispEnded;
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

        private static void OnObjectChanged(object sender, ObjectEventArgs e)
        {
            NoteChange(sender as Database, e.DBObject);
            SafeMark(sender as Database, e.DBObject);
        }

        private static void OnObjectErased(object sender, ObjectErasedEventArgs e)
        {
            NoteChange(sender as Database, e.DBObject);
            SafeMark(sender as Database, e.DBObject, erasing: true);
            if (e.Erased && e.DBObject is BlockReference gone)
            {
                KeepForOops(sender as Database, gone);
            }
        }

        /// <summary>Bản chèn vừa mất vì ERASE / đóng block: OOPS còn đưa lại được (chỉ của lệnh xóa SAU CÙNG) nên định nghĩa của nó phải còn.</summary>
        private static void KeepForOops(Database? db, BlockReference gone)
        {
            try
            {
                if (db is null || !Attached.TryGetValue(db, out DocState? state) || !OopsCommands.Contains(state.Doc.CommandInProgress ?? string.Empty))
                {
                    return;
                }

                if (state.OopsStep != state.Step)
                {
                    state.OopsStep = state.Step;
                    state.OopsDefinitions.Clear();
                }

                state.OopsDefinitions.Add(gone.BlockTableRecord);
                if (gone.IsDynamicBlock)
                {
                    state.OopsDefinitions.Add(gone.DynamicBlockTableRecord);
                }
            }
            catch (System.Exception)
            {
                // Đối tượng đang lùi / đang đóng bản vẽ: bỏ qua.
            }
        }

        /// <summary>
        /// Block này còn có thể có bản chèn trở lại bằng OOPS (người dùng vừa xóa) hoặc do tool đưa về (<see cref="NoteRemoved"/>) → chưa được dọn: bản chèn về mà mất định nghĩa thì vô hình, mọi lệnh
        /// đọc nó đều lỗi (robot 26/12: xóa tên phòng rồi OOPS).
        /// </summary>
        public static bool MayComeBack(ObjectId blockId) =>
            !blockId.IsNull && Attached.TryGetValue(blockId.Database, out DocState? state) && (state.OopsDefinitions.Contains(blockId) || state.RemovedDefinitions.Contains(blockId));

        /// <summary>Sửa bản vẽ NGOÀI lệnh (palette, Properties, LISP…) = bước UNDO sổ không biết → quên sổ (lùi như AutoCAD thường).</summary>
        private static void NoteChange(Database? db, DBObject? obj)
        {
            try
            {
                if (db is null || !Attached.TryGetValue(db, out DocState? state))
                {
                    return;
                }

                if (state.Depth > 0)
                {
                    state.CommandChanged = true;
                    return;
                }

                if (obj is DrawOrderTable || obj is DimStyleTableRecord || obj is LinetypeTableRecord || obj is BlockTableRecord)
                {
                    // Đồ tạm của AutoCAD (kích thước động lúc kéo tay nắm polyline: tạo ngay lúc bấm, xóa sau khi lệnh đã xong — robot 26/12), không phải một bước UNDO. Người dùng thêm, sửa
                    // hình thì chính hình đó cũng báo.
                    return;
                }

                if (state.CommandTail && (obj is Hatch || obj is Curve || obj is MLeader))
                {
                    return; // AutoCAD tự cập nhật sau CommandEnded (đo 10/11; 24/12: gỡ liên kết hatch khỏi nét bao vừa xóa) — thuộc bước của lệnh vừa xong
                }

                if (state.InLisp)
                {
                    state.LispChanged = true;
                }
                else if (string.IsNullOrEmpty(state.Doc.CommandInProgress))
                {
                    state.Groups.Forget();
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        /// <summary>Sự kiện của AutoCAD: không bao giờ để lỗi thoát ra (đọc đối tượng lúc COPY / UNDO có thể ném lỗi).</summary>
        private static void SafeMark(Database? db, DBObject? obj, bool erasing = false)
        {
            try
            {
                Mark(db, obj, erasing);
            }
            catch (System.Exception)
            {
                // Bỏ qua — lần sửa sau / gõ lệnh đồng bộ tay vẫn bắt được.
            }
        }

        /// <summary>Chỉ ghi handle (rẻ) — kiểm tra thật lúc rảnh. Bỏ qua thay đổi do lệnh TP-Arch và block không có dữ liệu.</summary>
        /// <param name="erasing">Vừa bị xóa / vừa về lại. Hatch chỉ xét lúc này: hatch liên kết tự chạy theo nét ở mọi lần sửa, không phải người dùng sửa nó.</param>
        private static void Mark(Database? db, DBObject? obj, bool erasing)
        {
            if (db is null || obj is null || !(obj is BlockReference || obj is AttributeReference || obj is Curve || (erasing && obj is Hatch)))
            {
                return;
            }

            // Lệnh TP-Arch tự vẽ lại → bỏ qua TRƯỚC khi đọc XData (lệnh tool sửa hàng trăm đối tượng — nhẹ, AGENTS.md mục 20).
            Document? doc = AcApp.DocumentManager.GetDocument(db);
            string command = doc?.CommandInProgress ?? string.Empty;
            if (command.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (Attached.TryGetValue(db, out DocState? state))
            {
                if (state.CommandTail && state.ToolEnded && !state.InLisp && command.Length == 0)
                {
                    return; // AutoCAD tự gỡ liên kết hatch khỏi nét tool vừa xóa (sau CommandEnded): không phải người dùng sửa
                }

                if (!(obj is AttributeReference || obj is Hatch))
                {
                    state.Touching.Add(obj.Handle.Value);
                }
            }

            if (!Watched(obj, erasing))
            {
                return;
            }

            ObjectId id = obj is AttributeReference ? obj.OwnerId : obj.ObjectId;
            if (id.IsNull)
            {
                return;
            }

            if (!Pending.TryGetValue(db, out HashSet<long>? scope))
            {
                Pending[db] = scope = new HashSet<long>();
            }

            scope.Add(id.Handle.Value);
        }

        /// <summary>Món này mang dữ liệu của tool (hay là thuộc tính của block): sửa nó thì phải xét đồng bộ. Block thường, nét thường → không.</summary>
        /// <param name="erasing">Vừa bị xóa / vừa về lại: chỉ lúc này mới xét hatch.</param>
        private static bool Watched(DBObject obj, bool erasing)
        {
            switch (obj)
            {
                case AttributeReference _:
                    return true;
                case BlockReference _:
                    return !obj.ExtensionDictionary.IsNull || HasCurveApp(obj);
                case Curve _:
                    // Nét tim tường nét rời mang dữ liệu (ADR-0021) / nét trục Polyline (27/11): MOVE / COPY / ERASE / STRETCH; biên / lỗ vùng gộp tường: grip / STRETCH / MOVE / ERASE / COPY (W4).
                    return IsWallCarrier(obj) || Walls.WallEntities.RegionLoopTag(obj) != null || Grids.GridAxisCarrier.Is(obj) || Grids.GridAxisCarrier.IsLeader(obj) || HasCurveApp(obj);
                case Hatch _:
                    return erasing && Walls.WallEntities.RegionTag(obj) != null; // hatch tường: phóng gần rồi bấm vào thân tường là bấm trúng nó
                default:
                    return false;
            }
        }

        private static bool HasCurveApp(DBObject obj) => HasApp(obj, CurveApps);

        private static bool HasApp(DBObject obj, HashSet<string> apps)
        {
            foreach (string app in apps)
            {
                using (ResultBuffer? data = obj.GetXDataForApplication(app))
                {
                    if (data != null)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Chỉ nét tim (XData mốc <see cref="Walls.WallEntities.CarrierApp"/>) — không theo dõi mọi polyline có dictionary (nhẹ, AGENTS.md mục 20).</summary>
        private static bool IsWallCarrier(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(Walls.WallEntities.CarrierApp))
            {
                return data != null;
            }
        }

        private static void OnCommandWillStart(object sender, CommandEventArgs e)
        {
            try
            {
                if (!(sender is Document doc) || !Attached.TryGetValue(doc.Database, out DocState? state))
                {
                    return;
                }

                if (state.Depth == 0)
                {
                    if (!UndoCommands.Contains((e.GlobalCommandName ?? string.Empty).ToUpperInvariant()))
                    {
                        ForgetReturned(state); // U / REDO chỉ đi tới đi lui giữa các bước cũ
                    }

                    state.CommandChanged = false;
                    state.RedoSteps = 0;
                    state.Running = e.GlobalCommandName ?? string.Empty;
                    state.Step++;
                    state.NextHandle = doc.Database.Handseed.Value;
                    if (!state.InLisp && ViewMoved(state))
                    {
                        // Cuộn chuột / pan từ lệnh trước tới giờ: AutoCAD ghi một bước (INTELLIZOOM), không qua sự kiện lệnh.
                        if ((UndoControl() & UndoCombineZoom) != 0)
                        {
                            state.Groups.View();
                        }
                        else
                        {
                            state.Groups.Forget(); // mỗi nấc cuộn một bước — không đếm được
                        }
                    }
                }

                state.Depth++;
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        private const int UndoOn = 1;
        private const int UndoOneCommand = 2;
        private const int UndoGroupActive = 8;
        private const int UndoCombineZoom = 16;

        private static int UndoControl()
        {
            try
            {
                return Convert.ToInt32(AcApp.GetSystemVariable("UNDOCTL"));
            }
            catch (System.Exception)
            {
                return 0;
            }
        }

        /// <summary>Tâm / cỡ khung nhìn của bản vẽ đang mở (VIEWCTR, VIEWSIZE); null nếu không phải bản vẽ đang mở.</summary>
        private static double[]? CurrentView(DocState state)
        {
            if (!ReferenceEquals(AcApp.DocumentManager.MdiActiveDocument, state.Doc))
            {
                return null;
            }

            var center = (Point3d)AcApp.GetSystemVariable("VIEWCTR");
            return new[] { center.X, center.Y, Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE")) };
        }

        private static bool ViewMoved(DocState state)
        {
            double[]? now = CurrentView(state);
            double[]? last = state.LastView;
            if (now is null || last is null)
            {
                return false;
            }

            double tolerance = Math.Max(Math.Abs(last[2]), 1) * 1e-6;
            return Math.Abs(now[0] - last[0]) > tolerance || Math.Abs(now[1] - last[1]) > tolerance || Math.Abs(now[2] - last[2]) > tolerance;
        }

        /// <summary>Lệnh đóng block vừa xong có để lại bản chèn mới tại chỗ (nó là đối tượng sau cùng của bản vẽ).</summary>
        private static bool LeftBlock(DocState state)
        {
            ObjectId last = Autodesk.AutoCAD.Internal.Utils.EntLast();
            return last.IsValid && last.Handle.Value >= state.NextHandle && last.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference)));
        }

        /// <summary>Lệnh xong / hủy / lỗi (AutoCAD vẫn ghi bước UNDO cho lệnh hủy giữa chừng).</summary>
        private static void OnCommandEnded(object sender, CommandEventArgs e)
        {
            try
            {
                if (!(sender is Document doc))
                {
                    return;
                }

                string name = (e.GlobalCommandName ?? string.Empty).ToUpperInvariant();
                if (!name.StartsWith("TPA_", StringComparison.Ordinal) && Attached.TryGetValue(doc.Database, out DocState? running) && running.Depth <= 1)
                {
                    running.LastCommand = BlockCommands.Contains(name) && !LeftBlock(running) ? "ERASE" : name; // lệnh đồng bộ của tool chạy xen giữa không tính
                }

                if (UndoCommands.Contains(name))
                {
                    Pending.Remove(doc.Database);
                }
                else if (name == "OOPS")
                {
                    KeepRestored(doc.Database);
                }

                if ((name == "BCLOSE" || name == "REFCLOSE") && AfterBlockEditCommands.Count + AfterBlockEditTouched.Count > 0)
                {
                    BlockEditClosed.Add(doc.Database);
                }

                if (Attached.TryGetValue(doc.Database, out DocState? state))
                {
                    state.CommandTail = true; // AutoCAD còn cập nhật hatch liên kết / leader / thứ tự vẽ SAU CommandEnded — vẫn thuộc bước của lệnh
                    state.ToolEnded = name.StartsWith("TPA_", StringComparison.Ordinal);
                    try
                    {
                        TrackUndo(state, name);
                    }
                    catch (System.Exception)
                    {
                        state.Groups.ClearChain(); // lỗi giữa chừng → sổ có thể lệch: quên, lùi như AutoCAD thường
                        state.Groups.Forget();
                    }
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        /// <summary>Block vừa được OOPS đưa lại: bước đồng bộ lúc xóa đã chạy (tường đã bỏ cửa này…) nên module phải nhận lại, không coi là đồ thừa. Hết hiệu lực ở <see cref="ForgetRestored"/>.</summary>
        public static bool WasRestored(Database db, long handle) => Attached.TryGetValue(db, out DocState? state) && state.Restored.Contains(handle);

        public static void ForgetRestored(Database db)
        {
            if (Attached.TryGetValue(db, out DocState? state))
            {
                state.Restored.Clear();
            }
        }

        /// <summary>Module đã nhận lại ĐÚNG đối tượng này (đối tượng OOPS khác của module khác vẫn còn chờ) — lần sửa sau của nó là sửa thường.</summary>
        public static void ForgetRestored(Database db, long handle)
        {
            if (Attached.TryGetValue(db, out DocState? state))
            {
                state.Restored.Remove(handle);
            }
        }

        /// <summary>
        /// Lệnh AutoCAD vừa xong (cấp ngoài cùng, chữ HOA, không gạch dưới); biểu thức LISP tự sửa bản vẽ → rỗng. Module đọc trong lệnh đồng bộ để biết nét biến mất vì XÓA hay vì EXPLODE / JOIN /
        /// BLOCK… (giữ phần đi theo). Đóng block mà không để lại gì tại chỗ (-BLOCK, -WBLOCK) → "ERASE".
        /// </summary>
        public static string LastCommand(Database db) => Attached.TryGetValue(db, out DocState? state) ? state.LastCommand : string.Empty;

        /// <summary><paramref name="command"/> (<see cref="LastCommand"/>) là lệnh xóa thật, không phải EXPLODE / JOIN / BLOCK…</summary>
        public static bool IsErase(string? command) => EraseCommands.Contains(command ?? string.Empty);

        /// <summary><paramref name="command"/> (<see cref="LastCommand"/>) tách / gộp đối tượng thành thứ khác của người dùng (EXPLODE, đóng block, JOIN…): tool thôi quản, không vẽ lại thứ cũ đè lên.</summary>
        public static bool IsBreakUp(string? command) => BreakUpCommands.Contains(command ?? string.Empty);

        /// <summary>
        /// TOOL vừa tự xóa <paramref name="part"/> vì người dùng xóa thứ nó gắn vào (bóng theo trục, neo theo lưới…). Người dùng đưa phần của họ trở lại (OOPS, cắt rồi dán) → module lấy lại đúng
        /// đối tượng cũ (<see cref="Removed"/>), không vẽ cái mới: chỗ dời, layer, chữ người dùng đã sửa còn nguyên.
        /// </summary>
        public static void NoteRemoved(Database db, string bimId, DBObject part)
        {
            if (!string.IsNullOrEmpty(bimId) && Attached.TryGetValue(db, out DocState? state))
            {
                state.Removed[bimId] = part.ObjectId;
                if (part is BlockReference insert)
                {
                    state.RemovedDefinitions.Add(insert.BlockTableRecord);
                }
            }
        }

        /// <summary>Bản vẽ đang mở trong AutoCAD (có theo dõi sửa, OOPS được) — không phải file đọc ngầm.</summary>
        public static bool IsWatched(Database db) => Attached.ContainsKey(db);

        /// <summary>Đối tượng mã <paramref name="bimId"/> mà TOOL đã tự xóa và vẫn đang xóa; không có (người dùng xóa, bản vẽ đọc ngầm) → Null.</summary>
        public static ObjectId Removed(Database db, string bimId) =>
            Attached.TryGetValue(db, out DocState? state) && state.Removed.TryGetValue(bimId ?? string.Empty, out ObjectId id) && id.IsErased ? id : ObjectId.Null;

        /// <summary>Lệnh mới bắt đầu mà thứ tool từng xóa đang có trên bản vẽ (OOPS, U đã đưa lại): từ lệnh này nó mất đi là do người dùng xóa.</summary>
        private static void ForgetReturned(DocState state)
        {
            foreach (string key in state.Removed.Where(r => !r.Value.IsErased).Select(r => r.Key).ToList())
            {
                state.Removed.Remove(key);
            }
        }

        /// <summary>Sổ tay riêng của module cho bản vẽ đang mở, bỏ khi đóng bản vẽ; bản vẽ không mở trong AutoCAD (file đối tác đọc ngầm) → sổ rỗng dùng một lần.</summary>
        public static T Session<T>(Database db) where T : class, new()
        {
            if (!Attached.TryGetValue(db, out DocState? state))
            {
                return new T();
            }

            if (!state.Session.TryGetValue(typeof(T), out object? notes))
            {
                state.Session[typeof(T)] = notes = new T();
            }

            return (T)notes;
        }

        /// <summary>OOPS: chỉ block và nét module tự nhận lại đi tiếp vào đồng bộ; nét khác đưa lại (vùng tường…) để yên như sau U.</summary>
        private static void KeepRestored(Database db)
        {
            if (!Pending.TryGetValue(db, out HashSet<long>? back))
            {
                return;
            }

            back.RemoveWhere(h => !IsBlock(db, h) && !IsRestorableCurve(db, h));
            if (Attached.TryGetValue(db, out DocState? state))
            {
                state.Restored.UnionWith(back);
            }
        }

        private static bool IsBlock(Database db, long handle) =>
            db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference)));

        private static bool IsRestorableCurve(Database db, long handle)
        {
            if (RestorableCurveApps.Count == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return false;
            }

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                bool result = (obj is Curve || obj is Hatch) && HasApp(obj, RestorableCurveApps);
                tr.Commit();
                return result;
            }
        }

        /// <summary>Ghi sổ <see cref="UndoGroups"/>; U / MREDO lùi / làm lại dở thao tác → gửi nốt.</summary>
        private static void TrackUndo(DocState state, string name)
        {
            state.Depth = Math.Max(0, state.Depth - 1);
            bool followUp = TakeExpected(state, name) || Registrations.Any(r => string.Equals(r.Command, name, StringComparison.OrdinalIgnoreCase));
            if (state.InLisp)
            {
                state.LispChanged = true; // lệnh gọi từ LISP — không biết AutoCAD gộp mấy bước
                return;
            }

            if (state.Depth > 0)
            {
                return; // lệnh lồng (gõ xuyên lệnh) thuộc bước của lệnh ngoài
            }

            bool changed = state.CommandChanged;
            int control = UndoControl();
            // UNDO tắt / chỉ một bước / đang mở nhóm UNDO BEgin (script…) — AutoCAD không ghi từng lệnh → không nối, quên sổ.
            bool plain = (control & UndoOn) == 0 || (control & (UndoOneCommand | UndoGroupActive)) != 0;
            string? send = null;
            switch (name)
            {
                case "U":
                    int undo = state.Groups.Undo(changed); // luôn qua sổ: U do sổ gửi phải được trừ
                    if (undo > 0)
                    {
                        send = string.Concat(Enumerable.Repeat("_U ", undo));
                    }

                    break;
                case "REDO":
                case "MREDO":
                    // Ctrl+Y = MREDO 1; MREDO n / All / Last không biết làm lại mấy bước → quên. REDO luôn một lần U.
                    int redo = state.Groups.Redo(changed, name == "REDO" ? 1 : state.RedoSteps);
                    if (redo > 0)
                    {
                        send = "_MREDO " + redo + " ";
                    }

                    break;
                case "UNDO":
                    state.Groups.Forget(); // UNDO có số / Back / Mark — không biết lùi mấy bước
                    break;
                default:
                    if (!IsNoUndoCommand(name))
                    {
                        state.Groups.Step(followUp, changed);
                    }

                    break;
            }

            if (plain)
            {
                state.Groups.ClearChain();
                state.Groups.Forget();
            }
            else if (send != null)
            {
                try
                {
                    state.Doc.SendStringToExecute(send, true, false, false);
                }
                catch (System.Exception)
                {
                    state.Groups.ClearChain();
                    state.Groups.Forget();
                }
            }

            state.LastView = CurrentView(state) ?? state.LastView;
        }

        /// <summary>Số bước người dùng nhập cho MREDO (Ctrl+Y gửi "_mredo 1"); All / Last = không biết.</summary>
        private static void OnPromptedForInteger(object sender, PromptIntegerResultEventArgs e)
        {
            try
            {
                if (sender is Editor ed && Attached.TryGetValue(ed.Document.Database, out DocState? state) && IsRedoPrompt(state))
                {
                    state.RedoSteps = e.Result.Status == PromptStatus.OK ? e.Result.Value : 0;
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        private static void OnPromptedForKeyword(object sender, PromptStringResultEventArgs e)
        {
            try
            {
                if (sender is Editor ed && Attached.TryGetValue(ed.Document.Database, out DocState? state) && IsRedoPrompt(state))
                {
                    state.RedoSteps = int.TryParse(e.Result.StringResult, out int steps) ? steps : 0;
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        private static bool IsRedoPrompt(DocState state) =>
            string.Equals(state.Doc.CommandInProgress, "MREDO", StringComparison.OrdinalIgnoreCase);

        private static bool TakeExpected(DocState state, string name)
        {
            DateTime now = DateTime.UtcNow;
            state.Expected.RemoveAll(x => now - x.SentAt > FollowUpTimeout);
            int index = state.Expected.FindIndex(x => string.Equals(x.Command, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return false;
            }

            state.Expected.RemoveAt(index);
            return true;
        }

        /// <summary>Lệnh TPA_* có cờ NoUndoMarker không ghi bước UNDO (đo 10/11: mọi lệnh khác, kể cả ID / ZOOM / lệnh rỗng, đều ghi).</summary>
        private static bool IsNoUndoCommand(string name)
        {
            if (!name.StartsWith("TPA_", StringComparison.Ordinal))
            {
                return false;
            }

            if (_toolCommands is null || !_toolCommands.Contains(name))
            {
                ScanToolCommands(); // module nạp sau lần quét trước
                _toolCommands!.Add(name); // không tìm thấy thì thôi, không quét lại mỗi lần
            }

            return _noUndoCommands!.Contains(name);
        }

        private static void ScanToolCommands()
        {
            var all = new HashSet<string>(_toolCommands ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var noUndo = new HashSet<string>(_noUndoCommands ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _toolCommands = all;
            _noUndoCommands = noUndo;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!(assembly.GetName().Name ?? string.Empty).StartsWith("TPArch.", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Type?[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch (System.Exception)
                {
                    continue;
                }

                foreach (Type? type in types)
                {
                    if (type is null)
                    {
                        continue;
                    }

                    try
                    {
                        foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                        {
                            foreach (CommandMethodAttribute command in method.GetCustomAttributes(typeof(CommandMethodAttribute), false).OfType<CommandMethodAttribute>())
                            {
                                all.Add(command.GlobalName);
                                if ((command.Flags & CommandFlags.NoUndoMarker) != 0)
                                {
                                    noUndo.Add(command.GlobalName);
                                }
                            }
                        }
                    }
                    catch (System.Exception)
                    {
                        // Lớp thiếu DLL phụ thuộc — bỏ qua.
                    }
                }
            }
        }

        private static void OnLispWillStart(object sender, LispWillStartEventArgs e)
        {
            try
            {
                if (sender is Document doc && Attached.TryGetValue(doc.Database, out DocState? state) && state.Depth == 0)
                {
                    state.InLisp = true;
                    ForgetReturned(state);
                    state.LispChanged = false;
                    state.LastCommand = string.Empty; // (entdel …) xóa thẳng, không qua lệnh; (command "_.ERASE" …) ghi lại tên khi lệnh đó xong
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        /// <summary>Hàm / lệnh LISP có sửa bản vẽ: không biết AutoCAD ghi mấy bước → quên sổ. LISP chỉ đọc (getvar, đếm…) không ảnh hưởng.</summary>
        private static void OnLispEnded(object? sender, EventArgs e)
        {
            try
            {
                if (sender is Document doc && Attached.TryGetValue(doc.Database, out DocState? state) && state.InLisp)
                {
                    state.InLisp = false;
                    if (state.LispChanged)
                    {
                        state.Groups.Forget();
                    }

                    state.LastView = CurrentView(state) ?? state.LastView; // LISP đổi khung nhìn không phải lần cuộn chuột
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
                foreach (DocState state in Attached.Values)
                {
                    state.CommandTail = false;
                    if ((state.Depth != 0 || state.InLisp) && string.IsNullOrEmpty(state.Doc.CommandInProgress))
                    {
                        // Lệnh / LISP bắt đầu mà không thấy kết thúc → sổ không chắc nữa.
                        state.Depth = 0;
                        state.InLisp = false;
                        state.Groups.Forget();
                    }
                }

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
            if (doc != null && BlockEditClosed.Contains(doc.Database) && string.IsNullOrEmpty(doc.CommandInProgress) && !BlockEditState.IsEditing())
            {
                BlockEditClosed.Remove(doc.Database);
                TouchAfterBlockEdit(doc.Database);
                foreach (string command in AfterBlockEditCommands.ToList())
                {
                    SendFollowUp(doc, command);
                }

                return; // lượt rảnh sau mới xét phần còn lại
            }

            bool editing = BlockEditDeferred.Count > 0 && doc != null && BlockEditState.IsEditing();
            if (doc != null && !editing && Deferred.TryGetValue(doc.Database, out HashSet<long>? later))
            {
                // Đã đóng REFEDIT / BEDIT → chạy các đăng ký bị hoãn.
                Deferred.Remove(doc.Database);
                if (!Pending.TryGetValue(doc.Database, out HashSet<long>? merged))
                {
                    Pending[doc.Database] = merged = new HashSet<long>();
                }

                merged.UnionWith(later);
            }

            if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            Database db = doc.Database;
            if (!Pending.TryGetValue(db, out HashSet<long>? scope) || scope.Count == 0)
            {
                if (Attached.TryGetValue(db, out DocState? idle))
                {
                    idle.Touching.Clear(); // chỉ sửa nét của người dùng: không có gì để đồng bộ
                    CheckLastSteps(doc, idle, editing);
                }

                return;
            }

            if (SendFirst(doc, db, scope, editing))
            {
                return; // phạm vi còn nguyên trong Pending: lượt rảnh sau mới xét
            }

            Pending.Remove(db);
            if (Attached.TryGetValue(db, out DocState? current))
            {
                if (!Registrations.Any(r => r.Queued.ContainsKey(db)))
                {
                    current.Touched.Clear(); // lượt trước đã đồng bộ xong
                }

                current.Touched.UnionWith(current.Touching);
                current.Touching.Clear();
            }

            foreach (Registration registration in Registrations.ToList())
            {
                if (editing && BlockEditDeferred.Contains(registration.Command))
                {
                    if (!Deferred.TryGetValue(db, out HashSet<long>? hold))
                    {
                        Deferred[db] = hold = new HashSet<long>();
                    }

                    hold.UnionWith(scope); // giữ tới khi đóng REFEDIT / BEDIT
                    continue;
                }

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
                        SendFollowUp(doc, registration.Command);
                    }
                }
                catch (System.Exception ex)
                {
                    registration.OnError?.Invoke("Lỗi khi kiểm tra đối tượng cần đồng bộ (" + registration.Command + ").", ex);
                }
            }
        }

        /// <summary>Gửi lệnh phải xong trước (<see cref="RegisterFirst"/>). true = lượt này dừng ở đây (vừa gửi, hoặc đã gửi mà chưa chạy).</summary>
        private static bool SendFirst(Document doc, Database db, HashSet<long> scope, bool editing)
        {
            if (FirstSteps.Count == 0 || !Attached.TryGetValue(db, out DocState? state))
            {
                return false;
            }

            if (!ReferenceEquals(state.FirstScope, scope))
            {
                state.FirstScope = scope; // lượt sửa mới
                state.FirstDone.Clear();
            }

            foreach (Registration first in FirstSteps)
            {
                if (first.Queued.TryGetValue(db, out (HashSet<long> Scope, DateTime SentAt) waiting))
                {
                    if (DateTime.UtcNow - waiting.SentAt < QueueTimeout)
                    {
                        return true;
                    }

                    first.Queued.Remove(db); // không chạy được (bị hủy): thôi, xét phần còn lại
                }

                if (state.FirstDone.Contains(first.Command))
                {
                    continue;
                }

                try
                {
                    bool needed;
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction()) // chỉ đọc, không khóa document
                    {
                        needed = first.NeedsSync(tr, db, scope);
                        tr.Commit();
                    }

                    if (!needed)
                    {
                        continue;
                    }

                    if (editing)
                    {
                        if (!Deferred.TryGetValue(db, out HashSet<long>? hold))
                        {
                            Deferred[db] = hold = new HashSet<long>();
                        }

                        hold.UnionWith(scope); // đang REFEDIT / BEDIT: đóng xong mới dời nội dung khối khác
                        continue;
                    }

                    state.FirstDone.Add(first.Command);
                    first.Queued[db] = (new HashSet<long>(scope), DateTime.UtcNow);
                    SendFollowUp(doc, first.Command);
                    return true;
                }
                catch (System.Exception ex)
                {
                    first.OnError?.Invoke("Lỗi khi kiểm tra việc phải làm trước đồng bộ (" + first.Command + ").", ex);
                }
            }

            return false;
        }

        private static void TouchAfterBlockEdit(Database db)
        {
            if (AfterBlockEditTouched.Count == 0)
            {
                return;
            }

            if (!Pending.TryGetValue(db, out HashSet<long>? scope))
            {
                Pending[db] = scope = new HashSet<long>();
            }

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (Func<Transaction, Database, IEnumerable<long>> touched in AfterBlockEditTouched)
                {
                    scope.UnionWith(touched(tr, db));
                }

                tr.Commit();
            }
        }

        /// <summary>Không còn gì chờ đồng bộ, không lệnh tự chạy nào đang chờ → tới lượt các lệnh sau cùng.</summary>
        private static void CheckLastSteps(Document doc, DocState state, bool editing)
        {
            Database db = doc.Database;
            foreach (LastStep step in LastSteps)
            {
                if (!step.Waiting(db) || (editing && BlockEditDeferred.Contains(step.Command)) || state.Expected.Any(x => DateTime.UtcNow - x.SentAt <= FollowUpTimeout)
                    || Registrations.Any(r => r.Queued.ContainsKey(db)))
                {
                    continue;
                }

                try
                {
                    bool needed;
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        needed = step.Needed(tr, db); // chỉ đọc, không khóa document
                        tr.Commit();
                    }

                    if (needed)
                    {
                        SendFollowUp(doc, step.Command);
                    }
                }
                catch (System.Exception ex)
                {
                    step.OnError?.Invoke("Lỗi khi kiểm tra việc còn lại sau đồng bộ (" + step.Command + ").", ex);
                }
            }
        }

        private sealed class LastStep
        {
            public LastStep(string command, Func<Database, bool> waiting, Func<Transaction, Database, bool> needed, Action<string, Exception>? onError)
            {
                Command = command;
                Waiting = waiting;
                Needed = needed;
                OnError = onError;
            }

            public string Command { get; }

            public Func<Database, bool> Waiting { get; }

            public Func<Transaction, Database, bool> Needed { get; }

            public Action<string, Exception>? OnError { get; }
        }

        private sealed class DocState
        {
            public DocState(Document doc)
            {
                Doc = doc;
            }

            public Document Doc { get; }

            public UndoGroups Groups { get; } = new UndoGroups();

            /// <summary>Lệnh đang chạy lồng nhau (0 = không lệnh nào).</summary>
            public int Depth { get; set; }

            /// <summary>Lệnh AutoCAD người dùng vừa chạy xong (không tính lệnh TPA_*); rỗng = LISP.</summary>
            public string LastCommand { get; set; } = string.Empty;

            /// <summary>Đang chạy biểu thức / lệnh LISP ở dòng lệnh.</summary>
            public bool InLisp { get; set; }

            /// <summary>LISP đang chạy đã sửa bản vẽ / gọi lệnh.</summary>
            public bool LispChanged { get; set; }

            /// <summary>Lệnh vừa xong, chưa tới lúc rảnh: sửa bản vẽ lúc này là phần đuôi của lệnh (hatch liên kết…), không phải sửa ngoài lệnh.</summary>
            public bool CommandTail { get; set; }

            /// <summary>Lệnh vừa xong là lệnh của tool.</summary>
            public bool ToolEnded { get; set; }

            /// <summary>Lệnh đang chạy (cấp ngoài cùng) đã sửa đối tượng.</summary>
            public bool CommandChanged { get; set; }

            /// <summary>Khung nhìn lúc lệnh cuối xong (X, Y tâm, cỡ) — khác lúc lệnh sau bắt đầu = đã cuộn / pan.</summary>
            public double[]? LastView { get; set; }

            /// <summary>Số bước MREDO đang chạy (0 = không biết / All / Last).</summary>
            public int RedoSteps { get; set; }

            /// <summary>Block OOPS vừa đưa lại (<see cref="WasRestored"/>).</summary>
            public HashSet<long> Restored { get; } = new HashSet<long>();

            /// <summary>Nét / block đang đổi (handle), chưa tới lượt đồng bộ.</summary>
            public HashSet<long> Touching { get; } = new HashSet<long>();

            /// <summary>Nét / block của lượt đang đồng bộ (<see cref="EditSync.Touched"/>).</summary>
            public HashSet<long> Touched { get; } = new HashSet<long>();

            /// <summary>Lượt sửa đang xét (chính tập trong <see cref="Pending"/>) và những lệnh phải-xong-trước đã chạy cho lượt đó.</summary>
            public HashSet<long>? FirstScope { get; set; }

            public HashSet<string> FirstDone { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            /// <summary>Thứ tool tự xóa theo người dùng: mã BIM → đối tượng (<see cref="EditSync.Removed"/>).</summary>
            public Dictionary<string, ObjectId> Removed { get; } = new Dictionary<string, ObjectId>(StringComparer.Ordinal);

            /// <summary>Định nghĩa block của những thứ trong <see cref="Removed"/>.</summary>
            public HashSet<ObjectId> RemovedDefinitions { get; } = new HashSet<ObjectId>();

            /// <summary>Số thứ tự lệnh (cấp ngoài cùng) đang chạy.</summary>
            public int Step { get; set; }

            /// <summary>Tên lệnh đó.</summary>
            public string Running { get; set; } = string.Empty;

            /// <summary>Lệnh (<see cref="Step"/>) đã ghi số đếm của bước UNDO (<see cref="KeepStep"/>).</summary>
            public int KeptStep { get; set; } = -1;

            /// <summary>Handle kế tiếp của bản vẽ lúc lệnh đó bắt đầu: từ đây trở lên = đối tượng lệnh vừa tạo.</summary>
            public long NextHandle { get; set; }

            /// <summary>Lệnh ERASE / BLOCK sau cùng có làm mất block, và định nghĩa của những block đó (<see cref="MayComeBack"/>).</summary>
            public int OopsStep { get; set; } = -1;

            public HashSet<ObjectId> OopsDefinitions { get; } = new HashSet<ObjectId>();

            /// <summary>Sổ tay của module (<see cref="EditSync.Session{T}"/>).</summary>
            public Dictionary<Type, object> Session { get; } = new Dictionary<Type, object>();

            /// <summary>Lệnh tự chạy đã gửi, chưa chạy xong.</summary>
            public List<(string Command, DateTime SentAt)> Expected { get; } = new List<(string Command, DateTime SentAt)>();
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
