using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Làm một việc CHỈ ĐỌC trong lúc một số layer tạm tắt (vd. dò vùng kín không vướng chỉ trần, đồ, lưới trục): tắt trong một giao dịch rồi HỦY giao dịch đó — bản vẽ không đổi, không
    /// thêm bước UNDO, màn hình trở lại như cũ. Block nằm trên layer đó ẩn cả khối (tắt layer chỉ ẩn nét layer 0 bên trong). Layer không có / đang tắt / đóng băng → bỏ qua.
    /// </summary>
    public static class LayerMute
    {
        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        public static T Run<T>(Database db, IEnumerable<string> layers, Func<T> work)
        {
            if (db is null)
            {
                throw new ArgumentNullException(nameof(db));
            }

            if (work is null)
            {
                throw new ArgumentNullException(nameof(work));
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                HashSet<ObjectId> muted = TurnOff(tr, db, layers ?? Array.Empty<string>());
                if (muted.Count > 0)
                {
                    HideBlocks(tr, db, muted);
                    tr.TransactionManager.QueueForGraphicsFlush();
                }

                T result = work();
                tr.Abort();
                return result;
            }
        }

        private static HashSet<ObjectId> TurnOff(Transaction tr, Database db, IEnumerable<string> layers)
        {
            var muted = new HashSet<ObjectId>();
            var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            foreach (string name in layers)
            {
                if (table.Has(name) && tr.GetObject(table[name], OpenMode.ForRead) is LayerTableRecord layer && !layer.IsOff && !layer.IsFrozen)
                {
                    layer.UpgradeOpen();
                    layer.IsOff = true;
                    muted.Add(layer.ObjectId);
                }
            }

            return muted;
        }

        private static void HideBlocks(Transaction tr, Database db, HashSet<ObjectId> layers)
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead))
            {
                if (id.ObjectClass == ReferenceClass && tr.GetObject(id, OpenMode.ForRead) is BlockReference block && block.Visible && layers.Contains(block.LayerId))
                {
                    ((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true)).Visible = false; // cả trên layer khóa — giao dịch này luôn bị hủy
                }
            }
        }
    }
}
