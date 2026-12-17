using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Mẫu Transaction an toàn. Luôn dùng các hàm này thay vì tự viết using/Commit:
    ///  - <see cref="Run"/>: trong lệnh [CommandMethod] bình thường (document đã được khóa sẵn).
    ///  - <see cref="RunLocked"/>: ngoài command context (palette, sự kiện, lệnh Session) — tự khóa document.
    /// Nếu <paramref name="work"/> ném lỗi, transaction bị hủy (không Commit) → bản vẽ giữ nguyên.
    /// </summary>
    public static class DatabaseExtensions
    {
        public static void Run(this Database db, Action<Transaction> work)
        {
            if (db is null)
            {
                throw new ArgumentNullException(nameof(db));
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                work(tr);
                tr.Commit();
            }
        }

        public static T Run<T>(this Database db, Func<Transaction, T> work)
        {
            if (db is null)
            {
                throw new ArgumentNullException(nameof(db));
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                T result = work(tr);
                tr.Commit();
                return result;
            }
        }

        /// <summary>
        /// CHỈ ĐỌC ở bất cứ đâu (sự kiện, palette, Idle, trong lệnh): OpenCloseTransaction, KHÔNG khóa document. Khóa document + transaction thường ngoài lệnh
        /// làm AutoCAD ghi một bước UNDO rỗng mỗi lần → Ctrl+Z phải bấm nhiều lần mới lùi được thao tác thật (lỗi 27/10, AGENTS.md mục 20). Không ghi gì
        /// trong <paramref name="work"/>.
        /// </summary>
        public static T ReadOnly<T>(this Document doc, Func<Transaction, T> work)
        {
            if (doc is null)
            {
                throw new ArgumentNullException(nameof(doc));
            }

            using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                T result = work(tr);
                tr.Commit();
                return result;
            }
        }

        public static void RunLocked(this Document doc, Action<Transaction> work)
        {
            if (doc is null)
            {
                throw new ArgumentNullException(nameof(doc));
            }

            using (doc.LockDocument())
            {
                doc.Database.Run(work);
            }
        }

        public static T RunLocked<T>(this Document doc, Func<Transaction, T> work)
        {
            if (doc is null)
            {
                throw new ArgumentNullException(nameof(doc));
            }

            using (doc.LockDocument())
            {
                return doc.Database.Run(work);
            }
        }

        /// <summary>
        /// Thêm entity MỚI vào không gian hiện tại (Model hoặc Layout đang mở) và báo cho transaction.
        /// Không bọc entity trong using sau khi gọi hàm này — transaction quản lý vòng đời của nó.
        /// </summary>
        public static ObjectId AppendToCurrentSpace(this Transaction tr, Database db, Entity entity)
        {
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
            EntityFactory.ReadableText(tr, db, entity);
            ObjectId id = space.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
            LayerLinetypeScales.ApplyNew(tr, entity); // độ giãn nét theo layer ⚙ Tiêu chuẩn (17/12) — sau khi vào bản vẽ (AppendEntity không đặt lại)
            return id;
        }
    }
}
