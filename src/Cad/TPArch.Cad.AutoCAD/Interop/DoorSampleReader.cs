using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Đọc nét mẫu cửa người dùng quét trên màn hình (spec walls/door-views.md câu 3–4) → <see cref="DoorSampleShape"/> (toạ độ bản vẽ): đường, polyline (giữ cung), cung, đường tròn,
    /// đường cong khác (chia điểm), hatch (vòng + tên mẫu), bung block lồng. Chữ, dim, ghi chú, thuộc tính bỏ qua. Nét có kiểu nét đứt (kể cả theo layer) → nét khuất. CHỈ ĐỌC.
    /// </summary>
    public static class DoorSampleReader
    {
        private const int MaxDepth = 6;

        public static List<DoorSampleShape> Read(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var result = new List<DoorSampleShape>();
            foreach (ObjectId id in ids ?? Enumerable.Empty<ObjectId>())
            {
                if (!id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    Collect(tr, entity, Matrix3d.Identity, ObjectId.Null, result, 0);
                }
            }

            return result;
        }

        /// <summary>Nét của MỘT đối tượng đặt qua biến đổi <paramref name="transform"/> (bản chèn lồng trong block khác — ký hiệu cửa của đối tác).</summary>
        public static List<DoorSampleShape> Read(Transaction tr, Entity entity, Matrix3d transform)
        {
            var result = new List<DoorSampleShape>();
            if (entity != null)
            {
                Collect(tr, entity, transform, ObjectId.Null, result, 0);
            }

            return result;
        }

        private static void Collect(Transaction tr, Entity entity, Matrix3d xf, ObjectId blockLinetype, List<DoorSampleShape> result, int depth)
        {
            if (!entity.Visible)
            {
                return;
            }

            bool hidden = Hidden(tr, entity, blockLinetype);
            switch (entity)
            {
                case DBText _: // gồm cả ATTDEF
                case MText _:
                case Dimension _:
                case Leader _:
                case MLeader _:
                case Table _:
                    return; // chữ / dim / ghi chú không phải hình cửa
                case Hatch hatch:
                    AddHatch(hatch, xf, result);
                    return;
                case BlockReference reference when depth < MaxDepth:
                    var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    ObjectId inherited = LinetypeOf(tr, reference, blockLinetype);
                    foreach (ObjectId id in block)
                    {
                        if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity inner)
                        {
                            Collect(tr, inner, xf * reference.BlockTransform, inherited, result, depth + 1);
                        }
                    }

                    return;
                case Polyline polyline:
                    var points = new List<BulgePoint>();
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        points.Add(new BulgePoint(Map(polyline.GetPoint3dAt(i), xf), Bulge(polyline.GetBulgeAt(i) * Flip(polyline.Normal), xf)));
                    }

                    Add(result, points, polyline.Closed, hidden);
                    return;
                case Line line:
                    Add(result, new List<BulgePoint> { new BulgePoint(Map(line.StartPoint, xf), 0), new BulgePoint(Map(line.EndPoint, xf), 0) }, false, hidden);
                    return;
                case Arc arc:
                    double sweep = arc.EndAngle - arc.StartAngle;
                    if (sweep <= 0)
                    {
                        sweep += 2 * Math.PI;
                    }

                    // Cung trên mặt phẳng pháp tuyến −Z đi ngược chiều khi nhìn từ trên → đảo dấu bulge.
                    double bulge = Bulge(Math.Tan(sweep / 4) * Flip(arc.Normal), xf);
                    Add(result, new List<BulgePoint> { new BulgePoint(Map(arc.StartPoint, xf), bulge), new BulgePoint(Map(arc.EndPoint, xf), 0) }, false, hidden);
                    return;
                case Circle circle:
                    Vector3d radial = circle.Normal.GetPerpendicularVector().GetNormal() * circle.Radius;
                    double half = Bulge(1 * Flip(circle.Normal), xf); // nửa vòng: bulge 1
                    Add(result, new List<BulgePoint>
                    {
                        new BulgePoint(Map(circle.Center + radial, xf), half),
                        new BulgePoint(Map(circle.Center - radial, xf), half),
                    }, true, hidden);
                    return;
                case Curve curve:
                    Add(result, Sample(curve, xf), curve.Closed, hidden); // spline, elip, polyline 2D / 3D cũ
                    return;
            }
        }

        private static void Add(List<DoorSampleShape> result, List<BulgePoint> points, bool closed, bool hidden)
        {
            if (points.Count >= 2)
            {
                result.Add(DoorSampleShape.Curve(points, closed, hidden));
            }
        }

        private static List<BulgePoint> Sample(Curve curve, Matrix3d xf)
        {
            var result = new List<BulgePoint>();
            try
            {
                double start = curve.StartParam;
                double end = curve.EndParam;
                const int Count = 48;
                for (int i = 0; i <= Count; i++)
                {
                    if (curve.Closed && i == Count)
                    {
                        break;
                    }

                    result.Add(new BulgePoint(Map(curve.GetPointAtParameter(start + ((end - start) * i / Count)), xf), 0));
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                result.Clear();
            }

            return result;
        }

        private static void AddHatch(Hatch hatch, Matrix3d xf, List<DoorSampleShape> result)
        {
            var loops = new List<List<BulgePoint>>();
            for (int i = 0; i < hatch.NumberOfLoops; i++)
            {
                HatchLoop loop = hatch.GetLoopAt(i);
                var points = new List<BulgePoint>();
                if (loop.IsPolyline)
                {
                    foreach (BulgeVertex vertex in loop.Polyline)
                    {
                        points.Add(new BulgePoint(Map(new Point3d(vertex.Vertex.X, vertex.Vertex.Y, 0), xf), Bulge(vertex.Bulge, xf)));
                    }
                }
                else
                {
                    foreach (Curve2d edge in loop.Curves)
                    {
                        switch (edge)
                        {
                            case LineSegment2d line:
                                points.Add(new BulgePoint(Map(new Point3d(line.StartPoint.X, line.StartPoint.Y, 0), xf), 0));
                                break;
                            case CircularArc2d arc:
                                double sweep = Math.Abs(arc.EndAngle - arc.StartAngle);
                                points.Add(new BulgePoint(Map(new Point3d(arc.StartPoint.X, arc.StartPoint.Y, 0), xf), Bulge(Math.Tan(sweep / 4) * (arc.IsClockWise ? -1 : 1), xf)));
                                break;
                            default:
                                Interval range = edge.GetInterval();
                                for (int k = 0; k < 16; k++)
                                {
                                    Point2d p = edge.EvaluatePoint(range.LowerBound + ((range.UpperBound - range.LowerBound) * k / 16));
                                    points.Add(new BulgePoint(Map(new Point3d(p.X, p.Y, 0), xf), 0));
                                }

                                break;
                        }
                    }
                }

                if (points.Count >= 3)
                {
                    loops.Add(points);
                }
            }

            if (loops.Count > 0)
            {
                // Góc hatch qua biến đổi (block lồng xoay / lật), tỉ lệ nhân hệ số phóng của block.
                Vector3d direction = new Vector3d(Math.Cos(hatch.PatternAngle), Math.Sin(hatch.PatternAngle), 0).TransformBy(xf);
                double factor = direction.Length > 1e-9 ? direction.Length : 1;
                result.Add(DoorSampleShape.Hatch(hatch.PatternName ?? string.Empty, loops, Math.Atan2(direction.Y, direction.X), hatch.PatternScale * factor));
            }
        }

        /// <summary>Kiểu nét có gạch (HIDDEN, DASHED…) — kể cả theo layer / theo block.</summary>
        private static bool Hidden(Transaction tr, Entity entity, ObjectId blockLinetype)
        {
            ObjectId linetype = LinetypeOf(tr, entity, blockLinetype);
            return !linetype.IsNull && tr.GetObject(linetype, OpenMode.ForRead) is LinetypeTableRecord record && record.NumDashes > 1;
        }

        private static ObjectId LinetypeOf(Transaction tr, Entity entity, ObjectId blockLinetype)
        {
            string name = entity.Linetype ?? string.Empty;
            if (string.Equals(name, "ByBlock", StringComparison.OrdinalIgnoreCase))
            {
                return blockLinetype;
            }

            if (string.Equals(name, "ByLayer", StringComparison.OrdinalIgnoreCase))
            {
                return tr.GetObject(entity.LayerId, OpenMode.ForRead) is LayerTableRecord layer ? layer.LinetypeObjectId : ObjectId.Null;
            }

            return entity.LinetypeId;
        }

        private static Vector2 Map(Point3d point, Matrix3d xf)
        {
            Point3d p = point.TransformBy(xf);
            return new Vector2(p.X, p.Y);
        }

        /// <summary>Biến đổi lật gương (bản chèn scale âm) đảo chiều cung.</summary>
        private static double Bulge(double bulge, Matrix3d xf)
        {
            Vector3d x = Vector3d.XAxis.TransformBy(xf);
            Vector3d y = Vector3d.YAxis.TransformBy(xf);
            return (x.X * y.Y) - (x.Y * y.X) < 0 ? -bulge : bulge;
        }

        private static double Flip(Vector3d normal) => normal.Z < 0 ? -1 : 1;
    }
}
