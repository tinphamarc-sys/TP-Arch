using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Nét thấy tool chuẩn hóa từ nét đối tác (chốt 01/12): polyline thường trên layer theo loại (⚙ Tiêu chuẩn) + XData <see cref="App"/> ghi loại — đối tác sửa như nét
    /// thường; bấm vào → mini panel đổi loại nét (<see cref="SeenPanelHost"/>).
    /// </summary>
    internal static class SeenLines
    {
        public const string App = "TPA_NET_THAY";

        public static void Tag(Transaction tr, Entity entity, string kind)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, App);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, SeenLineKinds.Normalize(kind))))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Loại nét (seen / hidden / thin) nếu là nét thấy tool vẽ; null nếu không.</summary>
        public static string? KindOf(DBObject obj)
        {
            if (!(obj is Curve))
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(App))
            {
                string? kind = data?.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string).FirstOrDefault();
                return kind is null ? null : SeenLineKinds.Normalize(kind);
            }
        }

        public static bool IsSeen(DBObject obj) => KindOf(obj) != null;
    }
}
