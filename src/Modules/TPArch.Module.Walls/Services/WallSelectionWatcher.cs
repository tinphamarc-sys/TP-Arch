using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bấm chọn tường khi không có lệnh (spec wall-edit.md; R2b): hiện MINI PANEL sửa tường cạnh con trỏ (giá trị của tường đầu tiên),
    /// đổi ô là áp ngay (TPA_WALL_QUICKEDIT). ESC / bỏ chọn → ẩn bảng. Sau mỗi lệnh xem lại lựa chọn (lệnh khác có thể đã bỏ chọn /
    /// xóa tường). Chỉ đọc bản vẽ (transaction mở-đóng), không ghi gì.
    /// </summary>
    internal sealed class WallSelectionWatcher : IDisposable
    {
        /// <summary>Chọn quá nhiều đối tượng (quét cả bản vẽ) thì bỏ qua cho nhanh.</summary>
        private const int MaxObjects = 300;

        private readonly WallEditSession _session;
        private static Point3d? _lastPoint;

        /// <summary>Vị trí con trỏ (WCS) lần cuối trên vùng vẽ — dò bấm trúng số dim tạm (R2f).</summary>
        public static Point3d? LastPoint => _lastPoint;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public WallSelectionWatcher(WallEditSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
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
                    doc.CommandEnded -= OnCommandEnded;
                    doc.CommandCancelled -= OnCommandEnded;
                    doc.CommandWillStart -= OnCommandWillStart;
                    doc.Editor.PointMonitor -= OnPointMonitor;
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
                e.Document.CommandEnded -= OnCommandEnded;
                e.Document.CommandCancelled -= OnCommandEnded;
                e.Document.CommandWillStart -= OnCommandWillStart;
                e.Document.Editor.PointMonitor -= OnPointMonitor;
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
                doc.CommandWillStart += OnCommandWillStart;
                doc.Editor.PointMonitor += OnPointMonitor;
            }
        }

        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            // Trong lệnh (kể cả lệnh của TP-Arch) AutoCAD tự xóa chọn → không coi là ESC; xem lại khi lệnh xong.
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc);
            }
        }

        /// <summary>Lệnh bắt đầu → dim tạm cũ không còn đúng: xóa (vẽ lại khi lệnh xong).</summary>
        private void OnCommandWillStart(object sender, CommandEventArgs e) => TempDimDisplay.Clear();

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            // TPA_WALL_QUICKEDIT tự nạp lại bảng; lệnh vẽ tường tự ẩn bảng vẽ.
            // Mọi lệnh (kể cả sửa nhanh / grip): đọc lại lựa chọn → bảng + dim tạm theo dữ liệu mới.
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
                List<(long Handle, Wall Wall)> walls = SelectedWalls(doc, _lastPoint, out string? pickedOpening);
                if (walls.Count == 0)
                {
                    if (_session.IsEditing && ReferenceEquals(_session.Owner, doc))
                    {
                        _session.EndEdit();
                    }

                    EndDoorEdit(doc);
                    if (WallsRuntime.Panel?.IsEditing == true)
                    {
                        WallsRuntime.Panel.Hide();
                    }

                    return;
                }

                // R2c: bấm đúng lên MỘT cửa (con trỏ vừa ở trên ô cửa / cánh cửa) → mini panel cửa thay vì tường.
                // Cửa là block riêng (ADR-0011 I3): chọn đúng block cửa → biết ngay cửa nào; tường cũ (cửa còn trong block tường) → theo con trỏ.
                WallOpening? door = walls.Count != 1 ? null
                    : pickedOpening != null ? walls[0].Wall.Openings.FirstOrDefault(o => o.Id == pickedOpening)
                    : _lastPoint.HasValue ? OpeningAt(walls[0].Wall, _lastPoint.Value) : null;
                if (door != null)
                {
                    if (_session.IsEditing)
                    {
                        _session.EndEdit();
                    }

                    if (!_session.IsEditingOpening || _session.OpeningId != door.Id || _session.OpeningWallHandle != walls[0].Handle)
                    {
                        _session.BeginOpeningEdit(doc, walls[0].Handle, door.Id, OpeningTemplate.FromOpening(door),
                            (door.Name.Length > 0 ? door.Name + " " : string.Empty) + $"{door.Width:0}×{door.Height:0}");
                    }

                    WallsRuntime.DoorPanel?.ShowEdit(door, walls[0].Wall);
                    ShowDoorDims(doc, walls[0].Handle, door.Id);
                    return;
                }

                EndDoorEdit(doc);

                var handles = walls.Select(w => w.Handle).ToList();
                bool same = _session.IsEditing && ReferenceEquals(_session.Owner, doc)
                    && _session.EditingHandles.OrderBy(h => h).SequenceEqual(handles.OrderBy(h => h));
                if (!same)
                {
                    _session.BeginEdit(doc, handles, WallTemplate.FromWall(walls[0].Wall), fromSelection: true);
                }

                WallsRuntime.Panel?.ShowEdit(walls.Select(w => w.Wall).ToList());
                ShowWallDims(doc, walls.Count == 1 ? walls[0].Handle : 0);
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Lỗi khi nạp thông số tường đang chọn.", ex);
            }
        }

        /// <summary>Dim tạm tới tường song song hai phía (chỉ khi chọn MỘT tường thẳng).</summary>
        private static void ShowWallDims(Document doc, long handle)
        {
            List<TempDim> dims = new List<TempDim>();
            string? level = null;
            if (handle != 0)
            {
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    level = TempDimService.LevelOf(tr, doc.Database, handle);
                    dims = TempDimService.ForWall(tr, doc.Database, handle);
                    tr.Commit();
                }
            }

            TempDimDisplay.Show(dims, TempDimDisplay.DefaultTextHeight(level)); // cỡ chữ theo tỷ lệ tầng của tường (B6c2)
        }

        /// <summary>Dim tạm từ hai mép cửa tới nách / vật cản gần nhất.</summary>
        private static void ShowDoorDims(Document doc, long wallHandle, string openingId)
        {
            double textHeight;
            List<TempDim> dims;
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                textHeight = TempDimDisplay.DefaultTextHeight(TempDimService.LevelOf(tr, doc.Database, wallHandle)); // tỷ lệ tầng của tường (B6c2)
                dims = TempDimService.ForDoor(tr, doc.Database, wallHandle, openingId, textHeight)?.Dims ?? new List<TempDim>();
                tr.Commit();
            }

            TempDimDisplay.Show(dims, textHeight);
        }

        private void EndDoorEdit(Document doc)
        {
            if (_session.IsEditingOpening && ReferenceEquals(_session.OpeningOwner, doc))
            {
                _session.EndOpeningEdit();
            }

            if (WallsRuntime.DoorPanel?.IsEditing == true)
            {
                WallsRuntime.DoorPanel.Hide();
            }
        }

        /// <summary>Nhớ vị trí con trỏ (WCS) để biết lúc bấm chọn, con trỏ đang trên cửa hay trên thân tường.</summary>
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

        /// <summary>Cửa dưới điểm (WCS): điểm chiếu nằm trong bề rộng ô cửa và không xa thân tường quá bề rộng cửa (vùng cánh mở).</summary>
        private static WallOpening? OpeningAt(Wall wall, Point3d point)
        {
            if (wall.Openings.Count == 0)
            {
                return null;
            }

            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            double station = frame.Project(new Vector2(point.X, point.Y), out double side);
            double left = wall.LeftFaceOffset;
            double right = left - wall.Thickness;
            return wall.Openings
                .Where(o => station >= o.Start && station <= o.End && side <= left + o.Width && side >= right - o.Width)
                .OrderBy(o => Math.Abs(o.Station - station))
                .FirstOrDefault();
        }

        /// <summary>
        /// Tường đang chọn. Chọn MỘT block cửa (không kèm tường nào) → tường chứa cửa đó + <paramref name="openingId"/>; chọn lẫn tường và cửa →
        /// chỉ lấy tường. Bấm vùng gộp / hatch / nét trát (tường nét rời, ADR-0021) → tường gần con trỏ <paramref name="cursor"/> nhất; handle = nét tim.
        /// </summary>
        private static List<(long Handle, Wall Wall)> SelectedWalls(Document doc, Point3d? cursor, out string? openingId)
        {
            openingId = null;
            var result = new List<(long, Wall)>();
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0
                || selection.Value.Count > MaxObjects)
            {
                return result;
            }

            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            RXClass curveClass = RXObject.GetClass(typeof(Curve));
            RXClass hatchClass = RXObject.GetClass(typeof(Hatch));
            var warnings = new List<string>();
            var doors = new List<(WallItem Item, string OpeningId)>();
            var seen = new HashSet<long>();
            Vector2? at = cursor.HasValue ? new Vector2(cursor.Value.X, cursor.Value.Y) : (Vector2?)null;
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in selection.Value.GetObjectIds())
                {
                    if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass) && !id.ObjectClass.IsDerivedFrom(hatchClass))
                    {
                        continue;
                    }

                    WallItem? item = WallSelection.TryRead(tr, id, warnings);
                    if (item is null && !id.ObjectClass.IsDerivedFrom(referenceClass))
                    {
                        item = WallSelection.RegionWalls(tr, id, warnings, at).FirstOrDefault(); // vùng gộp / hatch / nét trát → tường gần con trỏ
                    }

                    if (item != null)
                    {
                        if (seen.Add(item.Id.Handle.Value))
                        {
                            result.Add((item.Id.Handle.Value, item.Wall));
                        }
                    }
                    else
                    {
                        (WallItem Item, string OpeningId)? door = WallSelection.TryReadOpening(tr, id, warnings);
                        if (door.HasValue)
                        {
                            doors.Add(door.Value);
                        }
                    }
                }

                tr.Commit();
            }

            if (result.Count == 0 && doors.Count == 1)
            {
                result.Add((doors[0].Item.Id.Handle.Value, doors[0].Item.Wall));
                openingId = doors[0].OpeningId;
            }

            return result;
        }
    }
}
