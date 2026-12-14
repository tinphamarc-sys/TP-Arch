using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Đếm mọi cửa của bản vẽ cho bảng Mã cửa (spec docs/specs/walls/door-codes.md câu 2 — "Chia cột theo nguồn"): cửa trên tường + cửa tự do mặt bằng ở Model (File), trong
    /// block (Block, nhân số bản chèn), trong từng bản chèn xref (Xref). Hình mặt đứng / mặt cắt kéo ra không tính. Chỉ đọc (giao dịch của người gọi).
    /// </summary>
    internal static class DoorCodeCensus
    {
        /// <summary>Độ sâu block lồng tối đa khi nhân số bản chèn.</summary>
        private const int MaxDepth = 4;

        public static List<DoorCount> Collect(Transaction tr, Database db, List<string> warnings)
        {
            var counts = new List<DoorCount>();
            var inserts = new Dictionary<ObjectId, int>();
            foreach (WallItem item in WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)))
            {
                (DoorSource source, int times) = Where(tr, item.Id, inserts);
                counts.AddRange(item.Wall.Openings.Select(o => new DoorCount(o, source, times)));
            }

            foreach ((ObjectId id, FreeDoor door) in FreeDoorEntities.All(tr, db).Concat(NestedDoors.BlockFreeDoors(tr, db)))
            {
                if (FreeDoors.IsPlan(door))
                {
                    (DoorSource source, int times) = Where(tr, id, inserts);
                    counts.Add(new DoorCount(door.Opening, source, times));
                }
            }

            foreach (XrefModel model in XrefModels.ReadShared(tr, db))
            {
                counts.AddRange(model.DoorWalls.SelectMany(w => w.Openings).Select(o => new DoorCount(o, DoorSource.Xref)));
            }

            return counts;
        }

        /// <summary>
        /// Đối tượng ở Model / layout / block nhóm tầng của tool (mặt bằng đã đóng block — vẫn là "trong file") → File × 1; trong block thường → Block × số bản chèn của block đó.
        /// </summary>
        private static (DoorSource Source, int Times) Where(Transaction tr, ObjectId id, Dictionary<ObjectId, int> inserts)
        {
            ObjectId owner = tr.GetObject(id, OpenMode.ForRead).OwnerId;
            return GroupBlockSpaces.IsModelSpace(tr, owner)
                ? (DoorSource.File, 1)
                : (DoorSource.Block, InsertCount(tr, owner, MaxDepth, inserts));
        }

        /// <summary>Số lần block <paramref name="blockId"/> xuất hiện trên bản vẽ: bản chèn ở Model / layout + bản chèn trong block có tên (nhân dồn). Bản chèn trong block vô danh (hình chép của tool) không tính.</summary>
        private static int InsertCount(Transaction tr, ObjectId blockId, int depth, Dictionary<ObjectId, int> memo)
        {
            if (memo.TryGetValue(blockId, out int known))
            {
                return known;
            }

            memo[blockId] = 0; // chặn vòng lặp
            int count = 0;
            if (depth > 0 && tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord record)
            {
                foreach (ObjectId referenceId in References(tr, record))
                {
                    if (referenceId.IsErased || !(tr.GetObject(tr.GetObject(referenceId, OpenMode.ForRead).OwnerId, OpenMode.ForRead) is BlockTableRecord owner))
                    {
                        continue;
                    }

                    count += owner.IsLayout ? 1 : owner.IsAnonymous || owner.IsFromExternalReference ? 0 : InsertCount(tr, owner.ObjectId, depth - 1, memo);
                }
            }

            memo[blockId] = count;
            return count;
        }

        /// <summary>Bản chèn của block + của các bản <c>*U</c> nếu người dùng đã biến nó thành block động (bản chèn trỏ về <c>*U</c>).</summary>
        private static IEnumerable<ObjectId> References(Transaction tr, BlockTableRecord record)
        {
            foreach (ObjectId id in record.GetBlockReferenceIds(true, false))
            {
                yield return id;
            }

            if (!record.IsDynamicBlock)
            {
                yield break;
            }

            foreach (ObjectId anonymousId in record.GetAnonymousBlockIds())
            {
                if (anonymousId.IsErased || !(tr.GetObject(anonymousId, OpenMode.ForRead) is BlockTableRecord anonymous))
                {
                    continue;
                }

                foreach (ObjectId id in anonymous.GetBlockReferenceIds(true, false))
                {
                    yield return id;
                }
            }
        }
    }
}
