using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bấm chọn MỘT lưới trục khi không có lệnh (G3) → mini panel của trục gần con trỏ nhất (PointMonitor nhớ vị trí con trỏ lúc bấm). Chọn thứ khác /
    /// ESC → ẩn bảng; sau lệnh sửa trục (TPA_GRID_AXIS_EDIT / TPA_GRID_GRIPAPPLY) nạp lại bảng theo lưới mới. Chỉ đọc bản vẽ.
    /// </summary>
    internal sealed class GridSelectionWatcher : IDisposable
    {
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private Point3d? _lastPoint;
        private bool _disposed;

        public GridSelectionWatcher()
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
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
                doc.Editor.PointMonitor += OnPointMonitor;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.Editor.PointMonitor -= OnPointMonitor;
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            GridAxisPanelHost? panel = ProjectRuntime.AxisPanel;
            if (panel?.IsEditing == true && !ReferenceEquals(panel.Owner, e.Document))
            {
                panel.Hide();
            }
        }

        private void OnPointMonitor(object sender, PointMonitorEventArgs e)
        {
            try
            {
                _lastPoint = e.Context.RawPoint;
            }
            catch (System.Exception)
            {
                _lastPoint = null;
            }
        }

        private void OnImpliedSelectionChanged(object? sender, EventArgs e)
        {
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc, keepAxis: false);
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                string name = e.GlobalCommandName ?? string.Empty;
                bool ours = string.Equals(name, ProjectCommandNames.GridAxisEdit, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, ProjectCommandNames.GridGripApply, StringComparison.OrdinalIgnoreCase);
                Evaluate(doc, keepAxis: ours);
            }
        }

        /// <param name="keepAxis">Vừa sửa trục: giữ bảng của trục đang sửa (kể cả khi lựa chọn bị xóa lúc vẽ lại).</param>
        private void Evaluate(Document doc, bool keepAxis)
        {
            GridAxisPanelHost? panel = ProjectRuntime.AxisPanel;
            ProjectService? service = ProjectRuntime.Service;
            if (panel is null || service is null || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            try
            {
                GridSystem shared = service.GetEffective().Grid;
                if (keepAxis && panel.IsEditing && panel.AxisId != null)
                {
                    if (GridAxisEdits.Info(shared, panel.AxisId) is GridAxisInfo kept)
                    {
                        panel.ShowEdit(doc, kept);
                    }
                    else
                    {
                        panel.Hide();
                    }

                    return;
                }

                string? axisId = PickedAxis(doc);
                GridAxisInfo? info = axisId is null ? null : GridAxisEdits.Info(shared, axisId);
                if (info is null)
                {
                    if (panel.IsEditing)
                    {
                        panel.Hide();
                    }

                    return;
                }

                panel.ShowEdit(doc, info);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi đọc lưới trục đang chọn.", ex);
            }
        }

        /// <summary>Đúng MỘT đối tượng được chọn: block trục → trục đó; block lưới bản cũ → trục gần chỗ bấm nhất; còn lại → null.</summary>
        private string? PickedAxis(Document doc)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count != 1)
            {
                return null;
            }

            ObjectId id = selection.Value.GetObjectIds()[0];
            if (!id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(BlockReference))))
            {
                return null;
            }

            PlacedGrid? placed;
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                DBObject picked = tr.GetObject(id, OpenMode.ForRead);
                if (picked is BlockReference axis && GridAxisReader.AnchorOf(tr, axis) is (ObjectId, PlacedGrid, string) owner)
                {
                    tr.Commit();
                    return owner.AxisId; // ADR-0012: mỗi trục một block → đúng trục được bấm
                }

                placed = GridReader.TryRead(tr, picked);
                tr.Commit();
            }

            if (placed is null)
            {
                return null;
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            GridLayoutResult layout = placed.Layout(GridRenderer.BubbleRadius(settings, placed), settings.Grid);
            Point3d p = _lastPoint ?? Point3d.Origin;
            var at = new Vector2(p.X, p.Y);

            // Gần thân trục hoặc bóng tên của trục.
            double radius = GridRenderer.BubbleRadius(settings, placed);
            LaidOutAxis? byBubble = layout.Axes.FirstOrDefault(a => a.Bubbles.Any(b => b.DistanceTo(at) <= radius));
            return byBubble?.Id ?? GridAxisEdits.NearestAxis(layout, at, double.MaxValue);
        }
    }
}
