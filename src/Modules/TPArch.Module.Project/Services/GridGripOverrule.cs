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
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Grip trên lưới trục (G3, spec grid-v2 mục Giao diện 4): mỗi trục một grip THÂN (giữa trục — kéo = đổi khoảng tới trục trước, trục sau + thứ gắn
    /// vào dịch theo; làm tròn <see cref="Step"/> mm) và hai grip ĐẦU (kéo = độ dài tay). Giữ nguyên grip gốc của block (điểm chèn để dời lưới, chữ bóng
    /// tên). Kéo → hình xem trước cả lưới; thả → lệnh <c>TPA_GRID_GRIPAPPLY</c> (một bước UNDO, mọi lưới cập nhật). Overrule KHÔNG sửa block — chỉ ghi
    /// thay đổi chờ lệnh (như grip tường).
    /// </summary>
    internal sealed class GridGripOverrule : GripOverrule
    {
        /// <summary>Bước làm tròn khi kéo thân trục (mm).</summary>
        public const double Step = 10;

        private const short PreviewColor = 4; // cyan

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
            // ADR-0012: block trục → chỉ ba grip của trục đó (khóa theo neo lưới); không grip gốc (điểm chèn trùng grip đầu trục).
            if (ReadAxis(entity) is (long anchorHandle, PlacedGrid owner, string axisId)
                && owner.Layout(0, Tolerances()).Axes.FirstOrDefault(a => a.Id == axisId) is LaidOutAxis picked)
            {
                AddAxisGrips(grips, anchorHandle, owner, picked);
                return;
            }

            base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags); // điểm chèn + chữ bóng tên như cũ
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

        private static void AddAxisGrips(GripDataCollection grips, long handle, PlacedGrid placed, LaidOutAxis axis)
        {
            Curve2 body = axis.Core ?? axis.Curve;
            grips.Add(new AxisGrip(handle, placed, axis.Id, AxisGripKind.Body, body.PointAt(0.5).ToPoint3d()));
            grips.Add(new AxisGrip(handle, placed, axis.Id, AxisGripKind.Start, axis.Curve.Start.ToPoint3d()));
            grips.Add(new AxisGrip(handle, placed, axis.Id, AxisGripKind.End, axis.Curve.End.ToPoint3d()));
        }

        public override void MoveGripPointsAt(Entity entity, GripDataCollection grips, Vector3d offset, MoveGripPointsFlags bitFlags)
        {
            List<AxisGrip> ours = grips.OfType<AxisGrip>().ToList();
            if (ours.Count == 0)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags);
                return;
            }

            foreach (AxisGrip grip in ours)
            {
                Point3d to = grip.Origin + offset;
                Pending[grip.Key] = new PendingAxisGrip(grip.Handle, grip.AxisId, grip.Kind, new Vector2(to.X, to.Y));
            }

            DrawPreview(ours[0].Placed, ours[0].Handle);
        }

        /// <summary>Áp các grip đang chờ của MỘT lưới lên lưới chung (toạ độ lưới) — dùng cho xem trước và cho lệnh áp. Một grip lỗi → không đổi gì.</summary>
        public static GridTableResult Apply(GridSystem shared, PlacedGrid placed, IEnumerable<PendingAxisGrip> moves, GridLayoutOptions options) =>
            GridAxisEdits.Chain(shared, moves.Select(move => (Func<GridSystem, GridTableResult>)(current =>
            {
                Vector2 local = placed.ToLocal(move.To);
                return move.Kind == AxisGripKind.Body
                    ? GridAxisEdits.MoveBody(current, move.AxisId, local, options, Step)
                    : GridAxisEdits.MoveEnd(current, move.AxisId, move.Kind == AxisGripKind.End, local, options);
            })).ToList());

        private static void DrawPreview(PlacedGrid placed, long handle)
        {
            Preview.Clear();
            try
            {
                GridTolerances tol = Tolerances();
                var options = new GridLayoutOptions { Tolerances = tol };
                GridTableResult edited = Apply(placed.System, placed, Pending.Values.Where(p => p.Handle == handle), options);
                foreach (LaidOutAxis axis in placed.With(edited.System).Layout(0, tol).Axes)
                {
                    Curve2 c = axis.Curve;
                    if (c.IsArc)
                    {
                        Preview.Add(new Arc(c.Center.ToPoint3d(), c.Radius, c.StartAngle, c.EndAngle), PreviewColor);
                    }
                    else
                    {
                        Preview.Add(new Line(c.Start.ToPoint3d(), c.End.ToPoint3d()), PreviewColor);
                    }
                }
            }
            catch (System.Exception)
            {
                // Hình học chưa hợp lệ lúc rê: chỉ không có hình xem trước.
            }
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

        /// <summary>Block trục (ADR-0012) → (handle neo, chỗ đặt lưới của neo, mã trục); khác → null.</summary>
        private static (long Anchor, PlacedGrid Grid, string AxisId)? ReadAxis(Entity entity)
        {
            if (!(entity is BlockReference reference) || reference.ExtensionDictionary.IsNull || entity.Database is null || entity.ObjectId.IsNull)
            {
                return null;
            }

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
            public AxisGrip(long handle, PlacedGrid placed, string axisId, AxisGripKind kind, Point3d point)
            {
                Handle = handle;
                Placed = placed;
                AxisId = axisId;
                Kind = kind;
                Origin = point;
                GripPoint = point;
            }

            public long Handle { get; }

            public PlacedGrid Placed { get; }

            public string AxisId { get; }

            public AxisGripKind Kind { get; }

            public Point3d Origin { get; }

            public string Key => $"{Handle}|{AxisId}|{Kind}";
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
