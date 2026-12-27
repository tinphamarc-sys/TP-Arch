using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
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
        /// <summary>Chọn nhiều hơn chừng này nét thì không phải các khúc của một trục — khỏi mở từng nét ra đọc.</summary>
        private const int MaxPieces = 50;

        /// <summary>Nét đứt gióng đầu trục của trục đang chọn (người dùng 26/11: "có nét đứt ảo thể hiện đường gióng, giống trong Revit").</summary>
        private static readonly TransientPreview Guides = new TransientPreview();

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private Point3d? _lastPoint;
        private (long Anchor, Matrix3d Display)? _guide;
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
            documents.DocumentToBeDeactivated += OnDocumentToBeDeactivated;
        }

        /// <summary>Nét gióng là hình tạm của bản vẽ ĐANG hiện → xóa trước khi chuyển bản vẽ (sau khi chuyển, xóa sẽ nhầm bản vẽ mới).</summary>
        private void OnDocumentToBeDeactivated(object sender, DocumentCollectionEventArgs e)
        {
            HideGuides();
            _guide = null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            HideGuides();
            try
            {
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                AcApp.DocumentManager.DocumentToBeDeactivated -= OnDocumentToBeDeactivated;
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
                doc.CommandWillStart += OnCommandWillStart;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
                doc.Editor.PointMonitor += OnPointMonitor;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandWillStart -= OnCommandWillStart;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.Editor.PointMonitor -= OnPointMonitor;
        }

        /// <summary>Lệnh bắt đầu (kéo grip có đường gióng riêng của nó, MOVE…) → bỏ nét gióng đang hiện, lệnh xong thì vẽ lại theo lựa chọn.</summary>
        private static void OnCommandWillStart(object sender, CommandEventArgs e) => HideGuides();

        /// <summary>Tắt nét đứt gióng (bỏ chọn, lệnh bắt đầu, mini panel trục đóng).</summary>
        internal static void HideGuides()
        {
            try
            {
                Guides.Clear();
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng bản vẽ.
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (ReferenceEquals(e.Document, AcApp.DocumentManager.MdiActiveDocument))
            {
                HideGuides();
                _guide = null;
            }

            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            LevelAxisPanelHost? levelPanel = ProjectRuntime.LevelAxisPanel;
            if (levelPanel?.IsEditing == true && !ReferenceEquals(levelPanel.Owner, e.Document))
            {
                levelPanel.Hide();
            }

            GridAxisPanelHost? panel = ProjectRuntime.AxisPanel;
            if (panel?.IsEditing == true && !ReferenceEquals(panel.Owner, e.Document))
            {
                HideGuides();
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
            ViewGripOverrule.EndDrag();
            if (sender is Document doc)
            {
                string name = e.GlobalCommandName ?? string.Empty;
                if (string.Equals(name, ProjectCommandNames.LevelAxisEdit, StringComparison.OrdinalIgnoreCase))
                {
                    return; // lệnh sửa trục cos tự nạp lại panel của nó
                }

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
                _levelGuides = null;
                if (EvaluateLevelAxis(doc))
                {
                    if (panel.IsEditing)
                    {
                        _guide = null;
                        panel.Hide();
                    }

                    ShowLevelGuides(_levelGuides); // trục cos: nét gióng như trục mặt bằng
                    return;
                }

                GridSystem shared = service.GetEffective().Grid;
                if (keepAxis && panel.IsEditing && panel.AxisId != null)
                {
                    PlacedGrid? keptGrid = ReadGrid(doc, panel.Anchor);
                    if (GridAxisEdits.Info(keptGrid?.Source(shared) ?? shared, panel.AxisId) is GridAxisInfo kept)
                    {
                        panel.ShowEdit(doc, kept, panel.Anchor, keptGrid);
                        if (_guide is (long anchor, Matrix3d display))
                        {
                            ShowGuides(doc, anchor, kept.Id, display); // vừa kéo / sửa trục: đường gióng theo lưới mới
                        }
                    }
                    else
                    {
                        HideGuides();
                        _guide = null;
                        panel.Hide();
                    }

                    return;
                }

                (string AxisId, long Anchor, Matrix3d Display)? picked = PickedAxis(doc);
                PlacedGrid? grid = picked is null ? null : ReadGrid(doc, picked.Value.Anchor);
                GridAxisInfo? info = picked is null ? null : GridAxisEdits.Info(grid?.Source(shared) ?? shared, picked.Value.AxisId);
                if (info is null)
                {
                    HideGuides();
                    _guide = null;
                    if (panel.IsEditing)
                    {
                        panel.Hide();
                    }

                    return;
                }

                panel.ShowEdit(doc, info, picked!.Value.Anchor, grid);
                _guide = (picked!.Value.Anchor, picked.Value.Display);
                ShowGuides(doc, picked.Value.Anchor, info.Id, picked.Value.Display);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi đọc lưới trục đang chọn.", ex);
            }
        }

        /// <summary>Nét đứt gióng đầu trục cos (06/12 — như trục mặt bằng) của trục cos đang chọn — vẽ SAU khi bộ trục mặt bằng tắt nét của nó.</summary>
        private static List<Segment2>? _levelGuides;

        /// <summary>Vẽ nét đứt gióng của trục cos đang chọn (toạ độ thật); mỗi lần gọi vẽ lại từ đầu.</summary>
        internal static void ShowLevelGuides(IEnumerable<Segment2>? guides)
        {
            HideGuides();
            try
            {
                foreach (Segment2 guide in guides ?? Enumerable.Empty<Segment2>())
                {
                    GridGripOverrule.AddGuide(Guides, guide, Matrix3d.Identity);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi vẽ đường gióng trục cos.", ex);
            }
        }

        /// <summary>
        /// Trục cos (V4): đúng MỘT nét trục cos được chọn → mini panel trục cos (true); khác → ẩn panel đó (false). Chỉ đọc (OpenCloseTransaction — AGENTS mục 20).
        /// </summary>
        private static bool EvaluateLevelAxis(Document doc)
        {
            LevelAxisPanelHost? levelPanel = ProjectRuntime.LevelAxisPanel;
            ProjectService? service = ProjectRuntime.Service;
            if (levelPanel is null || service is null)
            {
                return false;
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status == PromptStatus.OK && selection.Value != null && selection.Value.Count == 1)
            {
                ObjectId id = selection.Value.GetObjectIds()[0];
                if (id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Polyline))))
                {
                    ViewModels.LevelAxisInfo? info = doc.ReadOnly(tr => Commands.ProjectCommands.ReadLevelAxisInfo(tr, doc.Database, id, service.GetCurrent()));
                    if (info != null)
                    {
                        levelPanel.ShowEdit(doc, info, id.Handle.Value);
                        _levelGuides = info.Guides;
                        return true;
                    }
                }
            }

            levelPanel.Hide();
            return false;
        }

        /// <summary>
        /// Đúng MỘT đối tượng được chọn: nét trục → trục đó (nét bị cắt: chọn một khúc hay mọi khúc đều được); block lưới bản cũ / block nhóm Hệ trục đang đóng → trục gần chỗ bấm nhất; còn lại
        /// → null. Kèm neo + biến đổi toạ độ lưới → màn hình (để vẽ đường gióng).
        /// </summary>
        private (string AxisId, long Anchor, Matrix3d Display)? PickedAxis(Document doc)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0 || (selection.Value.Count > 1 && !SameAxis(doc, selection.Value.GetObjectIds())))
            {
                return null;
            }

            ObjectId id = selection.Value.GetObjectIds()[0];
            if (!id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(BlockReference))) && !id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Polyline))))
            {
                return null;
            }

            var candidates = new List<(long Anchor, PlacedGrid Grid, Matrix3d Display)>();
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                DBObject picked = tr.GetObject(id, OpenMode.ForRead);
                if (picked is Entity axis && (axis is BlockReference || GridAxisCarrier.Is(axis)) && GridAxisReader.AnchorOf(tr, axis) is (ObjectId, PlacedGrid, string) owner)
                {
                    tr.Commit();
                    return (owner.AxisId, owner.Anchor.Handle.Value, Matrix3d.Identity); // mỗi trục một nét (Polyline 27/11; block cũ ADR-0012) → đúng trục được bấm
                }

                if (GridReader.TryRead(tr, picked) is PlacedGrid placed)
                {
                    candidates.Add((id.Handle.Value, placed, Matrix3d.Identity));
                }

                tr.Commit();
            }

            if (candidates.Count == 0 && GroupGrids(id) is List<(long, PlacedGrid, Matrix3d)> group)
            {
                candidates.AddRange(group); // block nhóm Hệ trục (26/11): bấm trúng trục nào → panel trục đó
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            Point3d p = _lastPoint ?? Point3d.Origin;
            (string AxisId, long Anchor, Matrix3d Display)? best = null;
            double bestDistance = double.MaxValue;
            foreach ((long anchor, PlacedGrid placed, Matrix3d display) in candidates)
            {
                Point3d local = p.TransformBy(display.Inverse());
                var at = new Vector2(local.X, local.Y);
                double radius = GridRenderer.BubbleRadius(settings, placed);
                GridLayoutResult layout = placed.Layout(radius, settings.Grid);

                // Gần thân trục hoặc bóng tên của trục.
                LaidOutAxis? byBubble = layout.Axes.FirstOrDefault(a => a.Bubbles.Any(b => b.DistanceTo(at) <= radius));
                string? axisId = byBubble?.Id ?? GridAxisEdits.NearestAxis(layout, at, double.MaxValue);
                double distance = byBubble != null ? 0 : layout.Axis(axisId ?? string.Empty)?.Curve.DistanceTo(at) ?? double.MaxValue;
                if (axisId != null && distance < bestDistance)
                {
                    best = (axisId, anchor, display);
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>Mọi đối tượng đang chọn đều là khúc của cùng một nét trục (BREAK / TRIM khoét giữa).</summary>
        private static bool SameAxis(Document doc, ObjectId[] ids)
        {
            RXClass polyline = RXObject.GetClass(typeof(Polyline));
            if (ids.Length > MaxPieces || ids.Any(id => !id.ObjectClass.IsDerivedFrom(polyline)))
            {
                return false;
            }

            return doc.ReadOnly(tr =>
            {
                List<GridAxisRef?> axes = ids.Select(id => GridAxisReader.TryRead(tr, tr.GetObject(id, OpenMode.ForRead))).ToList();
                return axes.All(a => a != null && a.Pieces != null && a.Grid == axes[0]!.Grid && a.Axis == axes[0]!.Axis);
            });
        }

        /// <summary>Lưới đã đặt của block neo <paramref name="anchor"/> (chỉ đọc — AGENTS mục 20); không còn → null.</summary>
        private static PlacedGrid? ReadGrid(Document doc, long anchor)
        {
            if (anchor == 0 || !doc.Database.TryGetObjectId(new Handle(anchor), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            try
            {
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    PlacedGrid? placed = GridReader.TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
                    tr.Commit();
                    return placed;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static List<(long, PlacedGrid, Matrix3d)>? GroupGrids(ObjectId id)
        {
            try
            {
                using (Transaction tr = id.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    Entity entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    List<(long, PlacedGrid, Matrix3d)> grids = GridGripOverrule.ReadGroupGrids(entity);
                    tr.Commit();
                    return grids.Count > 0 ? grids : null;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Nét đứt gióng (như Revit) qua các đầu thẳng hàng với hai đầu của trục đang chọn; mỗi lần gọi vẽ lại từ đầu.</summary>
        private static void ShowGuides(Document doc, long anchorHandle, string axisId, Matrix3d display)
        {
            HideGuides();
            try
            {
                Database db = doc.Database;
                if (!db.TryGetObjectId(new Handle(anchorHandle), out ObjectId anchorId) || anchorId.IsErased)
                {
                    return;
                }

                PlacedGrid? placed;
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    placed = GridReader.TryRead(tr, tr.GetObject(anchorId, OpenMode.ForRead));
                    tr.Commit();
                }

                if (placed is null)
                {
                    return;
                }

                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                foreach (Segment2 guide in GridEndAlignment.Guides(placed.Layout(0, settings.Grid), axisId))
                {
                    GridGripOverrule.AddGuide(Guides, guide, display);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi vẽ đường gióng đầu trục.", ex);
            }
        }
    }
}
