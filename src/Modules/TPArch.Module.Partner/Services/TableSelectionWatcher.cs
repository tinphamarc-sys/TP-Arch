using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Sheets;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Partner.Services
{
    /// <summary>Đang chọn đúng một bảng của tool, không có lệnh nào chạy → mini panel của bảng (<see cref="TablePanelHost"/>); không thì ẩn. Chỉ đọc bản vẽ.</summary>
    internal sealed class TableSelectionWatcher : IDisposable
    {
        private static readonly RXClass TableClass = RXObject.GetClass(typeof(Table));

        private readonly TablePanelHost _panel;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public TableSelectionWatcher(TablePanelHost panel)
        {
            _panel = panel;
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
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
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            _attached.Clear();
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnSelectionChanged;
                doc.CommandEnded += OnCommandDone;
                doc.CommandCancelled += OnCommandDone;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnSelectionChanged;
            doc.CommandEnded -= OnCommandDone;
            doc.CommandCancelled -= OnCommandDone;
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
                HideUnless(null, e.Document);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => HideUnless(e.Document, null);

        /// <summary>Bảng nhỏ của bản vẽ khác <paramref name="keep"/> (hoặc đúng bản vẽ <paramref name="closing"/>) thì ẩn.</summary>
        private void HideUnless(Document? keep, Document? closing)
        {
            if (_panel.Handle != 0 && (closing is null ? !ReferenceEquals(_panel.Owner, keep) : ReferenceEquals(_panel.Owner, closing)))
            {
                _panel.Hide();
            }
        }

        private void OnSelectionChanged(object? sender, EventArgs e)
        {
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc);
            }
        }

        private void OnCommandDone(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                Evaluate(doc);
            }
        }

        private void Evaluate(Document doc)
        {
            if (!ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            try
            {
                TableSketch? sketch = Selected(doc, out long handle);
                if (sketch != null)
                {
                    _panel.Show(doc, handle, sketch);
                }
                else if (_panel.Handle != 0)
                {
                    _panel.Hide();
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi đọc bảng đang chọn.", ex);
            }
        }

        private static TableSketch? Selected(Document doc, out long handle)
        {
            handle = 0;
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count != 1)
            {
                return null;
            }

            ObjectId id = selection.Value[0].ObjectId;
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(TableClass))
            {
                return null;
            }

            handle = id.Handle.Value;
            return doc.ReadOnly(tr => tr.GetObject(id, OpenMode.ForRead) is Table table ? ToolTables.Sketch(tr, doc.Database, table) : null);
        }
    }
}
