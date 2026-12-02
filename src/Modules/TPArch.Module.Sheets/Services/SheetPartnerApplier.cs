using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Commands;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho KHUNG BẢN VẼ (khung tên, ADR-0011 I7): sửa TEN_BAN_VE / NGAY → dữ liệu khung; dời khung → chỗ đặt mới;
    /// xóa → xóa khung (đánh số lại). Số hiệu / tỷ lệ / thông tin dự án → ghi chú (sửa ở tool); bản sao / chèn thêm → chưa hỗ trợ (tạo khung bằng
    /// tool). Áp xong vẽ lại bộ khung + danh mục.
    /// </summary>
    internal sealed class SheetPartnerApplier : IPartnerApplier
    {
        public string Kind => BimKinds.Sheet;

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added || change.ChangeType == ChangeTypes.Copied)
            {
                return PartnerApplyResult.NotSupported("Khung bản vẽ mới tạo bằng tool (Xuất bản › Khung bản vẽ).");
            }

            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    SheetsCommands.Rewrite(tr, db, SheetRules.Renumber, new HashSet<long>()); // khung khác đang chờ quét: bỏ qua, không dừng
                    return new PartnerApplyResult();
                }

                myId = Live(db, change.TheirHandle);
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn khung bản vẽ này trong file của bạn.");
            }

            var reference = (BlockReference)tr.GetObject(myId, OpenMode.ForWrite, false, true);
            if (!(Read(tr, reference) is SheetFrame mine))
            {
                return PartnerApplyResult.Failed("Khung trong file của bạn không đọc được dữ liệu BIM.");
            }

            var result = new PartnerApplyResult();
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                reference.Erase();
                SheetsCommands.Rewrite(tr, db, SheetRules.Renumber, new HashSet<long>()); // khung khác đang chờ quét: bỏ qua, không dừng
                return result;
            }

            List<FieldChange> edits = change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
            SheetFrame work = JsonCodec.Deserialize<SheetFrame>(JsonCodec.Serialize(mine));
            SheetSyncResult edited = SheetObjects.Apply(work, edits);
            if (!edited.Ok)
            {
                return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
            }

            result.Warnings.AddRange(edited.Notes);

            // Scale = tỷ lệ khung (23/11): file đang mở → nhận tỷ lệ theo Scale X; file đối tác gửi lại → báo (đổi bằng bảng nhỏ để hình bên trong vẽ lại theo).
            double? partnerScale = null;
            if (change.Fields.Any(f => f.Field == ChangeFields.Scale))
            {
                if (change.InOpenFile)
                {
                    string blockName = ((BlockTableRecord)tr.GetObject(TPArch.Cad.AutoCAD.Interop.ToolBlocks.DefinitionOf(reference), OpenMode.ForRead)).Name;
                    partnerScale = SheetObjects.ScaleFromInsert(blockName, mine.Scale, reference.ScaleFactors.X);
                    result.Warnings.Add($"Khung nhận tỷ lệ 1:{partnerScale.Value:0.##} theo Scale X — hình bên trong chưa vẽ lại: chọn khung, chọn lại tỷ lệ ở bảng nhỏ.");
                }
                else
                {
                    result.Warnings.Add("Đối tác đổi Scale (tỷ lệ) khung — chưa áp: đổi tỷ lệ ở bảng nhỏ khung để hình bên trong vẽ lại theo.");
                }
            }

            bool moved = change.Fields.Any(f => f.Field == ChangeFields.Position) && !change.InOpenFile;
            if (moved)
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của khung.");
                }

                Vector2 at = BimPose.Map(change.Base, change.Theirs)(new Vector2(reference.Position.X, reference.Position.Y));
                reference.TransformBy(Matrix3d.Displacement(new Point3d(at.X, at.Y, 0) - reference.Position)); // thuộc tính đi theo (chữ dời tay giữ chỗ tương đối)
            }

            if (!(moved || edited.Changed || change.InOpenFile || partnerScale != null))
            {
                return PartnerApplyResult.NotSupported(edited.Notes.Count > 0 ? string.Join(" ", edited.Notes) : "Không có thay đổi nào áp được.");
            }

            SheetsCommands.Rewrite(tr, db, frames =>
            {
                SheetFrame? target = frames.FirstOrDefault(f => f.Id == mine.Id);
                if (target != null)
                {
                    target.Name = work.Name;
                    target.Date = work.Date;
                    if (partnerScale > 0)
                    {
                        target.Scale = partnerScale.Value;
                    }
                }

                return SheetRules.Renumber(frames) + 1;
            }, new HashSet<long> { myId.Handle.Value });

            return Fingerprints.Read(tr, tr.GetObject(myId, OpenMode.ForRead)) is null
                ? PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : result;
        }

        private static SheetFrame? Read(Transaction tr, BlockReference reference)
        {
            DataEnvelope? envelope = TPArch.Cad.AutoCAD.EnvelopeStore.Read(tr, reference);
            return SheetStorage.IsSheet(envelope) ? SheetStorage.Sheets.Unwrap(envelope!) : null;
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
