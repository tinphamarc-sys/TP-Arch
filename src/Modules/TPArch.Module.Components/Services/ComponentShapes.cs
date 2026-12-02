using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Hình thật của cấu kiện đọc từ block đang chèn (người dùng 02/12 — sửa tự do): người dùng sửa block cột thành block động rồi kéo, BEDIT / REFEDIT, SCALE… → tool nhận lại kích thước
    /// theo hình, không ép hình về dữ liệu. Chỉ đọc; nhớ trong giao dịch.
    /// </summary>
    internal static class ComponentShapes
    {
        /// <summary>Lệch dưới mức này (mm) coi như không đổi.</summary>
        private const double Same = 0.5;

        private static readonly ConditionalWeakTable<Transaction, Dictionary<ObjectId, LocalShape>> Caches = new ConditionalWeakTable<Transaction, Dictionary<ObjectId, LocalShape>>();

        /// <summary>Nét bao trong định nghĩa block (toạ độ block).</summary>
        internal sealed class LocalShape
        {
            /// <summary>Đa giác kín lớn nhất (cung chia dây cung); rỗng = không có.</summary>
            public List<Vector2> Outline { get; } = new List<Vector2>();

            /// <summary>Hình tròn lớn nhất (bán kính 0 = không có).</summary>
            public double Radius { get; set; }

            public Vector2 Center { get; set; }

            /// <summary>Số đối tượng không phải ATTDEF / hatch.</summary>
            public int Curves { get; set; }

            public int Hatches { get; set; }
        }

        public static LocalShape Read(Transaction tr, ObjectId blockId)
        {
            Dictionary<ObjectId, LocalShape> cache = Caches.GetValue(tr, _ => new Dictionary<ObjectId, LocalShape>());
            if (cache.TryGetValue(blockId, out LocalShape? known))
            {
                return known;
            }

            var shape = new LocalShape();
            double area = 0;
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity is AttributeDefinition)
                {
                    continue;
                }

                if (entity is Hatch)
                {
                    shape.Hatches++;
                    continue;
                }

                shape.Curves++;
                if (!entity.Visible)
                {
                    continue; // trạng thái ẩn của block động
                }

                if (entity is Circle circle && circle.Radius > shape.Radius)
                {
                    shape.Radius = circle.Radius;
                    shape.Center = circle.Center.ToVector2();
                }
                else if (entity is Polyline polyline && polyline.NumberOfVertices >= 3)
                {
                    var points = new List<Vector2>();
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        Vector2 a = polyline.GetPoint3dAt(i).ToVector2();
                        Vector2 b = polyline.GetPoint3dAt((i + 1) % polyline.NumberOfVertices).ToVector2();
                        points.AddRange(Math.Abs(polyline.GetBulgeAt(i)) > 1e-9 ? ArcFit.Densify(a, b, polyline.GetBulgeAt(i)).Where(p => !p.IsEqualTo(b)) : new List<Vector2> { a });
                    }

                    points = Polyline2.RemoveDuplicates(points, true);
                    bool closed = polyline.Closed || (polyline.NumberOfVertices > 3 && polyline.StartPoint.DistanceTo(polyline.EndPoint) < Same);
                    double size = Math.Abs(Polyline2.SignedArea(points));
                    if (closed && size > area)
                    {
                        area = size;
                        shape.Outline.Clear();
                        shape.Outline.AddRange(points);
                    }
                }
            }

            cache[blockId] = shape;
            return shape;
        }

        /// <summary>Định nghĩa vừa vẽ lại trong giao dịch này → đọc lại lần sau.</summary>
        public static void Forget(Transaction tr, ObjectId blockId)
        {
            if (Caches.TryGetValue(tr, out Dictionary<ObjectId, LocalShape>? cache))
            {
                cache.Remove(blockId);
            }
        }

        /// <summary>Định nghĩa khác hình tool vẽ (block động, thêm nét, dời gốc) → block của người dùng, vẽ lại không thay.</summary>
        public static bool IsUserBlock(Transaction tr, BlockReference reference)
        {
            if (reference.IsDynamicBlock)
            {
                return true;
            }

            LocalShape shape = Read(tr, reference.BlockTableRecord);
            if (shape.Outline.Count == 0 && shape.Radius <= 0)
            {
                return shape.Curves > 0;
            }

            Vector2 center = shape.Outline.Count > 0 ? Middle(shape.Outline) : shape.Center;
            return shape.Curves != 1 || shape.Hatches > 1 || center.Length > Same;
        }

        private static Vector2 Middle(IReadOnlyList<Vector2> points) =>
            new Vector2((points.Min(p => p.X) + points.Max(p => p.X)) / 2, (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2);

        /// <summary>
        /// Cột theo hình đang thấy: khác dữ liệu (kích thước, tâm) → chép vào <paramref name="column"/> và bỏ kiểu cũ (bộ vẽ tự tìm / tự tạo kiểu đúng kích thước). Hình không phải chữ nhật /
        /// tròn → chữ nhật bao.
        /// </summary>
        public static void Adopt(Transaction tr, BlockReference reference, Column column)
        {
            LocalShape shape = Read(tr, reference.BlockTableRecord);
            Matrix3d transform = reference.BlockTransform;
            Vector2 World(Vector2 p) => new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2();
            if (shape.Outline.Count == 0 && shape.Radius > 0)
            {
                Vector2 center = World(shape.Center);
                double diameter = 2 * World(shape.Center + new Vector2(shape.Radius, 0)).DistanceTo(center);
                if (column.Shape != ColumnShape.Round || Math.Abs(diameter - column.Width) > Same || center.DistanceTo(column.Center) > Same)
                {
                    Take(column, ColumnShape.Round, center, diameter, diameter, column.Rotation);
                }

                return;
            }

            if (shape.Outline.Count < 3 || (column.Shape == ColumnShape.Round && !reference.IsDynamicBlock && shape.Curves == 1))
            {
                return;
            }

            // Cạnh theo trục X của bản chèn; hình chữ nhật xoay trong block → theo cạnh của nó.
            List<Vector2> clean = TPArch.Core.Walls.WallFree.Clean(shape.Outline, 0.1);
            Vector2 u = new Vector2(1, 0);
            if (clean.Count == 4)
            {
                Vector2 e = (clean[1] - clean[0]).Normalized();
                Vector2 f = (clean[2] - clean[1]).Normalized();
                if (Math.Abs(e.Dot(f)) < 1e-3)
                {
                    u = Math.Abs(e.X) >= Math.Abs(f.X) ? e : f;
                    u = u.X < 0 ? -u : u;
                }
            }

            Vector2 v = u.PerpendicularLeft();
            double a0 = clean.Min(p => p.Dot(u)), a1 = clean.Max(p => p.Dot(u)), b0 = clean.Min(p => p.Dot(v)), b1 = clean.Max(p => p.Dot(v));
            Vector2 local = (u * ((a0 + a1) / 2)) + (v * ((b0 + b1) / 2));
            Vector2 at = World(local);
            Vector2 x = World(local + u) - at, y = World(local + v) - at;
            double width = (a1 - a0) * x.Length, depth = (b1 - b0) * y.Length;
            if (column.Shape == ColumnShape.Rectangle && Math.Abs(width - column.Width) <= Same && Math.Abs(depth - column.Depth) <= Same && at.DistanceTo(column.Center) <= Same
                && Math.Abs(u.Y) < 1e-6)
            {
                return;
            }

            Take(column, ColumnShape.Rectangle, at, width, depth, Math.Atan2(x.Y, x.X));
        }

        private static void Take(Column column, string shape, Vector2 center, double width, double depth, double rotation)
        {
            if (!(width > 1) || !(depth > 1))
            {
                return;
            }

            bool resized = column.Shape != shape || Math.Abs(width - column.Width) > Same || Math.Abs(depth - column.Depth) > Same;
            column.Center = center;
            column.Rotation = ColumnRules.NormalizeAngle(rotation);
            if (resized)
            {
                column.Shape = shape;
                column.Width = Math.Round(width, 1);
                column.Depth = Math.Round(depth, 1);
                column.TypeId = string.Empty; // kiểu đúng kích thước: ColumnRenderer tự tìm / tự tạo
            }
        }
    }
}
