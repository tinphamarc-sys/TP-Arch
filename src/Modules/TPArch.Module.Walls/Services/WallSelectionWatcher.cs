using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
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

        /// <summary>
        /// Bấm MỘT vùng gộp / hatch tường → tường gần chỗ bấm (handle nét tim) + handle đối tượng vùng đã bấm. Nét tim ẩn (người dùng chốt 01/12) → Delete lúc này = xóa đúng
        /// tường đó (<see cref="TakePendingErase"/>), không phải cả vùng.
        /// </summary>
        private static (Database Db, HashSet<long> Regions, long Wall)? _regionPick;

        private static (Database Db, HashSet<long> Regions, long Wall)? _pendingErase;

        /// <summary>
        /// ERASE vừa chạy khi đang chọn tường bằng cách bấm vùng của nó → (handle vùng đã bấm, handle nét tim tường cần xóa). Lấy một lần (lệnh đồng bộ sau ERASE gọi).
        /// </summary>
        public static (HashSet<long> Regions, long Wall)? TakePendingErase(Database db)
        {
            if (_pendingErase is (Database owner, HashSet<long> regions, long wall) && db != null && owner.UnmanagedObject == db.UnmanagedObject)
            {
                _pendingErase = null;
                return (regions, wall);
            }

            return null;
        }

        /// <summary>Đối tượng vừa chọn (handle → các điểm bấm) và đối tượng chọn bằng khung — để lệnh xóa biết người dùng bấm tường nào. Sự kiện chỉ ghi nhớ.</summary>
        private static readonly Dictionary<long, List<Vector2>> Picks = new Dictionary<long, List<Vector2>>();

        private static readonly HashSet<long> Windowed = new HashSet<long>();

        private static (Database Db, Dictionary<long, List<Vector2>> Picks, HashSet<long> Windowed)? _eraseSelection;

        /// <summary>
        /// Vùng chọn của lệnh ERASE / CUTCLIP vừa chạy: điểm bấm trên từng đối tượng, đối tượng chọn bằng khung. null = lệnh vừa rồi không phải xóa (EXPLODE, JOIN… cũng làm mất
        /// polyline) → không được xóa tường. Lấy một lần.
        /// </summary>
        public static (Dictionary<long, List<Vector2>> Picks, HashSet<long> Windowed)? TakeErase(Database db)
        {
            if (_eraseSelection is (Database owner, Dictionary<long, List<Vector2>> picks, HashSet<long> windowed) && db != null && owner.UnmanagedObject == db.UnmanagedObject)
            {
                _eraseSelection = null;
                return (picks, windowed);
            }

            return null;
        }

        /// <summary>Có lần ERASE / CUTCLIP vừa chạy chưa ai lấy (<see cref="TakeErase"/>).</summary>
        public static bool HasErase(Database db) => _eraseSelection is { } last && last.Db.UnmanagedObject == db.UnmanagedObject;

        private static bool IsErase(string command) =>
            new[] { "ERASE", "CUTCLIP", "CUTBASE" }.Any(c => string.Equals(command, c, StringComparison.OrdinalIgnoreCase));

        /// <summary>Cờ AutoCAD gắn khi mới RÊ chuột qua một nét (dò để làm sáng) — không có tên trong <see cref="SelectionFlags"/>.</summary>
        private const int HoverFlag = 1024;

        private void OnSelectionAdded(object sender, SelectionAddedEventArgs e)
        {
            if (((int)e.Flags & HoverFlag) != 0)
            {
                return; // chưa bấm: gõ E rồi rê ngang qua tường khác không được tính là bấm tường đó (26/12: xóa nhầm tường)
            }

            try
            {
                foreach (SelectedObject selected in e.AddedObjects)
                {
                    if (selected is null)
                    {
                        continue;
                    }

                    long handle = selected.ObjectId.Handle.Value;
                    if (selected is PickPointSelectedObject pick)
                    {
                        if (!Picks.TryGetValue(handle, out List<Vector2>? points))
                        {
                            Picks[handle] = points = new List<Vector2>();
                        }

                        points.Add(new Vector2(pick.PickPoint.PointOnLine.X, pick.PickPoint.PointOnLine.Y));
                    }
                    else
                    {
                        Windowed.Add(handle);
                    }
                }
            }
            catch (System.Exception)
            {
                // Không đọc được vùng chọn: lệnh xóa sau đó chỉ vẽ lại vùng, không xóa tường.
            }
        }

        private static void ForgetPicks()
        {
            Picks.Clear();
            Windowed.Clear();
        }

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
                    doc.Editor.SelectionAdded -= OnSelectionAdded;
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
            if (e.Document != null && ReferenceEquals(e.Document, AcApp.DocumentManager.MdiActiveDocument))
            {
                // Đóng bản vẽ khi còn chọn tường / cửa (vd. tab xref › Xong): xóa hình tạm TRƯỚC khi cơ sở dữ liệu của nó bị hủy — xóa sau làm AutoCAD thoát đột ngột (thử 02/12).
                TempDimDisplay.ClearOwn();
                WallAxisGlow.Clear();
                WallsRuntime.Panel?.Hide();
                WallsRuntime.DoorPanel?.Hide();
            }

            if (e.Document != null && _attached.Remove(e.Document))
            {
                e.Document.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
                e.Document.CommandEnded -= OnCommandEnded;
                e.Document.CommandCancelled -= OnCommandEnded;
                e.Document.CommandWillStart -= OnCommandWillStart;
                e.Document.Editor.PointMonitor -= OnPointMonitor;
                e.Document.Editor.SelectionAdded -= OnSelectionAdded;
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
                doc.Editor.SelectionAdded += OnSelectionAdded;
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

        /// <summary>Lệnh bắt đầu → dim tạm / tim sáng cũ không còn đúng: xóa (vẽ lại khi lệnh xong). ERASE khi đang chọn tường qua vùng → nhớ tường cần xóa.</summary>
        private void OnCommandWillStart(object sender, CommandEventArgs e)
        {
            TempDimDisplay.Clear();
            WallAxisGlow.Clear();
            bool tool = e.GlobalCommandName.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase);
            if (!tool && sender is Document drawing)
            {
                bool waiting = EditSync.HasPending(drawing.Database); // LISP / menu xóa rồi chạy ngay lệnh khác: lần xóa đó còn chờ đồng bộ
                if (!waiting)
                {
                    _eraseSelection = null;
                }

                if (!waiting || !IsErase(e.GlobalCommandName))
                {
                    // Lệnh người dùng kế tiếp (không phải lệnh đồng bộ TPA_… tự gửi sau ERASE): lần xóa trước không dẫn tới đồng bộ (xóa riêng hatch) → bỏ, không để tường đó bị xóa
                    // nhầm về sau, kể cả khi lệnh kế tiếp cũng là ERASE (lỗi 26/12: xóa hatch rồi xóa cửa, mất luôn cả phòng).
                    _pendingErase = null;
                }
            }

            if (sender is Document doc && IsErase(e.GlobalCommandName)
                && _regionPick is (Database picked, HashSet<long> regions, long wall) && picked.UnmanagedObject == doc.Database.UnmanagedObject)
            {
                _pendingErase = (doc.Database, regions, wall);
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            // TPA_WALL_QUICKEDIT tự nạp lại bảng; lệnh vẽ tường tự ẩn bảng vẽ.
            // Mọi lệnh (kể cả sửa nhanh / grip): đọc lại lựa chọn → bảng + dim tạm theo dữ liệu mới.
            if (sender is Document doc)
            {
                if (IsErase(e.GlobalCommandName))
                {
                    _eraseSelection = (doc.Database, Picks.ToDictionary(p => p.Key, p => p.Value.ToList()), new HashSet<long>(Windowed));
                }

                if (!e.GlobalCommandName.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase))
                {
                    ForgetPicks();
                }

                Evaluate(doc);
            }
        }

        private void Evaluate(Document doc)
        {
            if (!ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            if (string.IsNullOrEmpty(doc.CommandInProgress) && (Picks.Count > 0 || Windowed.Count > 0) && doc.Editor.SelectImplied().Status != PromptStatus.OK)
            {
                ForgetPicks(); // đã bỏ chọn
            }

            try
            {
                List<(long Handle, Wall Wall)> walls = SelectedWalls(doc, _lastPoint, out string? pickedOpening, out HashSet<long>? regionPick);
                _regionPick = regionPick != null && walls.Count == 1 ? (doc.Database, regionPick, walls[0].Handle) : ((Database, HashSet<long>, long)?)null;
                if (walls.Count == 0)
                {
                    WallAxisGlow.Clear();
                    if (_session.IsEditing && ReferenceEquals(_session.Owner, doc))
                    {
                        _session.EndEdit();
                    }

                    if (WallsRuntime.Panel?.IsEditing == true)
                    {
                        WallsRuntime.Panel.Hide();
                    }

                    // Cửa tự do (10/12): chọn đúng MỘT block cửa tự do → cùng mini panel Cửa (kiểu, lật, mẫu, xóa).
                    if (SelectedFreeDoor(doc) is (long Handle, FreeDoor Door) free)
                    {
                        if (!_session.IsEditingOpening || !_session.OpeningFree || _session.OpeningWallHandle != free.Handle || !ReferenceEquals(_session.OpeningOwner, doc))
                        {
                            _session.BeginOpeningEdit(doc, free.Handle, free.Door.Opening.Id, OpeningTemplate.FromOpening(free.Door.Opening),
                                (free.Door.Opening.Name.Length > 0 ? free.Door.Opening.Name + " " : string.Empty) + $"{free.Door.Opening.Width:0}×{free.Door.Opening.Height:0}", free: true);
                        }

                        WallsRuntime.DoorPanel?.ShowEdit(free.Door.Opening);
                        return;
                    }

                    // Hốc tường (spec walls/niche.md): chọn đúng MỘT polyline hốc → mini panel hốc.
                    if (SelectedNiche(doc) is (long, WallNiche) niche)
                    {
                        EndDoorEdit(doc);
                        WallsRuntime.NichePanel?.ShowEdit(doc, niche.Item1, niche.Item2);
                        return;
                    }

                    if (WallsRuntime.NichePanel?.IsEditing == true)
                    {
                        WallsRuntime.NichePanel.Hide();
                    }

                    // Cửa nằm trong block (14/12 — "lấy cửa từ bất cứ chỗ nào"): panel đang mở cho cửa trong block mà vùng chọn vẫn như lúc mở → giữ; bấm bản chèn block mà con trỏ
                    // trên một cửa bên trong → panel của cửa đó.
                    if (_session.IsEditingOpening && _session.OpeningPin is long[] pin && ReferenceEquals(_session.OpeningOwner, doc) && pin.Length > 0
                        && NestedDoors.Selection(doc.Editor).SequenceEqual(pin))
                    {
                        return;
                    }

                    if (SelectedNestedDoor(doc, _lastPoint) is NestedDoorHit nested)
                    {
                        if (!_session.IsEditingOpening || _session.OpeningId != nested.Opening.Id || !ReferenceEquals(_session.OpeningOwner, doc))
                        {
                            NestedDoors.Show(doc, nested, NestedDoors.Selection(doc.Editor));
                        }
                        else
                        {
                            _session.PinOpening(NestedDoors.Selection(doc.Editor));
                            WallsRuntime.DoorPanel?.ShowEdit(nested.Opening, nested.Wall);
                        }

                        return;
                    }

                    EndDoorEdit(doc);

                    // Nét thấy chuẩn hóa từ đối tác (01/12): chọn toàn nét thấy → mini panel Loại nét.
                    List<long> seen = SelectedSeen(doc, out string seenKind);
                    if (seen.Count > 0)
                    {
                        WallsRuntime.SeenPanel?.ShowEdit(doc, seen, seenKind);
                    }
                    else if (WallsRuntime.SeenPanel?.IsEditing == true)
                    {
                        WallsRuntime.SeenPanel.Hide();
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
                    WallAxisGlow.Clear();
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
                WallAxisGlow.Show(walls.Select(w => w.Wall)); // tim tường chỉ hiện lúc chọn (nét tim thật trên layer tắt — 01/12)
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

        /// <summary>Đúng MỘT đối tượng đang chọn và là polyline hốc tường → (handle, dữ liệu theo hình polyline hiện tại); khác → null. Chỉ đọc.</summary>
        private static (long Handle, WallNiche Niche)? SelectedNiche(Document doc)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count != 1)
            {
                return null;
            }

            ObjectId id = selection.Value.GetObjectIds()[0];
            if (!id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Polyline))))
            {
                return null;
            }

            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                PlacedNiche? placed = TPArch.Cad.AutoCAD.Walls.NicheEntities.Placed(tr, tr.GetObject(id, OpenMode.ForRead));
                tr.Commit();
                return placed is null ? ((long, WallNiche)?)null : (id.Handle.Value, placed.Niche);
            }
        }

        /// <summary>Đúng MỘT đối tượng đang chọn và là cửa tự do → (handle, dữ liệu); khác → null. Chỉ đọc.</summary>
        private static (long Handle, FreeDoor Door)? SelectedFreeDoor(Document doc)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count != 1)
            {
                return null;
            }

            ObjectId id = selection.Value.GetObjectIds()[0];
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                FreeDoor? door = TPArch.Cad.AutoCAD.Walls.FreeDoorEntities.Read(tr, id);
                tr.Commit();
                return door is null ? ((long, FreeDoor)?)null : (id.Handle.Value, door);
            }
        }

        /// <summary>
        /// Đúng MỘT bản chèn block thường (không xref, không phải block cửa / hình triển khai — bản chèn có thẻ nguồn do module Công trình xét) đang chọn và con trỏ lúc bấm nằm trên một
        /// cửa tool bên trong → cửa đó. Chỉ đọc; chỉ mở dữ liệu bản chèn có khung bao chứa con trỏ (mục 33).
        /// </summary>
        private static NestedDoorHit? SelectedNestedDoor(Document doc, Point3d? cursor)
        {
            if (!cursor.HasValue)
            {
                return null;
            }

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

            double reach = 20;
            try
            {
                reach = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture) / 100;
            }
            catch (System.Exception)
            {
                // Không đọc được khung nhìn: sai số mặc định.
            }

            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                NestedDoorHit? hit = null;
                if (tr.GetObject(id, OpenMode.ForRead) is BlockReference insert)
                {
                    using (ResultBuffer? tag = insert.GetXDataForApplication(TPArch.Core.Project.DeployTag.App))
                    {
                        hit = tag is null ? NestedDoors.At(tr, insert, cursor.Value, reach) : null;
                    }
                }

                tr.Commit();
                return hit;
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
        internal static WallOpening? OpeningAt(Wall wall, Point3d point)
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
        /// chỉ lấy tường. Bấm vùng gộp / hatch / nét trát (tường nét rời, ADR-0021) → tường gần con trỏ <paramref name="cursor"/> nhất; handle = nét tim. Chọn đúng MỘT đối tượng
        /// vùng → <paramref name="regionPick"/> = handle của nó (Delete lúc này xóa tường đó).
        /// </summary>
        /// <summary>Mọi đối tượng đang chọn là nét thấy tool (<see cref="SeenLines"/>) → handle + loại của nét đầu; không thì rỗng.</summary>
        private static List<long> SelectedSeen(Document doc, out string kind)
        {
            kind = SeenLineKinds.Seen;
            var result = new List<long>();
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0 || selection.Value.Count > MaxObjects)
            {
                return result;
            }

            RXClass curveClass = RXObject.GetClass(typeof(Curve));
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in selection.Value.GetObjectIds())
                {
                    string? one = id.ObjectClass.IsDerivedFrom(curveClass) ? SeenLines.KindOf(tr.GetObject(id, OpenMode.ForRead)) : null;
                    if (one is null)
                    {
                        result.Clear();
                        return result;
                    }

                    if (result.Count == 0)
                    {
                        kind = one;
                    }

                    result.Add(id.Handle.Value);
                }
            }

            return result;
        }

        private static List<(long Handle, Wall Wall)> SelectedWalls(Document doc, Point3d? cursor, out string? openingId, out HashSet<long>? regionPick)
        {
            openingId = null;
            regionPick = null;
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
                        if (item != null && selection.Value.Count == 1)
                        {
                            regionPick = new HashSet<long> { id.Handle.Value };
                        }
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
