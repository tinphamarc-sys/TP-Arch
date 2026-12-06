using System;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Đường dẫn file thật của file tổng và của xref nó đã tải — MỘT chỗ cho mọi lệnh xref (người dùng 04/12: "tool chỉ làm việc thống nhất file tổng và file xref load vào,
    /// đúng đường dẫn").
    /// <para>
    /// KHÔNG dùng <see cref="Database.Filename"/> của bản vẽ đang mở làm chỗ file tổng: sau khi AutoCAD lưu tự động, nó trả file <c>.sv$</c> trong thư mục Temp → xref tương
    /// đối (<c>.\ABC_MB_T1_XREF.dwg</c>) bị tìm trong Temp ("không thấy file xref C:\Users\…\Temp\ABC_MB_T1_XREF.dwg"). Chỗ file tổng = <see cref="Document.Name"/>.
    /// </para>
    /// </summary>
    public static class XrefFiles
    {
        /// <summary>Đường dẫn file trên ổ đĩa của bản vẽ <paramref name="db"/> (rỗng = bản vẽ chưa lưu). Bản vẽ đang mở → tên tab, không phải file lưu tự động.</summary>
        public static string HostPath(Database db)
        {
            if (db is null)
            {
                return string.Empty;
            }

            try
            {
                foreach (Document doc in AcApp.DocumentManager)
                {
                    if (ReferenceEquals(doc.Database, db))
                    {
                        return doc.IsNamedDrawing ? doc.Name ?? string.Empty : string.Empty;
                    }
                }
            }
            catch (System.Exception)
            {
                // không có danh sách bản vẽ (chạy nền) → theo database bên dưới
            }

            string original = db.OriginalFileName ?? string.Empty;
            return original.Length > 0 && !IsAutosave(original) ? original : db.Filename ?? string.Empty;
        }

        /// <summary>File của xref <paramref name="block"/> trong <paramref name="host"/> (rỗng = không có xref tên đó). Xem <see cref="Locate(BlockTableRecord, Database)"/>.</summary>
        public static string Locate(Transaction tr, Database host, string block)
        {
            var table = (BlockTable)tr.GetObject(host.BlockTableId, OpenMode.ForRead);
            return table.Has(block) && tr.GetObject(table[block], OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference ? Locate(record, host) : string.Empty;
        }

        /// <summary>
        /// File của xref <paramref name="record"/>, theo thứ tự: (1) file AutoCAD ĐANG nạp cho xref này (database của xref — đúng cái người dùng thấy trên màn hình);
        /// (2) đường dẫn lưu trong xref, tương đối thì tính từ thư mục file tổng THẬT; (3) AutoCAD tự tìm (thư mục file tổng, đường dẫn dự án / hỗ trợ). Không thấy → trả (2) để báo.
        /// </summary>
        public static string Locate(BlockTableRecord record, Database host)
        {
            string stored = record.PathName ?? string.Empty;
            try
            {
                if (record.IsResolved && record.GetXrefDatabase(false) is Database xdb && Exists(xdb.Filename))
                {
                    return Path.GetFullPath(xdb.Filename);
                }
            }
            catch (System.Exception)
            {
                // xref lỗi / đang tải lại → tìm theo đường dẫn lưu
            }

            string resolved = XrefNormalize.Resolve(stored, HostPath(host));
            if (Exists(resolved))
            {
                return resolved;
            }

            foreach (string name in new[] { stored, Path.GetFileName(stored) })
            {
                try
                {
                    string found = name.Length > 0 ? HostApplicationServices.Current.FindFile(name, host, FindFileHint.XRefDrawing) : string.Empty;
                    if (Exists(found))
                    {
                        return Path.GetFullPath(found);
                    }
                }
                catch (System.Exception)
                {
                    // FindFile ném lỗi khi không thấy
                }
            }

            return resolved;
        }

        private static bool Exists(string? path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

        private static bool IsAutosave(string path) => path.EndsWith(".sv$", StringComparison.OrdinalIgnoreCase);
    }
}
