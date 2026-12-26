using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Một tường đọc được từ bản vẽ.</summary>
    internal sealed class WallItem
    {
        public WallItem(ObjectId id, Wall wall)
        {
            Id = id;
            Wall = wall;
        }

        public ObjectId Id { get; }

        public Wall Wall { get; set; }
    }

    /// <summary>
    /// Chọn tường TP-Arch: nét tim (tường nét rời, ADR-0021), vùng gộp / hatch / nét trát của tường (→ tường của vùng — bấm: tường gần chỗ bấm), block tường cũ (I4).
    /// </summary>
    internal static class WallSelection
    {
        /// <summary>
        /// Hỏi người dùng chọn (bấm lần lượt, quét khung, Shift + bấm bỏ ra — <see cref="WallPicker"/>); trả theo thứ tự bấm, danh sách rỗng nếu ESC / không chọn được tường nào.
        /// </summary>
        /// <param name="with">Tường đã chọn ở câu hỏi trước (tường gốc khi gộp): tim vẫn sáng trong lúc chọn tiếp.</param>
        public static List<WallItem> Prompt(Editor ed, Transaction tr, string message, List<string> warnings, IReadOnlyList<WallItem>? with = null)
        {
            var options = new PromptSelectionOptions { MessageForAdding = message };
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT,LWPOLYLINE,HATCH,LINE") });
            ed.SetImpliedSelection(System.Array.Empty<ObjectId>()); // vùng chọn sẵn đã xét rồi: để lại thì GetSelection lấy luôn, không hỏi
            using (var picker = new WallPicker(ed, tr, warnings, with))
            {
                return picker.Walls(ed.GetSelection(options, filter));
            }
        }

        /// <summary>Mọi tường trong Model và các Layout (dùng cho "Áp dụng lại cho tường").</summary>
        public static List<WallItem> All(Transaction tr, Database db, List<string> warnings)
        {
            var walls = new List<WallItem>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            foreach (ObjectId blockId in table)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (!block.IsLayout && !GroupBlockSpaces.IsGroup(tr, blockId)) // + block nhóm (ADR-0022)
                {
                    continue;
                }

                foreach (ObjectId id in block)
                {
                    if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                    {
                        continue;
                    }

                    WallItem? item = TryRead(tr, id, warnings);
                    if (item != null)
                    {
                        walls.Add(item);
                    }
                }
            }

            return walls;
        }

        /// <summary>
        /// Như <see cref="TryRead"/> nhưng bấm lên BLOCK CỬA (cửa riêng, ADR-0011 I3) cũng được: trả về tường chứa cửa đó (điểm bấm vẫn nằm
        /// trên ô cửa → các lệnh tìm cửa theo điểm bấm như cũ).
        /// </summary>
        public static WallItem? TryReadPicked(Transaction tr, ObjectId id, List<string> warnings, Vector2? at = null) =>
            TryRead(tr, id, warnings) ?? TryReadOpening(tr, id, warnings)?.Item ?? RegionWalls(tr, id, warnings, at).FirstOrDefault();

        /// <summary>
        /// Đối tượng của vùng gộp (polyline biên / lỗ, hatch, nét trát — ADR-0021) → các tường của vùng trong cùng không gian; có <paramref name="at"/> → tường gần điểm đó nhất đứng đầu.
        /// Không phải → rỗng. Đọc nhiều đối tượng một lúc → dùng chung một <see cref="RegionWallReader"/>.
        /// </summary>
        public static List<WallItem> RegionWalls(Transaction tr, ObjectId id, List<string> warnings, Vector2? at)
        {
            List<WallItem> walls = new RegionWallReader(tr, warnings).Of(id);
            return at is Vector2 point ? walls.OrderBy(w => WallPicks.Distance(w.Wall, point)).ToList() : walls;
        }

        /// <summary>Nét của chính tool tường (nét tim, vùng gộp, hatch, nét trát — ADR-0021): lệnh "nét CAD → tường" phải bỏ qua, không tạo tường chồng tường.</summary>
        public static bool IsToolEntity(Transaction tr, DBObject obj) => WallEntities.IsWall(tr, obj) || WallEntities.RegionTag(obj) != null || SeenLines.IsSeen(obj);

        /// <summary>Block cửa → (tường chứa nó, mã lỗ mở); null nếu không phải block cửa / tường không còn / cửa không còn trong tường.</summary>
        public static (WallItem Item, string OpeningId)? TryReadOpening(Transaction tr, ObjectId id, List<string> warnings)
        {
            if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference door) || door.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, door);
            if (!OpeningRefStorage.IsOpeningRef(envelope))
            {
                return null;
            }

            OpeningRef link;
            try
            {
                link = OpeningRefStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }

            if (!door.Database.TryGetObjectId(new Handle(link.WallHandle), out ObjectId wallId))
            {
                return null;
            }

            WallItem? item = TryRead(tr, wallId, warnings);
            if (item is null || item.Wall.Id != link.WallId || item.Wall.Openings.All(o => o.Id != link.OpeningId))
            {
                return null;
            }

            return (item, link.OpeningId);
        }

        public static WallItem? TryRead(Transaction tr, ObjectId id, List<string> warnings)
        {
            if (id.IsNull || id.IsErased)
            {
                return null;
            }

            DBObject obj = tr.GetObject(id, OpenMode.ForRead);
            try
            {
                return WallReader.TryRead(tr, obj, out Wall wall) ? new WallItem(id, wall) : null;
            }
            catch (InvalidDataException ex)
            {
                warnings.Add($"Bỏ qua một tường không đọc được: {ex.Message}");
                return null;
            }
        }
    }
}
