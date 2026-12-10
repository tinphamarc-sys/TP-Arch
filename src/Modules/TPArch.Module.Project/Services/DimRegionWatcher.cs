using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Commands;
using TPArch.Module.Project.ViewModels;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ theo dõi bộ dim quét chọn (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1 — người dùng chốt 08/12 "tự theo, giữ chỗ sửa tay"):
    /// <list type="bullet">
    /// <item>Sự kiện bản vẽ CHỈ ghi nhớ handle nét / block vừa đổi và mã bản ghi dữ liệu vừa ghi (AGENTS.md mục 33) — không mở giao dịch, không đọc gì.</item>
    /// <item>Lệnh xong (kể cả lệnh TP-Arch — sửa tường bằng mini panel, đặt cửa… <see cref="EditSync"/> không ghi các lệnh này) → lúc rảnh đọc sổ bộ dim (chỉ đọc); bộ đang
    /// Đồng bộ có đối tượng đã quét vừa đổi VÀ đoạn đo thật sự đổi → gửi <c>TPA_DIM_SYNC_AUTO</c> qua <see cref="EditSync.SendFollowUp"/> (Ctrl+Z một lần lùi cả thao tác).</item>
    /// <item>Bấm chọn dim của một bộ khi không có lệnh → mini panel Bộ dim (<see cref="DimRegionPanelHost"/>); chọn thứ khác → ẩn.</item>
    /// </list>
    /// Sau U / UNDO / REDO: quên danh sách (sổ bộ dim + dim cũng lùi theo, không đồng bộ lại).
    /// </summary>
    internal sealed class DimRegionWatcher : IDisposable
    {
        /// <summary>Quá số này thì thôi ghi từng handle — coi như mọi bộ đều có thể đổi (dán hàng nghìn nét).</summary>
        private const int MaxTouched = 5000;

        private const int MaxRecords = 500;

        private static readonly string[] UndoCommands = { "U", "UNDO", "REDO", "MREDO" };

        /// <summary>Mã các bộ dim lệnh <c>TPA_DIM_SYNC_AUTO</c> sắp cập nhật, theo bản vẽ.</summary>
        private static readonly Dictionary<Database, List<string>> Pending = new Dictionary<Database, List<string>>();

        /// <summary>Bản vẽ có ký hiệu cửa (cửa tool vẽ) cần cập nhật chữ ở lần <c>TPA_DIM_SYNC_AUTO</c> tới (V8b — chung lệnh theo sau để Ctrl+Z một lần lùi cả thao tác).</summary>
        private static readonly HashSet<Database> PendingDoorTags = new HashSet<Database>();

        /// <summary>Lệnh <c>TPA_DIM_SYNC_AUTO</c> hỏi: ký hiệu cửa có cần cập nhật không (một lần).</summary>
        public static bool TakeDoorTags(Database db) => db != null && PendingDoorTags.Remove(db);

        /// <summary>Bản vẽ có bảng thống kê cửa cần vẽ lại ở lần <c>TPA_DIM_SYNC_AUTO</c> tới (spec project/door-board.md B3 — chung lệnh theo sau).</summary>
        private static readonly HashSet<Database> PendingDoorBoards = new HashSet<Database>();

        public static bool TakeDoorBoards(Database db) => db != null && PendingDoorBoards.Remove(db);

        private readonly Dictionary<Database, DocState> _states = new Dictionary<Database, DocState>();
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _idleHooked;
        private bool _disposed;

        public DimRegionWatcher()
        {
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += OnDocumentCreated;
            documents.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            documents.DocumentActivated += OnDocumentActivated;
        }

        /// <summary>Lệnh <c>TPA_DIM_SYNC_AUTO</c> lấy các bộ cần cập nhật (một lần).</summary>
        public static List<string> TakePending(Database db)
        {
            if (db != null && Pending.TryGetValue(db, out List<string>? ids))
            {
                Pending.Remove(db);
                return ids;
            }

            return new List<string>();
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
            _states.Clear();
            Pending.Clear();
            PendingDoorTags.Clear();
            PendingDoorBoards.Clear();
        }

        private sealed class DocState
        {
            public DocState(Document doc)
            {
                Doc = doc;
            }

            public Document Doc { get; }

            /// <summary>Handle nét / block vừa sửa / xóa.</summary>
            public HashSet<long> Touched { get; } = new HashSet<long>();

            /// <summary>Chủ của bản ghi dữ liệu vừa ghi (dictionary mở rộng của đối tượng) — lúc rảnh mới tìm ra đối tượng.</summary>
            public HashSet<ObjectId> Records { get; } = new HashSet<ObjectId>();

            /// <summary>Bản ghi cấp bản vẽ (nằm thẳng trong NOD) vừa ghi — bảng cửa chỉ xét khi đó là bộ kiểu cửa / mẫu ký hiệu cửa / mẫu cos.</summary>
            public HashSet<ObjectId> NodRecords { get; } = new HashSet<ObjectId>();

            /// <summary>Quá nhiều thay đổi — xét mọi bộ.</summary>
            public bool Everything { get; set; }

            /// <summary>Lệnh của chính bộ dim đang chạy — thay đổi của nó không tính.</summary>
            public bool Own { get; set; }

            public bool Check { get; set; }

            public bool Selection { get; set; }

            /// <summary>Số lệnh đang chạy (lệnh lồng — 'ZOOM trong lệnh khác) — 0 = thay đổi đến từ ngoài lệnh (bảng Properties, LISP).</summary>
            public int Depth { get; set; }

            public bool Any => Everything || Touched.Count > 0 || Records.Count > 0;

            public void Clear()
            {
                Touched.Clear();
                Records.Clear();
                NodRecords.Clear();
                Everything = false;
            }
        }

        private void Attach(Document? doc)
        {
            if (doc is null || !_attached.Add(doc))
            {
                return;
            }

            _states[doc.Database] = new DocState(doc);
            doc.CommandWillStart += OnCommandWillStart;
            doc.CommandEnded += OnCommandEnded;
            doc.CommandCancelled += OnCommandEnded;
            doc.CommandFailed += OnCommandEnded;
            doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
            doc.Database.ObjectModified += OnObjectChanged;
            doc.Database.ObjectAppended += OnObjectChanged;
            doc.Database.ObjectErased += OnObjectErased;
        }

        private void Detach(Document doc)
        {
            doc.CommandWillStart -= OnCommandWillStart;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.CommandFailed -= OnCommandEnded;
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            Database db = doc.Database;
            if (db != null)
            {
                db.ObjectModified -= OnObjectChanged;
                db.ObjectAppended -= OnObjectChanged;
                db.ObjectErased -= OnObjectErased;
                _states.Remove(db);
                Pending.Remove(db);
                PendingDoorTags.Remove(db);
                PendingDoorBoards.Remove(db);
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            try
            {
                DimRegionPanelHost? panel = ProjectRuntime.DimPanel;
                if (panel?.IsEditing == true && ReferenceEquals(panel.Owner, e.Document))
                {
                    panel.Hide();
                }

                DoorTagPanelHost? tagPanel = ProjectRuntime.DoorTagPanel;
                if (tagPanel?.IsEditing == true && ReferenceEquals(tagPanel.Owner, e.Document))
                {
                    tagPanel.Hide();
                }
            }
            catch (System.Exception)
            {
                // Bản vẽ đang đóng.
            }

            if (e.Document != null && _attached.Remove(e.Document))
            {
                try
                {
                    Detach(e.Document);
                }
                catch (System.Exception)
                {
                    // Bản vẽ đang đóng.
                }
            }
        }

        private static void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            try
            {
                DimRegionPanelHost? panel = ProjectRuntime.DimPanel;
                if (panel?.IsEditing == true && !ReferenceEquals(panel.Owner, e.Document))
                {
                    panel.Hide();
                }

                DoorTagPanelHost? tagPanel = ProjectRuntime.DoorTagPanel;
                if (tagPanel?.IsEditing == true && !ReferenceEquals(tagPanel.Owner, e.Document))
                {
                    tagPanel.Hide();
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang chuyển / đóng bản vẽ.
            }
        }

        private void OnObjectChanged(object sender, ObjectEventArgs e) => Note(sender as Database, e.DBObject);

        private void OnObjectErased(object sender, ObjectErasedEventArgs e) => Note(sender as Database, e.DBObject);

        /// <summary>Chỉ ghi nhớ (mục 33): handle nét / block; chủ của bản ghi dữ liệu. Không mở gì.</summary>
        private void Note(Database? db, DBObject? obj)
        {
            try
            {
                if (db is null || obj is null || !_states.TryGetValue(db, out DocState? state) || state.Own || state.Everything)
                {
                    return;
                }

                if (obj is Curve || obj is BlockReference)
                {
                    if (state.Touched.Count >= MaxTouched)
                    {
                        state.Everything = true;
                        state.Touched.Clear();
                        state.Records.Clear();
                    }
                    else
                    {
                        state.Touched.Add(obj.Handle.Value);
                    }
                }
                else if (obj is Xrecord)
                {
                    ObjectId owner = obj.OwnerId;
                    if (owner.IsNull)
                    {
                        return;
                    }

                    if (state.Records.Count >= MaxRecords)
                    {
                        state.Everything = true;
                        state.Touched.Clear();
                        state.Records.Clear();
                    }
                    else
                    {
                        state.Records.Add(owner);
                        if (owner == db.NamedObjectsDictionaryId)
                        {
                            state.NodRecords.Add(obj.ObjectId); // chỉ so ObjectId, không mở gì (mục 33)
                        }
                    }
                }
                else
                {
                    return;
                }

                // Sửa NGOÀI lệnh (bảng Properties, LISP): không có "lệnh xong" nào để xét → hẹn xét lúc rảnh (vẫn chỉ ghi nhớ — mục 33).
                if (state.Depth == 0 && !state.Check)
                {
                    state.Check = true;
                    HookIdle();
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
                    if (state.Depth == 1)
                    {
                        state.Own = IsOwn(e.GlobalCommandName);
                    }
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
                    HookIdle(); // lệnh lồng xong — lệnh ngoài còn chạy; lúc rảnh tự sửa bộ đếm nếu AutoCAD bỏ sót một "lệnh xong"
                    return;
                }

                string name = (e.GlobalCommandName ?? string.Empty).ToUpperInvariant();
                bool own = state.Own || IsOwn(name);
                state.Own = false;
                if (UndoCommands.Contains(name))
                {
                    state.Clear(); // sổ bộ dim + dim lùi cùng bản vẽ → không đồng bộ lại
                    state.Check = false;
                    Pending.Remove(doc.Database);
                    PendingDoorTags.Remove(doc.Database);
                    PendingDoorBoards.Remove(doc.Database);
                }
                else if (!own && state.Any)
                {
                    state.Check = true;
                }

                DimRegionPanelHost? panel = ProjectRuntime.DimPanel;
                if (panel?.IsEditing == true && !string.Equals(name, ProjectCommandNames.DimSetEdit, StringComparison.OrdinalIgnoreCase))
                {
                    state.Selection = true; // lệnh vừa xong có thể đã xóa / đổi dim đang chọn → nạp lại panel theo lựa chọn
                }

                DoorTagPanelHost? tagPanel = ProjectRuntime.DoorTagPanel;
                if (tagPanel?.IsEditing == true && !string.Equals(name, ProjectCommandNames.DoorTagEdit, StringComparison.OrdinalIgnoreCase))
                {
                    state.Selection = true; // ERASE / U / MOVE ký hiệu đang mở panel → nạp lại hoặc đóng panel
                }

                if (state.Check || state.Selection)
                {
                    HookIdle();
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi ghi nhận lệnh xong cho bộ dim quét chọn.", ex);
            }
        }

        private void OnImpliedSelectionChanged(object? sender, EventArgs e)
        {
            try
            {
                if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress) && _states.TryGetValue(doc.Database, out DocState? state))
                {
                    state.Selection = true;
                    HookIdle();
                }
            }
            catch (System.Exception)
            {
                // Bản vẽ đang đóng.
            }
        }

        private static bool IsOwn(string? name) =>
            string.Equals(name, ProjectCommandNames.DimAuto, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, ProjectCommandNames.DimSyncAuto, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, ProjectCommandNames.DimSetEdit, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, ProjectCommandNames.TagDoor, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, ProjectCommandNames.DoorTagEdit, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, ProjectCommandNames.DoorBoard, StringComparison.OrdinalIgnoreCase);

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
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || doc.IsDisposed || !_states.TryGetValue(doc.Database, out DocState? state))
            {
                return;
            }

            if (!string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return; // lệnh kế đã chạy — lệnh đó xong sẽ xét lại (cờ còn nguyên)
            }

            try
            {
                if (state.Depth != 0)
                {
                    // AutoCAD đang rảnh mà bộ đếm lệnh chưa về 0 (một "lệnh xong" không được báo): đặt lại, xét phần đã ghi nhớ.
                    state.Depth = 0;
                    state.Own = false;
                    state.Check |= state.Any;
                }

                if (state.Check)
                {
                    state.Check = false;
                    CheckRegions(doc, state);
                }

                if (state.Selection)
                {
                    state.Selection = false;
                    ShowPanel(doc);
                    ProjectRuntime.DoorTagPanel?.Evaluate(doc); // ký hiệu cửa (V8b) — cùng nhịp lựa chọn
                }
            }
            catch (System.Exception ex)
            {
                state.Clear();
                ProjectRuntime.Logger?.Error("Lỗi khi xét bộ dim quét chọn.", ex);
            }
        }

        /// <summary>Bộ đang Đồng bộ có đối tượng vừa đổi và đoạn đo đổi → gửi lệnh cập nhật. CHỈ ĐỌC (OpenCloseTransaction — mục 20).</summary>
        private static void CheckRegions(Document doc, DocState state)
        {
            var touched = new HashSet<long>(state.Touched);
            List<ObjectId> records = state.Records.ToList();
            var nodRecords = new HashSet<ObjectId>(state.NodRecords);
            bool everything = state.Everything;
            state.Clear();
            ProjectService? service = ProjectRuntime.Service;
            if (service is null || BlockEditState.IsEditing())
            {
                return;
            }

            Database db = doc.Database;
            bool doorTags = false;
            bool doorBoards = false;
            List<string> need = doc.ReadOnly(tr =>
            {
                var result = new List<string>();
                foreach (ObjectId record in records)
                {
                    if (OwnerEntity(tr, record) is long handle)
                    {
                        touched.Add(handle);
                    }
                }

                bool drawingData = BoardDataChanged(tr, db, nodRecords);

                // Bảng thống kê cửa (B3 "tự theo"): cửa tool vẽ trên tường vừa sửa / bộ kiểu cửa đổi → vẽ lại mục đổi ở cùng lệnh theo sau.
                try
                {
                    doorBoards = (everything || drawingData || touched.Count > 0) && ProjectCommands.DoorBoardsStale(tr, db, everything || drawingData ? null : touched, xrefToo: drawingData);
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Không kiểm được bảng cửa.", ex); // không chặn dim tự theo
                }

                // Ký hiệu cửa (V8b, câu 3 "chữ tự theo"): cửa tool vẽ trên tường vừa sửa đổi số → cập nhật chữ ở cùng lệnh theo sau.
                try
                {
                    doorTags = (everything || touched.Count > 0) && ProjectCommands.DoorTagsStale(tr, db, everything ? null : touched);
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Không kiểm được ký hiệu cửa.", ex); // không chặn dim tự theo
                }
                DimRegionSet? set = DimRegionStore.Read(tr, db);
                if (set is null || set.Regions.Count == 0)
                {
                    return result;
                }

                List<DimRegion> regions = everything ? set.Regions.Where(r => r.Follows).ToList() : DimRegionRules.Touched(set, touched);
                if (regions.Count == 0)
                {
                    return result;
                }

                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var renderer = new ViewRenderer(tr, db, settings, service.GetCurrent());
                result.AddRange(regions.Where(renderer.DimRegionNeedsSync).Select(r => r.Id));
                return result;
            });

            if (need.Count > 0 || doorTags || doorBoards)
            {
                Pending[db] = need;
                if (doorTags)
                {
                    PendingDoorTags.Add(db);
                }

                if (doorBoards)
                {
                    PendingDoorBoards.Add(db);
                }

                EditSync.SendFollowUp(doc, ProjectCommandNames.DimSyncAuto);
            }
        }

        /// <summary>Bộ kiểu cửa / mẫu ký hiệu cửa / mẫu ký hiệu cos chung vừa ghi (bảng thống kê cửa phụ thuộc). CHỈ ĐỌC NOD.</summary>
        private static bool BoardDataChanged(Transaction tr, Database db, HashSet<ObjectId> nodRecords)
        {
            if (nodRecords.Count == 0)
            {
                return false;
            }

            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            foreach (string key in new[] { TPArch.Core.Walls.DoorTypeStorage.Key, DoorTagRules.NodKey, LevelAxisMarks.LookKey, TPArch.Core.Walls.DoorBuildRules.NodKey }) // + cấu tạo theo mã (10/12)
            {
                if (nod.Contains(key) && nodRecords.Contains(nod.GetAt(key)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Đối tượng mang bản ghi dữ liệu (đi ngược từ dictionary chứa bản ghi); bản ghi cấp bản vẽ (NOD) → null.</summary>
        private static long? OwnerEntity(Transaction tr, ObjectId dictionaryId)
        {
            ObjectId id = dictionaryId;
            for (int depth = 0; depth < 4 && !id.IsNull && !id.IsErased; depth++)
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (obj is Curve || obj is BlockReference)
                {
                    return obj.Handle.Value;
                }

                if (!(obj is DBDictionary))
                {
                    return null;
                }

                id = obj.OwnerId;
            }

            return null;
        }

        /// <summary>Lựa chọn chỉ gồm dim của MỘT bộ dim quét chọn → mini panel; khác → ẩn. CHỈ ĐỌC.</summary>
        private static void ShowPanel(Document doc)
        {
            DimRegionPanelHost? panel = ProjectRuntime.DimPanel;
            if (panel is null || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            DimSetInfo? info = null;
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            bool empty = selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0;
            if (empty && panel.IsEditing && panel.Keep && ReferenceEquals(panel.Owner, doc))
            {
                // Vừa đổi ô trên panel: dim đang chọn bị vẽ lại nên lựa chọn trống — panel ở lại (Esc / chọn thứ khác mới đóng), nạp lại số dim.
                string regionId = panel.RegionId;
                DimSetInfo? kept = doc.ReadOnly(tr => ProjectCommands.ReadDimSetInfo(tr, doc.Database, regionId));
                if (kept != null)
                {
                    panel.ShowEdit(doc, kept, keep: true);
                }
                else
                {
                    panel.Hide();
                }

                return;
            }

            if (!empty && selection.Value!.Count <= 500)
            {
                ObjectId[] ids = selection.Value.GetObjectIds();
                RXClass dimClass = RXObject.GetClass(typeof(RotatedDimension));
                if (ids.All(id => id.ObjectClass.IsDerivedFrom(dimClass)))
                {
                    info = doc.ReadOnly(tr => ProjectCommands.ReadDimSetInfo(tr, doc.Database, ids));
                }
            }

            if (info != null)
            {
                panel.ShowEdit(doc, info);
            }
            else if (panel.IsEditing)
            {
                panel.Hide();
            }
        }
    }
}
