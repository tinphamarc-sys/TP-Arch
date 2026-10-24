using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bấm chọn khung tên mặt bằng (khi không có lệnh) → "tầng đang vẽ" đổi sang tầng của mặt bằng đó (P2c-3).
    /// Chỉ đọc bản vẽ; không ghi gì (tầng đang vẽ lưu vào bản vẽ ở lần Lưu sau).
    /// </summary>
    internal sealed class PlanSelectionWatcher : IDisposable
    {
        private const int MaxObjects = 50;

        private readonly ProjectService _service;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public PlanSelectionWatcher(ProjectService service)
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
                    doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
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
                e.Document.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
            }
        }

        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            if (!(sender is Document doc) || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument)
                || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            try
            {
                PromptSelectionResult selection = doc.Editor.SelectImplied();
                if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0
                    || selection.Value.Count > MaxObjects)
                {
                    return;
                }

                string? levelId = null;
                RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        if (id.ObjectClass.IsDerivedFrom(referenceClass) && ViewReader.TryReadPlan(tr, tr.GetObject(id, OpenMode.ForRead)) is PlanView view)
                        {
                            levelId = view.LevelId;
                            break;
                        }
                    }

                    tr.Commit();
                }

                if (levelId is null)
                {
                    return;
                }

                ProjectModel project = _service.GetCurrent();
                BuildingLevel? level = project.Levels.Find(l => l.Id == levelId);
                if (level is null || project.CurrentLevelId == levelId)
                {
                    return;
                }

                _service.SetWorkingLevel(levelId);
                doc.Editor.WriteMessage($"\nTP-Arch: tầng đang vẽ = {level.Name} ({ProjectRules.FormatCos(level.Elevation)}) — theo mặt bằng vừa chọn.\n");
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi đọc khung mặt bằng đang chọn.", ex);
            }
        }
    }
}
