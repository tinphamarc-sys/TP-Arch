using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Đọc dữ liệu tường từ BlockReference. Người dùng có thể MOVE / ROTATE / MIRROR tường bằng lệnh AutoCAD:
    /// phép biến đổi của BlockReference được "gộp" vào đường vẽ ở đây, lần vẽ lại sau đặt BlockReference về gốc.
    /// </summary>
    internal static class WallReader
    {
        /// <summary>False nếu đối tượng không phải tường TP-Arch. Ném <see cref="InvalidDataException"/> nếu dữ liệu hỏng / mới hơn.</summary>
        public static bool TryRead(Transaction tr, DBObject obj, out Wall wall)
        {
            wall = null!;
            if (!(obj is BlockReference reference))
            {
                return false;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!WallStorage.IsWall(envelope))
            {
                return false;
            }

            wall = WallStorage.Serializer.Unwrap(envelope!);
            ApplyTransform(wall, reference.BlockTransform);
            return true;
        }

        /// <summary>Đối tượng có mang dữ liệu tường không (không giải mã JSON — dùng để lọc nhanh).</summary>
        public static bool IsWall(Transaction tr, DBObject obj) =>
            obj is BlockReference reference && WallStorage.IsWall(EnvelopeStore.Read(tr, reference));

        private static void ApplyTransform(Wall wall, Matrix3d transform)
        {
            if (transform.IsEqualTo(Matrix3d.Identity))
            {
                return;
            }

            // MIRROR đảo chiều trái / phải → Core đảo chiều đường vẽ (cửa, chỗ nối đổi theo) để mép trái vẫn đúng phía.
            CoordinateSystem3d cs = transform.CoordinateSystem3d;
            bool mirrored = cs.Xaxis.CrossProduct(cs.Yaxis).DotProduct(Vector3d.ZAxis) < 0;
            WallTransform.Apply(wall, p => new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2(), mirrored);
        }
    }
}
