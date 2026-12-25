using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Đỉnh của polyline ↔ hình Core, và VÂN HÌNH (chuỗi đỉnh) để biết người dùng đã sửa polyline của tool chưa — dùng chung chỉ trần / len và cấu kiện vẽ trên mặt cắt.
    /// Sửa đỉnh NGAY TRÊN polyline đang có (không xóa vẽ lại): giữ màu, layer, nét in người dùng đã đổi.
    /// </summary>
    public static class PolylineShapes
    {
        /// <summary>Đỉnh đúng như trên bản vẽ (toạ độ bản vẽ, KHÔNG chia cung).</summary>
        public static List<Vector2> Vertices(Polyline polyline)
        {
            var points = new List<Vector2>(polyline.NumberOfVertices);
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point3d p = polyline.GetPoint3dAt(i);
                points.Add(new Vector2(p.X, p.Y));
            }

            return points;
        }

        /// <summary>Đỉnh + bulge (cung) của polyline.</summary>
        public static List<BulgePoint> Bulges(Polyline polyline)
        {
            var points = new List<BulgePoint>(polyline.NumberOfVertices);
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point2d p = polyline.GetPoint2dAt(i);
                points.Add(new BulgePoint(new Vector2(p.X, p.Y), polyline.GetBulgeAt(i)));
            }

            return points;
        }

        /// <summary>Đỉnh đúng như trên bản vẽ kèm bulge — như <see cref="Vertices"/>, cho hình có cạnh cong.</summary>
        public static List<BulgePoint> Loop(Polyline polyline)
        {
            int turn = polyline.Normal.Z < 0 ? -1 : 1; // bị lật (MIRROR3D…): cung cong ngược lại
            return Vertices(polyline).Select((p, i) => new BulgePoint(p, turn * polyline.GetBulgeAt(i))).ToList();
        }

        /// <summary>Có đoạn cung.</summary>
        public static bool HasArc(Polyline polyline) => polyline.HasBulges;

        /// <summary>Vân hình: đỉnh làm tròn 0,01 mm (+ bulge nếu là cung) + kín / hở.</summary>
        public static string Of(Polyline polyline) => Of(Bulges(polyline), polyline.Closed);

        /// <summary>Vân hình của một dãy điểm (thế đứng của block ghi bằng ba điểm — <see cref="TPArch.Core.Sections.SectionPose"/>).</summary>
        public static string Of(IEnumerable<BulgePoint> points, bool closed)
        {
            var sb = new StringBuilder(closed ? "c" : "o");
            foreach (BulgePoint p in points)
            {
                sb.Append(';').Append(Math.Round(p.Point.X, 2).ToString("0.##", CultureInfo.InvariantCulture))
                    .Append(',').Append(Math.Round(p.Point.Y, 2).ToString("0.##", CultureInfo.InvariantCulture));
                if (Math.Abs(p.Bulge) > 1e-6)
                {
                    sb.Append(',').Append(Math.Round(p.Bulge, 4).ToString("0.####", CultureInfo.InvariantCulture));
                }
            }

            return sb.ToString();
        }

        /// <summary>Đọc lại đỉnh từ vân hình — hình cũ của nét người dùng vừa kéo đi hoặc vừa xóa.</summary>
        public static List<Vector2> Parse(string? shape) => ParseBulges(shape).Select(p => p.Point).ToList();

        /// <summary>Đọc lại đỉnh kèm cung từ vân hình.</summary>
        public static List<BulgePoint> ParseBulges(string? shape)
        {
            var points = new List<BulgePoint>();
            foreach (string vertex in (shape ?? string.Empty).Split(';').Skip(1))
            {
                string[] parts = vertex.Split(',');
                if (parts.Length >= 2 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                    && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
                {
                    double bulge = 0;
                    if (parts.Length > 2)
                    {
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out bulge);
                    }

                    points.Add(new BulgePoint(new Vector2(x, y), bulge));
                }
            }

            return points;
        }

        /// <summary>Đặt lại MỌI đỉnh (toạ độ bản vẽ, đoạn thẳng) trên polyline đang có.</summary>
        public static void SetVertices(Polyline polyline, IReadOnlyList<Vector2> points) => SetLoop(polyline, points.Select(p => new BulgePoint(p, 0)).ToList());

        /// <summary>Như trên, kèm cung — hình đọc bằng <see cref="Loop"/>.</summary>
        public static void SetLoop(Polyline polyline, IReadOnlyList<BulgePoint> loop)
        {
            if (!polyline.Normal.IsEqualTo(Vector3d.ZAxis))
            {
                polyline.Normal = Vector3d.ZAxis; // bị lật (MIRROR3D…): SetPointAt nhận toạ độ theo pháp tuyến
            }

            SetBulges(polyline, loop);
        }

        public static void SetBulges(Polyline polyline, IReadOnlyList<BulgePoint> points)
        {
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                var p = new Point2d(points[i].Point.X, points[i].Point.Y);
                if (i < polyline.NumberOfVertices)
                {
                    polyline.SetPointAt(i, p);
                    polyline.SetBulgeAt(i, points[i].Bulge);
                }
                else
                {
                    polyline.AddVertexAt(i, p, points[i].Bulge, 0, 0);
                }
            }

            while (polyline.NumberOfVertices > n && polyline.NumberOfVertices > 2)
            {
                polyline.RemoveVertexAt(polyline.NumberOfVertices - 1);
            }
        }
    }
}
