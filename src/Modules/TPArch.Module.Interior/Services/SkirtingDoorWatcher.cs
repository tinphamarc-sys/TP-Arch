using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using TPArch.Module.Interior.Commands;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Len đi theo cửa (spec <c>docs/specs/interior/skirting.md</c> "Len theo cửa"). Chỉ bản vẽ có len mới theo dõi:
    /// <list type="bullet">
    /// <item>Lúc rảnh đầu tiên đọc MỘT lần chỗ cửa đi của mọi tường tool + cửa tự do (không tính xref — sửa cửa trong xref là việc của file xref).</item>
    /// <item>Sự kiện CHỈ ghi mã tường / cửa / bản ghi dữ liệu vừa đổi (AGENTS.md mục 33). Lệnh xong đọc lại đúng các tường đó; cửa đi có đổi chỗ / rộng / thêm / bớt VÀ có khúc len bị ảnh
    /// hưởng → gửi <c>TPA_SKIRTING_DOORS_AUTO</c> theo sau (Ctrl+Z một lần lùi cả thao tác; chạy trước lần triển khai phòng vẽ lại lúc rảnh).</item>
    /// <item>Lùi / làm lại: len lùi cùng bản vẽ → chỉ đọc lại, không gửi.</item>
    /// </list>
    /// </summary>
    internal sealed class SkirtingDoorWatcher : IDisposable
    {
        /// <summary>Quá số thay đổi này trong một lệnh (dán cả bản vẽ…) → đọc lại hết thay vì từng đối tượng.</summary>
        private const int MaxNotes = 3000;

        private static readonly string[] UndoCommands = { "U", "UNDO", "REDO", "MREDO" };

        /// <summary>Cửa trước / sau của lần len theo cửa đang chờ chạy, theo bản vẽ.</summary>
        private static readonly Dictionary<Database, (List<SkirtingSpot> Before, List<SkirtingSpot> After)> Pending = new Dictionary<Database, (List<SkirtingSpot>, List<SkirtingSpot>)>();

        private readonly Dictionary<Database, DocState> _states = new Dictionary<Database, DocState>();
        private bool _idleHooked;
        private bool _disposed;

        public SkirtingDoorWatcher()
        {
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
            HookIdle();
        }

        /// <summary>Lệnh <c>TPA_SKIRTING_DOORS_AUTO</c> lấy cửa trước / sau (một lần); null = lệnh gửi trùng / người dùng tự gõ.</summary>
        public static (List<SkirtingSpot> Before, List<SkirtingSpot> After)? Take(Database db)
        {
            if (db is null || !Pending.TryGetValue(db, out (List<SkirtingSpot>, List<SkirtingSpot>) doors))
            {
                return null;
            }

            Pending.Remove(db);
            return doors;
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
                if (_idleHooked)
                {
                    AcApp.Idle -= OnIdle;
                    _idleHooked = false;
                }

                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                foreach (DocState state in _states.Values.ToList())
                {
                    Detach(state.Doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            _states.Clear();
            Pending.Clear();
        }

        private sealed class DocState
        {
            public DocState(Document doc)
            {
                Doc = doc;
            }

            public Document Doc { get; }

            /// <summary>Cửa đi + đoạn tường đang có, theo đối tượng (tường đã xóa giữ mục rỗng — OOPS / lùi còn nhận ra); null = bản vẽ chưa có len.</summary>
            public Dictionary<ObjectId, SkirtingSpot>? Spots { get; set; }

            /// <summary>Tường (nét tim) / block vừa đổi, xóa, thêm.</summary>
            public HashSet<ObjectId> Touched { get; } = new HashSet<ObjectId>();

            /// <summary>Dictionary chứa bản ghi dữ liệu vừa ghi — lệnh xong mới tìm ra đối tượng.</summary>
            public HashSet<ObjectId> Records { get; } = new HashSet<ObjectId>();

            public bool Everything { get; set; }

            /// <summary>Số lệnh đang chạy (lệnh lồng); 0 = thay đổi đến từ ngoài lệnh.</summary>
            public int Depth { get; set; }

            public bool Noted => Everything || Touched.Count > 0 || Records.Count > 0;

            public void Clear()
            {
                Touched.Clear();
                Records.Clear();
                Everything = false;
            }
        }

        private void Attach(Document? doc)
        {
            if (doc is null || _states.ContainsKey(doc.Database))
            {
                return;
            }

            _states[doc.Database] = new DocState(doc);
            doc.CommandWillStart += OnCommandWillStart;
            doc.CommandEnded += OnCommandEnded;
            doc.CommandCancelled += OnCommandEnded;
            doc.CommandFailed += OnCommandEnded;
            doc.Database.ObjectModified += OnObjectChanged;
            doc.Database.ObjectAppended += OnObjectChanged;
            doc.Database.ObjectReappended += OnObjectChanged;
            doc.Database.ObjectUnappended += OnObjectChanged;
            doc.Database.ObjectErased += OnObjectErased;
        }

        private void Detach(Document doc)
        {
            doc.CommandWillStart -= OnCommandWillStart;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.CommandFailed -= OnCommandEnded;
            Database db = doc.Database;
            if (db != null)
            {
                db.ObjectModified -= OnObjectChanged;
                db.ObjectAppended -= OnObjectChanged;
                db.ObjectReappended -= OnObjectChanged;
                db.ObjectUnappended -= OnObjectChanged;
                db.ObjectErased -= OnObjectErased;
                _states.Remove(db);
                Pending.Remove(db);
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e)
        {
            Attach(e.Document);
            HookIdle();
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => HookIdle();

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            try
            {
                if (e.Document != null)
                {
                    Detach(e.Document);
                }
            }
            catch (System.Exception)
            {
                // Bản vẽ đang đóng.
            }
        }

        private void OnObjectChanged(object sender, ObjectEventArgs e) => Note(sender as Database, e.DBObject);

        private void OnObjectErased(object sender, ObjectErasedEventArgs e) => Note(sender as Database, e.DBObject);

        /// <summary>Chỉ ghi mã (mục 33): bản ghi dữ liệu, block, nét tim tường đã biết. Không mở gì.</summary>
        private void Note(Database? db, DBObject? obj)
        {
            try
            {
                if (db is null || obj is null || !_states.TryGetValue(db, out DocState? state) || state.Spots is null || state.Everything)
                {
                    return;
                }

                bool record = obj is Xrecord;
                ObjectId id = record ? obj.OwnerId : obj.ObjectId;
                if (id.IsNull || !(record || obj is BlockReference || state.Spots.ContainsKey(id)))
                {
                    return;
                }

                (record ? state.Records : state.Touched).Add(id);
                if (state.Records.Count + state.Touched.Count > MaxNotes)
                {
                    state.Clear();
                    state.Everything = true;
                }

                if (state.Depth == 0)
                {
                    HookIdle(); // sửa ngoài lệnh (bảng Properties, LISP): không có "lệnh xong" để xét
                }
            }
            catch (System.Exception)
            {
                // Đối tượng đang bị hủy.
            }
        }

        private void OnCommandWillStart(object sender, CommandEventArgs e)
        {
            try
            {
                if (sender is Document doc && _states.TryGetValue(doc.Database, out DocState? state))
                {
                    state.Depth++;
                }
            }
            catch (System.Exception)
            {
                // Bản vẽ đang đóng.
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            try
            {
                if (!(sender is Document doc) || !_states.TryGetValue(doc.Database, out DocState? state))
                {
                    return;
                }

                state.Depth = Math.Max(0, state.Depth - 1);
                if (state.Depth > 0)
                {
                    HookIdle(); // lệnh lồng xong — lúc rảnh tự sửa bộ đếm nếu AutoCAD bỏ sót một "lệnh xong"
                    return;
                }

                Check(doc, state, UndoCommands.Contains((e.GlobalCommandName ?? string.Empty).ToUpperInvariant()));
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error("Không xét được len theo cửa.", ex);
            }
        }

        private void HookIdle()
        {
            if (!_idleHooked && !_disposed)
            {
                _idleHooked = true;
                AcApp.Idle += OnIdle;
            }
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _idleHooked = false;
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null || doc.IsDisposed || !_states.TryGetValue(doc.Database, out DocState? state) || !string.IsNullOrEmpty(doc.CommandInProgress))
                {
                    return; // lệnh đang chạy xong sẽ xét
                }

                state.Depth = 0;
                Check(doc, state, false);
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error("Không xét được len theo cửa.", ex);
            }
        }

        /// <summary>CHỈ ĐỌC (OpenCloseTransaction — mục 20).</summary>
        private static void Check(Document doc, DocState state, bool undo)
        {
            Database db = doc.Database;
            if (state.Spots is null)
            {
                state.Spots = doc.ReadOnly(tr => MoldingEntities.Any(tr, db) ? ReadAll(tr, db) : null);
                return;
            }

            if (!state.Noted || BlockEditState.IsEditing())
            {
                return; // đang REFEDIT / BEDIT: giữ phần đã ghi, đóng block xong mới xét
            }

            List<SkirtingSpot> before = state.Spots.Values.ToList();
            bool moved = doc.ReadOnly(tr => Refresh(tr, db, state));
            if (undo)
            {
                Pending.Remove(db);
                return;
            }

            if (!moved)
            {
                return;
            }

            var timer = new SyncTimer();
            if (Pending.TryGetValue(db, out (List<SkirtingSpot> Before, List<SkirtingSpot> After) waiting))
            {
                before = waiting.Before; // lần trước đã gửi mà chưa chạy → gộp
            }

            List<SkirtingSpot> after = state.Spots.Values.ToList();
            bool affected = doc.ReadOnly(tr => SkirtingDoorCommands.Affected(tr, db, before, after));
            Pending.Remove(db);
            if (affected)
            {
                Pending[db] = (before, after);
                EditSync.SendFollowUp(doc, InteriorCommandNames.SkirtingDoorsAuto, false);
            }

            timer.Step(affected ? "co-len" : "khong-len");
            timer.Log("Xét len theo cửa");
        }

        /// <summary>Đọc lại các tường / cửa vừa ghi nhớ. true = có cửa đi đổi chỗ / rộng / thêm / bớt.</summary>
        private static bool Refresh(Transaction tr, Database db, DocState state)
        {
            Dictionary<ObjectId, SkirtingSpot> spots = state.Spots!;
            if (state.Everything)
            {
                state.Clear();
                state.Spots = ReadAll(tr, db);
                return SkirtingDoors.Moved(spots.Values, state.Spots.Values);
            }

            var ids = new HashSet<ObjectId>(state.Touched);
            ids.UnionWith(state.Records.Select(r => EnvelopeStore.OwnerOf(tr, r)).Where(id => !id.IsNull));
            state.Clear();
            var old = new List<SkirtingSpot>();
            var now = new List<SkirtingSpot>();
            foreach (ObjectId id in ids)
            {
                SkirtingSpot spot = Read(tr, id);
                if (spots.TryGetValue(id, out SkirtingSpot? last))
                {
                    old.Add(last);
                }
                else if (ReferenceEquals(spot, SkirtingSpot.Empty))
                {
                    continue; // không phải tường / cửa
                }

                now.Add(spot);
                spots[id] = spot;
            }

            return SkirtingDoors.Moved(old, now);
        }

        private static Dictionary<ObjectId, SkirtingSpot> ReadAll(Transaction tr, Database db)
        {
            var timer = new SyncTimer();
            var result = new Dictionary<ObjectId, SkirtingSpot>();
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(tr, db))
            {
                SkirtingSpot spot = Read(tr, id);
                if (!ReferenceEquals(spot, SkirtingSpot.Empty))
                {
                    result[id] = spot;
                }
            }

            timer.Step(result.Count + "-tuong");
            timer.Log("Đọc cửa cho len");
            return result;
        }

        private static SkirtingSpot Read(Transaction tr, ObjectId id)
        {
            try
            {
                if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(entity is BlockReference || entity is Curve) || entity.ExtensionDictionary.IsNull
                    || !GroupBlockSpaces.IsModelSpace(tr, entity.OwnerId))
                {
                    return SkirtingSpot.Empty;
                }

                return WallEntities.TryRead(tr, entity, out Wall wall) ? SkirtingSpot.Of(wall)
                    : FreeDoorEntities.PlacedWall(tr, entity) is Wall carrier ? SkirtingSpot.Of(carrier, onLines: true) : SkirtingSpot.Empty;
            }
            catch (System.Exception)
            {
                return SkirtingSpot.Empty; // dữ liệu hỏng / đối tượng không mở được
            }
        }
    }
}
