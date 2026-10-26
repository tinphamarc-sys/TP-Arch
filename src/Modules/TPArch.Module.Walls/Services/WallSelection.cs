using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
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

        public Wall Wall { get; }
    }

    /// <summary>Chọn tường TP-Arch: lọc INSERT, bỏ qua block thường và đối tượng khác.</summary>
    internal static class WallSelection
    {
        /// <summary>Hỏi người dùng chọn; trả về danh sách rỗng nếu ESC / không chọn được tường nào.</summary>
        public static List<WallItem> Prompt(Editor ed, Transaction tr, string message, List<string> warnings)
        {
            var options = new PromptSelectionOptions { MessageForAdding = message };
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") });
            PromptSelectionResult result = ed.GetSelection(options, filter);
            var walls = new List<WallItem>();
            if (result.Status != PromptStatus.OK)
            {
                return walls;
            }

            foreach (ObjectId id in result.Value.GetObjectIds())
            {
                WallItem? item = TryRead(tr, id, warnings);
                if (item != null)
                {
                    walls.Add(item);
                }
            }

            return walls;
        }

        /// <summary>Mọi tường trong Model và các Layout (dùng cho "Áp dụng lại cho tường").</summary>
        public static List<WallItem> All(Transaction tr, Database db, List<string> warnings)
        {
            var walls = new List<WallItem>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId blockId in table)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (!block.IsLayout)
                {
                    continue;
                }

                foreach (ObjectId id in block)
                {
                    if (!id.ObjectClass.IsDerivedFrom(referenceClass))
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
        public static WallItem? TryReadPicked(Transaction tr, ObjectId id, List<string> warnings) =>
            TryRead(tr, id, warnings) ?? TryReadOpening(tr, id, warnings)?.Item;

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
