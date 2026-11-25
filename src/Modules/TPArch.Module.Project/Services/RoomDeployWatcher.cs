using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD;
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
        };

        private readonly ProjectService _service;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private readonly HashSet<Database> _dirty = new HashSet<Database>();

        /// <summary>Chỉ chữ / leader đổi (có thể là ghi chú vật liệu bị dời) — sau lệnh chỉ xét ghi chú rời leader (nhẹ), không xét cả bộ.</summary>
        private readonly HashSet<Database> _notesDirty = new HashSet<Database>();

        private bool _pendingNotesOnly;
        private readonly List<ObjectId> _highlighted = new List<ObjectId>();
        private Document? _pendingSelect;
        private ObjectId _pendingEntity;
        private Document? _pendingSync;
        private ObjectId _redirectTarget;
        private Document? _pendingMarkup;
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
        }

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
            // DBText / Leader: dời chữ ghi chú vật liệu → leader nối lại ngay sau lệnh (25/11, như ký hiệu trích đoạn).
            if (sender is Database db && (e.DBObject is BlockReference || e.DBObject is AttributeReference))
            {
                _dirty.Add(db); // chỉ đánh dấu (không đọc gì trong sự kiện)
            }
            else if (sender is Database notesDb && (e.DBObject is DBText || e.DBObject is Leader))
            {
                _notesDirty.Add(notesDb);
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
            if (name == ProjectCommandNames.RoomDeployMarkup || name == ProjectCommandNames.RoomDeployNote || name == ProjectCommandNames.RoomDeployLevel)
            {
                _pendingMarkup = doc; // lệnh vừa vẽ lại + chọn lại ký hiệu → nạp lại mini panel
                HookIdle();
            }

            if (SkipCommands.Contains(name))
            {
                _dirty.Remove(doc.Database);
                _notesDirty.Remove(doc.Database);
                return;
            }

            bool notes = _notesDirty.Remove(doc.Database);
            if (_dirty.Remove(doc.Database))
            {
                _pendingSync = doc;
                _pendingNotesOnly = false;
                HookIdle();
            }
            else if (notes)
            {
                _pendingSync = doc;
                _pendingNotesOnly = true;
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
            Document? markup = _pendingMarkup;
            _pendingSelect = null;
            _pendingEntity = ObjectId.Null;
            _pendingSync = null;
            _pendingMarkup = null;
            try
            {
                if (markup != null && ReferenceEquals(markup, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(markup.CommandInProgress))
                {
                    ShowMarkupPanel(markup);
                    ShowNotePanel(markup);
                    ShowLevelPanel(markup);
                }

                if (sync != null && ReferenceEquals(sync, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(sync.CommandInProgress) && NeedsSync(sync, _pendingNotesOnly))
                {
                    EditSync.SendFollowUp(sync, ProjectCommandNames.RoomDeploySync);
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

                List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.All(tr, db).RoomDeploys.Where(d => deployIds.Contains(d.Deploy.Id)).ToList();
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
                (ObjectId Id, RoomDeploy Deploy) found = ViewReader.All(tr, db).RoomDeploys.FirstOrDefault(d => d.Deploy.Id == tag.DeployId);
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

                (ObjectId Id, RoomDeploy Deploy) found = ViewReader.All(tr, db).RoomDeploys.FirstOrDefault(d => d.Deploy.Id == tag.DeployId);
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

        private bool NeedsSync(Document doc, bool notesOnly = false)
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
                return notesOnly
                    ? deploys.Any(d => renderer.NotesDisconnected(d.Deploy)) // chỉ chữ / leader đổi: chữ ghi chú bị dời → nối lại leader
                    : deploys.Any(d => tr.GetObject(d.Id, OpenMode.ForRead) is BlockReference reference && renderer.NeedsDeployUpdate(reference, d.Deploy));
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
                    || string.IsNullOrEmpty(tag.SourceId) || tag.SourceKind == DeployMarkupRules.SourceKind || tag.Key.Contains("/N/") || tag.SourceKind == DeploySymbolKinds.Level)
                {
                    // Ghi chú vật liệu (Multileader, 25/11): để chọn bình thường — grip chấm / vai / chữ + mini panel ghi chú.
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
