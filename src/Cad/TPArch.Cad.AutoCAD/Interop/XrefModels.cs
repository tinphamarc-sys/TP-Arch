using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// X5 (spec xref-normalize "Triển khai trên file tổng"): đọc cấu kiện tool (tường, cột, dầm, sàn) nằm trong các XREF đã tải của file tổng — toạ độ đổi theo bản chèn xref
    /// cấp ngoài cùng ở Model, tầng theo tầng đã nhớ của xref (NOD <see cref="XrefNormalize.Key"/>, câu 7). CHỈ ĐỌC (giao dịch mở / đóng trên database của xref), đọc một lần
    /// mỗi giao dịch của file tổng. Xref lồng xref, xref chưa tải / không tìm thấy, bản chèn tỷ lệ khác 1 → bỏ qua.
    /// </summary>
    public static class XrefModels
    {
        private static readonly ConditionalWeakTable<Transaction, List<XrefModel>> Caches = new ConditionalWeakTable<Transaction, List<XrefModel>>();

        private static readonly Autodesk.AutoCAD.Runtime.RXClass ReferenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));

        private static readonly Autodesk.AutoCAD.Runtime.RXClass CurveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));

        /// <summary>Mọi bản chèn xref (đã tải) ở Model của <paramref name="db"/> cùng cấu kiện tool của nó (toạ độ file tổng).</summary>
        public static IReadOnlyList<XrefModel> Read(Transaction tr, Database db)
        {
            if (tr is null || db is null)
            {
                return Array.Empty<XrefModel>();
            }

            if (Caches.TryGetValue(tr, out List<XrefModel>? cached))
            {
                return cached;
            }

            var result = new List<XrefModel>();
            try
            {
                if (HasXref(tr, db))
                {
                    Collect(tr, db, result);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Xref hỏng / đang tải lại: coi như không có.
            }

            Caches.Add(tr, result);
            return result;
        }

        /// <summary>Tường của mọi xref (toạ độ file tổng).</summary>
        public static IEnumerable<Wall> Walls(Transaction tr, Database db) => Read(tr, db).SelectMany(x => x.Walls);

        /// <summary>Tiền tố tên gốc block bọc xref (<see cref="Wrapper"/>).</summary>
        public const string WrapperPrefix = "TPA_TK_XREF_";

        /// <summary>
        /// Block bọc bản chèn xref (X5): định nghĩa gốc (0, 0) chứa MỘT bản chèn xref đúng chỗ của nó ở file tổng → toạ độ định nghĩa = toạ độ file tổng, chèn + XCLIP như block
        /// nhóm (ADR-0022 B4). Lỗi InvalidInput khi thử AutoCAD 2021 (02/12) là do hai đỉnh trùng liền kề của đường bao
        /// (đã bỏ ở <c>DetailRenderer.Clip</c>); chưa thử XCLIP thẳng lên bản chèn xref không bọc. Xref tải lại / đối tác gửi bản mới → hình trong block tự đổi theo; dời bản chèn xref ở file tổng → bản chèn trong block đặt lại khi vẽ lại bộ.
        /// </summary>
        public static ObjectId Wrapper(Transaction tr, Database db, XrefModel xref)
        {
            if (xref is null)
            {
                throw new ArgumentNullException(nameof(xref));
            }

            string stamp = "xref:" + string.Join(",", xref.Transform.ToArray().Select(v => Math.Round(v, 6).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            string name = WrapperPrefix + xref.Name;
            ObjectId id = ToolBlocks.Find(tr, db, name);
            if (!id.IsNull && string.Equals(((BlockTableRecord)tr.GetObject(id, OpenMode.ForRead)).Comments, stamp, StringComparison.Ordinal))
            {
                return id;
            }

            if (id.IsNull)
            {
                id = ToolBlocks.Create(tr, db, name, string.Empty);
            }

            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            foreach (ObjectId old in block.Cast<ObjectId>().ToList())
            {
                tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
            }

            var inner = new BlockReference(Point3d.Origin, xref.BlockId);
            inner.SetDatabaseDefaults(db);
            inner.BlockTransform = xref.Transform;
            inner.LayerId = db.LayerZero;
            block.AppendEntity(inner);
            tr.AddNewlyCreatedDBObject(inner, true);
            block.Comments = stamp;
            return id;
        }

        /// <summary>Bản vẽ có xref đã tải nào không (bảng block — không duyệt Model).</summary>
        public static bool HasXref(Transaction tr, Database db)
        {
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                var record = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (record.IsFromExternalReference && record.IsResolved)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Xref chứa cửa <paramref name="openingId"/> (mã ở file tổng) + cửa đó (bản chép, mã như trong xref); null = không có.</summary>
        public static (XrefModel Model, WallOpening Opening)? FindOpening(IEnumerable<XrefModel> models, string openingId)
        {
            foreach (XrefModel model in models)
            {
                if (model.Walls.SelectMany(w => w.Openings).FirstOrDefault(o => o.Id == openingId) is WallOpening placed)
                {
                    WallOpening opening = placed.Clone();
                    opening.Id = model.RawId(placed.Id);
                    return (model, opening);
                }
            }

            return null;
        }

        /// <summary>Xref chứa cấu kiện (tường / cửa / cột / dầm / sàn) mã <paramref name="id"/> ở file tổng; null = không phải cấu kiện xref.</summary>
        public static XrefModel? FindOwner(IEnumerable<XrefModel> models, string id) =>
            string.IsNullOrEmpty(id) ? null : models.FirstOrDefault(m => m.Walls.Any(w => w.Id == id || w.Openings.Any(o => o.Id == id)) || m.Solids.Any(g => g.Any(s => s.SourceId == id)));

        private static void Collect(Transaction tr, Database db, List<XrefModel> result)
        {
            XrefNormalizeSettings? memory = null;
            try
            {
                memory = EnvelopeStore.ReadNamed(tr, db, XrefNormalize.Key) is DataEnvelope envelope ? XrefNormalize.Serializer.Unwrap(envelope) : null;
            }
            catch (System.Exception)
            {
                memory = null; // dữ liệu nhớ hỏng: tầng giữ như trong xref
            }

            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            var contents = new Dictionary<ObjectId, (List<Wall> Walls, List<List<SectionSolid>> Solids)?>();
            var count = new Dictionary<ObjectId, int>();
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass) || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                    || !reference.Visible)
                {
                    continue;
                }

                var record = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                if (!record.IsFromExternalReference || !record.IsResolved)
                {
                    continue;
                }

                Matrix3d transform = reference.BlockTransform;
                CoordinateSystem3d cs = transform.CoordinateSystem3d;
                if (!XrefModelRules.Readable(cs.Xaxis.Length, cs.Yaxis.Length) || !cs.Zaxis.IsParallelTo(Vector3d.ZAxis))
                {
                    continue; // tỷ lệ khác 1 / nghiêng khỏi mặt XY: không đọc (bề dày tường không co giãn)
                }

                if (!contents.TryGetValue(record.ObjectId, out var content))
                {
                    content = ReadXref(record);
                    contents[record.ObjectId] = content;
                }

                if (content is null)
                {
                    continue;
                }

                count.TryGetValue(record.ObjectId, out int index);
                count[record.ObjectId] = index + 1;
                string suffix = XrefModelRules.Suffix(index, reference.Handle.Value);
                bool mirrored = cs.Xaxis.CrossProduct(cs.Yaxis).DotProduct(Vector3d.ZAxis) < 0;
                Vector2 Map(Vector2 p) => new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2();
                XrefNormalizeEntry? entry = XrefNormalize.Find(memory, record.Name);
                string levelId = entry?.LevelId ?? string.Empty;
                if (index == 0)
                {
                    content.Value.Walls.ForEach(w => XrefDoorEdits.Apply(entry?.DoorEdits, w)); // cửa sửa trên file tổng, chờ ghi vào xref (02/12)
                }

                result.Add(new XrefModel(
                    record.Name,
                    levelId,
                    record.ObjectId,
                    reference.ObjectId,
                    transform,
                    content.Value.Walls.Select(w => XrefModelRules.Place(w, Map, mirrored, levelId, suffix)).ToList(),
                    content.Value.Solids.Select(g => g.Select(s => XrefModelRules.Place(s, Map, suffix)).ToList()).ToList())
                {
                    Suffix = suffix,
                    Path = record.PathName ?? string.Empty,
                });
            }
        }

        /// <summary>Cấu kiện tool ở Model của database xref (toạ độ xref); không đọc được → null.</summary>
        private static (List<Wall> Walls, List<List<SectionSolid>> Solids)? ReadXref(BlockTableRecord record)
        {
            Database? xdb;
            try
            {
                xdb = record.GetXrefDatabase(false);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }

            if (xdb is null)
            {
                return null;
            }

            var walls = new List<Wall>();
            var solids = new List<List<SectionSolid>>();
            using (Transaction xtr = xdb.TransactionManager.StartOpenCloseTransaction())
            {
                ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(xdb);
                walls.AddRange(WallEntities.InSpace(xtr, modelId).Select(w => w.Wall)); // nét tim + block cũ + block nhóm (đường vẽ đã gộp phép dời)
                foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(xtr, xdb, modelId))
                {
                    if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(ReferenceClass) || id.ObjectClass.IsDerivedFrom(CurveClass)))
                    {
                        continue;
                    }

                    try
                    {
                        if (!(xtr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity.ExtensionDictionary.IsNull || !entity.Visible
                            || !(EnvelopeStore.Read(xtr, entity) is DataEnvelope envelope))
                        {
                            continue;
                        }

                        if (ColumnStorage.IsColumn(envelope))
                        {
                            solids.Add(new List<SectionSolid> { SectionSolids.FromColumn(ColumnStorage.Serializer.Unwrap(envelope)) });
                        }
                        else if (BeamStorage.IsBeam(envelope))
                        {
                            solids.Add(new List<SectionSolid> { SectionSolids.FromBeam(BeamStorage.Serializer.Unwrap(envelope)) });
                        }
                        else if (SlabStorage.IsSlab(envelope))
                        {
                            solids.Add(new List<SectionSolid> { SectionSolids.FromSlab(SlabStorage.Serializer.Unwrap(envelope)) });
                        }
                    }
                    catch (System.Exception)
                    {
                        // Dữ liệu hỏng / bản mới hơn: bỏ qua cấu kiện đó.
                    }
                }

                xtr.Commit();
            }

            return (walls, solids);
        }
    }

    /// <summary>Một bản chèn xref ở Model của file tổng + cấu kiện tool trong đó (toạ độ file tổng).</summary>
    public sealed class XrefModel
    {
        public XrefModel(string name, string levelId, ObjectId blockId, ObjectId referenceId, Matrix3d transform, List<Wall> walls, List<List<SectionSolid>> solids)
        {
            Name = name;
            LevelId = levelId ?? string.Empty;
            BlockId = blockId;
            ReferenceId = referenceId;
            Transform = transform;
            Walls = walls;
            Solids = solids;
        }

        /// <summary>Tên block xref trong file tổng.</summary>
        public string Name { get; }

        /// <summary>Đường dẫn xref như lưu trong file tổng.</summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>Hậu tố mã cấu kiện của bản chèn này (<see cref="XrefModelRules.Suffix"/>).</summary>
        public string Suffix { get; set; } = string.Empty;

        /// <summary>Mã cấu kiện như trong file xref.</summary>
        public string RawId(string id) => Suffix.Length > 0 && id.EndsWith(Suffix, StringComparison.Ordinal) ? id.Substring(0, id.Length - Suffix.Length) : id;

        /// <summary>Tầng đã nhớ của xref (câu 7); rỗng = chưa nhớ (cấu kiện giữ tầng ghi trong xref).</summary>
        public string LevelId { get; }

        /// <summary>Xref thuộc tầng <paramref name="levelId"/> (chưa nhớ tầng / không lọc tầng → có).</summary>
        public bool OnLevel(string? levelId) => string.IsNullOrEmpty(levelId) || LevelId.Length == 0 || LevelId == levelId;

        /// <summary>Mặt bằng cột tool trong xref (toạ độ file tổng).</summary>
        public IEnumerable<IReadOnlyList<Vector2>> ColumnOutlines =>
            Solids.SelectMany(g => g).Where(s => s.Kind == SolidKinds.Column && s.Footprint.Count >= 3).Select(s => (IReadOnlyList<Vector2>)s.Footprint);

        public ObjectId BlockId { get; }

        public ObjectId ReferenceId { get; }

        /// <summary>Biến đổi bản chèn (toạ độ xref → file tổng).</summary>
        public Matrix3d Transform { get; }

        public List<Wall> Walls { get; }

        /// <summary>Khối cột / dầm / sàn (mỗi cấu kiện một nhóm, như bộ đọc mặt cắt).</summary>
        public List<List<SectionSolid>> Solids { get; }
    }
}
