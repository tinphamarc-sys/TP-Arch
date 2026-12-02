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
        /// <summary>Hỏi người dùng chọn; trả về danh sách rỗng nếu ESC / không chọn được tường nào.</summary>
        public static List<WallItem> Prompt(Editor ed, Transaction tr, string message, List<string> warnings)
        {
            var options = new PromptSelectionOptions { MessageForAdding = message };
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT,LWPOLYLINE,HATCH,LINE") });
            PromptSelectionResult result = ed.GetSelection(options, filter);
            var walls = new List<WallItem>();
            if (result.Status != PromptStatus.OK)
            {
                return walls;
            }

            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (SelectedObject selected in result.Value)
            {
                if (selected is null)
                {
                    continue;
                }

                Vector2? at = selected is PickPointSelectedObject pick ? pick.PickPoint.PointOnLine.ToVector2() : (Vector2?)null;
                foreach (WallItem item in TryReadAll(tr, selected.ObjectId, warnings, at))
                {
                    if (seen.Add(item.Wall.Id))
                    {
                        walls.Add(item);
                    }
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

        /// <summary>Tường của đối tượng: chính tường / tường chứa cửa / các tường của vùng gộp (bấm: chỉ tường gần chỗ bấm nhất).</summary>
        public static List<WallItem> TryReadAll(Transaction tr, ObjectId id, List<string> warnings, Vector2? at = null)
        {
            WallItem? direct = TryRead(tr, id, warnings) ?? TryReadOpening(tr, id, warnings)?.Item;
            if (direct != null)
            {
                return new List<WallItem> { direct };
            }

            List<WallItem> walls = RegionWalls(tr, id, warnings, at);
            return at.HasValue ? walls.Take(1).ToList() : walls;
        }

        /// <summary>
        /// Đối tượng của vùng gộp (polyline biên / lỗ, hatch, nét trát — ADR-0021) → các tường của vùng trong cùng không gian; có <paramref name="at"/> → tường có tim gần
        /// điểm đó nhất đứng đầu. Không phải → rỗng.
        /// </summary>
        public static List<WallItem> RegionWalls(Transaction tr, ObjectId id, List<string> warnings, Vector2? at)
        {
            var result = new List<WallItem>();
            if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(WallEntities.RegionTag(entity) is { } tag))
            {
                return result;
            }

            var space = (BlockTableRecord)tr.GetObject(entity.OwnerId, OpenMode.ForRead);
            HashSet<string>? ids = null;
            if (tag.WallId.Length > 0)
            {
                ids = new HashSet<string>(System.StringComparer.Ordinal) { tag.WallId }; // nét trát của một tường
            }
            else
            {
                // Hatch / lỗ: dữ liệu nằm trên polyline biên ngoài cùng tầng + khóa (chính nó, biên liên kết của hatch, hoặc biên bao quanh lỗ).
                foreach (ObjectId other in space)
                {
                    if (other.IsErased || !(tr.GetObject(other, OpenMode.ForRead) is Polyline outer) || !(WallEntities.RegionTag(outer) is { } outerTag)
                        || outerTag.Role != WallEntities.RoleOuter || outerTag.Level != tag.Level || outerTag.Key != tag.Key)
                    {
                        continue;
                    }

                    bool owns = other == id
                        || (entity is Hatch hatch && hatch.Associative && hatch.GetAssociatedObjectIds().Cast<ObjectId>().Contains(other))
                        || (tag.Role == WallEntities.RoleHole && outer.Bounds is Extents3d box && entity.Bounds is Extents3d inner && Contains(box, inner));
                    if (owns && WallEntities.ReadRegion(tr, outer) is WallRegionData data)
                    {
                        ids = new HashSet<string>(data.WallIds, System.StringComparer.Ordinal);
                        break;
                    }
                }
            }

            if (ids is null || ids.Count == 0)
            {
                return result;
            }

            foreach (ObjectId other in space)
            {
                if (other.IsErased || !(tr.GetObject(other, OpenMode.ForRead) is Curve))
                {
                    continue;
                }

                WallItem? item = TryRead(tr, other, warnings);
                if (item != null && ids.Contains(item.Wall.Id))
                {
                    result.Add(item);
                }
            }

            if (at is Vector2 point)
            {
                result = result.OrderBy(w => Distance(w.Wall, point)).ToList();
            }

            return result;
        }

        /// <summary>Nét của chính tool tường (nét tim, vùng gộp, hatch, nét trát — ADR-0021): lệnh "nét CAD → tường" phải bỏ qua, không tạo tường chồng tường.</summary>
        public static bool IsToolEntity(Transaction tr, DBObject obj) => WallEntities.IsWall(tr, obj) || WallEntities.RegionTag(obj) != null || SeenLines.IsSeen(obj);

        internal static double Distance(Wall wall, Vector2 point)
        {
            IReadOnlyList<Vector2> points = wall.Points;
            double best = double.MaxValue;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                best = System.Math.Min(best, new Segment2(points[i], points[i + 1]).DistanceTo(point));
            }

            if (wall.Closed && points.Count > 2)
            {
                best = System.Math.Min(best, new Segment2(points[points.Count - 1], points[0]).DistanceTo(point));
            }

            return best;
        }

        private static bool Contains(Extents3d outer, Extents3d inner) =>
            inner.MinPoint.X >= outer.MinPoint.X && inner.MinPoint.Y >= outer.MinPoint.Y && inner.MaxPoint.X <= outer.MaxPoint.X && inner.MaxPoint.Y <= outer.MaxPoint.Y;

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
