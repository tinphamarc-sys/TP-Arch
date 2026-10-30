using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Bim3d
{
    /// <summary>
    /// Lưới tam giác của một đối tượng 3D (mặt phẳng, mỗi tam giác ba đỉnh riêng + pháp tuyến mặt → bóng đổ phẳng như Revit / SketchUp). Thuần,
    /// cửa sổ 3D chuyển sang MeshGeometry3D của WPF. Test <c>Mesh3Tests</c>.
    /// </summary>
    public sealed class Mesh3
    {
        public List<Point3> Positions { get; } = new List<Point3>();

        public List<Point3> Normals { get; } = new List<Point3>();

        public List<int> Indices { get; } = new List<int>();

        public int TriangleCount => Indices.Count / 3;

        public bool IsEmpty => Indices.Count == 0;

        public void AddTriangle(Point3 a, Point3 b, Point3 c)
        {
            Point3 normal = (b - a).Cross(c - a).Normalized();
            if (normal.Length < 0.5)
            {
                return; // tam giác suy biến
            }

            AddTriangle(a, b, c, normal);
        }

        public void AddTriangle(Point3 a, Point3 b, Point3 c, Point3 normal)
        {
            int start = Positions.Count;
            Positions.Add(a);
            Positions.Add(b);
            Positions.Add(c);
            Normals.Add(normal);
            Normals.Add(normal);
            Normals.Add(normal);
            Indices.Add(start);
            Indices.Add(start + 1);
            Indices.Add(start + 2);
        }

        /// <summary>Tứ giác phẳng a-b-c-d (ngược chiều kim đồng hồ nhìn từ phía mặt ngoài).</summary>
        public void AddQuad(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        /// <summary>Đa giác phẳng nằm ngang ở cao độ <paramref name="z"/>; <paramref name="up"/> = mặt quay lên.</summary>
        public void AddCap(IReadOnlyList<Vector2> polygon, double z, bool up)
        {
            List<int> triangles = Triangulator.Triangulate(polygon);
            Point3 normal = up ? Point3.UnitZ : -Point3.UnitZ;
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                var a = new Point3(polygon[triangles[i]], z);
                var b = new Point3(polygon[triangles[i + 1]], z);
                var c = new Point3(polygon[triangles[i + 2]], z);
                if (up)
                {
                    AddTriangle(a, b, c, normal);
                }
                else
                {
                    AddTriangle(a, c, b, normal);
                }
            }
        }

        /// <summary>Lăng trụ đứng: đa giác mặt bằng × cao độ đáy → đỉnh (có đáy, đỉnh, mặt bên).</summary>
        public void AddPrism(IReadOnlyList<Vector2> footprint, double bottom, double top)
        {
            List<Vector2> ring = Polyline2.RemoveDuplicates(footprint ?? Array.Empty<Vector2>(), true);
            if (ring.Count < 3 || top - bottom < 1e-6 || Math.Abs(Polyline2.SignedArea(ring)) < 1e-6)
            {
                return;
            }

            if (Polyline2.SignedArea(ring) < 0)
            {
                ring.Reverse();
            }

            AddCap(ring, bottom, up: false);
            AddCap(ring, top, up: true);
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 p = ring[i];
                Vector2 q = ring[(i + 1) % ring.Count];
                if (p.DistanceTo(q) < 1e-6)
                {
                    continue;
                }

                AddQuad(new Point3(p, bottom), new Point3(q, bottom), new Point3(q, top), new Point3(p, top));
            }
        }

        /// <summary>
        /// Hộp theo khung cục bộ: gốc <paramref name="origin"/>, trục dọc <paramref name="u"/> (đơn vị), ngang = trái của u; dọc từ
        /// <paramref name="u0"/> → <paramref name="u1"/>, ngang <paramref name="v0"/> → <paramref name="v1"/>, cao <paramref name="z0"/> → <paramref name="z1"/>.
        /// </summary>
        public void AddBox(Vector2 origin, Vector2 u, double u0, double u1, double v0, double v1, double z0, double z1)
        {
            Vector2 v = u.PerpendicularLeft();
            var footprint = new List<Vector2>
            {
                origin + (u * u0) + (v * v0),
                origin + (u * u1) + (v * v0),
                origin + (u * u1) + (v * v1),
                origin + (u * u0) + (v * v1),
            };
            AddPrism(footprint, z0, z1);
        }

        public void Append(Mesh3 other)
        {
            if (other is null)
            {
                return;
            }

            int offset = Positions.Count;
            Positions.AddRange(other.Positions);
            Normals.AddRange(other.Normals);
            Indices.AddRange(other.Indices.Select(i => i + offset));
        }

        public Box3 Bounds()
        {
            Box3 box = Box3.Empty;
            foreach (Point3 p in Positions)
            {
                box = box.Include(p);
            }

            return box;
        }

        /// <summary>Thể tích (mm³) của lưới kín (định lý phân kỳ) — kiểm tra trong test.</summary>
        public double Volume()
        {
            double sum = 0;
            for (int i = 0; i + 2 < Indices.Count; i += 3)
            {
                Point3 a = Positions[Indices[i]];
                Point3 b = Positions[Indices[i + 1]];
                Point3 c = Positions[Indices[i + 2]];
                sum += a.Dot(b.Cross(c));
            }

            return sum / 6;
        }

        /// <summary>Bản sao đã đổi toạ độ (dời / xoay mặt bằng).</summary>
        public Mesh3 Map(Func<Point3, Point3> point, Func<Point3, Point3> normal)
        {
            var copy = new Mesh3();
            copy.Positions.AddRange(Positions.Select(point));
            copy.Normals.AddRange(Normals.Select(normal));
            copy.Indices.AddRange(Indices);
            return copy;
        }
    }
}
