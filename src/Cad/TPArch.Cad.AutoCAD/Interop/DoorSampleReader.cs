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
    /// đường cong khác (chia điểm), hatch (vòng + tên mẫu), bung block lồng. Dim, bảng bỏ qua. Chữ / thuộc tính hiện / leader / ký hiệu tô đặc (solid 2D, polyline có bề rộng) chỉ đọc
    /// khi <c>notes</c> (quét chọn mẫu, đọc ngược BEDIT — 10/12 "giữ lại chữ và ký hiệu của người dùng"); ký hiệu cửa của đối tác chỉ lấy nét. Nét có kiểu nét đứt (kể cả theo layer)
    /// → nét khuất. CHỈ ĐỌC.
    /// </summary>
    public static class DoorSampleReader
    {
        private const int MaxDepth = 6;

        public static List<DoorSampleShape> Read(Transaction tr, IEnumerable<ObjectId> ids, bool notes = false)
        {
            var result = new List<DoorSampleShape>();
            foreach (ObjectId id in ids ?? Enumerable.Empty<ObjectId>())
            {
                if (!id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    Collect(tr, entity, Matrix3d.Identity, ObjectId.Null, result, 0, notes);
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
                Collect(tr, entity, transform, ObjectId.Null, result, 0, false);
            }

            return result;
        }

        private static void Collect(Transaction tr, Entity entity, Matrix3d xf, ObjectId blockLinetype, List<DoorSampleShape> result, int depth, bool notes)
        {
            if (!entity.Visible)
            {
                return;
            }

            bool hidden = Hidden(tr, entity, blockLinetype);
            switch (entity)
            {
                case AttributeDefinition _:
                    return; // ATTDEF: chữ mẫu của block, giá trị thật ở thuộc tính của bản chèn
                case DBText text when notes:
                    AddText(text.TextString, text, xf, text.Height, text.Rotation, result);
                    return;
                case MText paragraph when notes:
                    AddText(paragraph.Text, paragraph, xf, paragraph.TextHeight, paragraph.Rotation, result);
                    return;
                case Leader _ when notes && depth < MaxDepth:
                case MLeader _ when notes && depth < MaxDepth:
                    Exploded(tr, entity, xf, blockLinetype, result, depth, notes); // ký hiệu chỉ dẫn: nét + đầu mũi tên + chữ
                    return;
                case Solid solid when notes:
                    AddSolid(solid, xf, result);
                    return;
                case DBText _:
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
                            Collect(tr, inner, xf * reference.BlockTransform, inherited, result, depth + 1, notes);
                        }
                    }

                    if (notes)
                    {
                        foreach (ObjectId attributeId in reference.AttributeCollection)
                        {
                            if (!attributeId.IsErased && tr.GetObject(attributeId, OpenMode.ForRead) is AttributeReference attribute && !attribute.Invisible && attribute.Visible)
                            {
                                AddText(attribute.TextString, attribute, xf, attribute.Height, attribute.Rotation, result); // thuộc tính nằm sẵn trong hệ chứa bản chèn
                            }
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
                    if (notes)
                    {
                        AddWidths(polyline, xf, result); // mũi tên / nét dày vẽ bằng bề rộng polyline
                    }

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

        /// <summary>Chữ: tâm khung bao (qua biến đổi), cao theo hệ số phóng, góc theo hướng chữ sau biến đổi — lật gương vẫn đọc xuôi.</summary>
        private static void AddText(string? value, Entity entity, Matrix3d xf, double height, double rotation, List<DoorSampleShape> result)
        {
            string text = (value ?? string.Empty).Trim();
            if (text.Length == 0 || height <= 0)
            {
                return;
            }

            Point3d center;
            try
            {
                Extents3d box = entity.GeometricExtents;
                center = box.MinPoint + ((box.MaxPoint - box.MinPoint) / 2);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return; // chữ rỗng / không có khung bao
            }

            Vector3d up = Vector3d.YAxis.TransformBy(xf);
            Vector3d direction = new Vector3d(Math.Cos(rotation), Math.Sin(rotation), 0).TransformBy(xf);
            double angle = Math.Atan2(direction.Y, direction.X);
            if (Bulge(1, xf) < 0 && Math.Cos(angle) < -1e-6)
            {
                angle -= Math.PI; // block lật: giữ chữ đọc từ trái sang
            }

            result.Add(DoorSampleShape.Note(text, Map(center, xf), height * (up.Length > 1e-9 ? up.Length : 1), angle));
        }

        /// <summary>Solid 2D (đầu mũi tên, ký hiệu tô đặc) → vùng tô đặc.</summary>
        private static void AddSolid(Solid solid, Matrix3d xf, List<DoorSampleShape> result)
        {
            var points = new List<BulgePoint>();
            foreach (short k in new short[] { 0, 1, 3, 2 }) // thứ tự đỉnh solid: 0-1-3-2 là vòng
            {
                Vector2 p = Map(solid.GetPointAt(k), xf);
                if (points.Count == 0 || points[points.Count - 1].Point.DistanceTo(p) > 1e-6)
                {
                    points.Add(new BulgePoint(p, 0));
                }
            }

            if (points.Count >= 3 && points[0].Point.DistanceTo(points[points.Count - 1].Point) < 1e-6)
            {
                points.RemoveAt(points.Count - 1);
            }

            if (points.Count >= 3)
            {
                result.Add(DoorSampleShape.Hatch(DoorSampleShape.SolidPattern, new[] { points }));
            }
        }

        /// <summary>Đoạn thẳng polyline có bề rộng (đầu mũi tên vẽ bằng PLINE) → vùng tô đặc hình thang / tam giác; đoạn cong chỉ giữ nét tim.</summary>
        private static void AddWidths(Polyline polyline, Matrix3d xf, List<DoorSampleShape> result)
        {
            int n = polyline.NumberOfVertices;
            int count = polyline.Closed ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                double start = polyline.GetStartWidthAt(i);
                double end = polyline.GetEndWidthAt(i);
                if (Math.Max(start, end) <= 1e-6 || Math.Abs(polyline.GetBulgeAt(i)) > 1e-9)
                {
                    continue;
                }

                Point3d a = polyline.GetPoint3dAt(i);
                Point3d b = polyline.GetPoint3dAt((i + 1) % n);
                Vector3d along = b - a;
                if (along.Length < 1e-6)
                {
                    continue;
                }

                Vector3d side = polyline.Normal.CrossProduct(along).GetNormal();
                var points = new List<BulgePoint> { new BulgePoint(Map(a + (side * (start / 2)), xf), 0), new BulgePoint(Map(b + (side * (end / 2)), xf), 0) };
                if (end > 1e-6)
                {
                    points.Add(new BulgePoint(Map(b - (side * (end / 2)), xf), 0));
                }

                if (start > 1e-6)
                {
                    points.Add(new BulgePoint(Map(a - (side * (start / 2)), xf), 0));
                }

                if (points.Count >= 3)
                {
                    result.Add(DoorSampleShape.Hatch(DoorSampleShape.SolidPattern, new[] { points }));
                }
            }
        }

        /// <summary>Leader / MLeader: bung thành nét + đầu mũi tên + chữ rồi đọc từng phần (đối tượng bung không nằm trong bản vẽ — giải phóng sau khi đọc).</summary>
        private static void Exploded(Transaction tr, Entity entity, Matrix3d xf, ObjectId blockLinetype, List<DoorSampleShape> result, int depth, bool notes)
        {
            var parts = new DBObjectCollection();
            try
            {
                entity.Explode(parts);
                foreach (DBObject part in parts)
                {
                    if (part is Entity inner)
                    {
                        Collect(tr, inner, xf, blockLinetype, result, depth + 1, notes);
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không bung được — bỏ ký hiệu này, nét khác vẫn đọc.
            }
            finally
            {
                foreach (DBObject part in parts)
                {
                    part.Dispose();
                }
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
