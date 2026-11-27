using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;

namespace TPArch.Module.Project.Services
{
    /// <summary>Block ký hiệu tự vẽ (thư viện cá nhân): tạo từ nét người dùng chọn + ghi .dwg, nạp lại vào bản vẽ khi dùng.</summary>
    internal static class SymbolBlocks
    {
        public const string MarkPrefix = "TPA_COS_";

        public static string NewMarkBlockName(string name) =>
            MarkPrefix + LevelMarkLibrary.SafeFileName(name).ToUpperInvariant() + "_" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();

        /// <summary>Có sẵn trong bản vẽ → true; chưa có → nạp từ <paramref name="file"/>. Gọi NGOÀI transaction đang mở.</summary>
        public static bool Ensure(Database db, string blockName, string file, ICollection<string> warnings)
        {
            if (string.IsNullOrEmpty(blockName))
            {
                return false;
            }

            if (db.Run(tr => !TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(tr, db, blockName).IsNull)) // tên theo mã dự án (27/11)
            {
                return true;
            }

            if (!File.Exists(file))
            {
                warnings.Add($"Không thấy block {blockName} trong bản vẽ lẫn thư viện ({file}) — dùng ký hiệu mẫu của tool.");
                return false;
            }

            try
            {
                using (var source = new Database(false, true))
                {
                    source.ReadDwgFile(file, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    source.CloseInput(true);
                    db.Insert(db.Run(tr => TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(tr, db, blockName)), source, true);
                }

                return true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                warnings.Add($"Không nạp được block {blockName}: {ex.Message} — dùng ký hiệu mẫu của tool.");
                return false;
            }
        }

        /// <summary>Tạo định nghĩa block từ các đối tượng đã chọn (đưa về gốc bằng <paramref name="toLocal"/>) rồi ghi ra .dwg.</summary>
        public static void CreateDefinition(Database db, string blockName, IEnumerable<ObjectId> entities, Matrix3d toLocal, string file)
        {
            ObjectId blockId = db.Run(tr =>
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                var block = new BlockTableRecord { Name = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(tr, db, blockName), Origin = Point3d.Origin };
                table.Add(block);
                tr.AddNewlyCreatedDBObject(block, true);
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
    }
}
