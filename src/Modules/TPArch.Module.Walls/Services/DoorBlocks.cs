using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Block tự vẽ của model cửa (spec door-library.md): tạo định nghĩa từ nét người dùng chọn, lưu ra file .dwg trong thư viện,
    /// nạp vào bản vẽ khi dùng. Quy ước block: gốc = mép ô cửa phía bản lề trên mặt tường phía cửa mở; X dọc tường về mép kia;
    /// Y ra phía cửa mở (xem Core <see cref="BlockPlacement"/>).
    /// </summary>
    internal static class DoorBlocks
    {
        public const string Prefix = "TPA_DOOR_";

        /// <summary>Tên block mới (duy nhất) từ tên model.</summary>
        public static string NewBlockName(string modelName) =>
            Prefix + DoorLibraryStore.SafeFileName(modelName).ToUpperInvariant() + "_" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();

        /// <summary>
        /// Bảo đảm block có trong bản vẽ: có sẵn → true; chưa có → nạp từ file .dwg của thư viện. Gọi NGOÀI transaction đang mở.
        /// </summary>
        public static bool Ensure(Database db, DoorLibraryStore store, string blockName, ICollection<string> warnings)
        {
            if (string.IsNullOrEmpty(blockName))
            {
                return false;
            }

            if (db.Run(tr => !Find(tr, db, blockName).IsNull))
            {
                return true;
            }

            string file = store.BlockFile(TPArch.Core.Interop.ToolBlockNames.Canonical(blockName)); // file thư viện theo tên gốc (27/11)
            if (!File.Exists(file))
            {
                warnings.Add($"Không thấy block {blockName} trong bản vẽ lẫn thư viện ({file}) — cửa vẽ theo tham số.");
                return false;
            }

            try
            {
                using (var source = new Database(false, true))
                {
                    source.ReadDwgFile(file, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    source.CloseInput(true);
                    ObjectId stored = source.Run(tr => Find(tr, source, blockName));
                    if (!stored.IsNull)
                    {
                        // Block động (I8a) lưu NGUYÊN định nghĩa trong bảng block của file → chép định nghĩa, giữ tham số động.
                        var mapping = new IdMapping();
                        source.WblockCloneObjects(new ObjectIdCollection { stored }, db.BlockTableId, mapping, DuplicateRecordCloning.Ignore, false);
                        if (mapping.Contains(stored) && mapping[stored].IsCloned)
                        {
                            ObjectId copied = mapping[stored].Value;
                            db.Run(tr => TPArch.Cad.AutoCAD.Interop.ToolBlocks.Normalize(tr, db, copied)); // tên theo mã dự án của bản vẽ này
                        }
                    }
                    else
                    {
                        db.Insert(db.Run(tr => TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(tr, db, blockName)), source, true);
                    }
                }

                return true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                warnings.Add($"Không nạp được block {blockName}: {ex.Message} — cửa vẽ theo tham số.");
                return false;
            }
        }

        /// <summary>Nạp block cho mọi cửa / thông số có dùng block (trước khi rê hoặc vẽ lại).</summary>
        public static void EnsureFor(Database db, DoorLibraryStore store, OpeningStyle? style, ICollection<string> warnings)
        {
            if (style != null && style.HasBlock)
            {
                Ensure(db, store, style.BlockName, warnings);
            }
        }

        /// <summary>Id định nghĩa block trong bản vẽ; Null nếu chưa có.</summary>
        public static ObjectId Find(Transaction tr, Database db, string blockName)
        {
            return TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(tr, db, blockName); // tên gốc / mã dự án bất kỳ (27/11)
        }

        /// <summary>
        /// Tạo (hoặc thay) định nghĩa block từ các đối tượng đã chọn, đưa về hệ toạ độ block bằng <paramref name="toLocal"/>,
        /// rồi ghi ra <paramref name="file"/> (.dwg). Đối tượng gốc giữ nguyên.
        /// </summary>
        public static void CreateDefinition(Database db, string blockName, IEnumerable<ObjectId> entities, Matrix3d toLocal, string file)
        {
            ObjectId blockId = db.Run(tr =>
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                BlockTableRecord block;
                ObjectId found = Find(tr, db, blockName);
                if (!found.IsNull)
                {
                    block = (BlockTableRecord)tr.GetObject(found, OpenMode.ForWrite);
                    foreach (ObjectId old in block)
                    {
                        tr.GetObject(old, OpenMode.ForWrite).Erase();
                    }
                }
                else
                {
                    block = new BlockTableRecord { Name = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(tr, db, blockName), Origin = Point3d.Origin };
                    table.Add(block);
                    tr.AddNewlyCreatedDBObject(block, true);
                }

                foreach (ObjectId id in entities)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                    {
                        continue;
                    }

                    var copy = (Entity)entity.Clone();
                    copy.TransformBy(toLocal);
                    block.AppendEntity(copy);
                    tr.AddNewlyCreatedDBObject(copy, true);
                }

                return block.ObjectId;
            });

            string? folder = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using (Database output = db.Wblock(blockId))
            {
                output.SaveAs(file, DwgVersion.Current);
            }
        }

        /// <summary>
        /// Ghi định nghĩa block <paramref name="blockName"/> (có trong bản vẽ) ra file .dwg của thư viện, GIỮ NGUYÊN block động: block nằm trong bảng
        /// block của file (không nổ ra Model như WBLOCK) — <see cref="Ensure"/> chép lại đúng định nghĩa đó.
        /// </summary>
        public static void ExportDefinition(Database db, string blockName, string file)
        {
            ObjectId blockId = db.Run(tr => Find(tr, db, blockName));
            if (blockId.IsNull)
            {
                throw new ArgumentException($"Không có block {blockName} trong bản vẽ.");
            }

            string? folder = Path.GetDirectoryName(file);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            using (var output = new Database(true, true))
            {
                db.WblockCloneObjects(new ObjectIdCollection { blockId }, output.BlockTableId, new IdMapping(), DuplicateRecordCloning.Replace, false);
                output.SaveAs(file, DwgVersion.Current);
            }
        }

        /// <summary>BlockReference (chưa thêm vào bản vẽ) đặt theo <paramref name="placement"/>.</summary>
        public static BlockReference CreateReference(ObjectId blockId, BlockPlacement placement)
        {
            double s = placement.Scale > 0 ? placement.Scale : 1;
            return new BlockReference(placement.Origin.ToPoint3d(), blockId)
            {
                Rotation = placement.Rotation,
                ScaleFactors = new Scale3d(s, placement.Mirror ? -s : s, s),
            };
        }
    }
}
