using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho TAG tường / cửa (spec interop "Tab Đối tác", I2). Tag sinh từ mô hình nên chỉnh tay được giữ bằng
    /// <see cref="TagOverride"/> trong bộ tag (qua ⟳ vẫn còn):
    /// <list type="bullet">
    /// <item>dời / xoay → vị trí + góc (toạ độ lưới);</item>
    /// <item>sửa chữ thuộc tính → chữ ghi đè;</item>
    /// <item>xóa → ẩn tag đó;</item>
    /// <item>bản sao / thêm mới → chưa hỗ trợ (thêm tag bằng ⌗ Tag); layer / tỷ lệ / lật → bỏ qua (tag theo chuẩn của tool).</item>
    /// </list>
    /// Áp xong vẽ lại cả bộ tag rồi kiểm tra tag còn đọc được vân tay (trừ khi ẩn).
    /// </summary>
    internal sealed class TagPartnerApplier : IPartnerApplier
    {
        public string Kind => BimKinds.Tag;

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Copied || change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Tag sinh từ mô hình — muốn thêm tag hãy dùng ⌗ Tag tường / ⌗ Tag cửa.");
            }

            if (!TagIds.TrySplit(change.BimId, out string setId, out string sourceId))
            {
                return PartnerApplyResult.Failed("Mã tag không đúng dạng — không biết tag thuộc bộ nào.");
            }

            (ObjectId anchorId, AnnotationSet set) = ViewReader.All(tr, db).TagSets.FirstOrDefault(s => s.Set.Id == setId);
            if (anchorId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn bộ tag chứa tag này trong file của bạn (đã xóa bộ tag?).");
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var renderer = new ViewRenderer(tr, db, settings, project);
            PlacedGrid? grid = renderer.GridByHandle(set.GridHandle);
            if (grid is null)
            {
                return PartnerApplyResult.Failed("Lưới trục của mặt bằng đã bị xóa — không đặt lại được tag.");
            }

            var result = new PartnerApplyResult();
            TagOverride manual = set.EnsureOverride(sourceId);
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                manual.Hidden = true;
            }
            else
            {
                int applied = 0;
                if (change.Field(ChangeFields.Position) != null || change.Field(ChangeFields.Rotation) != null)
                {
                    BimFingerprint? theirs = change.Theirs;
                    if (theirs is null)
                    {
                        return PartnerApplyResult.Failed("Thiếu vị trí của tag trong file đối tác.");
                    }

                    (Vector2 at, double rotation) = AnnotationRules.ToLocal(new Vector2(theirs.X, theirs.Y), theirs.Rotation, grid.Origin, grid.Angle);
                    manual.HasPosition = true;
                    manual.X = at.X;
                    manual.Y = at.Y;
                    manual.Rotation = rotation;
                    applied++;
                }

                foreach (FieldChange field in change.Fields)
                {
                    if (field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        manual.Texts[field.Field.Substring(ChangeFields.AttributePrefix.Length)] = field.After;
                        applied++;
                    }
                    else if (field.Field != ChangeFields.Position && field.Field != ChangeFields.Rotation)
                    {
                        result.Warnings.Add($"Bỏ qua {field.Label} (tag luôn theo layer / tỷ lệ chuẩn của tool).");
                    }
                }

                if (applied == 0)
                {
                    return PartnerApplyResult.NotSupported("Không có thay đổi nào của tag áp được (chỉ dời / xoay / sửa chữ / xóa).");
                }
            }

            renderer.UpdateAnnotation((BlockReference)tr.GetObject(anchorId, OpenMode.ForWrite), set, dims: false);
            result.Warnings.AddRange(renderer.Warnings);

            // Kiểm tra sau: tag (nếu không ẩn) phải còn và đọc được vân tay — không thì bộ chạy hoàn tác.
            if (!manual.Hidden && !TagExists(tr, db, set, change.BimId))
            {
                return PartnerApplyResult.Failed("Vẽ lại bộ tag xong không thấy tag này (tường / cửa gốc đã đổi?) — đã hoàn tác.");
            }

            return result;
        }

        private static bool TagExists(Transaction tr, Database db, AnnotationSet set, string bimId)
        {
            foreach (long handle in set.TagHandles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                    && Fingerprints.Read(tr, tr.GetObject(id, OpenMode.ForRead)) is BimFingerprint stored
                    && string.Equals(stored.BimId, bimId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
