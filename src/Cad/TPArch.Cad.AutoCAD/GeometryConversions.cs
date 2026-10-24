using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>Chuyển đổi giữa kiểu hình học của Core và của AutoCAD. Chỉ tồn tại ở lớp adapter.</summary>
    public static class GeometryConversions
    {
        public static Point2d ToPoint2d(this Vector2 v) => new Point2d(v.X, v.Y);

        public static Point3d ToPoint3d(this Vector2 v, double z = 0) => new Point3d(v.X, v.Y, z);

        public static Vector2 ToVector2(this Point2d p) => new Vector2(p.X, p.Y);

        public static Vector2 ToVector2(this Point3d p) => new Vector2(p.X, p.Y);
    }
}
