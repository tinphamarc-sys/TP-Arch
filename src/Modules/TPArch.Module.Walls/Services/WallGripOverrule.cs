using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Grip kiểu Revit cho tường (R2e, spec docs/specs/walls/wall-grips.md): mỗi đỉnh đường vẽ (đầu / góc tường) và tâm mỗi cửa có một
    /// grip. Kéo grip → hình xem trước hai mép tường; thả → lệnh TPA_WALL_GRIPAPPLY sửa dữ liệu tường + vẽ lại + tự trim (một bước UNDO).
    /// Overrule KHÔNG tự sửa BlockReference (block ẩn danh dùng chung với bản sao lúc rê) — chỉ ghi lại thay đổi chờ lệnh. Cửa kéo xa khỏi tường → rời tường: sang tường khác /
    /// đứng riêng (Core <see cref="DoorGripDrag"/>).
    /// Không phải tường → để AutoCAD xử lý như thường.
    /// </summary>
    internal sealed class WallGripOverrule : GripOverrule
    {
        private const short PreviewColor = TransientPreview.TentativeColor; // nét tạm: cam, khác nét thật

        private static readonly Dictionary<string, PendingGrip> Pending = new Dictionary<string, PendingGrip>(StringComparer.Ordinal);
        private static readonly TransientPreview Preview = new TransientPreview();

        /// <summary>Các tường khác của tường chứa cửa đang kéo (theo handle tường) — đọc khi cửa rời tường, bỏ khi xong lần kéo.</summary>
        private static readonly Dictionary<long, List<Wall>> Neighbours = new Dictionary<long, List<Wall>>();

        /// <summary>Thiết lập cho hình tạm của cửa đang kéo — đọc một lần cho cả lần kéo.</summary>
        private static ProjectSettings? _dragSettings;

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _registered;

        /// <summary>Lần kéo grip vừa xong (lệnh TPA_WALL_GRIPAPPLY lấy ra và xóa).</summary>
        public static List<PendingGrip> TakePending()
        {
            List<PendingGrip> list = Pending.Values.ToList();
            Pending.Clear();
            return list;
        }

        public void Register()
        {
            if (_registered)
            {
                return;
            }

            AddOverrule(RXObject.GetClass(typeof(BlockReference)), this, false);
            AddOverrule(RXObject.GetClass(typeof(Polyline)), this, false); // tường nét rời: grip tool trên nét tim (ADR-0021)
            Overruling = true;
            _registered = true;
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += OnDocumentCreated;
            documents.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
        }

        public void Unregister()
        {
            if (!_registered)
            {
                return;
            }

            _registered = false;
            try
            {
                RemoveOverrule(RXObject.GetClass(typeof(BlockReference)), this);
                RemoveOverrule(RXObject.GetClass(typeof(Polyline)), this);
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir, GetGripPointsFlags bitFlags)
        {
            Wall? wall = ReadWall(entity);
            if (wall is null)
            {
                // Block cửa riêng (ADR-0011 I3): một grip ở tâm cửa, kéo = trượt dọc tường (áp vào tường chứa cửa như grip cửa của tường).
                (long Handle, Wall Wall, string OpeningId)? door = ReadDoor(entity);
                WallOpening? opening = door?.Wall.Openings.FirstOrDefault(o => o.Id == door.Value.OpeningId);
                Vector2? doorCenter = door.HasValue && opening != null
                    ? WallGripRules.PointAtStation(WallGripRules.FrameOf(door.Value.Wall), opening.Station, door.Value.Wall.CenterOffset)
                    : null;
                if (!door.HasValue || opening is null || !doorCenter.HasValue)
                {
                    base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags);
                    return;
                }

                grips.Add(new WallGrip(door.Value.Handle, door.Value.Wall, -1, opening.Id, doorCenter.Value.ToPoint3d()) { OriginStation = opening.Station, Database = entity.Database });
                return;
            }

            long handle = entity.ObjectId.IsNull ? 0 : entity.Handle.Value;
            int last = wall.Closed && wall.Path.Count > 1 && SameXY(wall.Path[0], wall.Path[wall.Path.Count - 1]) ? wall.Path.Count - 1 : wall.Path.Count;
            for (int i = 0; i < last; i++)
            {
                grips.Add(new WallGrip(handle, wall, i, null, new Point3d(wall.Path[i].X, wall.Path[i].Y, 0)));
            }

            // G5b: grip giữa mỗi đoạn cong — kéo = đổi độ cong (hai đầu đứng yên).
            foreach ((int segment, Vector2 point) in WallGripRules.ArcMids(wall))
            {
                grips.Add(new WallGrip(handle, wall, ArcGrip(segment), null, point.ToPoint3d()));
            }

            WallPathFrame frame = WallGripRules.FrameOf(wall);
            foreach (WallOpening opening in wall.Openings)
            {
                Vector2? center = WallGripRules.PointAtStation(frame, opening.Station, wall.CenterOffset);
                if (center.HasValue)
                {
                    grips.Add(new WallGrip(handle, wall, -1, opening.Id, center.Value.ToPoint3d()) { OriginStation = opening.Station, Database = entity.Database });
                }
            }

            // R2f: tường thẳng → grip DỜI đúng giữa tim (28/10; có cửa giữa thì lùi ra ngoài mép cửa — Core WallGripRules.MoveGripPoint).
            if (WallGripRules.MoveGripPoint(wall) is Vector2 mid)
            {
                grips.Add(new WallGrip(handle, wall, MoveGrip, null, mid.ToPoint3d())
                {
                    Others = ReadOthers(entity.Database, handle),
                    TextHeight = TempDimDisplay.DefaultTextHeight(wall.LevelId), // tỷ lệ tầng của tường (B6c2)
                });
            }
        }

        /// <summary>Chỉ số "đỉnh" của grip dời cả tường.</summary>
        public const int MoveGrip = -2;

        /// <summary>Grip giữa đoạn cong (G5b): chỉ số "đỉnh" = <see cref="ArcGripBase"/> − đoạn.</summary>
        public const int ArcGripBase = -1000;

        public static int ArcGrip(int segment) => ArcGripBase - segment;

        public static bool IsArcGrip(int vertexIndex) => vertexIndex <= ArcGripBase;

        /// <summary>Các tường khác trong không gian hiện tại (để vẽ dim tạm khi kéo; cửa kéo sang tường khác).</summary>
        private static List<Wall> ReadOthers(Database db, long handle)
        {
            try
            {
                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var warnings = new List<string>();
                    List<Wall> result = WallCandidate.Collect(tr, db, warnings)
                        .Where(c => c.Id.Handle.Value != handle).Select(c => c.Wall).ToList();
                    tr.Commit();
                    return result;
                }
            }
            catch (System.Exception)
            {
                return new List<Wall>();
            }
        }

        public override void MoveGripPointsAt(Entity entity, GripDataCollection grips, Vector3d offset, MoveGripPointsFlags bitFlags)
        {
            List<WallGrip> ours = grips.OfType<WallGrip>().ToList();
            if (ours.Count == 0)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags);
                return;
            }

            double step = WallsRuntime.SnapStep;
            foreach (WallGrip grip in ours.Where(g => g.Handle != 0))
            {
                Point3d to = grip.Origin + offset;
                var target = new Vector2(to.X, to.Y);
                Vector2 delta = Vector2.Zero;
                if (DragAway(grip, target) is DoorDrop drop)
                {
                    Pending[grip.Key] = new PendingGrip(grip.Handle, grip.VertexIndex, grip.OpeningId, target) { Drop = drop };
                    continue;
                }

                if (grip.VertexIndex == MoveGrip && TempDimRules.TryAxis(grip.Wall, out Segment2 axis))
                {
                    // Dời vuông góc tường, làm tròn theo bước nhảy.
                    Vector2 normal = axis.LeftNormal;
                    double d = TempDimRules.Snap(new Vector2(offset.X, offset.Y).Dot(normal), step);
                    delta = normal * d;
                    target = new Vector2(grip.Origin.X, grip.Origin.Y) + delta;
                }
                else if (grip.OpeningId != null)
                {
                    // Cửa trượt dọc tường từng bước nhảy (khoảng cách tới nách giữ số tròn).
                    WallPathFrame frame = WallGripRules.FrameOf(grip.Wall);
                    double station = frame.Project(target, out _);
                    double snapped = grip.OriginStation + TempDimRules.Snap(station - grip.OriginStation, step);
                    target = WallGripRules.PointAtStation(frame, snapped) ?? target;
                }

                Pending[grip.Key] = new PendingGrip(grip.Handle, grip.VertexIndex, grip.OpeningId, target) { Delta = delta };
            }

            DrawPreview(ours);
        }

        /// <summary>Tay nắm cửa kéo xa khỏi tường (Core <see cref="DoorGripDrag.SlideReach"/>) → chỗ cửa sẽ nằm khi thả; còn gần (hay không phải tay nắm cửa) → null = trượt dọc tường.</summary>
        private static DoorDrop? DragAway(WallGrip grip, Vector2 cursor)
        {
            WallOpening? opening = grip.OpeningId is null ? null : grip.Wall.Openings.FirstOrDefault(o => o.Id == grip.OpeningId);
            if (opening is null || grip.Database is null)
            {
                return null;
            }

            double pick = Commands.WallCommands.PickTolerance();
            if (DoorGripDrag.Distance(grip.Wall, cursor) <= DoorGripDrag.SlideReach(grip.Wall.Thickness, opening.Width, pick))
            {
                return null;
            }

            if (!Neighbours.TryGetValue(grip.Handle, out List<Wall>? others))
            {
                Neighbours[grip.Handle] = others = ReadOthers(grip.Database, grip.Handle); // một lần cho cả lần kéo, chỉ khi thật sự kéo ra xa
            }

            string level = grip.Wall.LevelId ?? string.Empty;
            return DoorGripDrag.Drop(grip.Wall, opening.Id, others.Where(w => (w.LevelId ?? string.Empty) == level), cursor, pick,
                OpeningSnapOptions.ForDoor(opening.Width, WallsRuntime.SnapStep, WallsRuntime.DoorCenterSnap, WallsRuntime.DoorNachOffset));
        }

        private static void DrawPreview(List<WallGrip> grips)
        {
            Preview.Clear();
            foreach (IGrouping<long, WallGrip> group in grips.GroupBy(g => g.Handle))
            {
                Wall wall = WallStorage.Clone(group.First().Wall);
                List<PendingGrip> moves = Pending.Values.Where(p => p.Handle == group.Key).ToList();
                foreach (PendingGrip move in moves)
                {
                    move.ApplyTo(wall);
                }

                WallGripRules.CloseLoop(wall, WallsRuntime.AutoJoin ? wall.Thickness : 0);
                try
                {
                    List<PendingGrip> doors = moves.Where(m => m.OpeningId != null).ToList();
                    WallShape shape = WallGeometry.Compute(wall, doors.Count > 0 ? SymbolOf : (Func<string, string>?)null);
                    foreach (PendingGrip move in doors)
                    {
                        WallShape host = move.Drop is null ? shape : WallGeometry.Compute(move.Drop.Host, SymbolOf);
                        DrawSymbol(host.Symbols.FirstOrDefault(s => s.OpeningId == (move.Drop?.Opening.Id ?? move.OpeningId)));
                    }

                    Preview.Add(EntityFactory.CreatePolyline(shape.LeftEdge, shape.Closed), PreviewColor);
                    Preview.Add(EntityFactory.CreatePolyline(shape.RightEdge, shape.Closed), PreviewColor);
                    WallGrip? mover = group.FirstOrDefault(g => g.VertexIndex == MoveGrip && g.Others != null);
                    if (mover != null)
                    {
                        TempDimDisplay.Draw(Preview, TempDimRules.WallDims(wall, mover.Others!, mover.TextHeight), mover.TextHeight);
                    }
                    WallPathFrame frame = WallGripRules.FrameOf(wall);
                    foreach (WallOpening opening in wall.Openings)
                    {
                        Vector2? a = WallGripRules.PointAtStation(frame, opening.Start, wall.LeftFaceOffset);
                        Vector2? b = WallGripRules.PointAtStation(frame, opening.End, wall.LeftFaceOffset - wall.Thickness);
                        if (a.HasValue && b.HasValue)
                        {
                            Preview.Add(new Line(a.Value.ToPoint3d(), b.Value.ToPoint3d()), PreviewColor);
                        }
                    }
                }
                catch (ArgumentException)
                {
                    // Hình học chưa hợp lệ (vd. hai đỉnh trùng): chỉ không có hình xem trước.
                }
            }
        }

        private static string SymbolOf(string doorTypeId) => WallsRuntime.SymbolOf(_dragSettings ??= WallsRuntime.Settings.GetCurrent(), doorTypeId);

        /// <summary>Cửa đang kéo hiện đủ cánh + cung ở chỗ sẽ nằm.</summary>
        private static void DrawSymbol(OpeningSymbol? symbol)
        {
            if (symbol is null)
            {
                return;
            }

            foreach (Segment2 line in symbol.Lines)
            {
                Preview.Add(new Line(line.Start.ToPoint3d(), line.End.ToPoint3d()), PreviewColor);
            }

            foreach (ArcData arc in symbol.Arcs)
            {
                Preview.Add(new Arc(arc.Center.ToPoint3d(), arc.Radius, arc.StartAngle, arc.EndAngle), PreviewColor);
            }
        }

        private static Wall? ReadWall(Entity entity)
        {
            // Block tường cũ (I4) hoặc nét tim tường nét rời (ADR-0021); vùng gộp / polyline thường → grip gốc của AutoCAD.
            if (!(entity is BlockReference || entity is Polyline) || entity.ExtensionDictionary.IsNull || entity.Database is null)
            {
                return null;
            }

            try
            {
                using (Transaction tr = entity.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    bool ok = WallReader.TryRead(tr, entity, out Wall wall);
                    tr.Commit();
                    return ok ? wall : null;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Block cửa → (handle tường, tường, mã cửa); null nếu không phải block cửa / đang là bản rê tạm / là BLOCK ĐỘNG (I8a: giữ grip động của
        /// AutoCAD — kéo rộng / lật như đối tác, bộ đồng bộ đọc lại tham số).
        /// </summary>
        private static (long Handle, Wall Wall, string OpeningId)? ReadDoor(Entity entity)
        {
            if (!(entity is BlockReference reference) || reference.ExtensionDictionary.IsNull || entity.Database is null || entity.ObjectId.IsNull
                || reference.IsDynamicBlock)
            {
                return null;
            }

            try
            {
                using (Transaction tr = entity.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    (WallItem Item, string OpeningId)? hit = WallSelection.TryReadOpening(tr, entity.ObjectId, new List<string>());
                    tr.Commit();
                    return hit.HasValue ? (hit.Value.Item.Id.Handle.Value, hit.Value.Item.Wall, hit.Value.OpeningId) : ((long, Wall, string)?)null;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static bool SameXY(WallVertex a, WallVertex b) => Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6;

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandCancelled;
                doc.CommandFailed += OnCommandCancelled;
            }
        }

        private void Detach(Document doc)
        {
            if (_attached.Remove(doc))
            {
                doc.CommandEnded -= OnCommandEnded;
                doc.CommandCancelled -= OnCommandCancelled;
                doc.CommandFailed -= OnCommandCancelled;
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Detach(e.Document);
            }
        }

        private static bool IsGripCommand(CommandEventArgs e) =>
            (e.GlobalCommandName ?? string.Empty).StartsWith("GRIP_", StringComparison.OrdinalIgnoreCase);

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (!IsGripCommand(e))
            {
                return;
            }

            EndDrag();
            if (Pending.Count > 0 && sender is Document doc)
            {
                // Lệnh grip của AutoCAD xong → áp thay đổi bằng lệnh của TP-Arch (một bước UNDO, vẽ lại + trim).
                EditSync.SendFollowUp(doc, WallCommandNames.GripApply);
            }
        }

        private static void EndDrag()
        {
            Preview.Clear();
            Neighbours.Clear();
            _dragSettings = null;
        }

        private void OnCommandCancelled(object sender, CommandEventArgs e)
        {
            if (IsGripCommand(e))
            {
                EndDrag();
                Pending.Clear();
            }
        }

        /// <summary>Grip của tường: đỉnh đường vẽ (<see cref="VertexIndex"/> ≥ 0) hoặc tâm cửa (<see cref="OpeningId"/>).</summary>
        private sealed class WallGrip : GripData
        {
            public WallGrip(long handle, Wall wall, int vertexIndex, string? openingId, Point3d point)
            {
                Handle = handle;
                Wall = wall;
                VertexIndex = vertexIndex;
                OpeningId = openingId;
                Origin = point;
                GripPoint = point;
            }

            public long Handle { get; }

            public Wall Wall { get; }

            public int VertexIndex { get; }

            public string? OpeningId { get; }

            public Point3d Origin { get; }

            /// <summary>Grip cửa: station lúc bắt đầu kéo (để trượt theo bước nhảy).</summary>
            public double OriginStation { get; set; }

            /// <summary>Grip dời: các tường khác (vẽ dim tạm lúc kéo).</summary>
            public List<Wall>? Others { get; set; }

            /// <summary>Grip cửa: bản vẽ chứa tường (bản rê tạm của AutoCAD không cho biết).</summary>
            public Database? Database { get; set; }

            public double TextHeight { get; set; } = 250;

            public string Key => Handle + (OpeningId is null ? "|v" + VertexIndex : "|o" + OpeningId);
        }
    }

    /// <summary>Một grip vừa kéo: tường (handle) + đỉnh hoặc cửa + điểm mới (WCS).</summary>
    internal sealed class PendingGrip
    {
        public PendingGrip(long handle, int vertexIndex, string? openingId, Vector2 to)
        {
            Handle = handle;
            VertexIndex = vertexIndex;
            OpeningId = openingId;
            To = to;
        }

        public long Handle { get; }

        public int VertexIndex { get; }

        public string? OpeningId { get; }

        public Vector2 To { get; }

        /// <summary>Grip dời cả tường: vector dời (đã làm tròn theo bước).</summary>
        public Vector2 Delta { get; set; }

        public bool IsMove => VertexIndex == WallGripOverrule.MoveGrip;

        /// <summary>Cửa đã kéo ra khỏi tường: chỗ sẽ nằm khi thả. Null = trượt dọc tường.</summary>
        public DoorDrop? Drop { get; set; }

        /// <summary>Áp lên một tường (hình xem trước / tường không có tường nối). Dời cả tường trong lệnh dùng TempDimRules.MoveWall.</summary>
        public bool ApplyTo(Wall wall)
        {
            if (IsMove)
            {
                TempDimRules.Translate(wall, Delta);
                return true;
            }

            if (Drop != null)
            {
                return wall.Openings.RemoveAll(o => o.Id == OpeningId) > 0;
            }

            if (WallGripOverrule.IsArcGrip(VertexIndex))
            {
                return WallGripRules.MoveArcMid(wall, WallGripOverrule.ArcGripBase - VertexIndex, To);
            }

            return OpeningId is null
                ? WallGripRules.MoveVertex(wall, VertexIndex, To)
                : WallGripRules.MoveOpening(wall, OpeningId, To);
        }
    }
}
