using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho LƯỚI TRỤC (ADR-0011 I7c): sửa tên ở bóng → đổi tên trục trong lưới chung (mọi block lưới + khung nhìn vẽ
    /// lại); dời / xoay block lưới → chỗ đặt mới (lật / co giãn bỏ qua); xóa; bản sao → chỗ đặt lưới mới. Chèn thêm → chưa hỗ trợ.
    /// Kiểm tra sau: block lưới còn vân tay.
    /// </summary>
    internal sealed class GridPartnerApplier : IPartnerApplier
    {
        public string Kind => BimKinds.Grid;

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Lưới đối tác chèn thêm chưa có dữ liệu BIM — vẽ lưới bằng tool (Trục & Cos › Lưới trục).");
            }

            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    return new PartnerApplyResult();
                }

                myId = Live(db, change.TheirHandle);
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn lưới này trong file của bạn.");
            }

            var reference = (BlockReference)tr.GetObject(myId, OpenMode.ForWrite, false, true);
            if (!(GridReader.TryRead(tr, reference) is PlacedGrid placed))
            {
                return PartnerApplyResult.Failed("Lưới trong file của bạn không đọc được dữ liệu BIM.");
            }

            var result = new PartnerApplyResult();
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                new GridRenderer(tr, db, new ProjectSettings()).Erase(reference); // cả các block trục của chỗ đặt (ADR-0012)
                result.Warnings.Add("Tường / khung mặt bằng dựng theo lưới này giữ nguyên.");
                return result;
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var renderer = new GridRenderer(tr, db, settings);
            bool tilted = change.Base != null && change.Theirs != null && GridSync.Tilted(change.Base, change.Theirs);
            if (tilted)
            {
                result.Warnings.Add("Bỏ qua lật / co giãn lưới trục (lưới luôn thuận, tỷ lệ 1) — chỉ lấy dời / xoay.");
            }

            ObjectId target = myId;
            var renames = new List<(string Old, string New)>();
            if (change.ChangeType == ChangeTypes.Copied)
            {
                if (change.Fields.Any(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)))
                {
                    result.Warnings.Add("Bỏ qua sửa tên trục trên bản sao — bản sao dùng tên trục của lưới chung.");
                }

                if (change.InOpenFile && !Live(db, change.TheirHandle).IsNull)
                {
                    target = Live(db, change.TheirHandle);
                    var copyRef = (BlockReference)tr.GetObject(target, OpenMode.ForWrite, false, true);
                    renderer.Update(copyRef, (InFile(tr, copyRef, change) ?? placed).Follow(project.Grid)); // bản sao → mã mới
                }
                else if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của bản sao.");
                }
                else
                {
                    PlacedGrid copy = placed.Transform(BimPose.Map(change.Base, change.Theirs));
                    if (GridStacking.AnyAt(GridReader.InModel(tr, db).Select(g => g.Grid), copy))
                    {
                        var stacked = new PartnerApplyResult();
                        stacked.Warnings.Add("Bản sao lưới nằm đè đúng chỗ một lưới đang có — không tạo lưới chồng.");
                        return stacked;
                    }

                    target = renderer.Create(copy.Follow(project.Grid), SymbolUtilityServices.GetBlockModelSpaceId(db));
                }
            }
            else
            {
                List<FieldChange> edits = change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                bool moved = change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror
                    || f.Field == ChangeFields.Scale);
                GridSyncResult renamed = GridObjects.ApplyBubbleNames(project.Grid.Clone(), edits);
                if (!renamed.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", renamed.Errors));
                }

                if (!moved && !renamed.Changed)
                {
                    return PartnerApplyResult.NotSupported(renamed.Notes.Count > 0 ? string.Join(" ", renamed.Notes) : "Không có thay đổi nào áp được.");
                }

                if (moved)
                {
                    if (change.InOpenFile)
                    {
                        renderer.Update(reference, InFile(tr, reference, change) ?? placed);
                    }
                    else if (change.Base is null || change.Theirs is null)
                    {
                        return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của lưới.");
                    }
                    else
                    {
                        renderer.Update(reference, placed.Transform(BimPose.Map(change.Base, change.Theirs)));
                    }
                }

                var warnings = new List<string>();
                GridSyncResult applied = GridSync.Rename(tr, db, settings, project, edits, warnings);
                if (!applied.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", applied.Errors));
                }

                if (!applied.Changed)
                {
                    ViewUpdater.UpdateAll(tr, db, project, settings, warnings); // chỉ dời: tên bản vẽ bám lưới mới
                }

                result.Warnings.AddRange(applied.Notes);
                result.Warnings.AddRange(warnings);
                if (applied.Changed)
                {
                    result.Warnings.Add("Đổi tên trục " + string.Join(", ", applied.Renamed.Select(r => $"{r.Old} → {r.New}")) + ".");
                    renames.AddRange(applied.Renamed);
                }
            }

            if (Fingerprints.Read(tr, tr.GetObject(target, OpenMode.ForRead)) is null)
            {
                return PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.");
            }

            GridSync.RenamePending(renames); // mục áp thành công → bản nháp tab (nếu đang sửa dở) nhận tên trục mới
            return result;
        }

        /// <summary>
        /// Chỗ đặt lưới đối tác để trong file đang mở: dữ liệu gốc (chưa gộp tư thế) + phép biến đổi vân tay gốc → hiện trạng (bỏ lật / co giãn);
        /// thiếu vân tay → đọc theo tư thế hiện tại.
        /// </summary>
        private static PlacedGrid? InFile(Transaction tr, BlockReference reference, PartnerChange change)
        {
            if (change.Base is null || change.Theirs is null || !GridStorage.IsGrid(EnvelopeStore.Read(tr, reference)))
            {
                return GridReader.TryRead(tr, reference);
            }

            return PlacedGridStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!).Transform(BimPose.Map(change.Base, change.Theirs));
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
