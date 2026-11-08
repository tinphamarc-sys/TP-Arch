using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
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
        private static readonly string[] SkipCommands = { "U", "UNDO", "REDO", "MREDO", "OOPS", ProjectCommandNames.RoomDeploySync, ProjectCommandNames.RoomDeploy };

        private readonly ProjectService _service;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private readonly HashSet<Database> _dirty = new HashSet<Database>();
        private readonly List<ObjectId> _highlighted = new List<ObjectId>();
        private Document? _pendingSelect;
        private ObjectId _pendingEntity;
        private Document? _pendingSync;
        private ObjectId _redirectTarget;
        private bool _idleHooked;
        private bool _disposed;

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

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.Database.ObjectModified += OnObjectChanged;
                doc.Database.ObjectAppended += OnObjectChanged;
                doc.Database.ObjectErased += OnObjectErased;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandEnded -= OnCommandEnded;
            doc.Database.ObjectModified -= OnObjectChanged;
            doc.Database.ObjectAppended -= OnObjectChanged;
            doc.Database.ObjectErased -= OnObjectErased;
            _dirty.Remove(doc.Database);
        }

        // ---------- Đổi mô hình → vẽ lại ----------

        private void OnObjectChanged(object sender, ObjectEventArgs e)
        {
            // AttributeReference: EATTEDIT số trích đoạn / tên mặt cắt trên mặt bằng gốc (V3) chỉ sửa thuộc tính, không đụng BlockReference.
            if (sender is Database db && (e.DBObject is BlockReference || e.DBObject is AttributeReference))
            {
                _dirty.Add(db); // chỉ đánh dấu (không đọc gì trong sự kiện)
            }
        }

        private void OnObjectErased(object sender, ObjectErasedEventArgs e)
        {
            if (sender is Database db && e.DBObject is BlockReference)
            {
                _dirty.Add(db);
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (!(sender is Document doc))
            {
                return;
            }

            string name = (e.GlobalCommandName ?? string.Empty).TrimStart('_', '.', '-').ToUpperInvariant();
            if (SkipCommands.Contains(name))
            {
                _dirty.Remove(doc.Database);
                return;
            }

            if (_dirty.Remove(doc.Database))
            {
                _pendingSync = doc;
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
            _pendingSelect = null;
            _pendingEntity = ObjectId.Null;
            _pendingSync = null;
            try
            {
                if (sync != null && ReferenceEquals(sync, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(sync.CommandInProgress) && NeedsSync(sync))
                {
                    sync.SendStringToExecute("_" + ProjectCommandNames.RoomDeploySync + " ", true, false, false);
                    return;
                }

                if (select != null && ReferenceEquals(select, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(select.CommandInProgress) && !entity.IsNull)
                {
                    SelectSource(select, entity);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi bộ theo dõi triển khai phòng.", ex);
            }
        }

        private bool NeedsSync(Document doc)
        {
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = _service.GetCurrent();
            Database db = doc.Database;
            return doc.ReadOnly(tr =>
            {
                List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.All(tr, db).RoomDeploys;
                if (deploys.Count == 0)
                {
                    return false;
                }

                var renderer = new ViewRenderer(tr, db, settings, project);
                return deploys.Any(d => tr.GetObject(d.Id, OpenMode.ForRead) is BlockReference reference && renderer.NeedsDeployUpdate(reference, d.Deploy));
            });
        }

        /// <summary>Nét có nguồn → tô sáng mọi nét cùng nguồn + chọn sẵn cấu kiện gốc.</summary>
        private void SelectSource(Document doc, ObjectId entity)
        {
            Database db = doc.Database;
            (ObjectId source, List<ObjectId> related) = doc.ReadOnly(tr =>
            {
                // Ký hiệu mặt bằng gốc (nét đứt / hướng nhìn / trích đoạn — V3) không có cấu kiện gốc: để chọn bình thường (MOVE, grip, EATTEDIT).
                if (entity.IsErased || !(tr.GetObject(entity, OpenMode.ForRead) is Entity picked) || !(DeployRepresentation.Read(picked) is DeployTag tag)
                    || string.IsNullOrEmpty(tag.SourceId) || tag.SourceKind == DeployMarkupRules.SourceKind)
                {
                    return (ObjectId.Null, new List<ObjectId>());
                }

                List<ObjectId> same = new List<ObjectId>();
                ObjectId found = ObjectId.Null;
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                ObjectId fallback = ObjectId.Null;
                string key = "\"id\":\"" + tag.SourceId + "\"";
                string openingKey = "\"openingId\":\"" + tag.SourceId + "\""; // block cửa riêng (I3)
                foreach (ObjectId id in model)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e))
                    {
                        continue;
                    }

                    if (DeployRepresentation.Read(e) is DeployTag other)
                    {
                        if (other.SourceId == tag.SourceId)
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
                        if (tag.SourceKind == "furniture" && e.Handle.ToString() == tag.SourceId)
                        {
                            found = id; // đồ chưa có mã → mã = handle
                        }

                        continue;
                    }

                    // Mã cửa có trong cả dữ liệu tường (danh sách cửa) → ưu tiên block có đúng loại (block cửa riêng).
                    bool wallData = string.Equals(envelope.Type, "tpa.wall", StringComparison.Ordinal);
                    if (wallData && tag.SourceKind != "wall")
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
                return;
            }

            Highlight(doc, related);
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
