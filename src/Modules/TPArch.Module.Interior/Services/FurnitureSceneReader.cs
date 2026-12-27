using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Mọi thứ quanh đồ nội thất trong không gian đang vẽ (spec furniture-free-place): mặt HOÀN THIỆN của tường tool (cùng tầng, kể cả trong xref đã chuẩn hóa), cột, đồ đã đặt và cặp
    /// nét CAD của tường chưa chuẩn. Đọc MỘT lượt khi vào lệnh / khi cần số đo ảo; chỉ đọc.
    /// </summary>
    internal sealed class FurnitureSurroundings
    {
        private readonly List<FurnitureFace> _faces;
        private readonly List<(long Handle, PlacedFurniture Item)> _items;
        private readonly RawWallIndex _raw;

        private FurnitureSurroundings(List<FurnitureFace> faces, List<(long, PlacedFurniture)> items, RawWallIndex raw)
        {
            _faces = faces;
            _items = items;
            _raw = raw;
        }

        /// <summary>Cảnh để Core tính; <paramref name="except"/> = món đang sửa (không tính chính nó).</summary>
        public FurnitureScene Scene(long except = 0) => new FurnitureScene(_faces, _items.Where(i => i.Handle != except).Select(i => i.Item), _raw);

        public static FurnitureSurroundings Read(Transaction tr, Database db, string levelId)
        {
            var timer = new SyncTimer();
            bool model = db.CurrentSpaceId == SymbolUtilityServices.GetBlockModelSpaceId(db);
            var faces = new List<FurnitureFace>();
            void AddWalls(IEnumerable<Wall> walls)
            {
                foreach (Wall wall in walls)
                {
                    if (wall.LevelId.Length == 0 || levelId.Length == 0 || wall.LevelId == levelId) // như biên phòng (RoomRenderer.FaceLines)
                    {
                        faces.AddRange(FurnitureFaces.FromWall(wall));
                    }
                }
            }

            AddWalls(WallEntities.InSpace(tr, db.CurrentSpaceId).Select(w => w.Wall));
            if (model)
            {
                foreach (XrefModel xref in XrefModels.Read(tr, db).Where(x => x.OnLevel(levelId)))
                {
                    AddWalls(xref.Walls);
                    foreach (IReadOnlyList<Vector2> column in xref.ColumnOutlines)
                    {
                        AddColumn(faces, column);
                    }
                }
            }

            timer.Step("tuong");
            var items = new List<(long, PlacedFurniture)>();
            var boxes = new Dictionary<ObjectId, FurnitureBox?>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, db.CurrentSpaceId))
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                if (envelope is null)
                {
                    continue;
                }

                try
                {
                    if (FurnitureStorage.IsFurniture(envelope))
                    {
                        Furniture item = FurnitureStorage.Serializer.Unwrap(envelope);
                        if (Box(tr, item, reference.BlockTableRecord, boxes) is FurnitureBox box)
                        {
                            items.Add((id.Handle.Value, Placed(reference, box, item)));
                        }
                    }
                    else if (ColumnStorage.IsColumn(envelope))
                    {
                        Column column = ColumnStorage.Serializer.Unwrap(envelope);
                        if (column.LevelId.Length == 0 || levelId.Length == 0 || column.LevelId == levelId)
                        {
                            // Chỗ + góc thật của block (người dùng dời / xoay bằng lệnh AutoCAD).
                            column.X = reference.Position.X;
                            column.Y = reference.Position.Y;
                            column.Rotation = reference.Normal.Z < 0 ? -reference.Rotation : reference.Rotation;
                            AddColumn(faces, SectionSolids.FromColumn(column).Footprint);
                        }
                    }
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / bản mới hơn: bỏ qua đối tượng này.
                }
            }

            timer.Step("do");
            RawLines raw = model ? RawLines.Collect(tr, db) : RawLines.Empty();
            timer.Step("net");
            timer.Log("Đọc cảnh đặt đồ");
            return new FurnitureSurroundings(faces, items, raw.Index);
        }

        /// <summary>Khung của món theo toạ độ khối: đồ dựng sẵn = hình tham số (cạnh y = 0 áp tường; mặt đứng, mặt bên: đáy món); block = khung bao hình thật. Block rỗng → null.</summary>
        public static FurnitureBox? Box(Transaction tr, Furniture item, ObjectId blockId, Dictionary<ObjectId, FurnitureBox?>? cache = null)
        {
            if (item.Source == FurnitureSource.Builtin)
            {
                return FurnitureBox.Of(FurnitureFaceRules.Shape(item.Key, item.View, item.Width, item.Depth, FurnitureFaceRules.HeightOf(item.Height, null)));
            }

            if (cache != null && cache.TryGetValue(blockId, out FurnitureBox? known))
            {
                return known;
            }

            FurnitureBox? box = FurnitureLibrary.Extents(tr, blockId) is Extents3d e
                ? new FurnitureBox(e.MinPoint.X, e.MinPoint.Y, e.MaxPoint.X, e.MaxPoint.Y, e.MinPoint.Y)
                : (FurnitureBox?)null;
            if (cache != null)
            {
                cache[blockId] = box;
            }

            return box;
        }

        /// <summary>Bốn góc trên bản vẽ của món (kể cả xoay, lật, phóng bằng lệnh AutoCAD).</summary>
        /// <param name="item">Có → kèm đáy / đỉnh món (đồ khác độ cao không cản nhau).</param>
        public static PlacedFurniture Placed(BlockReference reference, FurnitureBox box, Furniture? item = null)
        {
            Matrix3d m = reference.BlockTransform;
            Vector2 At(double x, double y)
            {
                Point3d p = new Point3d(x, y, 0).TransformBy(m);
                return new Vector2(p.X, p.Y);
            }

            Vector2 origin = At(0, 0), side = At(1, 0) - origin;
            return new PlacedFurniture(
                new[] { At(box.X0, box.Y0), At(box.X1, box.Y0), At(box.X1, box.Y1), At(box.X0, box.Y1) },
                side.Length > 1e-6 ? side / side.Length : Vector2.UnitX, item?.Elevation ?? 0, Top(item));
        }

        /// <summary>Đỉnh món (mm trên sàn); chưa biết cao → 0 (coi như chiếm mọi độ cao).</summary>
        public static double Top(Furniture? item) => item != null && item.Height > 0 ? item.Elevation + item.Height : 0;

        private static void AddColumn(List<FurnitureFace> faces, IReadOnlyList<Vector2> outline)
        {
            if (outline.Count >= 3)
            {
                double size = Math.Min(outline.Max(p => p.X) - outline.Min(p => p.X), outline.Max(p => p.Y) - outline.Min(p => p.Y));
                faces.AddRange(FurnitureFaces.FromOutline(outline, Math.Max(1, size)));
            }
        }
    }
}
