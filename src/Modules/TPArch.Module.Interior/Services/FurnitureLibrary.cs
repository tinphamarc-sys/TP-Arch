using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Interop;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Một lựa chọn trên bảng nhỏ đặt đồ: nguồn + khóa + tên + nhóm + kích thước (đồ dựng sẵn đổi được kích thước).</summary>
    public sealed class FurnitureChoice
    {
        public FurnitureChoice(string source, string key, string name, string category, double width, double depth)
        {
            Source = source;
            Key = key;
            Name = name;
            Category = category;
            Width = width;
            Depth = depth;
        }

        public string Source { get; }

        public string Key { get; }

        public string Name { get; }

        public string Category { get; }

        public double Width { get; set; }

        public double Depth { get; set; }

        public bool IsBuiltin => Source == FurnitureSource.Builtin;

        public string Id => Source + ":" + Key;

        /// <summary>"Phòng ngủ · Giường đôi".</summary>
        public string Label => Category + " · " + Name;

        public string SizeText => IsBuiltin ? Width.ToString("0") + "×" + Depth.ToString("0") : "block";

        public override string ToString() => Label;
    }

    /// <summary>
    /// Thư viện đồ nội thất (R4b): đồ dựng sẵn (<see cref="FurnitureRules.Catalog"/>), file .dwg trong
    /// <c>TP Arch › Thư viện › Nội thất</c> (mỗi file = một món; điểm gốc = GIỮA CẠNH SÁT TƯỜNG, mặt trước hướng +Y), block có sẵn trong bản vẽ.
    /// </summary>
    internal static class FurnitureLibrary
    {
        public static string Folder =>
            TPArch.Core.Persistence.TpaFolder.FurnitureFolder;

        public static List<FurnitureChoice> Choices(Database? db)
        {
            var result = FurnitureRules.Catalog
                .Select(d => new FurnitureChoice(FurnitureSource.Builtin, d.Kind, d.Name, d.Category, d.Width, d.Depth)).ToList();
            try
            {
                if (Directory.Exists(Folder))
                {
                    foreach (string file in Directory.GetFiles(Folder, "*.dwg").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    {
                        result.Add(new FurnitureChoice(FurnitureSource.File, Path.GetFileName(file), Path.GetFileNameWithoutExtension(file),
                            "Thư viện cá nhân", 0, 0));
                    }
                }
            }
            catch (Exception)
            {
                // Không đọc được thư mục: bỏ qua.
            }

            if (db != null)
            {
                try
                {
                    db.Run(tr =>
                    {
                        var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        foreach (ObjectId id in table)
                        {
                            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                            if (block.IsLayout || block.IsAnonymous || block.IsFromExternalReference || block.IsDependent || GroupBlockSpaces.IsAnyGroup(tr, id)
                                || TPArch.Core.Interop.ToolBlockNames.IsTool(block.Name) || block.Name.StartsWith("A$", StringComparison.Ordinal)
                                || block.Name.StartsWith("_", StringComparison.Ordinal))
                            {
                                continue;
                            }

                            result.Add(new FurnitureChoice(FurnitureSource.Drawing, block.Name, block.Name, "Block trong bản vẽ", 0, 0));
                        }
                    });
                }
                catch (Exception)
                {
                    // Bản vẽ đang bận: chỉ hiện thư viện.
                }
            }

            return result;
        }

        /// <summary>
        /// Nạp file thư viện vào bản vẽ thành block "TPA_NTF_&lt;tên file&gt;" (chỉ lần đầu). Gọi NGOÀI transaction. Trả về tên block; lỗi → null.
        /// </summary>
        public static string? ImportFile(Database db, string fileName, List<string> warnings)
        {
            string canonical = "TPA_NTF_" + Clean(Path.GetFileNameWithoutExtension(fileName));
            (string blockName, string? existing) = db.Run(tr =>
            {
                ObjectId found = ToolBlocks.Find(tr, db, canonical);
                return (ToolBlocks.Real(tr, db, canonical), found.IsNull ? null : ((BlockTableRecord)tr.GetObject(found, OpenMode.ForRead)).Name);
            });
            if (existing != null)
            {
                return existing;
            }

            string path = Path.Combine(Folder, fileName);
            if (!File.Exists(path))
            {
                warnings.Add($"Không thấy file {path}.");
                return null;
            }

            try
            {
                using (var source = new Database(false, true))
                {
                    source.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    db.Insert(blockName, source, true);
                }

                return blockName;
            }
            catch (Exception ex)
            {
                warnings.Add($"Không nạp được {fileName}: {ex.Message}");
                return null;
            }
        }

        /// <summary>Block định nghĩa của đồ (đồ dựng sẵn: tạo nếu chưa có). Gọi trong transaction. Không có → ObjectId.Null.</summary>
        public static ObjectId EnsureBlock(Transaction tr, Database db, Furniture item, string? blockName)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (item.Source != FurnitureSource.Builtin)
            {
                return blockName != null ? ToolBlocks.Find(tr, db, blockName) : ObjectId.Null; // tên gốc / tên theo mã dự án (27/11)
            }

            string name = FurnitureRules.BlockName(item.Key, item.Width, item.Depth);
            ObjectId existing = ToolBlocks.Find(tr, db, name);
            if (!existing.IsNull)
            {
                EnsureAttributes(tr, db, existing); // block dựng sẵn vẽ trước I6: thêm thuộc tính ẩn
                return existing;
            }

            table.UpgradeOpen();
            var block = new BlockTableRecord { Name = ToolBlocks.Real(tr, db, name), Origin = Point3d.Origin };
            ObjectId blockId = table.Add(block);
            tr.AddNewlyCreatedDBObject(block, true);
            FurnitureShape shape = FurnitureRules.Shape(item.Key, item.Width, item.Depth);
            foreach (Segment2 line in shape.Lines)
            {
                AddByBlock(tr, db, block, EntityFactory.CreateLine(line));
            }

            foreach ((Vector2 center, double radius) in shape.Circles)
            {
                AddByBlock(tr, db, block, new Circle(center.ToPoint3d(), Vector3d.ZAxis, radius));
            }

            ToolBlocks.AddAttributeDefinitions(tr, db, blockId, FurnitureAttributeTags.All, Point3d.Origin);
            return blockId;
        }

        /// <summary>Block đồ dựng sẵn chưa có thuộc tính TEN / RONG / SAU → thêm (ẩn). Block thư viện / của bạn giữ nguyên.</summary>
        private static void EnsureAttributes(Transaction tr, Database db, ObjectId blockId)
        {
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            if (block.HasAttributeDefinitions)
            {
                return;
            }

            ToolBlocks.AddAttributeDefinitions(tr, db, blockId, FurnitureAttributeTags.All, Point3d.Origin);
        }

        /// <summary>Kích thước khung bao của block (mm): bề ngang theo X, sâu theo Y. Block rỗng → (0, 0).</summary>
        public static (double Width, double Depth) Size(Transaction tr, ObjectId blockId) =>
            Extents(tr, blockId) is Extents3d box ? (box.MaxPoint.X - box.MinPoint.X, box.MaxPoint.Y - box.MinPoint.Y) : (0, 0);

        /// <summary>Khung bao hình của block theo toạ độ khối; block rỗng → null.</summary>
        public static Extents3d? Extents(Transaction tr, ObjectId blockId)
        {
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            Extents3d? box = null;
            foreach (ObjectId id in block)
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    try
                    {
                        Extents3d e = entity.GeometricExtents;
                        if (box is null)
                        {
                            box = e;
                        }
                        else
                        {
                            Extents3d b = box.Value;
                            b.AddExtents(e);
                            box = b;
                        }
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Entity không có khung bao (vd. thuộc tính rỗng).
                    }
                }
            }

            return box;
        }

        private static void AddByBlock(Transaction tr, Database db, BlockTableRecord block, Entity entity)
        {
            entity.SetDatabaseDefaults(db);
            entity.Layer = "0";
            tr.AppendTo(block, entity);
            entity.ColorIndex = 0; // ByBlock: theo layer / màu của BlockReference
            entity.Linetype = "ByBlock";
            entity.LineWeight = LineWeight.ByBlock;
        }

        /// <summary>File thư viện (tên + đuôi) ứng với block <c>TPA_NTF_…</c> (<see cref="ImportFile"/>); không thấy → null.</summary>
        public static string? FileForBlock(string blockName)
        {
            try
            {
                if (!Directory.Exists(Folder))
                {
                    return null;
                }

                return Directory.GetFiles(Folder, "*.dwg")
                    .Select(Path.GetFileName)
                    .FirstOrDefault(f => string.Equals("TPA_NTF_" + Clean(Path.GetFileNameWithoutExtension(f)), TPArch.Core.Interop.ToolBlockNames.Canonical(blockName), StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Clean(string name)
        {
            char[] bad = { '<', '>', '/', '\\', '"', ':', ';', '?', '*', '|', ',', '=', '`' };
            return new string((name ?? string.Empty).Select(c => bad.Contains(c) ? '_' : c).ToArray());
        }
    }

    internal sealed class FurnitureItem
    {
        public FurnitureItem(ObjectId id, Furniture furniture, Point3d position, double rotation)
        {
            Id = id;
            Furniture = furniture;
            Position = position;
            Rotation = rotation;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public Furniture Furniture { get; }

        public Point3d Position { get; }

        public double Rotation { get; }
    }

    /// <summary>Đặt / đọc đồ nội thất (BlockReference + dữ liệu tpa.furniture, layer TPA_NOITHAT).</summary>
    internal static class FurnitureStore
    {
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, Furniture item, ObjectId blockId, Point3d position,
            double rotation) => Create(tr, db, settings, item, blockId, position, rotation, ObjectId.Null);

        /// <summary>Đặt đồ trong <paramref name="spaceId"/> (Null = không gian hiện tại) + thuộc tính (đồ dựng sẵn) + vân tay (ADR-0011 I6).</summary>
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, Furniture item, ObjectId blockId, Point3d position,
            double rotation, ObjectId spaceId, bool mirrored = false)
        {
            BlockReference reference = Reference(blockId, position, rotation, mirrored);
            reference.SetDatabaseDefaults(db);
            reference.LayerId = Layer(tr, db, settings);
            ObjectId id = spaceId.IsNull
                ? tr.AppendToCurrentSpace(db, reference)
                : tr.AppendTo((BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            Save(tr, reference, item);
            return id;
        }

        /// <summary>Bản chèn chưa vào bản vẽ (đặt thật + hình tạm khi rê): lật gương = tỷ lệ X −1, như MIRROR.</summary>
        public static BlockReference Reference(ObjectId blockId, Point3d position, double rotation, bool mirrored)
        {
            var reference = new BlockReference(position, blockId) { Rotation = rotation };
            if (mirrored)
            {
                reference.ScaleFactors = new Scale3d(-1, 1, 1);
            }

            return reference;
        }

        /// <summary>Ghi dữ liệu + thuộc tính (nếu block có ATTDEF) + vân tay lên block đồ (gọi sau mọi lần sửa đồ bằng tool).</summary>
        public static void Save(Transaction tr, BlockReference reference, Furniture item)
        {
            if (item.Source == FurnitureSource.Builtin)
            {
                ToolBlocks.SetAttributes(tr, reference, InteriorObjects.FurnitureValues(item)); // block thư viện / của bạn: giữ nguyên thuộc tính
            }

            EnvelopeStore.Write(tr, reference, FurnitureStorage.Serializer.Wrap(item));
            Fingerprints.Stamp(tr, reference, item.Id, BimKinds.Furniture);
        }

        public static ObjectId Layer(Transaction tr, Database db, ProjectSettings settings)
        {
            LayerDefinition definition = settings.FindLayer(LayerIds.Furniture) ?? LayerIds.FurnitureFallback;
            return SymbolTables.EnsureLayer(tr, db, definition);
        }

        public static Furniture? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!FurnitureStorage.IsFurniture(envelope))
            {
                return null;
            }

            try
            {
                return FurnitureStorage.Serializer.Unwrap(envelope!);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static List<FurnitureItem> All(Transaction tr, Database db)
        {
            var result = new List<FurnitureItem>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, db.CurrentSpaceId)) // + block nhóm (ADR-0022)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (TryRead(tr, reference) is Furniture item)
                {
                    result.Add(new FurnitureItem(id, item, reference.Position, reference.Rotation));
                }
            }

            return result;
        }
    }
}
