using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Nét CAD quanh một vùng (Line, Arc, Circle, Polyline; cả nét trong block / xref lồng nhau) dưới dạng đoạn thẳng — để biết một biên có đang nằm trên nét thật không. Chỉ trần / len của tool chạy sát
    /// mặt tường nên không tính. Chỉ đọc; đọc theo khung bao nên chỉ mở nét gần vùng cần.
    /// </summary>
    public static class CadLines
    {
        private const int MaxSegments = 60000;
        private const int MaxDepth = 4;

        /// <summary>Bước chia cung (radian).</summary>
        private const double ArcStep = Math.PI / 36;

        private static readonly RXClass CurveClass = RXObject.GetClass(typeof(Curve));
        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        /// <param name="areas">Các đa giác cần xét (chỉ dùng khung bao).</param>
        public static List<Segment2> Near(Transaction tr, ObjectId spaceId, params IReadOnlyList<Vector2>[] areas)
        {
            var result = new List<Segment2>();
            var boxes = areas.Where(a => a != null && a.Count > 0)
                .Select(a => (X0: a.Min(p => p.X) - 10, Y0: a.Min(p => p.Y) - 10, X1: a.Max(p => p.X) + 10, Y1: a.Max(p => p.Y) + 10)).ToList();
            bool Hit(Extents3d e) => boxes.Any(b => e.MinPoint.X <= b.X1 && e.MaxPoint.X >= b.X0 && e.MinPoint.Y <= b.Y1 && e.MaxPoint.Y >= b.Y0);
            if (boxes.Count > 0 && !spaceId.IsNull)
            {
                Collect(tr, spaceId, Matrix3d.Identity, 0, Hit, result);
            }

            return result;
        }

        private static void Collect(Transaction tr, ObjectId blockId, Matrix3d transform, int depth, Func<Extents3d, bool> hit, List<Segment2> result)
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (result.Count >= MaxSegments)
                {
                    return;
                }

                bool curve = id.ObjectClass.IsDerivedFrom(CurveClass);
                if (!curve && !id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    continue;
                }

                try
                {
                    var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!entity.Visible)
                    {
                        continue;
                    }

                    Extents3d box = entity.GeometricExtents;
                    if (depth > 0)
                    {
                        box.TransformBy(transform);
                    }

                    if (!hit(box))
                    {
                        continue;
                    }

                    if (curve)
                    {
                        if (!MoldingEntities.IsCarrier(entity) && MoldingEntities.PartOwner(entity) == 0)
                        {
                            Add(entity, transform, result);
                        }
                    }
                    else if (depth < MaxDepth && entity is BlockReference reference && !reference.BlockTableRecord.IsNull)
                    {
                        Collect(tr, reference.BlockTableRecord, transform * reference.BlockTransform, depth + 1, hit, result);
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không có khung bao (block rỗng, xref chưa nạp), nét hỏng: bỏ qua.
                }
            }
        }

        private static void Add(Entity entity, Matrix3d transform, List<Segment2> result)
        {
            switch (entity)
            {
                case Line line:
                    Add(line.StartPoint, line.EndPoint, transform, result);
                    break;
                case Polyline polyline:
                    int last = polyline.Closed ? polyline.NumberOfVertices : polyline.NumberOfVertices - 1;
                    for (int i = 0; i < last; i++)
                    {
                        double bulge = polyline.GetBulgeAt(i);
                        Point3d a = polyline.GetPoint3dAt(i), b = polyline.GetPoint3dAt((i + 1) % polyline.NumberOfVertices);
                        if (Math.Abs(bulge) < 1e-9)
                        {
                            Add(a, b, transform, result);
                        }
                        else
                        {
                            Along(polyline, i, i + 1, Math.Abs(4 * Math.Atan(bulge)), transform, result);
                        }
                    }

                    break;
                case Arc arc:
                    Along(arc, arc.StartParam, arc.EndParam, arc.TotalAngle, transform, result);
                    break;
                case Circle circle:
                    Along(circle, circle.StartParam, circle.EndParam, 2 * Math.PI, transform, result);
                    break;
            }
        }

        /// <summary>Khúc cong từ tham số này tới tham số kia, chia thành đoạn thẳng.</summary>
        private static void Along(Curve curve, double from, double to, double sweep, Matrix3d transform, List<Segment2> result)
        {
            int count = Math.Max(2, (int)Math.Ceiling(sweep / ArcStep));
            Point3d previous = curve.GetPointAtParameter(from);
            for (int i = 1; i <= count; i++)
            {
                Point3d next = curve.GetPointAtParameter(from + ((to - from) * i / count));
                Add(previous, next, transform, result);
                previous = next;
            }
        }

        private static void Add(Point3d a, Point3d b, Matrix3d transform, List<Segment2> result) =>
            result.Add(new Segment2(a.TransformBy(transform).ToVector2(), b.TransformBy(transform).ToVector2()));
    }
}
