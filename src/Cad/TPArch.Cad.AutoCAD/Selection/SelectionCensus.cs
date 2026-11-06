using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Persistence;
using TPArch.Core.Selection;

namespace TPArch.Cad.AutoCAD.Selection
{
    /// <summary>
    /// Đếm loại đối tượng TP-Arch trong vùng chọn (Quy chuẩn UI v2 — E1, hàng chip "Chỉ chọn Tường 5 · Cửa 2"). CHỈ ĐỌC: OpenCloseTransaction, không khóa
    /// document (quy tắc 20). Chọn quá nhiều (quét cả bản vẽ) thì bỏ qua cho nhanh.
    /// </summary>
    public static class SelectionCensus
    {
        public const int MaxObjects = 300;

        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        /// <summary>Phân loại vùng chọn hiện tại; null = không chọn gì / quá nhiều.</summary>
        public static SelectionMixResult? Read(Document doc)
        {
            ObjectId[] ids = Implied(doc);
            if (ids.Length == 0 || ids.Length > MaxObjects)
            {
                return null;
            }

            return doc.ReadOnly(tr => SelectionMix.Classify(ids.Select(id => TypeOf(tr, id))));
        }

        /// <summary>Đối tượng trong <paramref name="ids"/> có loại dữ liệu <paramref name="dataType"/>.</summary>
        public static ObjectId[] Filter(Document doc, IEnumerable<ObjectId> ids, string dataType) =>
            doc.ReadOnly(tr => ids.Where(id => string.Equals(TypeOf(tr, id), dataType, StringComparison.Ordinal)).ToArray());

        /// <summary>Vùng chọn sẵn (pickfirst); không có → rỗng.</summary>
        public static ObjectId[] Implied(Document doc)
        {
            if (doc is null)
            {
                return new ObjectId[0];
            }

            PromptSelectionResult selection = doc.Editor.SelectImplied();
            return selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : new ObjectId[0];
        }

        /// <summary>Loại dữ liệu TP-Arch của đối tượng (vd. "tpa.wall"); không phải đối tượng tool → null.</summary>
        public static string? TypeOf(Transaction tr, ObjectId id)
        {
            // Mọi đối tượng tool là block reference — nét / hatch… bỏ qua, không mở dictionary.
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass))
            {
                return null;
            }

            try
            {
                if (tr.GetObject(id, OpenMode.ForRead) is DBObject obj)
                {
                    DataEnvelope? envelope = EnvelopeStore.Read(tr, obj);
                    return envelope?.Type;
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Đối tượng hỏng / khóa: coi như không phải đối tượng tool.
            }

            return null;
        }
    }
}
