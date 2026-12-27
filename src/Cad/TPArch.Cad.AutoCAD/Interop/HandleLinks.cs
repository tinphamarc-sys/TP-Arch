using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Handle mà tường, nét biên, hatch, cửa, cột, đồ ghi về chính nó và về nhau. Tool nhận ra bản chép nhờ handle ghi khác handle thật; món vừa sang handle khác mà VẪN LÀ nó (EXPLODE khối tầng) phải
    /// đổi mọi chỗ ghi (<see cref="Follow"/>), không thì tường không thấy cửa của mình và vẽ thêm một cửa đè lên cửa cũ.
    /// </summary>
    public static class HandleLinks
    {
        /// <summary>Handle lúc tool vẽ ghi trên <paramref name="obj"/>; 0 = không ghi (nét của người dùng).</summary>
        public static long SelfOf(Transaction tr, DBObject obj) =>
            Fingerprints.Read(tr, obj)?.Handle ?? WallEntities.RegionLoopTag(obj)?.Self ?? WallEntities.Drawn(obj)?.Self ?? 0;

        /// <summary>Mọi handle ghi trên <paramref name="piece"/> đổi theo <paramref name="moved"/>. Chỗ đứng, hình lúc tool vẽ giữ nguyên: người dùng đã dời nó thì vẫn đọc ra là dời.</summary>
        public static void Follow(Transaction tr, Entity piece, HandleMap moved)
        {
            Fingerprints.Relink(tr, piece, moved);
            WallEntities.Relink(tr, piece, moved);
            if (piece is Curve)
            {
                if (WallEntities.ReadRaw(tr, piece) is Wall wall && moved.Apply(wall.OpeningRefs))
                {
                    EnvelopeStore.Write(tr, piece, WallStorage.Serializer.Wrap(wall));
                }

                return;
            }

            if (!(piece is BlockReference door))
            {
                return;
            }

            if (FreeDoorEntities.ReadMark(door) is RawDoorMark mark && moved.Has(mark.Self))
            {
                mark.Self = moved.Of(mark.Self);
                FreeDoorEntities.WriteMark(tr, tr.ForWriting(door), mark);
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, door);
            if (!OpeningRefStorage.IsOpeningRef(envelope))
            {
                return;
            }

            try
            {
                OpeningRef link = OpeningRefStorage.Serializer.Unwrap(envelope!);
                if (moved.Has(link.WallHandle))
                {
                    link.WallHandle = moved.Of(link.WallHandle);
                    EnvelopeStore.Write(tr, door, OpeningRefStorage.Serializer.Wrap(link));
                }
            }
            catch (System.IO.InvalidDataException)
            {
                // Dữ liệu cửa hỏng: để nguyên, đồng bộ cửa sẽ báo.
            }
        }
    }
}
