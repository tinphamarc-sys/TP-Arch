using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Đường cắt, vùng trích, khung hình người dùng vừa sửa, chờ vẽ lại khi mọi lệnh đồng bộ khác đã xong (<see cref="ViewFrameSync"/>).</summary>
    internal sealed class ViewFollowBook
    {
        public HashSet<long> Handles { get; } = new HashSet<long>();

        /// <summary>Vẽ lại tất cả: lượt ⟳ vừa rồi phải bỏ qua vì tường còn là số cũ.</summary>
        public bool All { get; set; }

        /// <summary>Lời nhắc đã nói trong phiên: dời đường cắt mười lần không nhắc mười lần.</summary>
        public HashSet<string> Told { get; } = new HashSet<string>(StringComparer.Ordinal);

        public bool Any => All || Handles.Count > 0;

        public void Clear()
        {
            Handles.Clear();
            All = false;
        }
    }

    /// <summary>
    /// Đường cắt, vùng trích là tay cầm của hình (AGENTS mục 32): dời, xoay, kéo dài, lật, chép, gõ chữ bằng lệnh AutoCAD nào thì mặt cắt, mặt đứng, trích đoạn vẽ lại ngay, một lần Ctrl+Z
    /// lùi cả hai. Lệnh <c>TPA_VIEW_FOLLOW_AUTO</c> chạy SAU mọi lệnh đồng bộ (<see cref="EditSync.RegisterLast"/>): kéo cả nhà cùng đường cắt thì tường phải là số mới trước đã. Riêng sửa
    /// tường thì mặt cắt vẽ lại ở ⟳ như trước.
    /// </summary>
    internal static class ViewFrameSync
    {
        /// <summary>Loại khung (<see cref="BimKinds"/>) theo dữ liệu trên block reference; null nếu không phải.</summary>
        public static string? KindOf(Transaction tr, DBObject obj) =>
            obj is BlockReference reference && !reference.ExtensionDictionary.IsNull ? ViewFrameItem.KindOf(EnvelopeStore.Read(tr, reference)) : null;

        public static ViewFollowBook Notes(Database db) => EditSync.Session<ViewFollowBook>(db);

        /// <summary>Hỏi cùng lúc với các đăng ký đồng bộ (<see cref="EditSync.Register"/>) nhưng chỉ ghi sổ, không đòi chạy lệnh nào: việc vẽ lại để tới lượt cuối.</summary>
        public static bool Note(Transaction tr, Database db, ICollection<long> scope)
        {
            foreach (long handle in scope)
            {
                if (Open(tr, db, handle) is DBObject obj && KindOf(tr, obj) != null)
                {
                    Notes(db).Handles.Add(handle);
                }
            }

            return false;
        }

        /// <summary>Có gì khác lúc tool ghi không (chỉ đọc). Không → xóa sổ, không gửi lệnh.</summary>
        public static bool Needed(Transaction tr, Database db)
        {
            ViewFollowBook book = Notes(db);
            bool needed = false;
            try
            {
                needed = book.All || book.Handles.Any(h => Open(tr, db, h) is BlockReference reference && Changed(tr, reference));
                return needed;
            }
            finally
            {
                if (!needed)
                {
                    book.Clear(); // kể cả khi lỗi: không hỏi lại mãi
                }
            }
        }

        /// <summary>
        /// Bản chép, hoặc chỗ / góc / cỡ / lật / chữ / tham số khác vân tay, hoặc nét kéo được trong khối khác số liệu (kéo chỗ gãy của đường cắt). Đổi màu, layer thì không phải làm gì.
        /// </summary>
        private static bool Changed(Transaction tr, BlockReference reference) =>
            (Fingerprints.Read(tr, reference) is BimFingerprint stored
                && (stored.Handle != reference.Handle.Value
                    || ChangeScanner.Diff(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Any(c => c.Field != ChangeFields.Layer && c.Field != ChangeFields.Block)))
            || (ViewFrameItem.Read(tr, reference) is ViewFrameItem item && FrameShapes.Edited(tr, item));

        /// <summary>Đường cắt, vùng trích có nét vừa sửa khi mở khối (BEDIT, REFEDIT): đóng khối là nhận (<see cref="EditSync.AfterBlockEdit(Func{Transaction, Database, IEnumerable{long}})"/>).</summary>
        public static IEnumerable<long> Reshaped(Transaction tr, Database db) =>
            ViewReader.FrameIds(tr, db, new SectionCutBlockMap()).Select(id => ViewFrameItem.Read(tr, tr.GetObject(id, OpenMode.ForRead)))
                .Where(i => i != null && FrameShapes.Edited(tr, i)).Select(i => i!.Handle).ToList();

        /// <summary>Vẽ lại ký hiệu và hình theo những gì người dùng vừa làm.</summary>
        /// <param name="edited">Handle vừa sửa trong phiên: nhận chữ họ gõ.</param>
        /// <param name="all">Vẽ lại mọi hình.</param>
        public static void Run(Transaction tr, Database db, ViewRenderer renderer, ICollection<long> edited, bool all, ICollection<string> notes)
        {
            var set = new ViewFrameSet(tr, db, renderer, ViewReader.FrameIds(tr, db, renderer.CutBlockMap).Concat(edited.Select(h => Id(db, h))), notes);
            set.Settle(edited, all);
            set.DrawSections();
            set.DrawDetails();
        }

        private static ObjectId Id(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;

        private static DBObject? Open(Transaction tr, Database db, long handle)
        {
            ObjectId id = Id(db, handle);
            return id.IsNull || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))) ? null : tr.GetObject(id, OpenMode.ForRead);
        }
    }
}
