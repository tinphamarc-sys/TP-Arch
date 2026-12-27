using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.ViewModels;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Grip trên lưới trục (G3, spec grid-v2 mục Giao diện 4): mỗi trục một grip THÂN (giữa trục — kéo = đổi khoảng tới trục trước, trục sau + thứ gắn
    /// vào dịch theo; làm tròn <see cref="Step"/> mm) và hai grip ĐẦU (kéo = độ dài tay). Nét bị cắt khúc / gãy khúc: thêm grip ngay ở chỗ cắt, chỗ gãy
    /// (<see cref="VertexGrip"/>, 25/12) — kéo là sửa thẳng nét đó. Giữ nguyên grip gốc của block (điểm chèn để dời lưới, chữ bóng tên). Kéo → hình xem trước cả lưới; thả → lệnh <c>TPA_GRID_GRIPAPPLY</c> (một bước UNDO, mọi lưới cập nhật). Overrule KHÔNG sửa block — chỉ ghi
    /// thay đổi chờ lệnh (như grip tường).
    /// </summary>
    internal sealed class GridGripOverrule : GripOverrule
    {
        /// <summary>Bước làm tròn khi kéo thân trục (mm).</summary>
        public const double Step = 10;

        private const short PreviewColor = 4; // cyan

        /// <summary>Số gạch tối đa của một đường gióng (mỗi gạch một hình tạm).</summary>
        private const int MaxGuideDashes = 100;

        private static readonly Dictionary<string, PendingAxisGrip> Pending = new Dictionary<string, PendingAxisGrip>(StringComparer.Ordinal);
        private static readonly TransientPreview Preview = new TransientPreview();

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _registered;

        /// <summary>Lần kéo grip vừa xong (lệnh TPA_GRID_GRIPAPPLY lấy ra và xóa).</summary>
        public static List<PendingAxisGrip> TakePending()
        {
            List<PendingAxisGrip> list = Pending.Values.ToList();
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
            AddOverrule(RXObject.GetClass(typeof(Polyline)), this, false); // nét trục = Polyline (27/11): grip tool thay grip đỉnh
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

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir,
            GetGripPointsFlags bitFlags)
        {
            // Nét trục Polyline (27/11) / block trục cũ (ADR-0012) → chỉ ba grip của trục đó (khóa theo neo lưới); không grip gốc (điểm chèn = nút 1-A chung của cả lưới, 27/11 — kéo nó không có nghĩa với một trục).
            if (ReadAxis(entity) is (long anchorHandle, PlacedGrid owner, string axisId)
                && owner.Layout(0, Tolerances()).Axes.FirstOrDefault(a => a.Id == axisId) is LaidOutAxis picked)
            {
                AddAxisGrips(grips, anchorHandle, owner, picked);
                AddVertexGrips(grips, entity, picked.Curve);
                return;
            }

            base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags); // điểm chèn + chữ bóng tên như cũ

            // Block nhóm Hệ trục đang đóng (ADR-0022) — người dùng 26/11: grip trục hiện ngay trên block, kéo là sửa thẳng trong block; grip điểm chèn (nút 1-A) vẫn để dời cả lưới.
            foreach ((long anchor, PlacedGrid inBlock, Matrix3d display) in ReadGroupGrids(entity))
            {
                foreach (LaidOutAxis axis in inBlock.Layout(0, Tolerances()).Axes)
                {
                    AddAxisGrips(grips, anchor, inBlock, axis, display);
                }
            }

            PlacedGrid? placed = ReadGrid(entity);
            if (placed is null || entity.ObjectId.IsNull)
            {
                return;
            }

            long handle = entity.Handle.Value;
            foreach (LaidOutAxis axis in placed.Layout(0, Tolerances()).Axes)
            {
                AddAxisGrips(grips, handle, placed, axis);
            }
        }

        /// <param name="display">Toạ độ của lưới → toạ độ hiện trên màn hình (lưới trong block nhóm: biến đổi của bản chèn gốc; còn lại: đơn vị).</param>
        private static void AddAxisGrips(GripDataCollection grips, long handle, PlacedGrid placed, LaidOutAxis axis, Matrix3d? display = null)
        {
            Matrix3d shown = display ?? Matrix3d.Identity;
            Curve2 body = axis.Core ?? axis.Curve;
            grips.Add(new AxisGrip(handle, placed, axis.Id, AxisGripKind.Body, body.PointAt(0.5).ToPoint3d(), shown));
            grips.Add(new AxisGrip(handle, placed, axis.Id, AxisGripKind.Start, axis.Curve.Start.ToPoint3d(), shown));
            grips.Add(new AxisGrip(handle, placed, axis.Id, AxisGripKind.End, axis.Curve.End.ToPoint3d(), shown));
        }

        /// <summary>Chỗ cắt / chỗ gãy của nét trục: grip của chính nét đó (<see cref="GridAxisPieces.Grips"/>).</summary>
        private static void AddVertexGrips(GripDataCollection grips, Entity entity, Curve2 axis)
        {
            if (entity is Polyline line && line.NumberOfVertices > 1)
            {
                List<BulgePoint> shape = GridAxisCarrier.Read(line, out bool closed);
                foreach (int index in GridAxisPieces.Grips(axis, shape, closed))
                {
                    grips.Add(new VertexGrip(shape, closed, index));
                }
            }
        }

        public override void MoveGripPointsAt(Entity entity, GripDataCollection grips, Vector3d offset, MoveGripPointsFlags bitFlags)
        {
            List<AxisGrip> ours = grips.OfType<AxisGrip>().ToList();
            List<VertexGrip> vertices = grips.OfType<VertexGrip>().ToList();
            if (ours.Count + vertices.Count == 0)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags); // Polyline / block thường: như AutoCAD, không chép lại danh sách grip
                return;
            }

            if (ours.Count + vertices.Count < grips.Count)
            {
                var others = new GripDataCollection();
                foreach (GripData grip in grips)
                {
                    if (!(grip is AxisGrip || grip is VertexGrip))
                    {
                        others.Add(grip);
                    }
                }

                base.MoveGripPointsAt(entity, others, offset, bitFlags); // grip gốc (điểm chèn…) chọn cùng lúc với grip trục vẫn dời như AutoCAD
            }

            if (vertices.Count > 0 && entity is Polyline line)
            {
                List<BulgePoint> shape = vertices[0].Shape; // hình lúc bắt đầu kéo: mỗi lần rê tính lại từ đầu
                foreach (VertexGrip grip in vertices.Where(g => g.Index < shape.Count))
                {
                    Point3d to = grip.GripPoint + offset;
                    shape = GridAxisPieces.Pull(shape, grip.Closed, grip.Index, new Vector2(to.X, to.Y));
                }

                GridAxisCarrier.Write(line, shape, vertices[0].Closed);
            }

            if (ours.Count == 0)
            {
                return;
            }

            foreach (AxisGrip grip in ours)
            {
                Point3d to = (grip.Shown + offset).TransformBy(grip.Display.Inverse()); // về toạ độ của lưới (block nhóm: toạ độ trong định nghĩa)
                Pending[grip.Key] = new PendingAxisGrip(grip.Handle, grip.AxisId, grip.Kind, new Vector2(to.X, to.Y));
            }

            DrawPreview(ours[0].Placed, ours[0].Handle, ours[0].Display);
        }

        /// <summary>
        /// Áp các grip đang chờ của MỘT lưới lên lưới của nó (lưới chung / lưới riêng, toạ độ lưới) — dùng cho xem trước và cho lệnh áp. Một grip lỗi → không đổi gì. Grip thân
        /// chỉ dời trục bị kéo (V4 câu 6, như Revit); "Cả dãy" trên mini panel (nhớ trên máy) → các trục sau dời theo.
        /// </summary>
        public static GridTableResult Apply(GridSystem shared, PlacedGrid placed, IEnumerable<PendingAxisGrip> moves, GridLayoutOptions options) =>
            GridAxisEdits.Chain(shared, moves.Select(move => (Func<GridSystem, GridTableResult>)(current =>
            {
                Vector2 local = placed.ToLocal(move.To);
                return move.Kind == AxisGripKind.Body
                    ? GridAxisEdits.MoveBody(current, move.AxisId, local, options, Step, TPArch.UI.State.ToolState.GetFlag(GridAxisQuickViewModel.ChainKey, false))
                    : GridEndAlignment.MoveEnd(current, move.AxisId, move.Kind == AxisGripKind.End, local, options); // đầu thẳng hàng còn khóa gióng chạy theo (26/11)
            })).ToList());

        private static void DrawPreview(PlacedGrid placed, long handle, Matrix3d display)
        {
            Preview.Clear();
            try
            {
                GridTolerances tol = Tolerances();
                var options = new GridLayoutOptions { Tolerances = tol };
                List<PendingAxisGrip> moves = Pending.Values.Where(p => p.Handle == handle).ToList();
                GridTableResult edited = Apply(placed.System, placed, moves, options);
                GridLayoutResult layout = placed.With(edited.System).Layout(0, tol);
                foreach (LaidOutAxis axis in layout.Axes)
                {
                    Curve2 c = axis.Curve;
                    Entity shape = c.IsArc ? new Arc(c.Center.ToPoint3d(), c.Radius, c.StartAngle, c.EndAngle) : (Entity)new Line(c.Start.ToPoint3d(), c.End.ToPoint3d());
                    shape.TransformBy(display);
                    Preview.Add(shape, PreviewColor);
                }

                // Đường gióng (nét đứt cam) qua các đầu thẳng hàng với đầu đang kéo — như Revit.
                foreach (PendingAxisGrip move in moves.Where(m => m.Kind != AxisGripKind.Body))
                {
                    if (GridEndAlignment.Guide(layout, move.AxisId, move.Kind == AxisGripKind.End) is Segment2 guide)
                    {
                        AddGuide(Preview, guide, display);
                    }
                }
            }
            catch (System.Exception)
            {
                // Hình học chưa hợp lệ lúc rê: chỉ không có hình xem trước.
            }
        }

        /// <summary>Đường gióng nét đứt ảo (màu hình tạm), dài thêm hai đầu một chút; gạch theo cỡ màn hình hiện tại (phóng to / nhỏ vẫn rõ nét đứt).</summary>
        internal static void AddGuide(TransientPreview preview, Segment2 guide, Matrix3d display)
        {
            Vector2 along = guide.End - guide.Start;
            double length = along.Length;
            if (length < TPArch.Core.Geometry.Tolerance.Length)
            {
                return;
            }

            double pixel = ViewPixel();
            Vector2 unit = along / length;
            Vector2 a = guide.Start - (unit * 12 * pixel), b = guide.End + (unit * 12 * pixel);
            double period = Math.Max(16 * pixel, (length + (24 * pixel)) / MaxGuideDashes); // phóng sát trên lưới dài: không quá ~100 gạch mỗi lần rê chuột
            foreach (Segment2 dash in Dashes.Split(new[] { a, b }, false, period * 0.625, period * 0.375))
            {
                var line = new Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d());
                line.TransformBy(display);
                preview.Add(line, TransientPreview.TentativeColor);
            }
        }

        /// <summary>Cỡ một điểm ảnh (đơn vị bản vẽ) của khung nhìn hiện tại.</summary>
        private static double ViewPixel()
        {
            try
            {
                if (AcApp.GetSystemVariable("VIEWSIZE") is double height && AcApp.GetSystemVariable("SCREENSIZE") is Point2d screen && screen.Y > 0)
                {
                    return height / screen.Y;
                }
            }
            catch (System.Exception)
            {
                // Không đọc được biến khung nhìn: dùng cỡ mặc định.
            }

            return 10;
        }

        private static GridTolerances Tolerances()
        {
            try
            {
                return (ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings()).Grid;
            }
            catch (System.Exception)
            {
                return new GridTolerances();
            }
        }

        /// <summary>Nét trục Polyline (27/11) / block trục cũ (ADR-0012) → (handle neo, chỗ đặt lưới của neo, mã trục); khác → null.</summary>
        private static (long Anchor, PlacedGrid Grid, string AxisId)? ReadAxis(Entity entity)
        {
            if (!(entity is BlockReference || GridAxisCarrier.Is(entity)) || entity.ExtensionDictionary.IsNull || entity.Database is null || entity.ObjectId.IsNull)
            {
                return null; // Polyline thường: chỉ đọc XData — không mở giao dịch
            }

            Entity reference = entity;

            try
            {
                using (Transaction tr = entity.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    (ObjectId Anchor, PlacedGrid Grid, string AxisId)? owner = GridAxisReader.TryRead(tr, reference) is null ? null : GridAxisReader.AnchorOf(tr, reference); // chỉ block trục — bóng (ADR-0020) giữ grip của chính nó
                    tr.Commit();
                    return owner is null ? ((long, PlacedGrid, string)?)null : (owner.Value.Anchor.Handle.Value, owner.Value.Grid, owner.Value.AxisId);
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static PlacedGrid? ReadGrid(Entity entity)
        {
            if (!(entity is BlockReference reference) || reference.ExtensionDictionary.IsNull || entity.Database is null)
            {
                return null;
            }

            try
            {
                using (Transaction tr = entity.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    PlacedGrid? grid = GridReader.TryRead(tr, reference);
                    tr.Commit();
                    return grid;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Bản chèn GỐC của block nhóm Hệ trục đang đóng → (handle neo, chỗ đặt lưới trong định nghĩa, biến đổi định nghĩa → màn hình) cho mỗi neo; khác → rỗng. Bản chèn
        /// trích đoạn / kịch bản không có grip trục.
        /// </summary>
        internal static List<(long Anchor, PlacedGrid Grid, Matrix3d Display)> ReadGroupGrids(Entity entity)
        {
            var result = new List<(long, PlacedGrid, Matrix3d)>();
            if (!(entity is BlockReference reference) || reference.ExtensionDictionary.IsNull || entity.Database is null || entity.ObjectId.IsNull)
            {
                return result; // bản chèn gốc mang dictionary đánh dấu (GroupBlockSpaces.MarkSource)
            }

            try
            {
                using (Transaction tr = entity.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    // Không mở lại chính bản chèn đang được hỏi grip (AutoCAD có thể đang mở nó để ghi): so handle ghi trong dữ liệu block.
                    if (GroupBlockSpaces.Read(tr, reference.BlockTableRecord) is GroupBlockData data && data.Group == GroupBlockGroups.Grid && !data.Editing
                        && data.SourceHandle == reference.Handle.Value
                        && tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record)
                    {
                        foreach (ObjectId id in record)
                        {
                            if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference anchor && GridReader.TryRead(tr, anchor) is PlacedGrid grid)
                            {
                                result.Add((anchor.Handle.Value, grid, reference.BlockTransform));
                            }
                        }
                    }

                    tr.Commit();
                }
            }
            catch (System.Exception)
            {
                result.Clear();
            }

            return result;
        }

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

            Preview.Clear();
            if (Pending.Count > 0 && sender is Document doc)
            {
                EditSync.SendFollowUp(doc, ProjectCommandNames.GridGripApply);
            }
        }

        private void OnCommandCancelled(object sender, CommandEventArgs e)
        {
            if (IsGripCommand(e))
            {
                Preview.Clear();
                Pending.Clear();
            }
        }

        private sealed class AxisGrip : GripData
        {
            public AxisGrip(long handle, PlacedGrid placed, string axisId, AxisGripKind kind, Point3d point, Matrix3d display)
            {
                Handle = handle;
                Placed = placed;
                AxisId = axisId;
                Kind = kind;
                Display = display;
                Shown = point.TransformBy(display);
                GripPoint = Shown;
            }

            public long Handle { get; }

            public PlacedGrid Placed { get; }

            public string AxisId { get; }

            public AxisGripKind Kind { get; }

            /// <summary>Chỗ grip trên màn hình lúc bắt đầu kéo.</summary>
            public Point3d Shown { get; }

            /// <summary>Toạ độ lưới → màn hình (block nhóm: biến đổi bản chèn gốc; còn lại: đơn vị).</summary>
            public Matrix3d Display { get; }

            public string Key => $"{Handle}|{AxisId}|{Kind}";
        }

        /// <summary>Đỉnh ở chỗ cắt / chỗ gãy của một khúc nét trục: kéo là sửa thẳng khúc đó, lệnh đồng bộ của lưới nhận hình mới như khi STRETCH.</summary>
        private sealed class VertexGrip : GripData
        {
            public VertexGrip(List<BulgePoint> shape, bool closed, int index)
            {
                Shape = shape;
                Closed = closed;
                Index = index;
                GripPoint = shape[index].Point.ToPoint3d();
            }

            /// <summary>Hình cả khúc lúc bắt đầu kéo.</summary>
            public List<BulgePoint> Shape { get; }

            public bool Closed { get; }

            public int Index { get; }
        }
    }

    internal enum AxisGripKind
    {
        Body,
        Start,
        End,
    }

    /// <summary>Một grip trục vừa kéo: lưới (handle block) + mã trục + loại grip + điểm mới (WCS).</summary>
    internal sealed class PendingAxisGrip
    {
        public PendingAxisGrip(long handle, string axisId, AxisGripKind kind, Vector2 to)
        {
            Handle = handle;
            AxisId = axisId;
            Kind = kind;
            To = to;
        }

        public long Handle { get; }

        public string AxisId { get; }

        public AxisGripKind Kind { get; }

        public Vector2 To { get; }
    }
}
