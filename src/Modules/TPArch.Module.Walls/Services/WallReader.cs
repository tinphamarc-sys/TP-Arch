using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Đọc dữ liệu tường từ đối tượng mang nó — nét tim (tường nét rời, ADR-0021) hoặc block tường cũ (I4). MOVE / ROTATE / MIRROR bằng lệnh AutoCAD được gộp vào đường
    /// vẽ ở đây (<see cref="WallEntities"/>); lần vẽ lại sau đặt lại mốc.
    /// </summary>
    internal static class WallReader
    {
        /// <summary>False nếu đối tượng không phải tường TP-Arch. Ném <see cref="System.IO.InvalidDataException"/> nếu dữ liệu hỏng / mới hơn.</summary>
        public static bool TryRead(Transaction tr, DBObject obj, out Wall wall) => WallEntities.TryRead(tr, obj, out wall);

        /// <summary>Đối tượng có mang dữ liệu tường không (không giải mã JSON — dùng để lọc nhanh).</summary>
        public static bool IsWall(Transaction tr, DBObject obj) => WallEntities.IsWall(tr, obj);
    }
}
