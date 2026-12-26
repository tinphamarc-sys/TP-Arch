using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Tay nắm + STRETCH của cột, dầm, sàn (AGENTS mục 37). Chúng là khối nên AutoCAD chỉ cho một tay nắm ở điểm chèn và STRETCH không kéo được; ở đây chúng nhận kéo như một nét thường: dầm có hai đầu + giữa,
    /// sàn có từng góc, giữa từng cạnh và nhãn, cột có thêm bốn cạnh (khi phóng đủ gần). Kéo cột, dầm chỉ đổi chỗ, góc, độ giãn của bản chèn; kéo sàn đổi nét biên trong khối riêng của nó. Số liệu, kiểu, chỗ cắt
    /// tính lại ở bước đồng bộ ngay sau lệnh.
    /// </summary>
    internal sealed class ComponentGripOverrule : GripOverrule
    {
        /// <summary>
        /// Hình của khối theo bản chèn đọc gần nhất. Lúc rê chuột AutoCAD gọi trên bản sao tạm (không có từ điển dữ liệu, không có mã đối tượng) → tra theo khối.
        /// </summary>
        private static readonly Dictionary<ObjectId, Shape> Known = new Dictionary<ObjectId, Shape>();

        /// <summary>Tay nắm cạnh cột chỉ hiện khi nửa cột rộng hơn chừng này lần cỡ tay nắm: ở xa bốn tay nắm chồng lên tay nắm giữa, bấm để dời thì lại thành kéo cạnh.</summary>
        private const double EdgeGripGap = 2.5;

        /// <summary>Kéo cạnh cột bằng chuột: cỡ tròn chừng này (mm). Bắt điểm (OSNAP) hoặc gõ số thì đúng số đó.</summary>
        private const double DragStep = 10;

        private static readonly TransientPreview Preview = new TransientPreview();
        private static SnapWatch? _snaps;

        /// <summary>Lần rê gần nhất là rê tự do (đã làm tròn) thì đây là khoảng rê; bấm đúng chỗ đó → làm tròn như hình đang thấy.</summary>
        private static Vector3d? _free;
        private bool _registered;

        /// <summary>
        /// Khối dầm / cột / sàn: <see cref="Length"/> &gt; 0 = dầm (dài theo toạ độ khối); <see cref="Section"/> = hình bao tiết diện cột; còn lại <see cref="Loop"/> = biên sàn (toạ độ khối).
        /// </summary>
        private sealed class Shape
        {
            public double Length { get; set; }

            public (Vector2 Min, Vector2 Max)? Section { get; set; }

            /// <summary>Cột tròn.</summary>
            public bool Round { get; set; }

            /// <summary>Gốc của khối.</summary>
            public Vector2 Origin { get; set; }

            public List<BulgePoint> Loop { get; set; } = new List<BulgePoint>();

            public Vector2? Label { get; set; }
        }

        private enum Part
        {
            /// <summary>Đầu dầm.</summary>
            Start,

            /// <summary>Cuối dầm.</summary>
            End,

            /// <summary>Cả dầm.</summary>
            Whole,

            /// <summary>Một góc sàn.</summary>
            Corner,

            /// <summary>Một cạnh sàn, một cạnh cột (<see cref="ComponentStretch.SectionEdges"/>).</summary>
            Edge,

            /// <summary>Nhãn sàn.</summary>
            Label,
        }

        public static ComponentGripOverrule Create()
        {
            var overrule = new ComponentGripOverrule();
            AddOverrule(RXObject.GetClass(typeof(BlockReference)), overrule, false);
            Overruling = true;
            overrule._registered = true;
            return overrule;
        }

        public void Remove()
        {
            if (!_registered)
            {
                return;
            }

            _registered = false;
            Preview.Clear();
            try
            {
                RemoveOverrule(RXObject.GetClass(typeof(BlockReference)), this);
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        /// <summary>Lệnh xong / hủy: xóa đường biên vẽ tạm lúc rê (STRETCH bị ESC thì AutoCAD không báo tay nắm).</summary>
        public static void EndDrag()
        {
            Preview.Clear();
            _snaps?.Dispose();
            _snaps = null;
            _free = null;
        }

        /// <summary>Cỡ cột có làm tròn ở lần gọi này không: đang rê → không bắt điểm nào; bấm xong → đúng chỗ vừa rê tự do (gõ số thì khoảng dời khác).</summary>
        private static double StepOf(BlockReference reference, PartGrip grip, Vector3d offset)
        {
            if (!reference.ObjectId.IsNull)
            {
                return _free is Vector3d last && (last - offset).Length < 1e-6 ? DragStep : 0;
            }

            _snaps ??= AcApp.DocumentManager.MdiActiveDocument is { } doc ? new SnapWatch(doc.Editor) : null;
            bool held = _snaps?.IsHeld(grip.Origin + offset) == true;
            _free = held ? (Vector3d?)null : offset;
            return held ? 0 : DragStep;
        }

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir, GetGripPointsFlags bitFlags)
        {
            if (!(entity is BlockReference reference) || !(Read(reference) is Shape shape))
            {
                base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags);
                return;
            }

            Matrix3d transform = reference.BlockTransform;
            void Add(Part part, int index, Vector2 local, string tip) => grips.Add(new PartGrip(part, index, local.ToPoint3d().TransformBy(transform), tip));
            if (shape.Section is { } section)
            {
                base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags); // giữa cột: dời cả cột
                Vector2 middle = (section.Min + section.Max) * 0.5;
                double half = Math.Min(section.Max.X - section.Min.X, section.Max.Y - section.Min.Y) / 2;
                if (half >= TentativePreview.PixelSize() * gripSize * EdgeGripGap)
                {
                    string tip = shape.Round ? "Đổi đường kính cột" : "Kéo cạnh cột";
                    Add(Part.Edge, 0, new Vector2(middle.X, section.Min.Y), tip);
                    Add(Part.Edge, 1, new Vector2(section.Max.X, middle.Y), tip);
                    Add(Part.Edge, 2, new Vector2(middle.X, section.Max.Y), tip);
                    Add(Part.Edge, 3, new Vector2(section.Min.X, middle.Y), tip);
                }

                return;
            }

            // Tay nắm điểm chèn của AutoCAD trùng đầu dầm / nhãn sàn → không lấy, thay bằng tay nắm của chính chỗ đó.
            if (shape.Length > 0)
            {
                Add(Part.Start, 0, default, "Kéo đầu dầm");
                Add(Part.Whole, 0, new Vector2(shape.Length / 2, 0), "Dời dầm");
                Add(Part.End, 0, new Vector2(shape.Length, 0), "Kéo đầu dầm");
                return;
            }

            for (int i = 0; i < shape.Loop.Count; i++)
            {
                Add(Part.Corner, i, shape.Loop[i].Point, "Kéo góc sàn");
                Add(Part.Edge, i, ArcFit.MidPoint(shape.Loop[i].Point, shape.Loop[(i + 1) % shape.Loop.Count].Point, shape.Loop[i].Bulge), "Dời cạnh sàn");
            }

            if (shape.Label is Vector2 label)
            {
                Add(Part.Label, 0, label, "Dời nhãn");
            }
        }

        public override void MoveGripPointsAt(Entity entity, GripDataCollection grips, Vector3d offset, MoveGripPointsFlags bitFlags)
        {
            List<PartGrip> mine = grips.Cast<GripData>().OfType<PartGrip>().ToList();
            if (mine.Count == 0 || !(entity is BlockReference reference) || !(Read(reference) is Shape shape))
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags);
                return;
            }

            if (shape.Section != null)
            {
                if (grips.Count > mine.Count)
                {
                    reference.TransformBy(Matrix3d.Displacement(offset)); // bắt cả tay nắm giữa: dời cả cột
                }
                else
                {
                    PullColumn(reference, shape, mine.Select(g => g.Index).ToList(), offset, StepOf(reference, mine[0], offset));
                }

                return;
            }

            if (shape.Length > 0)
            {
                bool whole = mine.Any(g => g.Part == Part.Whole);
                PullBeam(reference, shape, whole || mine.Any(g => g.Part == Part.Start), whole || mine.Any(g => g.Part == Part.End), offset);
                return;
            }

            var moved = new HashSet<int>();
            foreach (PartGrip grip in mine.Where(g => g.Part != Part.Label))
            {
                moved.Add(grip.Index);
                if (grip.Part == Part.Edge)
                {
                    moved.Add((grip.Index + 1) % shape.Loop.Count);
                }
            }

            PullSlab(reference, shape, moved, mine.Any(g => g.Part == Part.Label), offset);
        }

        public override void OnGripStatusChanged(Entity entity, GripStatus status)
        {
            Preview.Clear();
            base.OnGripStatusChanged(entity, status);
        }

        public override void GetStretchPoints(Entity entity, Point3dCollection stretchPoints)
        {
            if (!(entity is BlockReference reference) || !(Read(reference) is Shape shape) || shape.Round)
            {
                base.GetStretchPoints(entity, stretchPoints);
                return;
            }

            foreach (Vector2 point in StretchPoints(shape))
            {
                stretchPoints.Add(point.ToPoint3d().TransformBy(reference.BlockTransform));
            }
        }

        public override void MoveStretchPointsAt(Entity entity, IntegerCollection indices, Vector3d offset)
        {
            if (!(entity is BlockReference reference) || !(Read(reference) is Shape shape) || shape.Round)
            {
                base.MoveStretchPointsAt(entity, indices, offset);
                return;
            }

            var moved = new HashSet<int>(indices.Cast<int>());
            if (moved.Count >= StretchPoints(shape).Count)
            {
                reference.TransformBy(Matrix3d.Displacement(offset)); // cả khối nằm trong khung chọn
            }
            else if (shape.Section != null)
            {
                PullColumn(reference, shape, ComponentStretch.SectionEdges(moved), offset, 0);
            }
            else if (shape.Length > 0)
            {
                PullBeam(reference, shape, moved.Contains(0), moved.Contains(1), offset);
            }
            else
            {
                PullSlab(reference, shape, moved, moved.Contains(shape.Loop.Count), offset);
            }
        }

        /// <summary>Điểm STRETCH bắt được, theo toạ độ khối: dầm = đầu, cuối; cột chữ nhật = bốn góc (cột tròn như AutoCAD: điểm chèn); sàn = các góc rồi nhãn.</summary>
        private static List<Vector2> StretchPoints(Shape shape)
        {
            if (shape.Section is { } section)
            {
                return new List<Vector2> { section.Min, new Vector2(section.Max.X, section.Min.Y), section.Max, new Vector2(section.Min.X, section.Max.Y) };
            }

            if (shape.Length > 0)
            {
                return new List<Vector2> { default, new Vector2(shape.Length, 0) };
            }

            List<Vector2> points = shape.Loop.Select(p => p.Point).ToList();
            if (shape.Label is Vector2 label)
            {
                points.Add(label);
            }

            return points;
        }

        private static void PullBeam(BlockReference reference, Shape shape, bool moveStart, bool moveEnd, Vector3d offset)
        {
            if (moveStart && moveEnd)
            {
                reference.TransformBy(Matrix3d.Displacement(offset));
                return;
            }

            Vector2 start = reference.Position.ToVector2();
            Vector2 end = new Point3d(shape.Length, 0, 0).TransformBy(reference.BlockTransform).ToVector2();
            if (ComponentStretch.Beam(start, end, moveStart, moveEnd, new Vector2(offset.X, offset.Y)) is { } pull)
            {
                Matrix3d before = reference.BlockTransform;
                Scale3d scale = reference.ScaleFactors;
                reference.Position = new Point3d(pull.Start.X, pull.Start.Y, reference.Position.Z);
                reference.Rotation += reference.Normal.Z < 0 ? -pull.Turn : pull.Turn;
                reference.ScaleFactors = new Scale3d(scale.X * pull.Factor, scale.Y, scale.Z);
                CarryAttributes(reference, before);
            }
        }

        /// <summary>Kéo cạnh cột: bản chèn giãn theo hai trục của nó, cạnh đối diện đứng yên. Bước đồng bộ đọc lại cỡ mới, tự tìm / tự tạo kiểu đúng cỡ (như SCALE).</summary>
        /// <param name="step">Làm tròn cỡ (mm); 0 = không. Bản chèn đang phóng lệch (khối người dùng) thì không làm tròn.</param>
        private static void PullColumn(BlockReference reference, Shape shape, IReadOnlyList<int> edges, Vector3d offset, double step)
        {
            step = Math.Abs(Math.Abs(reference.ScaleFactors.X) - 1) < 1e-9 && Math.Abs(Math.Abs(reference.ScaleFactors.Y) - 1) < 1e-9 ? step : 0;
            Matrix3d before = reference.BlockTransform;
            Vector3d inside = offset.TransformBy(before.Inverse());
            var pull = new Vector2(inside.X, inside.Y);
            (Vector2 min, Vector2 max) = shape.Section!.Value;
            if (edges.Count == 0 || !((shape.Round ? ComponentStretch.Round(min, max, edges[0], pull, step) : ComponentStretch.Section(min, max, edges.ToList(), pull, step)) is { } to))
            {
                return;
            }

            double x = (to.Max.X - to.Min.X) / (max.X - min.X), y = (to.Max.Y - to.Min.Y) / (max.Y - min.Y);
            Scale3d scale = reference.ScaleFactors;
            var at = new Vector2((shape.Origin.X * x) + to.Min.X - (min.X * x), (shape.Origin.Y * y) + to.Min.Y - (min.Y * y)); // chỗ mới của điểm chèn, theo toạ độ khối cũ
            reference.Position = new Point3d(at.X, at.Y, 0).TransformBy(before);
            reference.ScaleFactors = new Scale3d(scale.X * x, scale.Y * y, scale.Z);
            CarryAttributes(reference, before);
        }

        /// <summary>Đổi thẳng chỗ, góc, độ giãn của bản chèn thì thuộc tính nằm lại chỗ cũ → đưa chúng theo (không thì lần vẽ lại sau tưởng người dùng đã dời thuộc tính).</summary>
        private static void CarryAttributes(BlockReference reference, Matrix3d before)
        {
            if (reference.ObjectId.IsNull || reference.AttributeCollection.Count == 0 || Math.Abs(before.GetDeterminant()) < 1e-12)
            {
                return;
            }

            Matrix3d change = reference.BlockTransform * before.Inverse();
            using (Transaction tr = reference.Database.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference).ToList())
                {
                    Point3d from = attribute.Justify == AttachmentPoint.BaseLeft ? attribute.Position : attribute.AlignmentPoint;
                    tr.ForWriting(attribute).TransformBy(Matrix3d.Displacement(from.TransformBy(change) - from));
                }

                tr.Commit();
            }
        }

        /// <summary>Sàn thật: sửa nét biên, nhãn ngay trong khối riêng. Bản sao lúc rê chuột: khối dùng chung với sàn thật nên không sửa được → vẽ tạm đường biên mới.</summary>
        private static void PullSlab(BlockReference reference, Shape shape, ICollection<int> moved, bool label, Vector3d offset)
        {
            Matrix3d transform = reference.BlockTransform;
            Vector3d inside = offset.TransformBy(transform.Inverse());
            List<BulgePoint> loop = ComponentStretch.Slab(shape.Loop, moved, new Vector2(inside.X, inside.Y));
            Preview.Clear();
            if (reference.ObjectId.IsNull)
            {
                Polyline line = EntityFactory.CreatePolyline(loop, true);
                line.TransformBy(transform);
                Preview.Add(line, TransientPreview.TentativeColor);
                return;
            }

            using (Transaction tr = reference.Database.TransactionManager.StartOpenCloseTransaction())
            {
                SlabRenderer.Reshape(tr, reference.BlockTableRecord, moved.Count > 0 ? loop : null, label ? new Vector2(inside.X, inside.Y) : (Vector2?)null);
                tr.Commit();
            }

            Known.Remove(reference.BlockTableRecord);
            reference.Position = reference.Position; // bản chèn cũng thành "vừa sửa": vẽ lại trên màn hình, vào phạm vi đồng bộ sau lệnh
            reference.RecordGraphicsModified(true);
        }

        private static Shape? Read(BlockReference reference)
        {
            if (reference.ObjectId.IsNull || reference.Database is null)
            {
                return Known.TryGetValue(reference.BlockTableRecord, out Shape? copy) ? copy : null;
            }

            if (reference.ExtensionDictionary.IsNull || reference.IsDynamicBlock)
            {
                return null; // block thường, block người dùng tự đổi thành block động: đúng như AutoCAD
            }

            try
            {
                using (Transaction tr = reference.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    Shape? shape = Read(tr, reference);
                    tr.Commit();
                    if (shape is null)
                    {
                        Known.Remove(reference.BlockTableRecord);
                    }
                    else
                    {
                        if (Known.Count > 500)
                        {
                            Known.Clear();
                        }

                        Known[reference.BlockTableRecord] = shape;
                    }

                    return shape;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static Shape? Read(Transaction tr, BlockReference reference)
        {
            DataEnvelope? data = EnvelopeStore.Read(tr, reference);
            if (BeamReader.Stored(data) is Beam beam && beam.Length > 1)
            {
                return new Shape { Length = beam.Length };
            }

            bool column = ColumnStorage.IsColumn(data);
            if (!column && !SlabStorage.IsSlab(data))
            {
                return null;
            }

            ComponentShapes.LocalShape drawn = ComponentShapes.Read(tr, reference.BlockTableRecord);
            if (!column)
            {
                return drawn.Loop.Count >= 3 ? new Shape { Loop = drawn.Loop, Label = drawn.Label } : null;
            }

            Vector2 origin = ((BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead)).Origin.ToVector2();
            if (drawn.Outline.Count == 0 && drawn.Radius > 0)
            {
                var radius = new Vector2(drawn.Radius, drawn.Radius);
                return new Shape { Section = (drawn.Center - radius, drawn.Center + radius), Round = true, Origin = origin };
            }

            return ComponentShapes.Rectangle(drawn.Outline) is { } section ? new Shape { Section = section, Origin = origin } : null; // người dùng vẽ cột chữ L… trong khối: đúng như AutoCAD
        }

        private sealed class PartGrip : GripData
        {
            private readonly string _tip;

            public PartGrip(Part part, int index, Point3d at, string tip)
            {
                Part = part;
                Index = index;
                Origin = at;
                GripPoint = at;
                _tip = tip;
            }

            public Part Part { get; }

            public int Index { get; }

            /// <summary>Chỗ đứng lúc bắt đầu kéo.</summary>
            public Point3d Origin { get; }

            public override string GetTooltip() => _tip;
        }
    }
}
