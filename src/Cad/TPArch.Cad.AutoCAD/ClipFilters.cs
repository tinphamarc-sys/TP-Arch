using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.DatabaseServices.Filters;
using Autodesk.AutoCAD.Runtime;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Khung cắt (XCLIP) tool gắn vào bản chèn — mặt bằng triển khai trên xref / block tầng, trích đoạn, bản vẽ kịch bản.
    /// <para>
    /// Ngăn <c>ACAD_FILTER</c> phải giữ bộ lọc bằng liên kết CHẶT (<see cref="DBDictionary.TreatElementsAsHard"/>, DXF 280 = 1 — như lệnh XCLIP của AutoCAD). Ngăn tạo bằng
    /// <c>new DBDictionary()</c> mặc định liên kết lỏng (280 = 0): COPY trong cùng bản vẽ (deep clone) vẫn chép bộ lọc, nhưng Ctrl+C / Ctrl+V sang bản vẽ khác, WBLOCK
    /// (wblock clone) BỎ bộ lọc → bản chèn dán sang mất khung cắt, hiện cả mặt bằng xref (người dùng 08/12, file KIMTON; thử <c>Database.Wblock</c> trên bản chép: lỏng → ngăn
    /// rỗng, chặt → giữ đủ 28 đỉnh).
    /// </para>
    /// </summary>
    public static class ClipFilters
    {
        private const string FilterDictionary = "ACAD_FILTER";
        private const string SpatialKey = "SPATIAL";

        /// <summary>Bản vẽ đã nâng ngăn khung cắt cũ trong phiên này (khung mới tạo đã chặt — chỉ cần quét một lần).</summary>
        private static readonly ConditionalWeakTable<Database, object> Hardened = new ConditionalWeakTable<Database, object>();

        /// <summary>Gắn <paramref name="filter"/> (bộ lọc MỚI, chưa vào bản vẽ) vào <paramref name="reference"/> (mở để ghi), ngăn <c>ACAD_FILTER</c> liên kết chặt.</summary>
        public static void Attach(Transaction tr, BlockReference reference, SpatialFilter filter)
        {
            if (reference.ExtensionDictionary.IsNull)
            {
                reference.CreateExtensionDictionary();
            }

            var extension = (DBDictionary)tr.GetObject(reference.ExtensionDictionary, OpenMode.ForWrite);
            DBDictionary filters;
            if (extension.Contains(FilterDictionary))
            {
                filters = (DBDictionary)tr.GetObject(extension.GetAt(FilterDictionary), OpenMode.ForWrite);
            }
            else
            {
                filters = new DBDictionary();
                extension.SetAt(FilterDictionary, filters);
                tr.AddNewlyCreatedDBObject(filters, true);
            }

            filters.TreatElementsAsHard = true;
            filters.SetAt(SpatialKey, filter);
            tr.AddNewlyCreatedDBObject(filter, true);
        }

        /// <summary>
        /// Bản chèn có ngăn <c>ACAD_FILTER</c> nhưng mất bộ lọc <c>SPATIAL</c> — dấu vết của khung cắt liên kết lỏng bị bỏ khi chép sang bản vẽ khác (file cũ chưa nâng chặt).
        /// Chỉ đọc.
        /// </summary>
        public static bool IsLost(Transaction tr, BlockReference reference)
        {
            if (reference.ExtensionDictionary.IsNull)
            {
                return false;
            }

            var extension = (DBDictionary)tr.GetObject(reference.ExtensionDictionary, OpenMode.ForRead);
            return extension.Contains(FilterDictionary) && tr.GetObject(extension.GetAt(FilterDictionary), OpenMode.ForRead) is DBDictionary filters
                && !filters.Contains(SpatialKey);
        }

        /// <summary>
        /// Lần đầu trong phiên mà bản vẽ này qua lệnh của tool có ghi (đồng bộ bộ triển khai, ⟳): nâng mọi ngăn khung cắt liên kết lỏng (bản vẽ cũ) thành chặt — để chép sang
        /// bản vẽ khác không mất khung cắt. Trả số ngăn đã nâng. Gọi trong lệnh, trong giao dịch ghi.
        /// </summary>
        public static int HardenOnce(Transaction tr, Database db)
        {
            if (Hardened.TryGetValue(db, out _))
            {
                return 0;
            }

            int count = Harden(tr, db);
            Hardened.Add(db, new object());
            return count;
        }

        /// <summary>Quét mọi không gian + định nghĩa block (trừ xref) — bản chèn có ngăn <c>ACAD_FILTER</c> liên kết lỏng → chặt. Chỉ mở ghi ngăn cần đổi. Trả số ngăn đã nâng.</summary>
        public static int Harden(Transaction tr, Database db)
        {
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            int count = 0;
            foreach (ObjectId recordId in table)
            {
                var record = (BlockTableRecord)tr.GetObject(recordId, OpenMode.ForRead);
                if (record.IsFromExternalReference || record.IsDependent)
                {
                    continue; // nội dung xref không thuộc bản vẽ này
                }

                foreach (ObjectId id in record)
                {
                    if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass)
                        || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    var extension = (DBDictionary)tr.GetObject(reference.ExtensionDictionary, OpenMode.ForRead);
                    if (!extension.Contains(FilterDictionary) || !(tr.GetObject(extension.GetAt(FilterDictionary), OpenMode.ForRead) is DBDictionary filters)
                        || filters.TreatElementsAsHard)
                    {
                        continue;
                    }

                    filters.UpgradeOpen();
                    filters.TreatElementsAsHard = true;
                    count++;
                }
            }

            return count;
        }
    }
}
