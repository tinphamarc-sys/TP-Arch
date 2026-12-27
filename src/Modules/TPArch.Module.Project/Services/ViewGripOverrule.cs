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
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Tay nắm + STRETCH của đường cắt, vùng trích: tay cầm của hình (AGENTS mục 32, 37). Chúng là khối nên AutoCAD chỉ cho một tay nắm ở điểm chèn; ở đây chúng nhận kéo như nét thường.
    /// Đường cắt có hai đầu và giữa (dời cả đường), gãy khúc thì giữa từng đoạn; vùng trích có bốn góc, bốn cạnh. Kéo đường thẳng, vùng trích chỉ đổi chỗ, góc, độ giãn của bản chèn; kéo
    /// đường gãy đổi nét trong khối riêng của nó. Số liệu, mặt cắt, trích đoạn tính lại ở bước đồng bộ ngay sau lệnh (<see cref="ViewFrameSync"/>).
    /// </summary>
    internal sealed class ViewGripOverrule : GripOverrule
    {
        /// <summary>Tay nắm góc, cạnh vùng trích chỉ hiện khi nửa khung rộng hơn chừng này lần cỡ tay nắm: ở xa chúng chồng lên tay nắm giữa.</summary>
        private const double BoxGripGap = 2.5;

        /// <summary>Hình đọc gần nhất theo khối: lúc rê chuột AutoCAD gọi trên bản sao tạm, không có dữ liệu.</summary>
        private static readonly Dictionary<ObjectId, Shape> Known = new Dictionary<ObjectId, Shape>();

        private static readonly TransientPreview Preview = new TransientPreview();
        private bool _registered;

        /// <summary>Theo toạ độ khối: đỉnh đường cắt (hai đỉnh = thẳng), hoặc khung vùng trích.</summary>
        private sealed class Shape
        {
            public Shape(List<Vector2> path)
            {
                Path = path;
            }

            public Shape((Vector2 Min, Vector2 Max) box)
            {
                Path = new List<Vector2> { box.Min, new Vector2(box.Max.X, box.Min.Y), box.Max, new Vector2(box.Min.X, box.Max.Y) };
                Box = box;
            }

            /// <summary>Điểm STRETCH bắt được: các đỉnh, hoặc bốn góc (thứ tự như <see cref="ComponentStretch.SectionEdges"/>).</summary>
            public List<Vector2> Path { get; }

            public (Vector2 Min, Vector2 Max)? Box { get; }

            public bool Straight => Box is null && Path.Count == 2;
        }

        private enum Part
        {
            /// <summary>Đầu đường cắt, góc vùng trích.</summary>
            Point,

            /// <summary>Đoạn của đường cắt gãy, cạnh vùng trích.</summary>
            Side,

            /// <summary>Giữa đường cắt thẳng: dời cả đường.</summary>
            Whole,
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
        }

        public void Unregister()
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

        /// <summary>Lệnh xong / hủy: xóa đường vẽ tạm lúc rê (STRETCH bị ESC thì AutoCAD không báo tay nắm).</summary>
        public static void EndDrag() => Preview.Clear();

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir, GetGripPointsFlags bitFlags)
        {
            base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags); // điểm chèn (giữa vùng trích: dời cả khung), từng chữ ký hiệu
            if (!(entity is BlockReference reference) || !(Read(reference) is Shape shape))
            {
                return;
            }

            Matrix3d transform = reference.BlockTransform;
            void Add(Part part, int index, Vector2 local, string tip) => grips.Add(new PartGrip(part, index, local.ToPoint3d().TransformBy(transform), tip));
            if (shape.Box is { } box)
            {
                double half = Math.Min((box.Max.X - box.Min.X) * reference.ScaleFactors.X, (box.Max.Y - box.Min.Y) * reference.ScaleFactors.Y) / 2;
                if (Math.Abs(half) >= TentativePreview.PixelSize() * gripSize * BoxGripGap)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Add(Part.Point, i, shape.Path[i], "Kéo góc vùng trích");
                        Add(Part.Side, i, (shape.Path[i] + shape.Path[(i + 1) % 4]) * 0.5, "Kéo cạnh vùng trích");
                    }
                }

                return;
            }

            foreach (GripData grip in grips.Cast<GripData>().Where(g => g.GripPoint.DistanceTo(reference.Position) < 1e-6).ToList())
            {
                grips.Remove(grip); // trùng đầu đường cắt: ở đó phải là kéo đầu, không phải dời cả đường
            }

            Add(Part.Point, 0, shape.Path[0], "Kéo đầu đường cắt");
            Add(Part.Point, shape.Path.Count - 1, shape.Path[shape.Path.Count - 1], "Kéo đầu đường cắt");
            for (int i = 0; i + 1 < shape.Path.Count; i++)
            {
                Add(shape.Straight ? Part.Whole : Part.Side, i, (shape.Path[i] + shape.Path[i + 1]) * 0.5, shape.Straight ? "Dời đường cắt" : "Dời đoạn cắt");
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

            if (mine.Any(g => g.Part == Part.Whole) || (shape.Box != null && grips.Count > mine.Count))
            {
                reference.TransformBy(Matrix3d.Displacement(offset)); // bắt cả tay nắm giữa: dời cả ký hiệu
                return;
            }

            if (shape.Box is { } box)
            {
                List<int> edges = mine.SelectMany(g => g.Part == Part.Side ? new List<int> { g.Index } : ComponentStretch.SectionEdges(new[] { g.Index })).Distinct().ToList();
                BlockStretch.Box(reference, box.Min, box.Max, edges, offset);
                return;
            }

            PartGrip? side = mine.Count == 1 && mine[0].Part == Part.Side ? mine[0] : null;
            Pull(reference, shape, new HashSet<int>(mine.SelectMany(g => g.Part == Part.Side ? new[] { g.Index, g.Index + 1 } : new[] { g.Index })), side?.Index, offset);
        }

        public override void OnGripStatusChanged(Entity entity, GripStatus status)
        {
            Preview.Clear();
            base.OnGripStatusChanged(entity, status);
        }

        public override void GetStretchPoints(Entity entity, Point3dCollection stretchPoints)
        {
            if (!(entity is BlockReference reference) || !(Read(reference) is Shape shape))
            {
                base.GetStretchPoints(entity, stretchPoints);
                return;
            }

            foreach (Vector2 point in shape.Path)
            {
                stretchPoints.Add(point.ToPoint3d().TransformBy(reference.BlockTransform));
            }
        }

        public override void MoveStretchPointsAt(Entity entity, IntegerCollection indices, Vector3d offset)
        {
            if (!(entity is BlockReference reference) || !(Read(reference) is Shape shape))
            {
                base.MoveStretchPointsAt(entity, indices, offset);
                return;
            }

            var moved = new HashSet<int>(indices.Cast<int>());
            if (moved.Count >= shape.Path.Count)
            {
                reference.TransformBy(Matrix3d.Displacement(offset)); // cả ký hiệu nằm trong khung chọn
            }
            else if (shape.Box is { } box)
            {
                BlockStretch.Box(reference, box.Min, box.Max, ComponentStretch.SectionEdges(moved), offset);
            }
            else
            {
                Pull(reference, shape, moved, null, offset);
            }
        }

        /// <param name="side">Kéo giữa một đoạn: đoạn đó chỉ dời ngang với chính nó.</param>
        private static void Pull(BlockReference reference, Shape shape, ICollection<int> moved, int? side, Vector3d offset)
        {
            if (shape.Straight)
            {
                BlockStretch.Line(reference, shape.Path[1].X, moved.Contains(0), moved.Contains(1), offset);
                return;
            }

            Preview.Clear();
            Matrix3d transform = reference.BlockTransform;
            List<Vector2> world = shape.Path.Select(p => p.ToPoint3d().TransformBy(transform).ToVector2()).ToList();
            var pull = new Vector2(offset.X, offset.Y);
            if (!((side is int index ? CutShape.PullSegment(world, index, pull) : CutShape.Pull(world, moved, pull)) is { } path))
            {
                return; // kéo ngắn quá, kéo ngược: đường cắt đứng yên
            }

            if (reference.ObjectId.IsNull)
            {
                Preview.Add(EntityFactory.CreatePolyline(path, false), TransientPreview.TentativeColor); // bản sao lúc rê dùng chung khối với đường thật: vẽ tạm đường mới
                return;
            }

            Matrix3d inside = transform.Inverse();
            using (Transaction tr = reference.Database.TransactionManager.StartOpenCloseTransaction())
            {
                FrameShapes.PullPath(tr, reference.BlockTableRecord, path.Select(p => p.ToPoint3d().TransformBy(inside).ToVector2()).ToList());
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
                return null;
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
            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (!(block.IsAnonymous || ViewRenderer.IsFrameBlock(block)) || !(ViewFrameItem.Read(tr, reference) is ViewFrameItem item) || !FrameShapes.IsOurs(tr, item))
            {
                return null;
            }

            if (item.Callout != null)
            {
                return new Shape(FrameShapes.Box(tr, block.ObjectId) ?? CalloutShape.Local(item.Callout));
            }

            if (item.Cut!.LocalPath.Count < 3)
            {
                return new Shape(CutShape.Local(item.Cut));
            }

            // Đường gãy: kéo là sửa nét trong khối → phải đọc được nét, khối không dùng chung (vừa chép xong, chưa tách).
            return ToolBlocks.CountLiveReferences(block) == 1 && FrameShapes.Path(tr, block.ObjectId) is { } path ? new Shape(path) : null;
        }

        private sealed class PartGrip : GripData
        {
            private readonly string _tip;

            public PartGrip(Part part, int index, Point3d at, string tip)
            {
                Part = part;
                Index = index;
                GripPoint = at;
                _tip = tip;
            }

            public Part Part { get; }

            public int Index { get; }

            public override string GetTooltip() => _tip;
        }
    }
}
