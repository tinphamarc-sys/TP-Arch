using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Placement;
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

        /// <summary>Đường khoanh dài tới đâu còn nhớ (điểm).</summary>
        private const int MaxDrag = 5000;

        private const int WmLButtonDown = 0x0201;
        private const int WmLButtonUp = 0x0202;

        private readonly WallEditSession _session;
        private static Point3d? _lastPoint;

        /// <summary>
        /// Bấm MỘT vùng gộp / hatch tường → tường gần chỗ bấm (handle nét tim) + handle đối tượng vùng đã bấm. Nét tim ẩn (người dùng chốt 01/12) → Delete lúc này = xóa đúng
        /// tường đó (<see cref="TakePendingErase"/>), không phải cả vùng.
        /// </summary>
        private static (Database Db, HashSet<long> Regions, long Wall, bool Hatch)? _regionPick;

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

        /// <summary>
        /// Người dùng đã bấm / quét những đâu ở từng bản vẽ → đang chỉ tường nào trong các tường chung một nét (Core <see cref="WallPickLog"/>). Sự kiện chỉ ghi nhớ, đọc bản vẽ khi
        /// chọn xong.
        /// </summary>
        private static readonly Dictionary<Document, WallPickLog> Logs = new Dictionary<Document, WallPickLog>();

        private static (Database Db, WallEraseSelection Selection)? _eraseSelection;

        /// <summary>
        /// Lệnh ERASE / CUTCLIP vừa chạy: người dùng đã bấm, quét vào đâu. null = lệnh vừa rồi không phải xóa (EXPLODE, JOIN… cũng làm mất polyline) → không được xóa tường. Lấy
        /// một lần; chỉ xem: <see cref="LastErase"/>.
        /// </summary>
        public static WallEraseSelection? TakeErase(Database db)
        {
            WallEraseSelection? last = LastErase(db);
            if (last != null)
            {
                _eraseSelection = null;
            }

            return last;
        }

        /// <summary>Lần ERASE / CUTCLIP vừa chạy mà chưa ai lấy (<see cref="TakeErase"/>); null = không có.</summary>
        public static WallEraseSelection? LastErase(Database db) =>
            _eraseSelection is { } last && db != null && last.Db.UnmanagedObject == db.UnmanagedObject ? last.Selection : null;

        private static bool IsErase(string command) =>
            string.Equals(command, "ERASE", StringComparison.OrdinalIgnoreCase) || IsCut(command);

        private static bool IsCut(string command) => new[] { "CUTCLIP", "CUTBASE" }.Any(c => string.Equals(command, c, StringComparison.OrdinalIgnoreCase));

        private static WallPickLog LogOf(Document doc)
        {
            if (!Logs.TryGetValue(doc, out WallPickLog? log))
            {
                Logs[doc] = log = new WallPickLog();
            }

            return log;
        }

        /// <summary>
        /// AutoCAD báo "vừa chọn" cả khi chuột mới RÊ qua một nét (dò để làm sáng) — cờ 1024, không có tên trong <see cref="SelectionFlags"/>. Chưa bấm thì không tính (lỗi 26/12: gõ
        /// E rồi rê ngang qua tường khác là tường đó mất theo).
        /// </summary>
        internal static bool IsHover(SelectionFlags flags) => ((int)flags & 1024) != 0;

        private void OnSelectionAdded(object sender, SelectionAddedEventArgs e)
        {
            try
            {
                if (IsHover(e.Flags) || !(sender is Editor ed))
                {
                    return;
                }

                // Lúc không có lệnh: AutoCAD kể lại cả vùng chọn kèm chỗ bấm mỗi khi có ai hỏi (SelectImplied). Trong lệnh xóa: từng lần bấm, quét. Lệnh khác, LISP tự gom đối tượng:
                // không phải người dùng chỉ tường cho tool.
                Document doc = ed.Document;
                bool erasing = IsErase(doc.CommandInProgress);
                if ((e.Flags & SelectionFlags.PickfirstSet) == 0 && !erasing)
                {
                    Presses.Clear(); // lệnh đang hỏi vừa nhận xong một lần chọn
                    return;
                }

                WallPickLog log = LogOf(doc);
                HashSet<ObjectId> grouped = Grouped(e.AddedObjects);
                foreach (SelectedObject other in e.AddedObjects)
                {
                    if (other != null && (other.SelectionMethod == SelectionMethod.NonGraphical || grouped.Contains(other.ObjectId)))
                    {
                        log.Forget(other.ObjectId.Handle.Value); // bấm một tường rồi Select Similar, QSELECT: AutoCAD thôi kể chỗ bấm; nhóm: đang chỉ cả nhóm
                    }
                }

                Note(log, e.AddedObjects, e.Selection, grouped);
                if (!erasing || (e.Flags & SelectionFlags.PickfirstSet) != 0)
                {
                    return;
                }

                if (e.AddedObjects.Count == 0)
                {
                    PressedAgain(log, e.Selection.GetObjectIds().Select(id => id.Handle.Value), _lastPoint); // "1 found (1 duplicate)": tường khác trên nét đã chọn
                }

                Presses.Clear();
            }
            catch (System.Exception)
            {
                // Không đọc được vùng chọn: lệnh xóa sau đó xóa cả vùng như AutoCAD.
            }
        }

        /// <summary>Ghi chỗ bấm / khung quét của những nét chưa biết (chỉ nét và hatch — tường không phải thứ khác). <paramref name="all"/> = cả vùng chọn tới lúc này.</summary>
        private static void Note(WallPickLog log, SelectionSet objects, SelectionSet all, ICollection<ObjectId> grouped)
        {
            var windows = new List<(List<Vector2> Corners, bool Crossing, List<long> Targets)>();
            foreach (SelectedObject selected in objects)
            {
                if (selected is null || !IsLine(selected.ObjectId) || grouped.Contains(selected.ObjectId) || log.Knows(selected.ObjectId.Handle.Value))
                {
                    continue;
                }

                long handle = selected.ObjectId.Handle.Value;
                switch (selected)
                {
                    case PickPointSelectedObject pick:
                        log.Click(handle, pick.PickPoint.PointOnLine.ToVector2());
                        break;
                    case CrossingOrWindowSelectedObject window:
                        List<Vector2> corners = window.GetPickPoints().Select(p => p.PointOnLine.ToVector2()).ToList();
                        bool crossing = window.SelectionMethod == SelectionMethod.Crossing;
                        int same = windows.FindIndex(w => w.Crossing == crossing && w.Corners.SequenceEqual(corners));
                        if (same < 0)
                        {
                            windows.Add((corners, crossing, new List<long> { handle }));
                        }
                        else
                        {
                            windows[same].Targets.Add(handle);
                        }

                        break;
                    case FenceSelectedObject fence:
                        foreach (PickPointDescriptor cut in fence.GetIntersectionPoints())
                        {
                            log.Click(handle, cut.PointOnLine.ToVector2());
                        }

                        break;
                }
            }

            if (windows.Count == 0)
            {
                return;
            }

            // Khung cũng quét qua những nét đã chọn từ trước (AutoCAD không báo lại): tường nào của chúng bị khung chạm thì cũng là tường người dùng chỉ.
            List<long> lines = objects.Cast<SelectedObject>().Concat(all?.Cast<SelectedObject>() ?? Enumerable.Empty<SelectedObject>()).Where(s => s != null && IsLine(s.ObjectId))
                .Select(s => s.ObjectId.Handle.Value).Distinct().ToList();
            foreach ((List<Vector2> corners, bool crossing, List<long> targets) in windows)
            {
                log.Window(targets, corners, crossing, Slack(), lines.Except(targets));
            }
        }

        /// <summary>
        /// Mọi món của những nhóm (GROUP) đang được chọn cả nhóm. AutoCAD kể chỗ bấm cho món vừa bấm, các món đi theo thì không có (<see cref="SelectionMethod.Unavailable"/>): người dùng
        /// đang chỉ cả nhóm, không phải một tường.
        /// </summary>
        private static HashSet<ObjectId> Grouped(SelectionSet objects)
        {
            var members = new HashSet<ObjectId>();
            List<ObjectId> along = objects.Cast<SelectedObject>().Where(s => s?.SelectionMethod == SelectionMethod.Unavailable).Select(s => s.ObjectId).Where(i => !i.IsNull && !i.IsErased).ToList();
            if (along.Count == 0)
            {
                return members;
            }

            using (Transaction tr = along[0].Database.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in along)
                {
                    if (members.Contains(id))
                    {
                        continue;
                    }

                    using (ObjectIdCollection reactors = tr.GetObject(id, OpenMode.ForRead).GetPersistentReactorIds())
                    {
                        foreach (ObjectId reactor in reactors)
                        {
                            if (!reactor.IsNull && !reactor.IsErased && reactor.ObjectClass.IsDerivedFrom(GroupClass) && tr.GetObject(reactor, OpenMode.ForRead) is Group { Selectable: true } group)
                            {
                                members.UnionWith(group.GetAllEntityIds());
                            }
                        }
                    }
                }

                tr.Commit();
            }

            return members;
        }

        private static readonly RXClass GroupClass = RXObject.GetClass(typeof(Group));
        private static readonly RXClass CurveClass = RXObject.GetClass(typeof(Curve));
        private static readonly RXClass HatchClass = RXObject.GetClass(typeof(Hatch));

        /// <summary>Lệnh AutoCAD tự gom đối tượng: vùng chọn sau đó không còn là chỗ người dùng đã bấm.</summary>
        private static readonly string[] Gathering = { "SELECTSIMILAR", "QSELECT", "FILTER", "SELECT", "AI_SELALL" };

        private static bool IsLine(ObjectId id) => id.ObjectClass.IsDerivedFrom(CurveClass) || id.ObjectClass.IsDerivedFrom(HatchClass);

        /// <summary>Bấm cách nét chừng nào thì AutoCAD còn coi là trúng (ô vuông chọn PICKBOX), theo mm ở mức phóng hiện tại.</summary>
        internal static double Reach()
        {
            try
            {
                return (Convert.ToDouble(AcApp.GetSystemVariable("PICKBOX"), System.Globalization.CultureInfo.InvariantCulture) + 2) * WallAxisGlow.Pixel();
            }
            catch (System.Exception)
            {
                return 0;
            }
        }

        /// <summary>AutoCAD bắt cả nét nằm ngoài khung quét chừng một điểm ảnh.</summary>
        internal static double Slack() => WallAxisGlow.Pixel() * 1.5;

        /// <summary>Chỗ bấm chuột từ lần chọn được gần nhất: một = bấm vào một thứ (hoặc giữ chuột kéo khung), hai = hai góc khung.</summary>
        private static readonly List<Vector2> Presses = new List<Vector2>();

        /// <summary>Đường con trỏ đi trong lúc GIỮ chuột trái: khoanh vùng tự do (lasso), kéo khung.</summary>
        private static readonly List<Vector2> Trail = new List<Vector2>();
        private static bool _down;

        /// <summary>Lần nhả chuột vừa rồi ở xa chỗ nhấn: khung đã xong ngay lúc nhả.</summary>
        private static bool _dragged;

        private bool _queued;
        private Point3d? _released;

        /// <summary>
        /// Bấm / quét lên những nét ĐÃ chọn: AutoCAD không báo gì thêm (lúc không có lệnh thì im hẳn). Một chỗ bấm (nhả chuột ngay đó) → tường dưới con trỏ; giữ chuột kéo hoặc bấm hai
        /// chỗ → vùng quét.
        /// </summary>
        private void PressedAgain(WallPickLog log, IEnumerable<long> selected, Point3d? released)
        {
            if (Presses.Count == 1 && released is Point3d cursor && cursor.ToVector2().DistanceTo(Presses[0]) <= Reach())
            {
                log.Again(Presses[0], Reach(), Replaces());
            }
            else if (Swept(released, out List<Vector2> area, out bool crossing))
            {
                log.Window(Array.Empty<long>(), area, crossing, Slack(), selected);
            }
        }

        /// <summary>Lần chọn vừa rồi là quét (hai lần bấm, hoặc giữ chuột kéo) → vùng đã quét; bấm vào một thứ → false.</summary>
        internal static bool Swept(Point3d? released, out List<Vector2> area, out bool crossing)
        {
            crossing = false;
            area = Presses.Count == 2 ? Corners(Presses[0], Presses[1], out crossing)
                : Presses.Count == 1 && _dragged && released is Point3d end ? Dragged(Presses[0], end.ToVector2(), out crossing) : new List<Vector2>();
            return area.Count >= 3;
        }

        /// <summary>Đã hiểu xong lần chọn vừa rồi: lần bấm sau tính lại từ đầu.</summary>
        internal static void Settled() => Presses.Clear();

        /// <summary>Giữ chuột kéo rồi nhả: vùng khoanh tự do (PICKAUTO có 4: khoanh ngược chiều kim đồng hồ = chạm là lấy), không thì khung chữ nhật.</summary>
        private static List<Vector2> Dragged(Vector2 pressed, Vector2 released, out bool crossing)
        {
            if ((Setting("PICKAUTO", 5) & 4) == 0)
            {
                return Corners(pressed, released, out crossing);
            }

            List<Vector2> area = Polyline2.RemoveDuplicates(new[] { pressed }.Concat(Trail).Concat(new[] { released }).ToList(), true).ToList();
            crossing = Polyline2.SignedArea(area) > 0;
            return area;
        }

        /// <summary>PICKADD 0: bấm thứ mới thì bỏ thứ cũ.</summary>
        private static bool Replaces() => Setting("PICKADD", 2) == 0;

        private static int Setting(string name, int usual)
        {
            try
            {
                return Convert.ToInt32(AcApp.GetSystemVariable(name), System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (System.Exception)
            {
                return usual;
            }
        }

        /// <summary>Khung quét thẳng theo MÀN HÌNH (khung nhìn xoay thì khung xoay theo); kéo từ phải sang trái = chạm là lấy.</summary>
        private static List<Vector2> Corners(Vector2 first, Vector2 second, out bool crossing)
        {
            double twist = 0;
            try
            {
                twist = Convert.ToDouble(AcApp.GetSystemVariable("VIEWTWIST"), System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (System.Exception)
            {
                // Không đọc được: coi như khung nhìn không xoay.
            }

            var across = new Vector2(Math.Cos(-twist), Math.Sin(-twist));
            Vector2 diagonal = second - first;
            double run = diagonal.Dot(across);
            crossing = run < 0;
            Vector2 side = across * run;
            return new List<Vector2> { first, first + side, second, second - side };
        }

        private void OnPreTranslateMessage(object sender, PreTranslateMessageEventArgs e)
        {
            int message = e.Message.message;
            if (message != WmLButtonDown && message != WmLButtonUp)
            {
                return;
            }

            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null || e.Handled || !_attached.Contains(doc) || !ScreenPoints.InDrawing(doc, e.Message.hwnd))
                {
                    return;
                }

                bool idle = string.IsNullOrEmpty(doc.CommandInProgress);
                _down = message == WmLButtonDown;
                if (_down)
                {
                    if (Presses.Count == 2 || _dragged || (idle && doc.Editor.IsQuiescent))
                    {
                        Presses.Clear(); // không phải góc thứ hai của khung; khung trước xong rồi (không trúng gì thì AutoCAD không báo)
                    }

                    _dragged = false;
                    Trail.Clear();
                    if (_lastPoint is Point3d at)
                    {
                        Presses.Add(at.ToVector2());
                    }

                    return;
                }

                _dragged = Presses.Count > 0 && _lastPoint is Point3d up && up.ToVector2().DistanceTo(Presses[Presses.Count - 1]) > Reach();
                if (idle && !_queued && !LogOf(doc).IsEmpty && Presses.Count > 0 && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None)
                {
                    _queued = true;
                    _released = _lastPoint;
                    AcApp.Idle += OnIdleAfterPress;
                }
            }
            catch (System.Exception)
            {
                // Không biết bấm ở đâu: vùng chọn vẫn như AutoCAD báo.
            }
        }

        /// <summary>Vừa bấm / quét lúc không có lệnh mà vùng chọn không đổi → người dùng chỉ thêm tường trên những nét đang chọn.</summary>
        private void OnIdleAfterPress(object sender, EventArgs e)
        {
            AcApp.Idle -= OnIdleAfterPress;
            _queued = false;
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress) || !(_shown is { } shown) || !ReferenceEquals(shown.Doc, doc) || TPArch.UI.QuickPanel.DimInputBox.IsOpen)
                {
                    return;
                }

                PromptSelectionResult now = doc.Editor.SelectImplied();
                if (now.Status != PromptStatus.OK || !shown.Selected.SetEquals(now.Value.GetObjectIds().Select(id => id.Handle.Value)))
                {
                    return; // chọn thêm / bớt thứ khác: Evaluate lo
                }

                // Thử trước trên các tường đã đọc: bấm chỗ trống thì thôi, khỏi đọc lại bản vẽ.
                if (_dragged && Presses.Count == 1 && WallPicks.Nearest(shown.Around, Presses[0], Reach()) != null)
                {
                    return; // nhấn ngay trên nét đang chọn rồi kéo: dời hình, không phải khoanh vùng
                }

                var probe = new WallPickLog();
                PressedAgain(probe, shown.Selected, _released);
                List<Wall> more = probe.Walls(shown.Selected.ToDictionary(h => h, h => (IReadOnlyList<Wall>)shown.Around));
                if (more.Count > 0 && (Replaces() || more.Any(w => !shown.Picked.Contains(w.Id))))
                {
                    PressedAgain(LogOf(doc), shown.Selected, _released);
                    Evaluate(doc);
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Lỗi khi chọn thêm tường.", ex);
            }
        }

        /// <summary>Lần xem vùng chọn gần nhất: những gì đang chọn, mọi tường của các nét đó, tường nào đang được chỉ.</summary>
        private (Document Doc, HashSet<long> Selected, List<Wall> Around, HashSet<string> Picked)? _shown;

        /// <summary>Số tường đang chỉ ở lần xem gần nhất (chip "Chỉ chọn" trên bảng nhỏ ghi số này, không phải số nét).</summary>
        private (Document Doc, int Walls)? _counted;

        /// <summary>Đang chỉ mấy tường ở <paramref name="doc"/>; 0 = không rõ.</summary>
        public int CountOf(Document doc) => _counted is { } last && ReferenceEquals(last.Doc, doc) ? last.Walls : 0;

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
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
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
                AcApp.PreTranslateMessage -= OnPreTranslateMessage;
                AcApp.Idle -= OnIdleAfterPress;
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
            Logs.Clear();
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
                Logs.Remove(e.Document);
                if (_shown is { } shown && ReferenceEquals(shown.Doc, e.Document))
                {
                    _shown = null;
                }

                if (_counted is { } counted && ReferenceEquals(counted.Doc, e.Document))
                {
                    _counted = null;
                }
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

            Presses.Clear();
            if (sender is Document current && Logs.TryGetValue(current, out WallPickLog? log))
            {
                if (string.Equals(e.GlobalCommandName, TPArch.Core.Abstractions.TpaCommandNames.SelectOnly, StringComparison.OrdinalIgnoreCase))
                {
                    log.Hold();
                }
                else if (Gathering.Any(c => string.Equals(e.GlobalCommandName, c, StringComparison.OrdinalIgnoreCase)))
                {
                    log.Release();
                }
            }

            if (sender is Document doc && IsErase(e.GlobalCommandName)
                && _regionPick is (Database picked, HashSet<long> regions, long wall, bool hatch) && picked.UnmanagedObject == doc.Database.UnmanagedObject
                && !(hatch && IsCut(e.GlobalCommandName))) // Ctrl+X riêng cái hatch: tường ở lại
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
                    _eraseSelection = (doc.Database, new WallEraseSelection(LogOf(doc).Copy(), IsCut(e.GlobalCommandName)));
                    LogOf(doc).Clear();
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

            try
            {
                List<(long Handle, Wall Wall)> walls = SelectedWalls(doc, out string? pickedOpening, out ObjectId regionPick);
                _counted = (doc, walls.Count);
                _regionPick = regionPick.IsNull || walls.Count != 1 ? ((Database, HashSet<long>, long, bool)?)null
                    : (doc.Database, new HashSet<long> { regionPick.Handle.Value }, walls[0].Handle, regionPick.ObjectClass.IsDerivedFrom(HatchClass));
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
                if (_down && Trail.Count < MaxDrag)
                {
                    Trail.Add(e.Context.RawPoint.ToVector2());
                }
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

        /// <summary>
        /// Tường đang chọn. Chọn MỘT block cửa (không kèm tường nào) → tường chứa cửa đó + <paramref name="openingId"/>; chọn lẫn tường và cửa → chỉ lấy tường. Bấm / quét lên nét của
        /// vùng gộp (ADR-0021) → đúng những tường được bấm, khung chạm tới, theo thứ tự bấm (<see cref="WallPickLog"/>); chọn bằng cách khác (Ctrl + A, QSELECT, LISP) → mọi tường của
        /// nét. Handle = nét tim. Đúng MỘT đối tượng vùng và MỘT tường → <paramref name="regionPick"/> = nét đó (Delete lúc này xóa tường đó); riêng hatch thì phải do bấm, quét mà có.
        /// </summary>
        private List<(long Handle, Wall Wall)> SelectedWalls(Document doc, out string? openingId, out ObjectId regionPick)
        {
            openingId = null;
            regionPick = ObjectId.Null;
            _shown = null;
            var result = new List<(long, Wall)>();
            PromptSelectionResult selection = doc.Editor.SelectImplied(); // AutoCAD kể lại chỗ bấm từng nét → OnSelectionAdded ghi vào sổ
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0)
            {
                if (string.IsNullOrEmpty(doc.CommandInProgress))
                {
                    LogOf(doc).Clear(); // đã bỏ chọn
                }

                return result;
            }

            if (selection.Value.Count > MaxObjects)
            {
                return result;
            }

            var doors = new List<(WallItem Item, string OpeningId)>();
            ObjectId[] ids = selection.Value.GetObjectIds();
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                List<WallItem> walls = Read(tr, LogOf(doc), ids, new List<string>(), doors, out List<Wall> around);
                result.AddRange(walls.Select(w => (w.Id.Handle.Value, w.Wall)));
                if (around.Count > 0)
                {
                    _shown = (doc, new HashSet<long>(ids.Select(id => id.Handle.Value)), around, new HashSet<string>(walls.Select(w => w.Wall.Id), StringComparer.Ordinal));
                    if (ids.Length == 1 && walls.Count == 1 && (!ids[0].ObjectClass.IsDerivedFrom(HatchClass) || LogOf(doc).Knows(ids[0].Handle.Value)))
                    {
                        regionPick = ids[0];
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

        /// <summary>Tường trong vùng chọn sẵn của lệnh vừa bắt đầu (cửa → tường chứa nó), cùng cách hiểu với lúc bấm chọn.</summary>
        public static List<WallItem> Selected(Document doc, Transaction tr, List<string> warnings)
        {
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null)
            {
                return new List<WallItem>();
            }

            var doors = new List<(WallItem Item, string OpeningId)>();
            List<WallItem> walls = Read(tr, LogOf(doc), selection.Value.GetObjectIds(), warnings, doors, out _);
            walls.AddRange(doors.Select(d => d.Item).Where(d => walls.All(w => w.Id != d.Id)).GroupBy(d => d.Id).Select(g => g.First()));
            return walls;
        }

        /// <param name="around">Mọi tường của các nét vùng đang chọn (để biết lần bấm sau trúng tường nào).</param>
        private static List<WallItem> Read(Transaction tr, WallPickLog log, IEnumerable<ObjectId> ids, List<string> warnings, List<(WallItem Item, string OpeningId)> doors, out List<Wall> around)
        {
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            var result = new List<WallItem>();
            var seen = new HashSet<ObjectId>();
            var reader = new RegionWallReader(tr, warnings);
            var targets = new Dictionary<long, IReadOnlyList<Wall>>();
            var items = new Dictionary<string, WallItem>(StringComparer.Ordinal);
            foreach (ObjectId id in ids)
            {
                bool reference = id.ObjectClass.IsDerivedFrom(referenceClass);
                if (!reference && !IsLine(id))
                {
                    continue;
                }

                if (WallSelection.TryRead(tr, id, warnings) is WallItem item)
                {
                    if (seen.Add(item.Id))
                    {
                        result.Add(item);
                    }
                }
                else if (reference)
                {
                    if (WallSelection.TryReadOpening(tr, id, warnings) is { } door)
                    {
                        doors.Add(door);
                    }
                }
                else if (reader.Of(id) is { Count: > 0 } walls && (!reader.IsFinish(id) || log.Clicked(id.Handle.Value))) // quét trúng mỗi nét trát: đang chỉ nét trát, không phải tường
                {
                    targets[id.Handle.Value] = walls.Select(w => w.Wall).ToList();
                    foreach (WallItem wall in walls)
                    {
                        items[wall.Wall.Id] = wall;
                    }
                }
            }

            log.Keep(new HashSet<long>(ids.Select(id => id.Handle.Value)));
            foreach (Wall wall in log.Walls(targets).Concat(targets.Where(t => !log.Knows(t.Key)).SelectMany(t => t.Value)))
            {
                if (seen.Add(items[wall.Id].Id))
                {
                    result.Add(items[wall.Id]);
                }
            }

            around = items.Values.Select(w => w.Wall).ToList();
            return result;
        }
    }
}
