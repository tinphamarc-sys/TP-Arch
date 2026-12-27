using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Đọc CỬA TỰ DO (10/12 — Core <see cref="FreeDoor"/>): block cửa tool đứng riêng, không thuộc tường, dữ liệu <see cref="FreeDoorStorage"/> trên chính bản chèn. Chỉ đọc —
    /// dùng chung cho module Tường (vẽ / mini panel) và module Dự án (Tag cửa, Bảng thống kê cửa).
    /// </summary>
    public static class FreeDoorEntities
    {
        /// <summary>XData của dấu cửa đứng riêng / cửa trên nét CAD (<see cref="RawDoorMark"/>).</summary>
        public const string MarkApp = "TPA_CUA_CAT";

        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        /// <summary>Dấu cắt của block cửa (kể cả block đã xóa — mở bằng openErased); không có → null.</summary>
        public static RawDoorMark? ReadMark(DBObject? obj)
        {
            if (!(obj is BlockReference))
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(MarkApp))
            {
                return data is null ? null : RawDoorMark.Decode(data.AsArray().Skip(1).Select(v => v.Value as string ?? string.Empty));
            }
        }

        /// <summary>Ghi dấu y như <paramref name="mark"/> lên block cửa (đã mở ghi).</summary>
        public static void WriteMark(Transaction tr, BlockReference reference, RawDoorMark mark)
        {
            SymbolTables.EnsureRegApp(tr, reference.Database, MarkApp);
            var values = new List<TypedValue> { new TypedValue((int)DxfCode.ExtendedDataRegAppName, MarkApp) };
            values.AddRange(mark.Encode().Select(s => new TypedValue((int)DxfCode.ExtendedDataAsciiString, s)));
            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                reference.XData = buffer;
            }
        }

        /// <summary>Dữ liệu cửa tự do của đối tượng; không phải cửa tự do → null.</summary>
        public static FreeDoor? Read(Transaction tr, DBObject? obj)
        {
            if (!(obj is BlockReference reference) || reference.ExtensionDictionary.IsNull)
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                return FreeDoorStorage.IsFreeDoor(envelope) ? FreeDoorStorage.Serializer.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null; // dữ liệu hỏng: coi như block thường
            }
        }

        public static FreeDoor? Read(Transaction tr, ObjectId id) =>
            id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass) ? null : Read(tr, tr.GetObject(id, OpenMode.ForRead));

        /// <summary>Tường mang ảo của cửa tự do MẶT BẰNG theo bản chèn (toạ độ bản vẽ — Core <see cref="FreeDoors.Placed"/>); không phải cửa tự do / mặt đứng, mặt cắt kéo ra từ ô mẫu → null.</summary>
        public static Wall? PlacedWall(Transaction tr, DBObject? obj) =>
            obj is BlockReference reference && Read(tr, reference) is FreeDoor door && FreeDoors.IsPlan(door) ? PlacedWall(reference, door) : null;

        /// <summary>Tường mang ảo của <paramref name="door"/> (đã đọc) theo bản chèn <paramref name="reference"/> của nó.</summary>
        public static Wall PlacedWall(BlockReference reference, FreeDoor door) =>
            FreeDoors.Placed(door, new TPArch.Core.Geometry.Vector2(reference.Position.X, reference.Position.Y), reference.Rotation, reference.ScaleFactors.X, reference.ScaleFactors.Y,
                reference.Handle.Value);

        /// <summary>Mọi cửa tự do ở Model + trong block nhóm tầng (đóng block giữ handle, toạ độ thật — <see cref="GroupBlockSpaces.ModelEntities"/>), kể cả mặt đứng / mặt cắt kéo ra từ ô mẫu (14/12 — vẽ lại cùng mã); đếm cửa thì lọc <see cref="FreeDoors.IsPlan"/>.</summary>
        public static List<(ObjectId Id, FreeDoor Door)> All(Transaction tr, Database db)
        {
            var result = new List<(ObjectId, FreeDoor)>();
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(tr, db))
            {
                if (Read(tr, id) is FreeDoor door)
                {
                    result.Add((id, door));
                }
            }

            return result;
        }
    }
}
