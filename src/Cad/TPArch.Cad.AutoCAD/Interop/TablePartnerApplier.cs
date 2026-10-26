using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho BẢNG của tool (ADR-0011 I7d) — dùng chung mọi loại bảng (nguồn bảng của từng module:
    /// <see cref="IToolTableSource"/>), module Đối tác đăng ký cho <see cref="BimKinds.Schedule"/> và <see cref="BimKinds.SheetIndex"/>:
    /// <list type="bullet">
    /// <item>sửa tiêu đề → tiêu đề riêng (giữ qua các lần vẽ lại); sửa ô nguồn hiểu được (vd. tên bản vẽ trong danh mục) → đổi mô hình;</item>
    /// <item>ô số liệu tool tự tính, đầu cột → ghi chú, bảng vẽ lại theo mô hình;</item>
    /// <item>dời / xoay bảng → chỗ đặt mới; xóa → xóa bảng; bản sao / chèn thêm → chưa hỗ trợ (tạo bảng bằng tool).</item>
    /// </list>
    /// </summary>
    public sealed class TablePartnerApplier : IPartnerApplier
    {
        public TablePartnerApplier(string kind)
        {
            Kind = string.IsNullOrEmpty(kind) ? throw new ArgumentException("Thiếu loại bảng.", nameof(kind)) : kind;
        }

        public string Kind { get; }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added || change.ChangeType == ChangeTypes.Copied)
            {
                return PartnerApplyResult.NotSupported("Bảng mới tạo bằng tool (nút đặt bảng thống kê / danh mục).");
            }

            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    return new PartnerApplyResult(); // đã xóa sẵn trong file đang mở
                }

                myId = Live(db, change.TheirHandle);
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn bảng này trong file của bạn.");
            }

            var table = (BlockReference)tr.GetObject(myId, OpenMode.ForWrite, false, true);
            if (ToolTables.SourceOf(tr, table) is null)
            {
                return PartnerApplyResult.Failed("Bảng trong file của bạn không đọc được dữ liệu BIM.");
            }

            if (change.ChangeType == ChangeTypes.Deleted)
            {
                table.Erase();
                return new PartnerApplyResult();
            }

            var result = new PartnerApplyResult();
            bool moved = !change.InOpenFile && change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation);
            if (moved)
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của bảng.");
                }

                Vector2 at = BimPose.Map(change.Base, change.Theirs)(new Vector2(table.Position.X, table.Position.Y));
                table.Position = new Point3d(at.X, at.Y, table.Position.Z);
                table.Rotation += change.Theirs.Rotation - change.Base.Rotation;
            }

            List<FieldChange> edits = change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
            var notes = new List<string>();
            int applied;
            try
            {
                applied = ToolTables.ApplyEdits(tr, db, table, edits, change.Base?.Attributes, notes);
            }
            catch (ArgumentException ex)
            {
                return PartnerApplyResult.Failed(ex.Message);
            }

            result.Warnings.AddRange(notes.Select(Sentence));
            if (!(moved || applied > 0 || change.InOpenFile))
            {
                return PartnerApplyResult.NotSupported(notes.Count > 0 ? string.Join(" ", notes.Select(Sentence)) : "Không có thay đổi nào áp được.");
            }

            return Fingerprints.Read(tr, tr.GetObject(myId, OpenMode.ForRead)) is null
                ? PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : result;
        }

        private static string Sentence(string note)
        {
            string text = (note ?? string.Empty).Trim().TrimEnd('.');
            return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1) + ".";
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
