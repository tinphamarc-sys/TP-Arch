using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Bim3d;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.UI.Model3D;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Cửa sổ mô hình 3D chạy song song bản vẽ (chặng M2 → M5, ADR-0014): mở / đưa lên trước, dựng lại mô hình lúc AutoCAD rảnh sau mỗi lệnh có đổi
    /// đối tượng BIM, đổi bản vẽ thì đổi mô hình, chọn hai chiều (CAD ↔ 3D). Yêu cầu từ cửa sổ (chọn, sửa, dời, lưu góc nhìn) đổi thành lệnh
    /// <c>TPA_3D_*</c> qua <see cref="ICommandSender"/> — không ghi bản vẽ ngoài lệnh (quy tắc 3). Đọc mô hình bằng <c>doc.ReadOnly</c> (không khóa).
    /// </summary>
    internal sealed class Model3dHost : IModel3dService
    {
        private static Model3dHost? _instance;
        private readonly ICommandSender _commands;
        private readonly HashSet<Document> _hooked = new HashSet<Document>();
        private Model3dWindow? _window;
        private Model3dViewModel? _viewModel;
        private Document? _document;
        private bool _dirty;
        private bool _idleHooked;

        private Model3dHost(ICommandSender commands)
        {
            _commands = commands;
        }

        public static Model3dHost Instance => _instance ??= new Model3dHost(ProjectRuntime.Host?.Commands ?? throw new InvalidOperationException("Chưa nạp module Công trình."));

        /// <summary>Yêu cầu đang chờ cho lệnh <c>TPA_3D_SELECT</c> / <c>TPA_3D_EDIT</c> / <c>TPA_3D_VIEWS_SAVE</c>.</summary>
        public static long PendingSelect { get; set; }

        public static bool PendingZoom { get; set; }

        public static BimEdit? PendingEdit { get; set; }

        public static Bim3dViewSet? PendingViews { get; set; }

        public bool IsOpen => _window != null && _window.IsVisible;

        /// <summary>Mở cửa sổ (hoặc đưa lên trước) cho bản vẽ đang mở.</summary>
        public void Open(Document doc)
        {
            if (_window is null)
            {
                _viewModel = new Model3dViewModel(this);
                _window = new Model3dWindow(_viewModel);
                _window.Closed += (s, e) =>
                {
                    _window = null;
                    _viewModel = null;
                    Unhook();
                };
                AcApp.ShowModelessWindow(_window);
                Hook();
            }
            else
            {
                _window.Activate();
            }

            Attach(doc);
            Rebuild();
        }

        // ---------- IModel3dService ----------

        public void Select(long handle, bool zoom)
        {
            PendingSelect = handle;
            PendingZoom = zoom;
            _commands.Send(ProjectCommandNames.Model3dSelect);
        }

        public void Apply(BimEdit edit)
        {
            PendingEdit = edit;
            _commands.Send(ProjectCommandNames.Model3dEdit);
        }

        public void SaveViews(Bim3dViewSet views)
        {
            PendingViews = views;
            _commands.Send(ProjectCommandNames.Model3dViewsSave);
        }

        public void Refresh()
        {
            _dirty = true;
            Rebuild();
        }

        // ---------- Theo dõi bản vẽ ----------

        private void Hook()
        {
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentDestroyed;
            if (!_idleHooked)
            {
                AcApp.Idle += OnIdle;
                _idleHooked = true;
            }
        }

        private void Unhook()
        {
            AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
            AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentDestroyed;
            if (_idleHooked)
            {
                AcApp.Idle -= OnIdle;
                _idleHooked = false;
            }

            foreach (Document doc in _hooked.ToList())
            {
                Detach(doc);
            }

            _document = null;
        }

        private void Attach(Document? doc)
        {
            _document = doc;
            if (doc is null || _hooked.Contains(doc))
            {
                return;
            }

            _hooked.Add(doc);
            doc.CommandEnded += OnCommandEnded;
            doc.CommandCancelled += OnCommandEnded;
            doc.ImpliedSelectionChanged += OnSelectionChanged;
            doc.Database.ObjectModified += OnObjectChanged;
            doc.Database.ObjectAppended += OnObjectChanged;
            doc.Database.ObjectErased += OnObjectErased;
        }

        private void Detach(Document doc)
        {
            if (!_hooked.Remove(doc))
            {
                return;
            }

            try
            {
                doc.CommandEnded -= OnCommandEnded;
                doc.CommandCancelled -= OnCommandEnded;
                doc.ImpliedSelectionChanged -= OnSelectionChanged;
                doc.Database.ObjectModified -= OnObjectChanged;
                doc.Database.ObjectAppended -= OnObjectChanged;
                doc.Database.ObjectErased -= OnObjectErased;
            }
            catch (System.Exception)
            {
                // Bản vẽ đang đóng.
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            if (_window is null || e.Document is null)
            {
                return;
            }

            Attach(e.Document);
            _dirty = true;
        }

        private void OnDocumentDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Detach(e.Document);
                if (ReferenceEquals(_document, e.Document))
                {
                    _document = null;
                    _viewModel?.SetScene(new BimScene());
                }
            }
        }

        /// <summary>Đối tượng có dữ liệu BIM (block có từ điển mở rộng) đổi → dựng lại lúc rảnh. Chỉ đánh dấu (không đọc thêm trong sự kiện).</summary>
        private void OnObjectChanged(object sender, ObjectEventArgs e)
        {
            if (!_dirty && e.DBObject is BlockReference reference && !reference.ExtensionDictionary.IsNull)
            {
                _dirty = true;
            }
            else if (!_dirty && e.DBObject is Xrecord)
            {
                _dirty = true; // dữ liệu dự án / kiểu / góc nhìn (NOD) đổi
            }
        }

        private void OnObjectErased(object sender, ObjectErasedEventArgs e)
        {
            if (!_dirty && e.DBObject is BlockReference)
            {
                _dirty = true;
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            string name = e.GlobalCommandName ?? string.Empty;
            if (name == "U" || name == "UNDO" || name == "REDO" || name == "MREDO" || name.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase))
            {
                _dirty = true; // UNDO / REDO không báo ObjectModified đầy đủ; lệnh tool có thể chỉ đổi dữ liệu NOD
            }
        }

        private void OnIdle(object sender, EventArgs e)
        {
            if (!_dirty || _window is null || !_window.IsVisible)
            {
                return;
            }

            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            if (!ReferenceEquals(doc, _document))
            {
                Attach(doc);
            }

            Rebuild();
        }

        private void OnSelectionChanged(object sender, EventArgs e)
        {
            if (_viewModel is null || !(sender is Document doc) || !ReferenceEquals(doc, _document))
            {
                return;
            }

            try
            {
                PromptSelectionResult result = doc.Editor.SelectImplied();
                if (result.Status == PromptStatus.OK && result.Value != null)
                {
                    _viewModel.SelectFromCad(result.Value.GetObjectIds().Select(id => id.Handle.Value).ToList());
                }
            }
            catch (System.Exception)
            {
                // Lựa chọn đang đổi giữa lệnh — bỏ qua lần này.
            }
        }

        private void Rebuild()
        {
            _dirty = false;
            Document? doc = _document ?? AcApp.DocumentManager.MdiActiveDocument;
            if (_viewModel is null || doc is null)
            {
                return;
            }

            try
            {
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
                (SceneSource source, Bim3dViewSet views) = doc.ReadOnly(tr =>
                    (BimSceneReader.Read(tr, doc.Database, settings, project), BimSceneReader.ReadViews(tr, doc.Database)));
                BimScene scene = SceneBuilder.Build(source);
                _viewModel.SetScene(scene, views);
                if (_window != null)
                {
                    _window.Title = "TP-Arch — Mô hình 3D — " + System.IO.Path.GetFileName(doc.Name);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Dựng mô hình 3D thất bại.", ex);
                if (_viewModel != null)
                {
                    _viewModel.Status = "Không dựng được mô hình 3D: " + ex.Message;
                }
            }
        }
    }
}
