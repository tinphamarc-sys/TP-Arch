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
    /// Bộ áp thay đổi của đối tác cho TAG tường / cửa (spec interop "Tab Đối tác", I2): làm lên tag của mình đúng việc đối tác đã làm (dời, xoay, sửa chữ, xóa) rồi vẽ lại bộ tag — sổ tag
    /// ghi nhận như người dùng tự sửa, ⟳ giữ (<see cref="TagKeeper"/>). Bản sao / thêm mới → chưa hỗ trợ (thêm tag bằng ⌗ Tag); layer / tỷ lệ / lật → bỏ qua.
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

            ObjectId tagId = renderer.FindTag(set, sourceId, change.MyHandle);
            if (tagId.IsNull)
            {
                return change.ChangeType == ChangeTypes.Deleted ? new PartnerApplyResult() : PartnerApplyResult.Failed("Không còn tag này trong file của bạn (đã xóa, hoặc tường / cửa gốc đã đổi).");
            }

            var result = new PartnerApplyResult();
            var tag = (BlockReference)tr.GetObject(tagId, OpenMode.ForWrite, false, true);
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                tag.Erase();
            }
            else
            {
                int applied = 0;
                if (change.Field(ChangeFields.Position) != null || change.Field(ChangeFields.Rotation) != null)
                {
                    if (change.Theirs is null)
                    {
                        return PartnerApplyResult.Failed("Thiếu vị trí của tag trong file đối tác.");
                    }

                    ViewRenderer.PlaceTag(tag, ViewRenderer.PoseOf(change.Theirs));
                    applied++;
                }

                var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (FieldChange field in change.Fields)
                {
                    if (field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        texts[field.Field.Substring(ChangeFields.AttributePrefix.Length)] = field.After;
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

                ToolBlocks.SetTexts(tr, tag, texts);
            }

            renderer.UpdateAnnotation((BlockReference)tr.GetObject(anchorId, OpenMode.ForWrite), set, dims: false);
            result.Warnings.AddRange(renderer.Warnings);

            // Kiểm tra sau: tag (nếu không phải áp việc xóa) phải còn — không thì bộ chạy hoàn tác.
            if (change.ChangeType != ChangeTypes.Deleted && tagId.IsErased)
            {
                return PartnerApplyResult.Failed("Vẽ lại bộ tag xong không thấy tag này (tường / cửa gốc đã đổi?) — đã hoàn tác.");
            }

            return result;
        }

    }
}
