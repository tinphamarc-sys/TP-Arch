using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Selection;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.ViewModels;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ theo dõi bộ triển khai phòng (TK6, ADR-0016) — CHỈ ĐỌC (<c>doc.ReadOnly</c>, AGENTS.md mục 20):
    /// <list type="bullet">
    /// <item>Bấm MỘT nét của bộ (không trong lệnh) mà nét đó có cấu kiện nguồn (tường, cửa, phòng, dầm, cột, sàn, đồ) → lúc rảnh: tô sáng mọi nét cùng nguồn ở mọi hình
    /// rồi chọn sẵn cấu kiện gốc → bộ theo dõi của module đó mở panel của nó (người dùng chốt 02/11). Nét không có nguồn (dim, chữ, viền) giữ chọn như nét CAD thường.</item>
    /// <item>Sau lệnh có đổi block reference (sửa tường / cửa / phòng / đồ, dời neo…) → lúc rảnh hỏi từng bộ <see cref="ViewRenderer.NeedsDeployUpdate"/> → gửi
    /// <c>TPA_ROOM_DEPLOY_SYNC</c> một lần. Bỏ qua sau U / UNDO / REDO (lùi được cả bước vẽ lại) và sau chính lệnh vẽ lại.</item>
    /// </list>
    /// </summary>
    internal sealed class RoomDeployWatcher : IDisposable
    {
        private static readonly string[] SkipCommands =
        {
            "U", "UNDO", "REDO", "MREDO", "OOPS", ProjectCommandNames.RoomDeploySync, ProjectCommandNames.RoomDeploy, ProjectCommandNames.RoomDeployMarkup, ProjectCommandNames.RoomDeployNote, ProjectCommandNames.RoomDeployLevel,
            ProjectCommandNames.RoomDeployLintel, ProjectCommandNames.RoomDeployPart, ProjectCommandNames.RoomDeployPick, ProjectCommandNames.PartnerOpening, ProjectCommandNames.PartnerOpeningAdd,
            ProjectCommandNames.RoomDeployCeilingEdge, ProjectCommandNames.CeilingStep, ProjectCommandNames.CeilingCurtain, ProjectCommandNames.CeilingLed, ProjectCommandNames.CeilingApply,
        };

        private readonly ProjectService _service;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private readonly HashSet<Database> _dirty = new HashSet<Database>();

        /// <summary>Chỉ chữ / leader đổi (có thể là ghi chú vật liệu bị dời) — sau lệnh chỉ xét ghi chú rời leader (nhẹ), không xét cả bộ.</summary>
        private readonly HashSet<Database> _notesDirty = new HashSet<Database>();

        /// <summary>Chỗ con trỏ gần nhất THEO BẢN VẼ (PointMonitor — chỉ đọc điểm): bấm trúng bản chèn block nhóm / mặt cắt → cấu kiện dưới con trỏ (R5).</summary>
        private readonly Dictionary<Document, Point3d> _lastPoints = new Dictionary<Document, Point3d>();

        /// <summary>Kết quả tìm cấu kiện trong block của lần đọc gần nhất (ShowLintelPanel + SelectSource cùng một lượt rảnh — không quét hai lần).</summary>
        private (ObjectId Entity, Point3d At, (string Kind, string Id)? Result)? _nestedMemo;

        private bool _pendingNotesOnly;

        /// <summary>
        /// Block / thuộc tính / chữ / leader vừa đổi trong lệnh đang chạy — sự kiện CHỈ ghi mã (mục 33). Sau lệnh: chỉ toàn nét của bộ triển khai (dời chữ ghi chú, dời cả mặt cắt…)
        /// → chỉ xét các bộ đó, bỏ đọc mô hình (người dùng 13/12: "chỉ 1 thao tác nhỏ thì cả bản vẽ bị vẽ lại"). <see cref="_touchedAll"/> = không rõ (xóa block, nét len / phào,
        /// quá nhiều) → xét mọi bộ như cũ.
        /// </summary>
        private readonly Dictionary<Database, HashSet<ObjectId>> _touched = new Dictionary<Database, HashSet<ObjectId>>();

        private readonly HashSet<Database> _touchedAll = new HashSet<Database>();

        /// <summary>Đối tượng vừa đổi của lần đồng bộ đang chờ lúc rảnh (gộp các lệnh chưa xét); <see cref="_pendingAll"/> = xét mọi bộ.</summary>
        private readonly HashSet<ObjectId> _pendingTouched = new HashSet<ObjectId>();

        private bool _pendingAll;

        /// <summary>Quá số đối tượng này (dán / sửa hàng loạt) → xét mọi bộ, không đọc thẻ từng đối tượng.</summary>
        private const int TouchedLimit = 3000;

        /// <summary>Nét trần đổi trong lệnh đang chạy / bản vẽ có nét trần chờ ✓ Cập nhật / bản vẽ chờ quét lúc mở.</summary>
        private readonly HashSet<Database> _ceilingTouched = new HashSet<Database>();

        /// <summary>
        /// Layer của các nét vừa vẽ / sửa / xóa. Sự kiện CHỈ ghi lại mã layer (AGENTS.md mục 33): đọc thiết lập trong sự kiện từng làm ✓ Cập nhật treo 14 giây
        /// (mỗi nét đọc cả bảng thiết lập 2 lần). Phân loại một lần khi lệnh xong (<see cref="ClassifyCurveLayers"/>).
        /// </summary>
        private readonly Dictionary<Database, HashSet<ObjectId>> _curveLayers = new Dictionary<Database, HashSet<ObjectId>>();

        /// <summary>Nét vừa đổi (layer, mã) — chỉ ghi; sau lệnh xét nét trên layer len / phào là nét mặt cắt của bộ (dời cả hình) hay nét len / phào trên mặt bằng (đọc vào phòng).</summary>
        private readonly Dictionary<Database, List<(ObjectId Layer, ObjectId Id)>> _curveIds = new Dictionary<Database, List<(ObjectId Layer, ObjectId Id)>>();
        private readonly HashSet<Document> _ceilingPending = new HashSet<Document>();
        private readonly List<Document> _ceilingScan = new List<Document>();
        private readonly List<ObjectId> _highlighted = new List<ObjectId>();
        private Document? _pendingSelect;
        private ObjectId _pendingEntity;
        private Document? _pendingSync;
        private ObjectId _redirectTarget;
        private Document? _pendingMarkup;

        /// <summary>Đối tượng vừa thêm trong lệnh đang chạy (sự kiện chỉ ghi mã) — COPY / dán cụm hình triển khai (02/12).</summary>
        private readonly Dictionary<Database, List<ObjectId>> _appended = new Dictionary<Database, List<ObjectId>>();

        private (Document Doc, List<ObjectId> Ids)? _pendingCopies;
        private bool _idleHooked;
        private bool _disposed;

        /// <summary>Bản vẽ cần đọc lại số sửa cửa chờ ghi vào xref (nút Cập nhật xref — 02/12).</summary>
        private Document? _pendingXref;

        /// <summary>Lệnh có thể đổi số sửa cửa chờ ghi vào xref.</summary>
        private static readonly HashSet<string> XrefEditCommands = new HashSet<string>(StringComparer.Ordinal)
        {
            "U", "UNDO", "REDO", "MREDO", "OOPS", ProjectCommandNames.PartnerOpening, ProjectCommandNames.DoorSample, ProjectCommandNames.DoorBlockSync, ProjectCommandNames.XrefUpdate,
            ProjectCommandNames.XrefNormalizeDone, ProjectCommandNames.XrefNormalizeCancel,
        };

        public RoomDeployWatcher(ProjectService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += OnDocumentCreated;
            documents.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            documents.DocumentActivated += OnDocumentActivated;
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
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }

                if (_idleHooked)
                {
                    AcApp.Idle -= OnIdle;
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng: bỏ qua.
            }

            _attached.Clear();
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        /// <summary>Đổi bản vẽ → đóng mini panel ký hiệu của bản vẽ cũ (handle bộ chỉ đúng trong bản vẽ đó).</summary>
        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            RefreshCeilingButton();
            _pendingXref = e.Document;
            HookIdle();
            DeployMarkupPanelHost? panel = ProjectRuntime.MarkupPanel;
            if (panel?.IsEditing == true && !ReferenceEquals(panel.Owner, e.Document))
            {
                panel.Hide();
            }

            DeployNotePanelHost? notes = ProjectRuntime.NotePanel;
            if (notes?.IsEditing == true && !ReferenceEquals(notes.Owner, e.Document))
            {
                notes.Hide();
            }

            DeployLevelPanelHost? levels = ProjectRuntime.LevelPanel;
            if (levels?.IsEditing == true && !ReferenceEquals(levels.Owner, e.Document))
            {
                levels.Hide();
            }

            DeployLintelPanelHost? lintels = ProjectRuntime.LintelPanel;
            if (lintels?.IsEditing == true && !ReferenceEquals(lintels.Owner, e.Document))
            {
                lintels.Hide();
            }

            PartnerOpeningPanelHost? partnerOpenings = ProjectRuntime.PartnerOpeningPanel;
            if (partnerOpenings?.IsEditing == true && !ReferenceEquals(partnerOpenings.Owner, e.Document))
            {
                partnerOpenings.Hide();
            }

            DeployPartPanelHost? parts = ProjectRuntime.PartPanel;
            if (parts?.IsEditing == true && !ReferenceEquals(parts.Owner, e.Document))
            {
                parts.Hide();
            }
        }

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }

            if (e.Document != null)
            {
                CeilingEditSession.Forget(e.Document); // phiên sửa nét trần của bản vẽ đã đóng
                CeilingDrawSession.Forget(e.Document);
            }

            if (e.Document != null && Commands.ProjectCommands.PendingPick is { } pending && ReferenceEquals(pending.Doc, e.Document))
            {
                Commands.ProjectCommands.PendingPick = null; // không giữ bản vẽ đã đóng
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.LispEnded += OnLispEnded;
                doc.CommandCancelled += OnCommandStopped;
                doc.CommandFailed += OnCommandStopped;
                _ceilingScan.Add(doc);
                _pendingXref = AcApp.DocumentManager.MdiActiveDocument;
                HookIdle();
                doc.Editor.PointMonitor += OnPointMonitor;
                doc.Database.ObjectModified += OnObjectChanged;
                doc.Database.ObjectAppended += OnObjectChanged;
                doc.Database.ObjectAppended += OnObjectAppended;
                doc.Database.ObjectErased += OnObjectErased;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandEnded -= OnCommandEnded;
            doc.LispEnded -= OnLispEnded;
            doc.CommandCancelled -= OnCommandStopped;
            doc.CommandFailed -= OnCommandStopped;
            _ceilingPending.Remove(doc);
            _ceilingScan.Remove(doc);
            doc.Editor.PointMonitor -= OnPointMonitor;
            _lastPoints.Remove(doc);
            doc.Database.ObjectModified -= OnObjectChanged;
            doc.Database.ObjectAppended -= OnObjectChanged;
            doc.Database.ObjectAppended -= OnObjectAppended;
            doc.Database.ObjectErased -= OnObjectErased;
            _appended.Remove(doc.Database);
            if (_pendingCopies.HasValue && ReferenceEquals(_pendingCopies.Value.Doc, doc))
            {
                _pendingCopies = null;
            }

            _dirty.Remove(doc.Database);
            _curveLayers.Remove(doc.Database);
            _curveIds.Remove(doc.Database);
            _touched.Remove(doc.Database);
            _touchedAll.Remove(doc.Database);
        }

        // ---------- Đổi mô hình → vẽ lại ----------

        private void OnObjectChanged(object sender, ObjectEventArgs e)
        {
            // AttributeReference: EATTEDIT số trích đoạn / tên mặt cắt trên mặt bằng gốc (V3) chỉ sửa thuộc tính, không đụng BlockReference.
            // DBText / Leader: dời chữ ghi chú vật liệu → leader nối lại ngay sau lệnh (25/11, như ký hiệu trích đoạn).
            if (sender is Database db && (e.DBObject is BlockReference || e.DBObject is AttributeReference))
            {
                _dirty.Add(db); // chỉ đánh dấu (không đọc gì trong sự kiện)
                Touch(db, e.DBObject is AttributeReference attribute ? attribute.OwnerId : e.DBObject.ObjectId);
            }
            else if (sender is Database notesDb && (e.DBObject is DBText || e.DBObject is Leader))
            {
                _notesDirty.Add(notesDb);
                Touch(notesDb, e.DBObject.ObjectId);
            }
            else if (sender is Database curveDb && e.DBObject is Curve curve)
            {
                NoteNiche(curveDb, curve);
                NoteCurve(curveDb, curve);
            }
        }

        /// <summary>Polyline hốc tường (18/12 — hốc là polyline thường) đổi / xóa (hoặc polyline chỉ trần — CT3) → mô hình đổi: bộ triển khai có tường chứa hốc vẽ lại. Chỉ đọc dấu XData (rẻ — mục 33).</summary>
        private void NoteNiche(Database db, Curve curve)
        {
            try
            {
                if (TPArch.Cad.AutoCAD.Walls.NicheEntities.IsCarrier(curve) || TPArch.Cad.AutoCAD.Interior.MoldingEntities.IsCarrier(curve)) // + chỉ trần (CT3, 21/12)
                {
                    _dirty.Add(db);
                    Touch(db, curve.ObjectId);
                }
            }
            catch (System.Exception)
            {
                // Đối tượng chưa đọc được (đang tạo) → bỏ qua.
            }
        }

        /// <summary>Ghi mã đối tượng vừa đổi (chỉ ghi — mục 33).</summary>
        private void Touch(Database db, ObjectId id)
        {
            if (_touchedAll.Contains(db))
            {
                return;
            }

            if (id.IsNull)
            {
                _touchedAll.Add(db); // đối tượng chưa vào bản vẽ: không biết của ai
                _touched.Remove(db);
                return;
            }

            if (!_touched.TryGetValue(db, out HashSet<ObjectId>? ids))
            {
                _touched[db] = ids = new HashSet<ObjectId>();
            }

            ids.Add(id);
            if (ids.Count > TouchedLimit)
            {
                _touchedAll.Add(db);
                _touched.Remove(db);
            }
        }

        /// <summary>Lệnh xong: chuyển đối tượng vừa đổi sang lần đồng bộ chờ lúc rảnh (<paramref name="keep"/>) hoặc bỏ (lệnh tool tự vẽ, lùi / làm lại).</summary>
        private void TakeTouched(Database db, bool keep)
        {
            bool all = _touchedAll.Remove(db);
            _touched.TryGetValue(db, out HashSet<ObjectId>? ids);
            _touched.Remove(db);
            if (!keep)
            {
                return;
            }

            if (all || _pendingAll)
            {
                _pendingAll = true;
                _pendingTouched.Clear();
            }
            else if (ids != null)
            {
                _pendingTouched.UnionWith(ids);
            }
        }

        private void OnObjectAppended(object sender, ObjectEventArgs e)
        {
            if (!(sender is Database db) || !(e.DBObject is Entity) || e.DBObject.ObjectId.IsNull)
            {
                return;
            }

            if (!_appended.TryGetValue(db, out List<ObjectId>? ids))
            {
                _appended[db] = ids = new List<ObjectId>();
            }

            ids.Add(e.DBObject.ObjectId);
        }

        /// <summary>Lệnh / LISP xong (COPY kết thúc bằng Esc cũng tính): đối tượng vừa thêm → xét lúc rảnh; lệnh tool tự vẽ, lùi / làm lại → bỏ.</summary>
        private void NoteCopies(Document doc, string name)
        {
            if (!_appended.TryGetValue(doc.Database, out List<ObjectId>? ids))
            {
                return;
            }

            _appended.Remove(doc.Database);
            if (SkipCommands.Contains(name))
            {
                return;
            }

            if (_pendingCopies.HasValue && ReferenceEquals(_pendingCopies.Value.Doc, doc))
            {
                _pendingCopies.Value.Ids.AddRange(ids);
            }
            else
            {
                _pendingCopies = (doc, ids);
            }

            HookIdle();
        }

        /// <summary>Có cụm hình triển khai vừa chép → lệnh đồng bộ nhận thành bộ riêng (một bước UNDO với COPY). true = đã gửi lệnh.</summary>
        private bool SendCopies()
        {
            if (!_pendingCopies.HasValue || !ReferenceEquals(_pendingCopies.Value.Doc, AcApp.DocumentManager.MdiActiveDocument)
                || !string.IsNullOrEmpty(_pendingCopies.Value.Doc.CommandInProgress) || BlockEditState.IsEditing())
            {
                return false;
            }

            (Document doc, List<ObjectId> ids) = _pendingCopies.Value;
            _pendingCopies = null;
            List<ObjectId> found = doc.ReadOnly(tr => ViewRenderer.FindDeployCopies(tr, doc.Database, ids));
            if (found.Count == 0)
            {
                return false;
            }

            Commands.ProjectCommands.PendingDeployCopies = (doc, found);
            Commands.ProjectCommands.PendingDeploySync = null; // đồng bộ cụm chép xét mọi bộ
            EditSync.SendFollowUp(doc, ProjectCommandNames.RoomDeploySync);
            return true;
        }

        /// <summary>Chạy cho MỌI nét (kể cả dán hàng nghìn nét): không mở transaction, không đọc thiết lập.</summary>
        private void NoteCurve(Database db, Curve curve)
        {
            try
            {
                ObjectId layer = curve.LayerId;
                if (!_curveLayers.TryGetValue(db, out HashSet<ObjectId>? layers))
                {
                    _curveLayers[db] = layers = new HashSet<ObjectId>();
                }

                layers.Add(layer);
                if (!_curveIds.TryGetValue(db, out List<(ObjectId Layer, ObjectId Id)>? curves))
                {
                    _curveIds[db] = curves = new List<(ObjectId Layer, ObjectId Id)>();
                }

                if (curves.Count <= TouchedLimit)
                {
                    curves.Add((layer, curve.ObjectId));
                }

                if (CeilingDrawSession.Holds(db) && CeilingDrawSession.Kind == CeilingEditSession.Zone && layer == CeilingDrawSession.LayerId && !curve.ObjectId.IsNull)
                {
                    CeilingDrawSession.Remember(curve.ObjectId); // cao đã gõ ở nút Giật cấp cho nét vừa vẽ (kể cả TRIM / FILLET tạo nét mới)
                }
            }
            catch (System.Exception)
            {
                // Đối tượng chưa đọc được (đang tạo) → bỏ qua.
            }
        }

        /// <summary>Tên layer theo vai trò (bảng ⚙ Tiêu chuẩn; chưa có dòng → tên chuẩn của tool).</summary>
        private static HashSet<string> LayerNames(ProjectSettings settings, params string[] roles) =>
            new HashSet<string>(roles.Select(role => DeployLayers.SettingsLayerFor(role) is string id && settings.FindLayer(id) is LayerDefinition standard
                ? standard.Layer
                : DeployLayers.For(role).Name), StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Sau lệnh: layer nét vừa đổi là len / phào (→ đọc vào phòng) hay trần (→ nút ✓ sáng; KHÔNG tự vẽ lại, 29/11). Đọc thiết lập + tên layer MỘT lần, chỉ đọc.
        /// </summary>
        private void ClassifyCurveLayers(Document doc)
        {
            Database db = doc.Database;
            if (!_curveLayers.TryGetValue(db, out HashSet<ObjectId>? layers))
            {
                return;
            }

            _curveLayers.Remove(db);
            _curveIds.TryGetValue(db, out List<(ObjectId Layer, ObjectId Id)>? curves);
            _curveIds.Remove(db);
            try
            {
                Dictionary<ObjectId, string> names = doc.ReadOnly(tr => layers.Where(id => !id.IsNull && !id.IsErased)
                    .ToDictionary(id => id, id => tr.GetObject(id, OpenMode.ForRead) is LayerTableRecord record ? record.Name : string.Empty));
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                // Len = đối tượng Len tường riêng trên layer len (spec interior/skirting.md câu 5) — không đọc vào phòng; chỉ nét phào.
                HashSet<string> finish = LayerNames(settings, DeployLayers.Cornice);
                var finishLayers = new HashSet<ObjectId>(names.Where(n => finish.Contains(n.Value)).Select(n => n.Key));
                if (finishLayers.Count > 0 && !OnlyDeployCurves(doc, curves, finishLayers))
                {
                    _dirty.Add(db); // nét len / phào trên mặt bằng (sửa / vẽ thêm) → đọc vào phòng sau lệnh (spec "Len / phào tùy chỉnh")
                    _touchedAll.Add(db); // nét len / phào thuộc dữ liệu phòng → xét cả nguồn
                }

                if (names.Values.Any(LayerNames(settings, DeployLayers.CeilingStep, DeployLayers.CeilingCurtain, DeployLayers.CeilingLed).Contains))
                {
                    _ceilingTouched.Add(db);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi đọc layer nét vừa đổi.", ex);
            }
        }

        /// <summary>
        /// Nét vừa đổi trên layer len / phào đều là nét mặt cắt / mặt đứng của bộ triển khai (thẻ nguồn khác nét len / phào mặt bằng) — vd. dời nguyên một mặt cắt (13/12): không phải
        /// sửa len / phào → không xét cả nguồn. Không rõ (quá nhiều nét, nét mới vẽ, nét len / phào mặt bằng) → false. Chỉ đọc.
        /// </summary>
        private static bool OnlyDeployCurves(Document doc, List<(ObjectId Layer, ObjectId Id)>? curves, HashSet<ObjectId> finishLayers)
        {
            if (curves is null || curves.Count > TouchedLimit)
            {
                return false;
            }

            return doc.ReadOnly(tr => curves.Where(c => finishLayers.Contains(c.Layer)).All(c => !c.Id.IsNull && !c.Id.IsErased
                && tr.GetObject(c.Id, OpenMode.ForRead, false, true) is Entity entity && DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId.Length > 0
                && tag.SourceKind != DeployParts.WallFinish));
        }

        private void OnObjectErased(object sender, ObjectErasedEventArgs e)
        {
            if (sender is Database db && e.DBObject is BlockReference)
            {
                _dirty.Add(db);
                Touch(db, e.DBObject.ObjectId); // xóa block: block ngoài bộ (tường, cửa, phòng…) → xét mọi bộ (DeploysOf)
            }
            else if (sender is Database curveDb && e.DBObject is Curve curve)
            {
                NoteNiche(curveDb, curve);
                NoteCurve(curveDb, curve);
            }
        }

        // ---------- Nét trần: chờ ✓ Cập nhật ----------

        /// <summary>Lệnh vẽ lại đọc hết nét trần vào phòng → không còn gì chờ cập nhật.</summary>
        private static readonly string[] CeilingReadCommands =
        {
            ProjectCommandNames.RoomDeploy, ProjectCommandNames.RoomDeploySync, ProjectCommandNames.RoomDeployPart, ProjectCommandNames.CeilingApply, ProjectCommandNames.ViewUpdate,
        };

        /// <summary>Sau mỗi lệnh / LISP: nét trần vừa đổi bởi NGƯỜI DÙNG (lệnh CAD, dim ảo) → bản vẽ có thay đổi chờ cập nhật; lệnh vẽ lại → hết.</summary>
        private void CeilingAfterCommand(Document doc, string name)
        {
            ClassifyCurveLayers(doc);
            bool touched = _ceilingTouched.Remove(doc.Database);
            if (CeilingReadCommands.Contains(name))
            {
                _ceilingPending.Remove(doc);
            }
            else if (touched && (!name.StartsWith("TPA_", StringComparison.Ordinal) || name == ProjectCommandNames.RoomDeployCeilingEdge))
            {
                _ceilingPending.Add(doc);
            }

            RefreshCeilingButton();
        }

        private void RefreshCeilingButton()
        {
            Document? active = AcApp.DocumentManager.MdiActiveDocument;
            CeilingUiState.SetPending(active != null && _ceilingPending.Contains(active));
        }

        private void OnCommandStopped(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                string name = (e.GlobalCommandName ?? string.Empty).TrimStart('_', '.', '-').ToUpperInvariant();
                CeilingAfterCommand(doc, name); // Esc giữa PLINE vẫn để lại nét
                NoteCopies(doc, name);
            }
        }

        /// <summary>
        /// Lúc mở bản vẽ: còn nét người dùng vẽ trên layer trần chưa vào dữ liệu (đóng trước khi bấm ✓) → nút sáng. Chỉ xét tên layer rồi mới mở nét. Chỉ đọc.
        /// </summary>
        private void ScanCeilingLines(Document doc)
        {
            Database db = doc.Database;
            bool found = doc.ReadOnly(tr =>
            {
                var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                if (ViewReader.RoomDeploys(tr, db).Count == 0)
                {
                    return false;
                }

                HashSet<string> names = LayerNames(ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings(), DeployLayers.CeilingStep, DeployLayers.CeilingCurtain, DeployLayers.CeilingLed);
                foreach (ObjectId id in model)
                {
                    if (!id.IsErased && (id.ObjectClass.DxfName == "LWPOLYLINE" || id.ObjectClass.DxfName == "LINE" || id.ObjectClass.DxfName == "ARC" || id.ObjectClass.DxfName == "CIRCLE")
                        && tr.GetObject(id, OpenMode.ForRead) is Entity entity && names.Contains(entity.Layer) && DeployRepresentation.Read(entity) is null)
                    {
                        return true;
                    }
                }

                return false;
            });

            if (found)
            {
                _ceilingPending.Add(doc);
                RefreshCeilingButton();
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (!(sender is Document doc))
            {
                return;
            }

            string name = (e.GlobalCommandName ?? string.Empty).TrimStart('_', '.', '-').ToUpperInvariant();
            if (name != ProjectCommandNames.RoomDeploySync)
            {
                Commands.ProjectCommands.PendingDeploySync = null; // có lệnh khác chen trước lần đồng bộ đã gửi → lần đó xét mọi bộ (an toàn)
            }

            CeilingAfterCommand(doc, name);
            NoteCopies(doc, name);
            if (XrefEditCommands.Contains(name))
            {
                _pendingXref = doc;
                HookIdle();
            }

            if (name == ProjectCommandNames.RoomDeployMarkup || name == ProjectCommandNames.RoomDeployNote || name == ProjectCommandNames.RoomDeployLevel || name == ProjectCommandNames.PartnerOpening)
            {
                _pendingMarkup = doc; // lệnh vừa vẽ lại + chọn lại ký hiệu → nạp lại mini panel
                HookIdle();
            }

            // Đang sửa nét trần bằng dim ảo (29/11): lệnh khác trên polyline (MOVE, grip, U…) KHÔNG đồng bộ ngay — bỏ chọn mới đồng bộ MỘT lần, và chỉ khi đã sửa; AutoCAD bỏ chọn
            // sau lệnh → chọn lại.
            if (CeilingEditSession.IsFor(doc) && name != ProjectCommandNames.RoomDeployCeilingEdge)
            {
                if (name == ProjectCommandNames.RoomDeployPart || name == ProjectCommandNames.RoomDeploySync)
                {
                    CeilingEditSession.End(doc); // lệnh vẽ lại đã đọc nét đã sửa
                }
                else
                {
                    CeilingEditSession.HoldAfterCommand = true;
                    _dirty.Remove(doc.Database);
                    _notesDirty.Remove(doc.Database);
                    TakeTouched(doc.Database, keep: false);
                    _pendingMarkup = doc;
                    HookIdle();
                    return;
                }
            }

            if (name == "U" || name == "UNDO" || name == "REDO" || name == "MREDO")
            {
                ProjectRuntime.PartnerOpeningPanel?.Hide(); // số trên panel cửa nền đối tác không còn khớp bản vẽ đã lùi
                ProjectRuntime.PartPanel?.Hide();
            }

            if (SkipCommands.Contains(name))
            {
                _dirty.Remove(doc.Database);
                _notesDirty.Remove(doc.Database);
                TakeTouched(doc.Database, keep: false);
                return;
            }

            bool notes = _notesDirty.Remove(doc.Database);
            bool dirty = _dirty.Remove(doc.Database);
            if (dirty || notes)
            {
                bool merge = ReferenceEquals(_pendingSync, doc); // lệnh trước chưa kịp xét (chưa rảnh) → gộp
                if (!merge)
                {
                    _pendingTouched.Clear();
                    _pendingAll = false;
                }

                _pendingNotesOnly = !dirty && (!merge || _pendingNotesOnly);
                _pendingSync = doc;
                TakeTouched(doc.Database, keep: true);
                HookIdle();
            }
            else
            {
                TakeTouched(doc.Database, keep: false);
            }
        }

        /// <summary>
        /// LISP vừa chạy xong (công cụ chọn nhanh / <c>sssetfirst</c> của người dùng): sự kiện đổi vùng chọn rơi vào lúc LISP đang chạy nên bị bỏ qua → xét lại mini panel theo vùng
        /// chọn lúc rảnh (chỉ đọc).
        /// </summary>
        private void OnLispEnded(object sender, EventArgs e)
        {
            if (sender is Document doc)
            {
                CeilingAfterCommand(doc, "LISP");
                NoteCopies(doc, "LISP");
                _pendingMarkup = doc;
                HookIdle();
            }
        }

        // ---------- Chọn nét → cấu kiện gốc ----------

        private void OnImpliedSelectionChanged(object? sender, EventArgs e)
        {
            if (!(sender is Document doc) || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument) || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            try
            {
                PromptSelectionResult selection = doc.Editor.SelectImplied();
                ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
                if (ids.Length == 1 && ids[0] == _redirectTarget)
                {
                    return; // chính lần chọn cấu kiện gốc do bộ này đặt → giữ tô sáng
                }

                ClearHighlight(doc);
                _redirectTarget = ObjectId.Null;
                _pendingMarkup = doc; // mini panel ký hiệu mặt bằng gốc (V4): xét lúc rảnh — chọn / bỏ chọn
                HookIdle();
                if (ids.Length != 1)
                {
                    return;
                }

                _pendingSelect = doc;
                _pendingEntity = ids[0];
                HookIdle();
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi đọc nét triển khai đang chọn.", ex);
            }
        }

        private void HookIdle()
        {
            if (!_idleHooked)
            {
                _idleHooked = true;
                AcApp.Idle += OnIdle;
            }
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _idleHooked = false;
            Document? select = _pendingSelect;
            ObjectId entity = _pendingEntity;
            Document? sync = _pendingSync;
            bool syncAll = _pendingAll;
            var touched = new List<ObjectId>(_pendingTouched);
            _pendingTouched.Clear();
            _pendingAll = false;
            Document? markup = _pendingMarkup;
            Document? scan = _ceilingScan.Count > 0 ? _ceilingScan[0] : null;
            if (scan != null)
            {
                _ceilingScan.RemoveAt(0);
            }

            Document? xref = _pendingXref;
            _pendingSelect = null;
            _pendingEntity = ObjectId.Null;
            _pendingSync = null;
            _pendingMarkup = null;
            _pendingXref = null;
            var timer = new RedrawTimer(); // đo một lượt rảnh (mục 33): bấm chọn → mini panel phải tức thì
            try
            {
                if (xref != null && !xref.IsDisposed && ReferenceEquals(xref, AcApp.DocumentManager.MdiActiveDocument))
                {
                    XrefUiState.Set(xref.ReadOnly(tr => Commands.ProjectCommands.PendingXrefEdits(tr, xref.Database)));
                    timer.Step("xref");
                }

                if (scan != null && !scan.IsDisposed)
                {
                    ScanCeilingLines(scan);
                    if (_ceilingScan.Count > 0)
                    {
                        HookIdle();
                    }
                }

                if (markup != null && ReferenceEquals(markup, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(markup.CommandInProgress))
                {
                    ShowMarkupPanel(markup);
                    timer.Step("kyHieu");
                    ShowNotePanel(markup);
                    timer.Step("ghiChu");
                    ShowLevelPanel(markup);
                    timer.Step("cos");
                    ShowLintelPanel(markup);
                    timer.Step("lanhTo");
                    ShowPartnerOpeningPanel(markup);
                    timer.Step("cua");
                    ShowPartPanel(markup);
                    timer.Step("cauKien");
                }

                if (SendCopies())
                {
                    return; // lệnh đồng bộ cũng vẽ lại các bộ cần vẽ
                }

                if (sync != null && ReferenceEquals(sync, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(sync.CommandInProgress)
                    && NeedsSync(sync, _pendingNotesOnly, syncAll ? null : touched) is (true, var limit))
                {
                    Commands.ProjectCommands.PendingDeploySync = limit is null ? null : (sync, limit);
                    EditSync.SendFollowUp(sync, ProjectCommandNames.RoomDeploySync);
                    return;
                }

                if (select != null && ReferenceEquals(select, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(select.CommandInProgress) && !entity.IsNull)
                {
                    SelectSource(select, entity);
                    timer.Step("nguon");
                }

                if ((markup != null || select != null) && timer.ElapsedMs > 100)
                {
                    timer.Log("Bấm chọn trên hình triển khai chậm"); // chỉ lần chậm: bấm chạy liên tục, không ghi rác vào log
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi bộ theo dõi triển khai phòng.", ex);
            }
        }

        /// <summary>
        /// Vùng chọn chỉ gồm MỘT loại ký hiệu mặt bằng gốc (nét đứt / hướng nhìn / trích đoạn) của các bộ triển khai → mini panel loại đó (nhiều bộ = áp cả); khác → ẩn panel.
        /// Chỉ đọc (<c>doc.ReadOnly</c>).
        /// </summary>
        private void ShowMarkupPanel(Document doc)
        {
            DeployMarkupPanelHost? panel = ProjectRuntime.MarkupPanel;
            if (panel is null)
            {
                return;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = _service.GetCurrent();
            (DeployMarkupInfo? info, List<long> anchors) = doc.ReadOnly(tr =>
            {
                string kind = string.Empty;
                bool inDrawing = false;
                var deployIds = new List<string>();
                foreach (ObjectId id in ids)
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(DeployRepresentation.Read(entity) is DeployTag tag)
                        || tag.SourceKind != DeployMarkupRules.SourceKind || (kind.Length > 0 && tag.SourceId != kind))
                    {
                        return ((DeployMarkupInfo?)null, new List<long>());
                    }

                    kind = tag.SourceId;
                    inDrawing |= tag.View != DeployMarkupRules.ViewKey; // ký hiệu trên trích đoạn (cùng chức năng, đồng bộ — AGENTS.md mục 31)
                    if (!deployIds.Contains(tag.DeployId))
                    {
                        deployIds.Add(tag.DeployId);
                    }
                }

                if (kind.Length == 0)
                {
                    return (null, new List<long>()); // không chọn ký hiệu nào: khỏi quét bản vẽ (Esc / bỏ chọn — lúc rảnh)
                }

                List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.RoomDeploys(tr, db).Where(d => deployIds.Contains(d.Deploy.Id)).ToList();
                if (deploys.Count == 0)
                {
                    return (null, new List<long>());
                }

                RoomDeploy first = deploys[0].Deploy;
                DeployMarkup markup = first.Markup;
                var renderer = new ViewRenderer(tr, db, settings, project);
                Room? room = renderer.ReadRoom(first.RoomId);
                var data = new DeployMarkupInfo
                {
                    Kind = kind,
                    Title = deploys.Count > 1 ? $"{deploys.Count} phòng" : room is null ? string.Empty : RoomDeployRules.RoomTitle(room, first),
                    OffsetPaper = markup.OffsetPaper,
                    RadiusPaper = markup.RadiusPaper,
                    BoxHidden = markup.BoxHidden || renderer.MarkupEntity(first, DeployMarkupRules.BoxId).IsNull, // chưa có nét đứt trên bản vẽ = đang ẩn (con mắt bấm là hiện)
                    OnlyThis = deploys.All(d => d.Deploy.Markup.Custom),
                    Detail = DeployMarkupRules.DetailOf(markup),
                    DetailAuto = markup.DetailText.Length == 0,
                    Sheet = markup.LastSheet,
                    SheetAuto = markup.SheetText.Length == 0,
                    CalloutName = markup.LastTitle,
                    CalloutNameAuto = markup.TitleText.Length == 0,
                    Symbol = kind == DeployMarkupRules.ElevId ? (inDrawing && markup.DrawingElevOwn ? markup.DrawingElevSymbol : markup.ElevSymbol) : markup.CalloutSymbol,
                    InDrawing = inDrawing && kind == DeployMarkupRules.ElevId,
                    DrawingOwn = deploys.All(d => d.Deploy.Markup.DrawingElevOwn),
                    Line = markup.Line.Clone(),
                    Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100, // nét đứt vẽ theo tỷ lệ bản vẽ (MarkupScale), không theo tỷ lệ bộ
                    DefaultLayer = DeployLayers.SettingsLayerFor(nameof(DeployStroke.Frame)) is string frameId && settings.FindLayer(frameId) is LayerDefinition standard
                        ? standard.Layer
                        : DeployLayers.For(nameof(DeployStroke.Frame)).Name,
                };
                if (kind == DeployMarkupRules.BoxId)
                {
                    // Phần "Nét" (⚙ — V4b): layer + kiểu nét của bản vẽ (chỉ đọc) + kiểu nét đứt chuẩn (tải từ acadiso.lin khi chọn).
                    foreach (ObjectId id in (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead))
                    {
                        var layer = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (!layer.IsErased && !layer.Name.Contains("|"))
                        {
                            data.Layers.Add(layer.Name);
                        }
                    }

                    foreach (ObjectId id in (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead))
                    {
                        var linetype = (LinetypeTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (!linetype.IsErased && !linetype.Name.Contains("|")
                            && !string.Equals(linetype.Name, "ByLayer", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(linetype.Name, "ByBlock", StringComparison.OrdinalIgnoreCase))
                        {
                            data.Linetypes.Add(linetype.Name);
                        }
                    }

                    data.Linetypes.AddRange(new[] { "DASHED", "DASHED2", "DASHEDX2", "HIDDEN", "HIDDEN2", "ACAD_ISO02W100", "ACAD_ISO03W100", "DASHDOT", "CENTER", "PHANTOM" });
                }
                foreach (RoomDeployElevation? e in DeployMarkupRules.SlotsByName(inDrawing ? markup.DrawingSlots : markup.LastSlots, first.Elevations))
                {
                    data.Slots.Add((e?.Name ?? string.Empty, e?.Enabled == true));
                }

                string libraryKind = kind == DeployMarkupRules.ElevId ? DeploySymbolKinds.Elevation : DeploySymbolKinds.Callout;
                data.Library.AddRange(ProjectRuntime.DeploySymbols.Load().Items.Where(i => i.Kind == libraryKind).Select(i => i.Block));
                return (data, deploys.Select(d => d.Id.Handle.Value).ToList());
            });

            if (info is null)
            {
                panel.Hide();
                return;
            }

            panel.ShowEdit(doc, info, anchors);
        }

        /// <summary>
        /// Vùng chọn là MỘT ghi chú vật liệu (Multileader của bộ triển khai, khóa "/N/") → mini panel ghi chú (25/11); khác → ẩn. Chỉ đọc (<c>doc.ReadOnly</c>).
        /// </summary>
        private void ShowNotePanel(Document doc)
        {
            DeployNotePanelHost? panel = ProjectRuntime.NotePanel;
            if (panel is null)
            {
                return;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            if (ids.Length != 1)
            {
                panel.Hide();
                return;
            }

            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = _service.GetCurrent();
            (DeployNoteInfo? info, long anchor) = doc.ReadOnly(tr =>
            {
                // Chữ hoặc leader của ghi chú (Leader + chữ như trích đoạn — 25/11): khóa "<hình>/N/<loại>/T|L".
                if (ids[0].IsErased || !(tr.GetObject(ids[0], OpenMode.ForRead) is Entity picked) || !(picked is DBText || picked is Leader)
                    || !(DeployRepresentation.Read(picked) is DeployTag tag) || !tag.Key.Contains("/N/"))
                {
                    return ((DeployNoteInfo?)null, 0L);
                }

                string[] parts = tag.Key.Split('/');
                if (parts.Length < 4)
                {
                    return (null, 0L);
                }

                string noteId = parts[2];
                string textKey = string.Join("/", parts.Take(3)) + "/T";
                (ObjectId Id, RoomDeploy Deploy) found = ViewReader.RoomDeploys(tr, db).FirstOrDefault(d => d.Deploy.Id == tag.DeployId);
                if (found.Deploy is null)
                {
                    return (null, 0L);
                }

                Room? room = new ViewRenderer(tr, db, settings, project).ReadRoom(found.Deploy.RoomId);
                DeployNoteSetting? setting = found.Deploy.Note(tag.View, noteId);
                string current = picked is DBText own ? own.TextString : string.Empty;
                if (current.Length == 0)
                {
                    foreach (long handle in found.Deploy.Handles)
                    {
                        if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is DBText label
                            && DeployRepresentation.Read(label) is DeployTag labelTag && labelTag.Key == textKey)
                        {
                            current = label.TextString;
                            break;
                        }
                    }
                }

                var data = new DeployNoteInfo
                {
                    Kind = noteId,
                    View = tag.View,
                    Title = (room is null ? string.Empty : RoomDeployRules.RoomTitle(room, found.Deploy) + " · ") + "Mặt cắt " + tag.View,
                    Text = current,
                    Own = setting != null && setting.Text.Length > 0,
                    Arrow = setting?.Arrow ?? DeployNoteRules.ArrowDot,
                    Shape = setting?.Shape ?? DeployNoteRules.ShapeAuto,
                };
                data.Presets.AddRange(NotePresetStore.Load().Of(noteId));
                return (data, found.Id.Handle.Value);
            });

            if (info is null)
            {
                panel.Hide();
                return;
            }

            panel.ShowEdit(doc, info, ids[0].Handle.Value, anchor);
        }

        /// <summary>
        /// Vùng chọn là MỘT ký hiệu cao độ của mặt cắt phòng (thẻ nguồn "level") → mini panel cos (25/11, chặng C1); khác → ẩn. Chỉ đọc (<c>doc.ReadOnly</c>).
        /// </summary>
        private void ShowLevelPanel(Document doc)
        {
            DeployLevelPanelHost? panel = ProjectRuntime.LevelPanel;
            if (panel is null)
            {
                return;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            if (ids.Length != 1)
            {
                panel.Hide();
                return;
            }

            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = _service.GetCurrent();
            (DeployLevelInfo? info, long anchor) = doc.ReadOnly(tr =>
            {
                if (ids[0].IsErased || !(tr.GetObject(ids[0], OpenMode.ForRead) is BlockReference mark) || !(DeployRepresentation.Read(mark) is DeployTag tag)
                    || tag.SourceKind != DeploySymbolKinds.Level)
                {
                    return ((DeployLevelInfo?)null, 0L);
                }

                (ObjectId Id, RoomDeploy Deploy) found = ViewReader.RoomDeploys(tr, db).FirstOrDefault(d => d.Deploy.Id == tag.DeployId);
                if (found.Deploy is null)
                {
                    return (null, 0L);
                }

                // Đọc nhẹ (phòng + khung tầng), không dựng cả nguồn bộ — chạy mỗi lần bấm chọn.
                Room? room = new ViewRenderer(tr, db, settings, project).ReadRoom(found.Deploy.RoomId);
                if (room is null)
                {
                    return (null, 0L);
                }

                BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == room.LevelId);
                double elevation = tag.SourceId == LevelMarkRules.Level ? room.LevelElevation
                    : tag.SourceId == LevelMarkRules.Upper ? (level is null ? null : ProjectRules.Above(project, level)?.Elevation) ?? room.FloorElevation
                    : room.FloorElevation;
                string autoName = Commands.ProjectCommands.AutoLevelName(project, room, tag.SourceId);
                LevelMarkLook look = LevelMarkRules.Resolve(found.Deploy.LevelMarks, tag.View, tag.SourceId, elevation, ProjectRules.FormatCos(elevation), autoName);
                var data = new DeployLevelInfo
                {
                    Kind = tag.SourceId,
                    View = tag.View,
                    Title = RoomDeployRules.RoomTitle(room, found.Deploy) + (tag.SourceId == LevelMarkRules.Plan ? " · Mặt bằng" : " · Mặt cắt " + tag.View),
                    Elevation = elevation,
                    Look = look,
                    Left = LevelMarkRules.LeftSide(found.Deploy.LevelMarks, tag.View, tag.SourceId),
                };
                return (data, found.Id.Handle.Value);
            });

            if (info is null)
            {
                panel.Hide();
                return;
            }

            panel.ShowEdit(doc, info, anchor);
        }

        /// <summary>
        /// Sau lệnh: có bộ nào cần đồng bộ không. <paramref name="touched"/> = đối tượng vừa đổi (null = không rõ): toàn nét của bộ triển khai → chỉ xét các bộ đó, bỏ đọc mô hình, trả
        /// đúng các bộ cần (lệnh đồng bộ chỉ làm các bộ này); có block ngoài bộ (tường, cửa, phòng, neo…) → xét mọi bộ như cũ (Limit null). Chỉ đọc.
        /// </summary>
        private (bool Needed, Dictionary<string, bool>? Limit) NeedsSync(Document doc, bool notesOnly, IReadOnlyCollection<ObjectId>? touched)
        {
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = _service.GetCurrent();
            Database db = doc.Database;
            var timer = new RedrawTimer();
            Dictionary<string, bool>? limit = null;
            bool needed = doc.ReadOnly(tr =>
            {
                List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.RoomDeploys(tr, db);
                if (deploys.Count == 0)
                {
                    return false;
                }

                var renderer = new ViewRenderer(tr, db, settings, project);

                renderer.CacheModel(); // một lần đọc mô hình cho mọi bộ (16/12, B2)
                if (touched != null && DeploysOf(tr, touched, deploys.ToDictionary(d => d.Id, d => d.Deploy.Id)) is (HashSet<string> sets, HashSet<string> rooms))
                {
                    limit = new Dictionary<string, bool>(StringComparer.Ordinal);
                    foreach ((ObjectId id, RoomDeploy deploy) in deploys)
                    {
                        bool room = rooms.Contains(deploy.RoomId); // tag phòng của bộ đổi → đọc lại nguồn (tên, hoàn thiện…); chỉ dời tag thì nguồn như cũ
                        if ((room || sets.Contains(deploy.Id)) && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                            && renderer.CheckDeploy(reference, deploy, modelUnchanged: !room) != DeployDirt.None)
                        {
                            limit[deploy.Id] = room;
                        }
                    }

                    return limit.Count > 0;
                }

                return notesOnly
                    ? deploys.Any(d => renderer.NotesDisconnected(d.Deploy)) // chỉ chữ / leader đổi: chữ ghi chú bị dời → nối lại leader
                    : deploys.Any(d => tr.GetObject(d.Id, OpenMode.ForRead) is BlockReference reference && renderer.NeedsDeployUpdate(reference, d.Deploy));
            });
            timer.Step("xet");
            timer.Log("Sau lệnh: xét " + (limit != null ? touched!.Count + " đối tượng vừa đổi" : touched is null ? "mọi bộ (không rõ đối tượng)" : "mọi bộ") + " — cần vẽ lại = " + needed);
            return (needed, limit);
        }

        /// <summary>
        /// Bộ triển khai chứa các đối tượng vừa đổi (thẻ <see cref="DeployTag"/>) + phòng có tag vừa đổi (dời tên phòng — 13/12: chỉ xét bộ của phòng đó); null = có block / thuộc tính
        /// KHÔNG thuộc bộ nào (tường, cửa, neo bộ, xref…) → mô hình có thể đã đổi. Chữ / leader ngoài bộ không ảnh hưởng hình triển khai → bỏ qua. Chỉ đọc.
        /// </summary>
        /// <param name="anchors">Neo bộ → mã bộ (dời neo = dời mặt bằng của bộ đó, không phải mô hình).</param>
        private static (HashSet<string> Sets, HashSet<string> Rooms)? DeploysOf(Transaction tr, IEnumerable<ObjectId> ids, IReadOnlyDictionary<ObjectId, string> anchors)
        {
            var sets = new HashSet<string>(StringComparer.Ordinal);
            var rooms = new HashSet<string>(StringComparer.Ordinal);
            foreach (ObjectId id in ids)
            {
                if (id.IsNull || !(tr.GetObject(id, OpenMode.ForRead, true, true) is Entity entity)) // đã xóa vẫn đọc được thẻ / chủ
                {
                    continue;
                }

                if (DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId.Length > 0)
                {
                    sets.Add(tag.DeployId);
                }
                else if (anchors.TryGetValue(id, out string? anchorOf))
                {
                    sets.Add(anchorOf);
                }
                else if (TPArch.Cad.AutoCAD.Walls.NicheEntities.IsCarrier(entity) || TPArch.Cad.AutoCAD.Interior.MoldingEntities.IsCarrier(entity))
                {
                    return null; // hốc tường / chỉ trần (CT3) dời / sửa / xóa (polyline — dấu XData đọc được cả khi đã xóa) → mô hình đổi
                }
                else if (entity.IsErased)
                {
                    if (entity is BlockReference)
                    {
                        return null; // block vừa xóa (tường, cửa, tag phòng…): từ điển dữ liệu đã xóa theo, không đọc được (eWasErased — log 16/12) → coi như mô hình đổi
                    }
                }
                else if (entity is BlockReference && EnvelopeStore.Read(tr, entity) is DataEnvelope envelope && RoomStorage.IsRoom(envelope))
                {
                    if (!(RoomStorage.Serializer.Unwrap(envelope) is Room room))
                    {
                        return null;
                    }

                    rooms.Add(room.Id);
                }
                else if (entity is BlockReference && RoomLevelMarkStorage.TryRead(EnvelopeStore.Read(tr, entity)) is RoomLevelMark mark)
                {
                    rooms.Add(mark.RoomId); // cos mặt bằng đi theo tag phòng
                }
                else if (entity is BlockReference && !InAnonymousBlock(tr, entity))
                {
                    return null;
                }
            }

            return (sets, rooms);
        }

        /// <summary>
        /// Đối tượng nằm trong block vô danh (dim *D…, bảng *T…): AutoCAD tạo lại nội dung dim mỗi lần dời (block mũi tên "_ArchTick" bị xóa / thêm — đo 13/12) — không phải mô hình.
        /// </summary>
        private static bool InAnonymousBlock(Transaction tr, Entity entity) =>
            tr.GetObject(entity.OwnerId, OpenMode.ForRead, true, true) is BlockTableRecord owner && !owner.IsLayout && owner.IsAnonymous;

        /// <summary>Loại cấu kiện mở được từ hình triển khai khi gốc nằm trong block tầng (R5): cửa trước, rồi tường / cột / dầm / sàn.</summary>
        private static readonly HashSet<string> PickableKinds = new HashSet<string>(StringComparer.Ordinal) { "opening", "wall", "column", "beam", "slab" };

        private void OnPointMonitor(object sender, PointMonitorEventArgs e)
        {
            try
            {
                if (sender is Editor editor && editor.Document is Document doc)
                {
                    _lastPoints[doc] = e.Context.RawPoint;
                }
            }
            catch (System.Exception)
            {
                // Chỉ đọc điểm — lỗi thì thôi.
            }
        }

        /// <summary>
        /// Nguồn của đối tượng được bấm: thẻ nguồn của nét triển khai; bản chèn block nhóm / block mặt cắt (nguồn "group") → cấu kiện dưới con trỏ BÊN TRONG block (R5 — mặt bằng
        /// theo block nhóm B4, mặt cắt B5). null = không có.
        /// </summary>
        private (string Kind, string Id, DeployTag Tag)? PickedSource(Transaction tr, ObjectId entity)
        {
            if (entity.IsErased || !(tr.GetObject(entity, OpenMode.ForRead) is Entity picked) || !(DeployRepresentation.Read(picked) is DeployTag tag))
            {
                return null;
            }

            // Bản chèn xref (X5): cấu kiện nằm trong file xref → tìm theo DỮ LIỆU cấu kiện của xref, không chọn xuyên vào xref.
            if (tag.SourceKind == ViewRenderer.GroupSourceKind && picked is BlockReference insert && _lastPoints.TryGetValue(AcApp.DocumentManager.MdiActiveDocument, out Point3d at))
            {
                string? xrefName = GroupBlockGroups.XrefName(tag.SourceId);
                (string Kind, string Id)? result;
                if (_nestedMemo.HasValue && _nestedMemo.Value.Entity == entity && _nestedMemo.Value.At.IsEqualTo(at))
                {
                    result = _nestedMemo.Value.Result;
                }
                else
                {
                    bool direct = tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference; // bộ cũ: block bọc (toạ độ file tổng)
                    result = xrefName is null ? NestedPick(tr, insert, at) : XrefHit(tr, picked.Database, xrefName, at.TransformBy(insert.BlockTransform.Inverse()), insert.ScaleFactors.X, direct);
                    _nestedMemo = (entity, at, result);
                }

                if (result is (string Kind, string Id) nested)
                {
                    return (nested.Kind, nested.Id, tag);
                }
            }

            return (tag.SourceKind, tag.SourceId, tag);
        }

        /// <summary>
        /// Cấu kiện của xref <paramref name="name"/> dưới điểm <paramref name="at"/> (toạ độ file tổng; <paramref name="inXref"/> = toạ độ trong file xref): cột, cửa, tường — theo
        /// dữ liệu (<see cref="XrefDoorEdits.Hit"/>). Chỉ đọc.
        /// </summary>
        private static (string Kind, string Id)? XrefHit(Transaction tr, Database db, string name, Point3d at, double scale, bool inXref = false)
        {
            List<XrefModel> models = XrefModels.ReadShared(tr, db).Where(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)).ToList(); // chỉ đọc lúc bấm: nhớ qua các lần bấm
            if (models.Count == 0)
            {
                return null;
            }

            double reach = 20;
            try
            {
                reach = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture) / 200 / Math.Max(1e-9, Math.Abs(scale));
            }
            catch (System.Exception)
            {
                // Không đọc được khung nhìn: sai số mặc định.
            }

            if (inXref)
            {
                models = models.Take(1).ToList(); // mặt bằng triển khai = bản chèn đầu của xref đó
                at = at.TransformBy(models[0].Transform);
            }

            var q = new TPArch.Core.Geometry.Vector2(at.X, at.Y);
            (string Kind, string Id)? hit = XrefDoorEdits.Hit(models.SelectMany(m => m.Walls), models.SelectMany(m => m.FreeDoors), q, reach); // kể cả cửa tự do (10/12)
            if (hit?.Kind == "opening")
            {
                return hit;
            }

            SectionSolid? column = models.SelectMany(m => m.Solids).SelectMany(g => g)
                .FirstOrDefault(s => s.Kind == SolidKinds.Column && s.SourceId.Length > 0 && s.Footprint.Count >= 3 && TPArch.Core.Geometry.PolygonClip.Contains(s.Footprint, q));
            return column != null ? (SolidKinds.Column, column.SourceId) : hit;
        }

        /// <summary>
        /// Cấu kiện dưới <paramref name="at"/> trong định nghĩa block của <paramref name="insert"/> (sai số = 1 % chiều cao khung nhìn): nét có thẻ nguồn (block mặt cắt) hoặc đối
        /// tượng có dữ liệu cửa / tường / cột / dầm / sàn (block nhóm tầng). Ưu tiên cửa / lanh tô (nằm trong tường) rồi gần nhất.
        /// </summary>
        private static (string Kind, string Id)? NestedPick(Transaction tr, BlockReference insert, Point3d at)
        {
            double tolerance;
            try
            {
                tolerance = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture) / 100;
            }
            catch (System.Exception)
            {
                tolerance = 50;
            }

            try
            {
                Extents3d box = insert.GeometricExtents; // con trỏ không nằm trên bản chèn (chọn bằng khung / Properties / bản vẽ khác) → không đoán
                if (at.X < box.MinPoint.X - tolerance || at.X > box.MaxPoint.X + tolerance || at.Y < box.MinPoint.Y - tolerance || at.Y > box.MaxPoint.Y + tolerance)
                {
                    return null;
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }

            double scale = Math.Abs(insert.ScaleFactors.X) > 1e-9 ? Math.Abs(insert.ScaleFactors.X) : 1;
            Point3d q = at.TransformBy(insert.BlockTransform.Inverse());
            double reach = tolerance / scale;
            (string Kind, string Id)? best = null;
            int bestRank = int.MaxValue;
            double bestDistance = double.MaxValue;
            var block = (BlockTableRecord)tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead);
            foreach (ObjectId id in block)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity is Hatch || entity is DBText || entity is AttributeDefinition)
                {
                    continue;
                }

                double distance = DistanceTo(tr, entity, q); // đo trước (rẻ), đọc dữ liệu sau
                if (distance > reach || !(SourceOf(tr, entity) is (string Kind, string Id) source))
                {
                    continue;
                }

                int rank = source.Kind == RoomDeployRules.LintelSourceKind || source.Kind == "opening" ? 0 : 1;
                if (rank < bestRank || (rank == bestRank && distance < bestDistance))
                {
                    best = source;
                    bestRank = rank;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>Nguồn của một đối tượng trong block: thẻ nguồn (block mặt cắt) hoặc dữ liệu BIM (block nhóm tầng: cửa / tường / cột / dầm / sàn).</summary>
        private static (string Kind, string Id)? SourceOf(Transaction tr, Entity entity)
        {
            if (DeployRepresentation.Read(entity) is DeployTag tag)
            {
                return tag.SourceId.Length > 0 && tag.SourceKind != ViewRenderer.GroupSourceKind ? (tag.SourceKind, tag.SourceId) : ((string, string)?)null;
            }

            if (entity.ExtensionDictionary.IsNull || !(EnvelopeStore.Read(tr, entity) is DataEnvelope envelope))
            {
                return null;
            }

            string kind = envelope.Type == "tpa.opening" ? "opening"
                : envelope.Type.StartsWith("tpa.wall", StringComparison.Ordinal) ? "wall"
                : envelope.Type == "tpa.column" ? "column" : envelope.Type == "tpa.beam" ? "beam" : envelope.Type == "tpa.slab" ? "slab" : string.Empty;
            if (kind.Length == 0)
            {
                return null;
            }

            string id = JsonField(envelope.Payload, kind == "opening" ? "openingId" : "id");
            if (id.Length == 0)
            {
                id = JsonField(envelope.Payload, "id");
            }

            return id.Length > 0 ? (kind, id) : ((string, string)?)null;
        }

        /// <summary>Giá trị chuỗi đầu tiên của trường <paramref name="name"/> trong JSON (đọc nhẹ, không giải cả dữ liệu).</summary>
        private static string JsonField(string json, string name)
        {
            string key = "\"" + name + "\":\"";
            int at = (json ?? string.Empty).IndexOf(key, StringComparison.Ordinal);
            if (at < 0)
            {
                return string.Empty;
            }

            int start = at + key.Length;
            int end = json!.IndexOf('"', start);
            return end > start ? json.Substring(start, end - start) : string.Empty;
        }

        /// <summary>
        /// Khoảng cách (toạ độ block) từ <paramref name="q"/> tới đối tượng: nét → điểm gần nhất; block lồng (tường, cửa) → nét gần nhất trong định nghĩa của nó (tường xiên không
        /// bị khung bao to nuốt điểm); không có nét → khung bao.
        /// </summary>
        private static double DistanceTo(Transaction tr, Entity entity, Point3d q)
        {
            try
            {
                if (entity is Curve curve)
                {
                    return curve.GetClosestPointTo(q, false).DistanceTo(q);
                }

                if (entity is BlockReference nested)
                {
                    double scale = Math.Abs(nested.ScaleFactors.X) > 1e-9 ? Math.Abs(nested.ScaleFactors.X) : 1;
                    Point3d inner = q.TransformBy(nested.BlockTransform.Inverse());
                    double best = double.MaxValue;
                    foreach (ObjectId id in (BlockTableRecord)tr.GetObject(nested.BlockTableRecord, OpenMode.ForRead))
                    {
                        if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Curve part)
                        {
                            best = Math.Min(best, part.GetClosestPointTo(inner, false).DistanceTo(inner) * scale);
                        }
                    }

                    if (best < double.MaxValue)
                    {
                        return best;
                    }
                }

                Extents3d box = entity.GeometricExtents;
                double dx = Math.Max(0, Math.Max(box.MinPoint.X - q.X, q.X - box.MaxPoint.X));
                double dy = Math.Max(0, Math.Max(box.MinPoint.Y - q.Y, q.Y - box.MaxPoint.Y));
                return Math.Sqrt((dx * dx) + (dy * dy));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return double.MaxValue;
            }
        }

        /// <summary>
        /// Bấm lanh tô trên mặt cắt triển khai (nét / hatch nguồn <see cref="RoomDeployRules.LintelSourceKind"/>, kể cả trong block mặt cắt) → mini panel lanh tô (R5); khác → ẩn.
        /// Chỉ đọc (<c>doc.ReadOnly</c>).
        /// </summary>
        private void ShowLintelPanel(Document doc)
        {
            DeployLintelPanelHost? panel = ProjectRuntime.LintelPanel;
            if (panel is null)
            {
                return;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            if (ids.Length == 0 && panel.HoldOnEmpty && ReferenceEquals(panel.Owner, doc))
            {
                return; // vừa sửa ở panel: lệnh vẽ lại xóa nét lanh tô đang chọn (tắt lanh tô → không còn nét) — giữ panel để bật lại được
            }

            if (ids.Length != 1)
            {
                panel.Hide();
                SelectionGlow.ClearFocus(doc, LintelGlow);
                return;
            }

            Database db = doc.Database;
            TPArch.Core.Components.LintelSettings? lintel = doc.ReadOnly(tr =>
            {
                if (!(PickedSource(tr, ids[0]) is (string Kind, string Id, DeployTag Tag) source) || source.Kind != RoomDeployRules.LintelSourceKind)
                {
                    return null;
                }

                DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, TPArch.Core.Components.LintelStorage.Key);
                return envelope != null && string.Equals(envelope.Type, TPArch.Core.Components.LintelStorage.DataType, StringComparison.Ordinal)
                    ? TPArch.Core.Components.LintelStorage.Serializer.Unwrap(envelope)
                    : new TPArch.Core.Components.LintelSettings();
            });

            if (lintel is null)
            {
                panel.Hide();
                SelectionGlow.ClearFocus(doc, LintelGlow);
                return;
            }

            panel.ShowEdit(doc, lintel.Enabled, lintel.Height, lintel.Bearing, "Mọi lanh tô của bản vẽ");
            GlowSource(doc, LintelGlow, RoomDeployRules.LintelSourceKind, null, ids[0]); // lanh tô của hình được bấm (28/11 — nhẹ)
        }

        /// <summary>
        /// Bấm cửa nền đối tác trên hình triển khai (nguồn "opening", mã <see cref="PartnerRooms.OpeningIdPrefix"/>…; kể cả trong block mặt cắt) → mini panel cửa nền đối tác
        /// (đợt 2b); khác → ẩn. Chỉ đọc (<c>doc.ReadOnly</c>).
        /// </summary>
        private void ShowPartnerOpeningPanel(Document doc)
        {
            PartnerOpeningPanelHost? panel = ProjectRuntime.PartnerOpeningPanel;
            if (panel is null)
            {
                return;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            if (ids.Length == 0 && panel.HoldOnEmpty && ReferenceEquals(panel.Owner, doc))
            {
                panel.ReleaseHold(); // vừa sửa ở panel: lệnh vẽ lại xóa nét cửa đang chọn — giữ panel MỘT lần
                return;
            }

            if (ids.Length != 1)
            {
                panel.Hide();
                SelectionGlow.ClearFocus(doc, PartnerOpeningGlow);
                return;
            }

            Database db = doc.Database;
            string pickedId = string.Empty;
            double width = 0;
            (string Key, string Block, PartnerOpeningState State)? found = doc.ReadOnly(tr =>
            {
                if (!(PickedOpening(tr, ids[0]) is string openingId) || openingId.Length == 0)
                {
                    return ((string, string, PartnerOpeningState)?)null;
                }

                if (!openingId.StartsWith(PartnerRooms.OpeningIdPrefix, StringComparison.Ordinal))
                {
                    // Cửa tool trong xref đã chuẩn hóa (02/12) — cùng panel, sửa nhớ ở file tổng. Cửa tool vẽ thẳng ở file tổng → mini panel cửa module Tường.
                    if (Commands.ProjectCommands.XrefDoorState(tr, db, openingId, shared: true) is (PartnerOpeningState State, double Width) xref)
                    {
                        pickedId = openingId;
                        width = xref.Width;
                        return (XrefDoorEdits.Key(openingId), string.Empty, xref.State);
                    }

                    return null;
                }

                string sourceId = openingId;

                PartnerBaseSettings partner = PartnerBaseStore.Read(tr, db);
                pickedId = sourceId;
                return PartnerRooms.TryParseOpeningId(sourceId, partner, out string key, out string block, out width)
                    ? (key, block, PartnerOpeningEdits.Current(partner, key, block, width))
                    : ((string, string, PartnerOpeningState)?)null;
            });

            if (!(found is (string Key, string Block, PartnerOpeningState State) hit))
            {
                panel.Hide();
                SelectionGlow.ClearFocus(doc, PartnerOpeningGlow);
                return;
            }

            panel.ShowEdit(doc, hit.Key, hit.Block, hit.State, width);
            GlowSource(doc, PartnerOpeningGlow, "opening", pickedId, ids[0]); // khung ô cửa được bấm sáng nổi, không cả block mặt cắt (28/11)
        }

        /// <summary>
        /// Mã cửa được bấm: nét nguồn "opening" trên hình triển khai (kể cả trong block mặt cắt, mặt bằng xref), hoặc cửa dưới con trỏ khi bấm thẳng bản chèn xref ở Model (02/12).
        /// </summary>
        private string? PickedOpening(Transaction tr, ObjectId entity)
        {
            if (PickedSource(tr, entity) is (string Kind, string Id, DeployTag Tag) source)
            {
                return source.Kind == "opening" ? source.Id : null;
            }

            if (entity.IsErased || !(tr.GetObject(entity, OpenMode.ForRead) is BlockReference reference) || !_lastPoints.TryGetValue(AcApp.DocumentManager.MdiActiveDocument, out Point3d at)
                || !(tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record) || !record.IsFromExternalReference)
            {
                return null;
            }

            (string Kind, string Id)? hit = XrefHit(tr, reference.Database, record.Name, at, 1);
            return hit?.Kind == "opening" ? hit.Value.Id : null;
        }

        private const string LintelGlow = "deploy.lintel";

        private const string PartGlow = "deploy.part";

        /// <summary>
        /// Bấm sàn / trần / lớp sàn (nguồn <see cref="DeployParts"/>) hoặc tường suy từ nền đối tác (nguồn "wall", mã "nen:…") trên mặt cắt triển khai (kể cả trong block mặt cắt)
        /// → mini panel cấu kiện (C1c — hiện ngay, không qua thông báo "Sửa"); khác → ẩn. Chỉ đọc (<c>doc.ReadOnly</c>).
        /// </summary>
        private void ShowPartPanel(Document doc)
        {
            DeployPartPanelHost? panel = ProjectRuntime.PartPanel;
            if (panel is null)
            {
                return;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
            if (KeepCeilingEdit(doc, ids))
            {
                return; // đang sửa nét trần: các cạnh vẫn chọn → giữ panel + dim ảo
            }

            if (ids.Length == 0 && panel.HoldOnEmpty && ReferenceEquals(panel.Owner, doc))
            {
                panel.ReleaseHold(); // vừa sửa ở panel: lệnh vẽ lại xóa nét đang chọn — giữ panel MỘT lần
                return;
            }

            if (ids.Length != 1)
            {
                panel.Hide();
                SelectionGlow.ClearFocus(doc, PartGlow);
                return;
            }

            Database db = doc.Database;
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = _service.GetCurrent();
            string glowKind = string.Empty;
            string glowId = string.Empty;
            (string DeployId, string View, DeployPartInfo Info)? found = doc.ReadOnly(tr =>
            {
                if (!(PickedSource(tr, ids[0]) is (string Kind, string Id, DeployTag Tag) source) || string.IsNullOrEmpty(source.Id))
                {
                    return ((string, string, DeployPartInfo)?)null;
                }

                bool partnerWall = source.Kind == SolidKinds.Wall && source.Id.StartsWith("nen:", StringComparison.Ordinal);
                if (!DeployParts.IsPart(source.Kind) && !partnerWall)
                {
                    return null;
                }

                glowKind = source.Kind;
                glowId = source.Id;
                string kind = partnerWall ? DeployParts.PartnerWall : DeployParts.PanelKind(source.Kind); // nét trần mặt bằng → panel Trần
                string view = source.Tag.View ?? string.Empty;
                DeployPartInfo? info = DeployPartReader.Info(tr, db, settings, project, kind, partnerWall ? string.Empty : source.Id, source.Tag.DeployId, view);
                return info is null ? null : (source.Tag.DeployId, view, info);
            });

            if (!(found is (string DeployId, string View, DeployPartInfo Info) hit))
            {
                panel.Hide();
                SelectionGlow.ClearFocus(doc, PartGlow);
                return;
            }

            panel.ShowEdit(doc, hit.DeployId, hit.View, hit.Info);
            GlowSource(doc, PartGlow, glowKind, glowId, ids[0]); // chỉ cấu kiện được bấm (yêu cầu tối thượng 28/11)
            if (glowKind == DeployParts.CeilingPlan)
            {
                StartCeilingEdit(doc, ids[0], hit.DeployId, hit.View);
            }
        }

        /// <summary>
        /// Phiên sửa nét trần bằng dim ảo (spec deploy-components "Sửa nét trần bằng dim ảo"): vùng chọn = polyline của phiên → làm mới dim (chỉ đọc đỉnh), giữ panel (true); vùng
        /// chọn rỗng ngay sau một lệnh trong phiên → chọn lại (true); khác (Esc, bấm ra ngoài, chọn thứ khác) → kết thúc; CHỈ khi polyline đã bị sửa mới đồng bộ (người dùng 29/11:
        /// "không sửa gì mà esc ra, tool vẫn tự động vẽ lại gây quá lag").
        /// </summary>
        private bool KeepCeilingEdit(Document doc, ObjectId[] ids)
        {
            if (!CeilingEditSession.Active)
            {
                return false;
            }

            if (CeilingEditSession.IsFor(doc))
            {
                if (ids.Length > 0 && CeilingEditSession.Owns(ids))
                {
                    if (CeilingEditSession.Refresh(doc, _service))
                    {
                        return true;
                    }
                }
                else if (ids.Length == 0 && CeilingEditSession.HoldAfterCommand)
                {
                    CeilingEditSession.HoldAfterCommand = false;
                    if (CeilingEditSession.LiveId(doc) is ObjectId live)
                    {
                        doc.Editor.SetImpliedSelection(new[] { live });
                        CeilingEditSession.Refresh(doc, _service);
                        return true;
                    }
                }
            }

            CeilingEditSession.End(CeilingEditSession.Doc); // không tự đồng bộ: đã sửa thì nút ✓ Cập nhật đang sáng
            return false;
        }

        /// <summary>Vừa bấm một polyline nét trần trên mặt bằng (giật cấp / khe LED / khe rèm) → phiên dim ảo. CHỈ ĐỌC — không ghi bản vẽ, không gửi lệnh.</summary>
        private void StartCeilingEdit(Document doc, ObjectId picked, string deployId, string view)
        {
            if (_pendingSync != null)
            {
                return; // phiên trước vừa kết thúc, đang chờ ghép + vẽ lại (vẽ lại thay nét đang chọn) → bấm lại sau
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            string? kind = doc.ReadOnly(tr =>
            {
                if (picked.IsErased || !(tr.GetObject(picked, OpenMode.ForRead) is Polyline polyline))
                {
                    return null;
                }

                string layer = polyline.Layer;
                bool Is(string role) => string.Equals(layer, CeilingEditSession.LayerOf(role, settings), StringComparison.OrdinalIgnoreCase);
                return Is(DeployLayers.CeilingStep) ? CeilingEditSession.Zone : Is(DeployLayers.CeilingLed) ? CeilingEditSession.Led
                    : Is(DeployLayers.CeilingCurtain) ? (polyline.Closed ? CeilingEditSession.Zone : CeilingEditSession.Curtain) : null;
            });

            if (kind != null)
            {
                CeilingEditSession.Start(doc, deployId, view, kind, picked.Handle.Value);
                CeilingEditSession.Refresh(doc, _service);
            }
        }

        private const string PartnerOpeningGlow = "deploy.partner-opening";

        /// <summary>
        /// Sáng nổi phần đang sửa khi nó nằm trong hình triển khai (28/11 — YÊU CẦU TỐI THƯỢNG "nhẹ nhất, không gây giật lag … chỉ sáng đối tượng cần"): CHỈ đối tượng vừa bấm —
        /// chính nét đó (nét rời), hoặc trong ĐÚNG bản chèn block mặt cắt được bấm: các polyline KÍN mang nguồn (<paramref name="kind"/>, <paramref name="id"/>; id null = mọi id của
        /// loại đó) — khung cửa / khối lanh tô, không cánh / mã / hatch; không có polyline kín → mọi nét khớp. Không quét cả bản vẽ. Chỉ đọc.
        /// </summary>
        private static void GlowSource(Document doc, string owner, string kind, string? id, ObjectId picked)
        {
            SelectionGlow.Focus(doc, owner, tr =>
            {
                var result = new List<(ObjectId Id, Matrix3d Transform)>();
                if (picked.IsNull || picked.IsErased || !(tr.GetObject(picked, OpenMode.ForRead) is Entity entity))
                {
                    return result;
                }

                bool Match(Entity e) => DeployRepresentation.Read(e) is DeployTag tag && tag.SourceKind == kind && (id is null || tag.SourceId == id);
                if (entity is BlockReference insert && DeployRepresentation.Read(insert) is DeployTag own && own.SourceKind == ViewRenderer.GroupSourceKind)
                {
                    var all = new List<ObjectId>();
                    var closed = new List<ObjectId>();
                    foreach (ObjectId childId in (BlockTableRecord)tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead))
                    {
                        if (!childId.IsErased && tr.GetObject(childId, OpenMode.ForRead) is Entity child && !(child is Hatch) && Match(child))
                        {
                            all.Add(childId);
                            if (child is Polyline p && p.Closed)
                            {
                                closed.Add(childId);
                            }
                        }
                    }

                    Matrix3d transform = insert.BlockTransform;
                    result.AddRange((closed.Count > 0 ? closed : all).Select(c => (c, transform)));
                    return result;
                }

                result.Add((picked, Matrix3d.Identity));
                return result;
            });
        }

        private static string PickLabel(string kind) => kind switch
        {
            "opening" => "Cửa",
            "wall" => "Tường",
            "column" => "Cột",
            "beam" => "Dầm",
            "slab" => "Sàn",
            _ => "Cấu kiện",
        };

        /// <summary>Nét có nguồn → tô sáng mọi nét cùng nguồn + chọn sẵn cấu kiện gốc.</summary>
        private void SelectSource(Document doc, ObjectId entity)
        {
            Database db = doc.Database;
            string pickKind = string.Empty;
            string pickId = string.Empty;
            bool inXref = false;
            (ObjectId source, List<ObjectId> related) = doc.ReadOnly(tr =>
            {
                // Ký hiệu mặt bằng gốc (nét đứt / hướng nhìn / trích đoạn — V3) không có cấu kiện gốc: để chọn bình thường (MOVE, grip, EATTEDIT).
                // Lanh tô → mini panel lanh tô (ShowLintelPanel); bản chèn block nhóm / mặt cắt → cấu kiện dưới con trỏ (R5).
                if (!(PickedSource(tr, entity) is (string Kind, string Id, DeployTag Tag) picked) || string.IsNullOrEmpty(picked.Id)
                    || picked.Kind == DeployMarkupRules.SourceKind || picked.Tag.Key.Contains("/N/") || picked.Kind == DeploySymbolKinds.Level
                    || picked.Kind == RoomDeployRules.LintelSourceKind || picked.Kind == ViewRenderer.GroupSourceKind
                    || (picked.Kind == "opening" && picked.Id.StartsWith(PartnerRooms.OpeningIdPrefix, StringComparison.Ordinal))
                    || DeployParts.IsPart(picked.Kind) || picked.Id.StartsWith("nen:", StringComparison.Ordinal))
                {
                    // Sàn / trần / lớp sàn của phòng, tường / cột suy từ nền đối tác (C1c): mini panel cấu kiện (ShowPartPanel) — không có cấu kiện gốc để chọn.
                    // Cửa nền đối tác (đợt 2b): không có cấu kiện trong bản vẽ — mini panel cửa nền đối tác (ShowPartnerOpeningPanel).
                    // Ghi chú vật liệu (Multileader, 25/11): để chọn bình thường — grip chấm / vai / chữ + mini panel ghi chú.
                    return (ObjectId.Null, new List<ObjectId>());
                }

                string srcKind = picked.Kind;
                string srcId = picked.Id;
                if (PickableKinds.Contains(srcKind) && XrefModels.FindOwner(XrefModels.ReadShared(tr, db), srcId) != null)
                {
                    // Cấu kiện trong xref (02/12): cửa → mini panel (ShowPartnerOpeningPanel); tường / cột / dầm / sàn → nút Sửa mở tab xref chọn sẵn.
                    pickKind = srcKind == "opening" ? string.Empty : srcKind;
                    pickId = srcId;
                    inXref = true;
                    return (ObjectId.Null, new List<ObjectId>());
                }

                if (PickableKinds.Contains(srcKind))
                {
                    pickKind = srcKind;
                    pickId = srcId;
                }

                if (picked.Tag.SourceKind == ViewRenderer.GroupSourceKind)
                {
                    return (ObjectId.Null, new List<ObjectId>()); // bản chèn block nhóm / mặt cắt: giữ chọn bản chèn, chỉ báo (nút Sửa)
                }

                List<ObjectId> same = new List<ObjectId>();
                ObjectId found = ObjectId.Null;
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                ObjectId fallback = ObjectId.Null;
                string key = "\"id\":\"" + srcId + "\"";
                string openingKey = "\"openingId\":\"" + srcId + "\""; // block cửa riêng (I3)
                foreach (ObjectId id in model)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e))
                    {
                        continue;
                    }

                    if (DeployRepresentation.Read(e) is DeployTag other)
                    {
                        if (other.SourceId == srcId)
                        {
                            same.Add(id);
                        }

                        continue;
                    }

                    if (!found.IsNull || !(e is BlockReference) || e.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, e);
                    if (envelope is null || RoomDeployStorage.IsDeploy(envelope) || (envelope.Payload.IndexOf(key, StringComparison.Ordinal) < 0 && envelope.Payload.IndexOf(openingKey, StringComparison.Ordinal) < 0))
                    {
                        if (srcKind == "furniture" && e.Handle.ToString() == srcId)
                        {
                            found = id; // đồ chưa có mã → mã = handle
                        }

                        continue;
                    }

                    // Mã cửa có trong cả dữ liệu tường (danh sách cửa) → ưu tiên block có đúng loại (block cửa riêng).
                    bool wallData = string.Equals(envelope.Type, "tpa.wall", StringComparison.Ordinal);
                    if (wallData && srcKind != "wall")
                    {
                        fallback = fallback.IsNull ? id : fallback;
                        continue;
                    }

                    found = id;
                }

                return (found.IsNull ? fallback : found, same);
            });

            if (source.IsNull)
            {
                // Cấu kiện gốc nằm trong block tầng đã đóng, hoặc bấm trúng bản chèn block nhóm / mặt cắt (R5): KHÔNG tự mở / đổi vùng chọn (bản chèn vẫn MOVE / grip được —
                // mục 29); thông báo có nút → người dùng bấm thì lệnh mở block tầng (nếu cần) rồi chọn sẵn cấu kiện → mini panel của nó (sửa thẳng mô hình).
                // Cửa tool nằm trong block (tầng đã đóng block, block mặt bằng…) — 14/12 "lấy cửa từ bất cứ chỗ nào": mini panel cửa của chính cửa đó (sửa thẳng mô hình, kéo ô mẫu ra
                // bản vẽ được), vùng chọn giữ nguyên. Không mở được → thông báo có nút Sửa như cũ.
                if (!inXref && pickKind == "opening" && pickId.Length > 0 && TPArch.Cad.AutoCAD.Walls.DoorDrags.ShowPanel(doc, pickId))
                {
                    return;
                }

                if (pickKind.Length > 0 && pickId.Length > 0)
                {
                    Commands.ProjectCommands.PendingPick = (doc, pickKind, pickId);
                    TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, PickLabel(pickKind) + (inXref ? " trong xref" : " trên hình triển khai"), "deploy.pick",
                        inXref ? "Sửa trong xref" : "Sửa", inXref ? ProjectCommandNames.XrefPick : ProjectCommandNames.RoomDeployPick);
                }

                return;
            }

            // KHÔNG tô sáng mọi nét cùng nguồn (28/11 — YÊU CẦU TỐI THƯỢNG nét sáng nhẹ nhất; ảnh thử: bấm sàn trên mặt cắt sáng cả sàn, trần, lớp sàn, ghi chú). Nét đứt mảnh
            // của cấu kiện được chọn do Host PanelGlowWatcher vẽ.
            _redirectTarget = source;
            doc.Editor.SetImpliedSelection(new[] { source });
        }

        private void Highlight(Document doc, List<ObjectId> ids)
        {
            doc.ReadOnly(tr =>
            {
                foreach (ObjectId id in ids)
                {
                    if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                    {
                        entity.Highlight(); // chỉ hiển thị — không ghi bản vẽ, không tạo bước UNDO
                        _highlighted.Add(id);
                    }
                }

                return 0;
            });
        }

        private void ClearHighlight(Document doc)
        {
            if (_highlighted.Count == 0)
            {
                return;
            }

            List<ObjectId> ids = _highlighted.ToList();
            _highlighted.Clear();
            doc.ReadOnly(tr =>
            {
                foreach (ObjectId id in ids)
                {
                    if (!id.IsErased && id.Database == doc.Database && tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                    {
                        entity.Unhighlight();
                    }
                }

                return 0;
            });
        }
    }
}
