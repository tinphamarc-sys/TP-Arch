using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>Chuyển đổi giữa kiểu hình học của Core và của AutoCAD. Chỉ tồn tại ở lớp adapter.</summary>
    public static class GeometryConversions
    {
        public static Point2d ToPoint2d(this Vector2 v) => new Point2d(v.X, v.Y);

        public static Point3d ToPoint3d(this Vector2 v, double z = 0) => new Point3d(v.X, v.Y, z);

        public static Vector2 ToVector2(this Point2d p) => new Vector2(p.X, p.Y);

        public static Vector2 ToVector2(this Point3d p) => new Vector2(p.X, p.Y);

        /// <summary>Phép dời + xoay + lật + phóng trên mặt phẳng → ma trận AutoCAD (cao độ phóng cùng tỷ lệ: TransformBy chỉ nhận phóng đều).</summary>
        public static Matrix3d ToMatrix3d(this PlanarMap map)
        {
            Vector2 zero = map.Apply(Vector2.Zero), x = Angles.Direction(map.Turn) * map.Factor, y = Angles.Direction(map.Turn + (System.Math.PI / 2)) * (map.Mirrored ? -map.Factor : map.Factor);
            return new Matrix3d(new[] { x.X, y.X, 0, zero.X, x.Y, y.Y, 0, zero.Y, 0, 0, map.Factor, 0, 0, 0, 0, 1 });
        }

        /// <summary>Tư thế bản chèn nhìn trên mặt phẳng XY (chỗ, xoay, lật, tỷ lệ hai chiều).</summary>
        public static BlockPose ToPose(this BlockReference reference)
        {
            Matrix3d matrix = reference.BlockTransform;
            Vector3d x = Vector3d.XAxis.TransformBy(matrix), y = Vector3d.YAxis.TransformBy(matrix);
            return new BlockPose(reference.Position.ToVector2(), new Vector2(x.X, x.Y), new Vector2(y.X, y.Y));
        }

        /// <summary>Phép của một bản chèn (<c>BlockTransform</c>) nhìn trên mặt phẳng XY, đo quanh <paramref name="near"/>; hai chiều phóng khác nhau / nghiêng khỏi mặt phẳng → null.</summary>
        public static PlanarMap? ToPlanarMap(this Matrix3d matrix, Point3d near)
        {
            const double Reach = 1e5;
            return PlanarMap.Fit(new[] { near, near + (Vector3d.XAxis * Reach), near + (Vector3d.YAxis * Reach) }.Select(p => (p.ToVector2(), p.TransformBy(matrix).ToVector2())).ToList(), 0.001);
        }
    }
}
