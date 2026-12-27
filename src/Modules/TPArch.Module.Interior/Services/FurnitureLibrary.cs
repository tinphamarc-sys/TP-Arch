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
    /// <summary>
    /// Thư viện đồ nội thất (R4b): đồ dựng sẵn (<see cref="FurnitureRules.Catalog"/>), file .dwg trong
    /// <c>TP Arch › Thư viện › Nội thất</c> (mỗi file = một món; điểm gốc = GIỮA CẠNH SÁT TƯỜNG, mặt trước hướng +Y), block có sẵn trong bản vẽ.
    /// </summary>
    internal static class FurnitureLibrary
    {
        /// <summary>Mọi món chọn được: đồ dựng sẵn + file thư viện (<see cref="FurnitureDisk"/>) + block trong bản vẽ.</summary>
        public static List<FurnitureChoice> Choices(Database? db)
        {
            List<FurnitureChoice> result = FurnitureDisk.Choices();
            if (db != null)
            {
                try
                {
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction()) // chỉ đọc, chạy cả khi bấm chọn đồ (AGENTS mục 20)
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

                            result.Add(new FurnitureChoice(FurnitureSource.Drawing, block.Name, block.Name, "Block trong bản vẽ", 0, 0) { Rooms = new[] { FurnitureRooms.Drawing } });
                        }

                        tr.Commit();
                    }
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
            string canonical = FurnitureAdoption.FileBlock(fileName);
            (string blockName, string? existing) = db.Run(tr =>
            {
                ObjectId found = ToolBlocks.Find(tr, db, canonical);
                return (ToolBlocks.Real(tr, db, canonical), found.IsNull ? null : ((BlockTableRecord)tr.GetObject(found, OpenMode.ForRead)).Name);
            });
            if (existing != null)
            {
                return existing;
            }

            string path = Path.Combine(FurnitureDisk.Folder, fileName);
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

        /// <summary>Block định nghĩa của đồ theo mặt đang vẽ (<see cref="Furniture.View"/>) — đồ dựng sẵn, mẫu ba mặt: tạo theo cỡ nếu chưa có. Gọi trong transaction. Không có → ObjectId.Null.</summary>
        /// <param name="model">Mẫu ba mặt của món (thư viện, hoặc <see cref="ModelOf"/> của block đang dùng).</param>
        public static ObjectId EnsureBlock(Transaction tr, Database db, Furniture item, string? blockName, FurnitureModel? model = null)
        {
            bool sampled = item.Source == FurnitureSource.File && model != null && !model.Loose;
            if (!sampled && item.Source != FurnitureSource.Builtin)
            {
                return blockName != null ? ToolBlocks.Find(tr, db, blockName) : ObjectId.Null; // tên gốc / tên theo mã dự án (27/11); file .dwg thường, block của bạn: mặt nào cũng là chính block đó
            }

            if (item.View != FurnitureView.Plan)
            {
                return EnsureFaceBlock(tr, db, item, sampled ? model : null);
            }

            if (sampled)
            {
                return EnsureModelBlock(tr, db, item, model!);
            }

            string name = FurnitureRules.BlockName(item.Key, item.Width, item.Depth);
            ObjectId existing = ToolBlocks.Find(tr, db, name);
            if (!existing.IsNull)
            {
                EnsureAttributes(tr, db, existing); // block dựng sẵn vẽ trước I6: thêm thuộc tính ẩn
                return existing;
            }

            BlockTableRecord block = NewBlock(tr, db, name);
            foreach (Entity entity in Entities(FurnitureRules.Shape(item.Key, item.Width, item.Depth)))
            {
                AddByBlock(tr, db, block, entity);
            }

            ToolBlocks.AddAttributeDefinitions(tr, db, block.ObjectId, FurnitureAttributeTags.All, Point3d.Origin);
            return block.ObjectId;
        }

        private static BlockTableRecord NewBlock(Transaction tr, Database db, string name)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = ToolBlocks.Real(tr, db, name), Origin = Point3d.Origin };
            table.Add(block);
            tr.AddNewlyCreatedDBObject(block, true);
            return block;
        }

        /// <summary>
        /// Mặt đứng / mặt bên của món, đáy ở y = 0 (spec ui/draw-any-view.md mục 11). Không mang thuộc tính đồ: chỉ hình trên mặt bằng được đếm. Mẫu ba mặt đi kèm block như ở mặt bằng.
        /// </summary>
        private static ObjectId EnsureFaceBlock(Transaction tr, Database db, Furniture item, FurnitureModel? model)
        {
            string name = FurnitureFaceRules.BlockName(item, item.View, model);
            ObjectId existing = ToolBlocks.Find(tr, db, name);
            if (!existing.IsNull)
            {
                return existing;
            }

            double height = FurnitureFaceRules.HeightOf(item.Height, model);
            BlockTableRecord block = NewBlock(tr, db, name);
            if (model != null)
            {
                SampleDwg.AddShapes(tr, db, block, FurnitureFaceRules.Figure(model, item.View, item.Width, item.Depth, height), byBlock: true);
                EnvelopeStore.WriteKey(tr, block, FurnitureModelStorage.Key, FurnitureModelStorage.Serializer.Wrap(model));
                return block.ObjectId;
            }

            foreach (Entity entity in Entities(FurnitureFaceRules.Shape(item.Key, item.View, item.Width, item.Depth, height)))
            {
                AddByBlock(tr, db, block, entity);
            }

            return block.ObjectId;
        }

        /// <summary>
        /// Mặt bằng của mẫu ở đúng cỡ món, thành một block (nét theo màu / layer của bản chèn, thuộc tính ẩn như đồ dựng sẵn). Dữ liệu ba mặt đi kèm định nghĩa block → đổi cỡ được cả khi máy không có
        /// file thư viện. Mẫu trong thư viện đổi hình → tên block khác, đồ đã đặt giữ hình cũ.
        /// </summary>
        private static ObjectId EnsureModelBlock(Transaction tr, Database db, Furniture item, FurnitureModel model)
        {
            string name = FurnitureModelRules.BlockName(item.Key, model, item.Width, item.Depth);
            ObjectId existing = ToolBlocks.Find(tr, db, name);
            if (!existing.IsNull)
            {
                return existing;
            }

            BlockTableRecord block = NewBlock(tr, db, name);
            SampleDwg.AddShapes(tr, db, block, FurnitureModelRules.Figure(model, FurnitureView.Plan, item.Width, item.Depth, item.Height), byBlock: true);
            ToolBlocks.AddAttributeDefinitions(tr, db, block.ObjectId, FurnitureAttributeTags.All, Point3d.Origin);
            EnvelopeStore.WriteKey(tr, block, FurnitureModelStorage.Key, FurnitureModelStorage.Serializer.Wrap(model));
            return block.ObjectId;
        }

        /// <summary>Mẫu ba mặt ghi trong định nghĩa block; block thường / đồ dựng sẵn → null.</summary>
        public static FurnitureModel? ModelOf(Transaction tr, ObjectId blockId)
        {
            try
            {
                return !blockId.IsNull && EnvelopeStore.ReadKey(tr, tr.GetObject(blockId, OpenMode.ForRead), FurnitureModelStorage.Key) is DataEnvelope envelope
                    ? FurnitureModelStorage.Serializer.Unwrap(envelope)
                    : null;
            }
            catch (Exception)
            {
                return null; // dữ liệu hỏng / của bản mới hơn: coi như block thường
            }
        }

        /// <summary>Block này dựng từ mẫu ba mặt (không đọc dữ liệu, chỉ xem có hay không).</summary>
        public static bool HasModel(Transaction tr, ObjectId blockId) => !blockId.IsNull && tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord block
            && !block.ExtensionDictionary.IsNull && ((DBDictionary)tr.GetObject(block.ExtensionDictionary, OpenMode.ForRead)).Contains(FurnitureModelStorage.Key);

        private const int PictureBudget = 150; // ms mỗi giây cho hình thu nhỏ của block trong bản vẽ

        private static readonly Dictionary<string, FurnitureModel?> Pictures = new Dictionary<string, FurnitureModel?>(StringComparer.OrdinalIgnoreCase);
        private static readonly System.Diagnostics.Stopwatch PictureClock = new System.Diagnostics.Stopwatch();
        private static int _pictureTick;

        /// <summary>Hình thu nhỏ của block trong bản vẽ đang mở, đọc khi ô cần hiện và nhớ lại. Hết giờ của lượt này → null, lần hiện sau đọc tiếp.</summary>
        public static FurnitureModel? BlockPicture(string name)
        {
            if (Pictures.TryGetValue(name, out FurnitureModel? known))
            {
                return known;
            }

            if (unchecked(Environment.TickCount - _pictureTick) > 1000)
            {
                _pictureTick = Environment.TickCount;
                PictureClock.Reset();
            }

            Autodesk.AutoCAD.ApplicationServices.Document? doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            if (doc is null || PictureClock.ElapsedMilliseconds > PictureBudget)
            {
                return null;
            }

            PictureClock.Start();
            try
            {
                return Pictures[name] = doc.ReadOnly(tr =>
                {
                    var table = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                    return table.Has(name) ? FurnitureModelDwg.Picture(tr, table[name]) : null;
                });
            }
            catch (Exception)
            {
                return Pictures[name] = null; // block đọc không được: khung chung
            }
            finally
            {
                PictureClock.Stop();
            }
        }

        /// <summary>Vào lệnh Đặt đồ / đổi bản vẽ: block có thể đã sửa.</summary>
        public static void ForgetPictures() => Pictures.Clear();

        /// <summary>Nét của hình dựng sẵn thành đối tượng AutoCAD chuẩn: khung = polyline kín, bầu dục = Ellipse.</summary>
        private static IEnumerable<Entity> Entities(FurnitureShape shape)
        {
            foreach ((IReadOnlyList<Vector2> points, bool closed) in shape.Paths)
            {
                yield return EntityFactory.CreatePolyline(points, closed);
            }

            foreach (Segment2 line in shape.Lines)
            {
                yield return EntityFactory.CreateLine(line);
            }

            foreach ((Vector2 center, double radius) in shape.Circles)
            {
                yield return new Circle(center.ToPoint3d(), Vector3d.ZAxis, radius);
            }

            foreach (FurnitureCurve c in shape.Curves)
            {
                Point3d center = c.Center.ToPoint3d();
                if (Math.Abs(c.RadiusX - c.RadiusY) < 0.01)
                {
                    yield return c.IsFull ? new Circle(center, Vector3d.ZAxis, c.RadiusX) : (Entity)new Arc(center, c.RadiusX, c.Start, c.End);
                    continue;
                }

                // Trục lớn của Ellipse phải là bán kính dài hơn: cao hơn rộng → trục lớn theo Y, góc lùi 90°.
                bool tall = c.RadiusY > c.RadiusX;
                Vector3d major = tall ? new Vector3d(0, c.RadiusY, 0) : new Vector3d(c.RadiusX, 0, 0);
                double ratio = tall ? c.RadiusX / c.RadiusY : c.RadiusY / c.RadiusX, shift = tall ? Math.PI / 2 : 0;
                yield return c.IsFull
                    ? new Ellipse(center, Vector3d.ZAxis, major, ratio, 0, 2 * Math.PI)
                    : new Ellipse(center, Vector3d.ZAxis, major, ratio, c.Start - shift, c.End - shift);
            }
        }

        /// <summary>Block đồ dựng sẵn vẽ bằng bản cũ thiếu thuộc tính ẩn (mã, cao, cách sàn…) → thêm phần thiếu. Block thư viện / của bạn giữ nguyên.</summary>
        private static void EnsureAttributes(Transaction tr, Database db, ObjectId blockId)
        {
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (block.HasAttributeDefinitions)
            {
                foreach (ObjectId id in block)
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition)
                    {
                        have.Add(definition.Tag);
                    }
                }
            }

            List<(string Tag, string Prompt)> missing = FurnitureAttributeTags.All.Where(a => !have.Contains(a.Tag)).ToList();
            if (missing.Count > 0)
            {
                ToolBlocks.AddAttributeDefinitions(tr, db, blockId, missing, Point3d.Origin);
            }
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
                if (tr.GetObject(id, OpenMode.ForRead) is Entity entity && !(entity is AttributeDefinition { Invisible: true }))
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

        /// <summary>File thư viện (đường dẫn tương đối) ứng với block <c>TPA_NTF_…</c> (<see cref="ImportFile"/>); không thấy → null.</summary>
        public static string? FileForBlock(string blockName)
        {
            return FurnitureDisk.Files.FirstOrDefault(f => FurnitureAdoption.IsFromFile(blockName, f));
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

        /// <summary>
        /// Ghi dữ liệu + thuộc tính (nếu block có ATTDEF) + vân tay lên block đồ (gọi sau mọi lần sửa đồ bằng tool). Hình trên mặt cắt / mặt đứng: chỉ ghi dữ liệu, loại riêng — bảng thống kê, so bản đối tác
        /// không đếm nó thành một món nữa.
        /// </summary>
        public static void Save(Transaction tr, BlockReference reference, Furniture item)
        {
            if (item.View != FurnitureView.Plan)
            {
                EnvelopeStore.Write(tr, reference, FurnitureFaceStorage.Serializer.Wrap(item));
                return;
            }

            if (item.Source == FurnitureSource.Builtin || (item.Source == FurnitureSource.File && FurnitureLibrary.HasModel(tr, reference.BlockTableRecord)))
            {
                ToolBlocks.SetAttributes(tr, reference, InteriorObjects.FurnitureValues(item)); // file .dwg thường / block của bạn: giữ nguyên thuộc tính
            }

            EnvelopeStore.Write(tr, reference, FurnitureStorage.Serializer.Wrap(item));
            Fingerprints.Stamp(tr, reference, item.Id, BimKinds.Furniture);
        }

        public static ObjectId Layer(Transaction tr, Database db, ProjectSettings settings)
        {
            LayerDefinition definition = settings.FindLayer(LayerIds.Furniture) ?? LayerIds.FurnitureFallback;
            return SymbolTables.EnsureLayer(tr, db, definition);
        }

        /// <summary>Món trên MẶT BẰNG (món thật); hình trên mặt cắt / mặt đứng → null, xem <see cref="TryReadAny"/>.</summary>
        public static Furniture? TryRead(Transaction tr, DBObject obj) => Read(tr, obj, false);

        /// <summary>Món trên mặt bằng hoặc hình của món trên mặt cắt / mặt đứng (<see cref="Furniture.View"/>) — cho chọn, sửa, dời.</summary>
        public static Furniture? TryReadAny(Transaction tr, DBObject obj) => Read(tr, obj, true);

        private static Furniture? Read(Transaction tr, DBObject obj, bool faces)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            try
            {
                if (FurnitureStorage.IsFurniture(envelope))
                {
                    return FurnitureStorage.Serializer.Unwrap(envelope!);
                }

                if (!faces || !FurnitureFaceStorage.IsFace(envelope))
                {
                    return null;
                }

                Furniture face = FurnitureFaceStorage.Serializer.Unwrap(envelope!);
                face.View = face.View == FurnitureView.Plan ? FurnitureView.Front : face.View;
                return face;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Mọi món trên mặt bằng của không gian đang vẽ; <paramref name="faces"/> = kèm hình trên mặt cắt / mặt đứng.</summary>
        public static List<FurnitureItem> All(Transaction tr, Database db, bool faces = false)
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
                if (Read(tr, reference, faces) is Furniture item)
                {
                    result.Add(new FurnitureItem(id, item, reference.Position, reference.Rotation));
                }
            }

            return result;
        }
    }
}
