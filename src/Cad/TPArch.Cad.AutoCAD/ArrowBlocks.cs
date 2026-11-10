using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Đầu mũi tên có sẵn của AutoCAD (Dot, Closed filled…) cho dim / leader. Định nghĩa block <c>_DOT</c>… chỉ có trong bản vẽ khi đã dùng — chưa có thì cho AutoCAD tự tạo
    /// bằng cách đặt tạm DIMBLK rồi TRẢ LẠI (cách duy nhất không cần vẽ tay block mũi tên; Properties hiện đúng tên "Dot").
    /// </summary>
    public static class ArrowBlocks
    {
        /// <summary>Chấm tròn đặc (Properties: Dot).</summary>
        public const string Dot = "_DOT";

        /// <summary>Block đầu mũi tên <paramref name="name"/>; không tạo được (bản vẽ không phải bản đang mở) → <see cref="ObjectId.Null"/>.</summary>
        public static ObjectId Get(Transaction tr, Database db, string name)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (table.Has(name))
            {
                return table[name];
            }

            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || doc.Database != db)
            {
                return ObjectId.Null; // DIMBLK chỉ tác động bản vẽ đang mở
            }

            string old = AcApp.GetSystemVariable("DIMBLK") as string ?? string.Empty;
            try
            {
                AcApp.SetSystemVariable("DIMBLK", name);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return ObjectId.Null;
            }
            finally
            {
                try
                {
                    AcApp.SetSystemVariable("DIMBLK", old.Length > 0 ? old : "."); // "." = về mặc định (Closed filled)
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không trả được: DIMBLK giữ giá trị tạm — chỉ ảnh hưởng dim vẽ tay sau đó, không hỏng bản vẽ.
                }
            }

            table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            return table.Has(name) ? table[name] : ObjectId.Null;
        }
    }
}
