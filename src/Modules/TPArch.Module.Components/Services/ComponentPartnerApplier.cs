using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho CỘT / DẦM / SÀN (block <c>TPA_COT_ / TPA_DAM_ / TPA_SAN_…</c>, ADR-0011 I5) — một lớp, đăng ký ba lần
    /// theo loại:
    /// <list type="bullet">
    /// <item>dời / xoay / lật cả block → phép biến đổi gốc → đối tác áp vào đối tượng của bạn (<see cref="ComponentSync"/>);</item>
    /// <item>sửa thuộc tính MA_KIEU / KY_HIEU / RONG / SAU / CAO / CAO_DO_… → dữ liệu;</item>
    /// <item>xóa → xóa; bản sao → đối tượng mới (mã mới); block đối tác chèn thêm → chưa hỗ trợ (I8).</item>
    /// </list>
    /// Quét file đang mở: tư thế đã gộp khi đọc → chỉ vẽ lại. Cột / dầm đổi → trim lại dầm. Kiểm tra sau: đối tượng còn vân tay.
    /// </summary>
    internal sealed class ComponentPartnerApplier : IPartnerApplier
    {
        public ComponentPartnerApplier(string kind)
        {
            Kind = kind;
        }

        public string Kind { get; }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Cấu kiện đối tác chèn thêm chưa có dữ liệu BIM — vẽ bằng tool (nhận nuôi block: bước I8).");
            }

            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    return new PartnerApplyResult(); // đã xóa ngay trong file này
                }

                myId = Live(db, change.TheirHandle); // bản gốc đã bị thay bằng bản mới (MIRROR xóa gốc / cắt + dán)
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn đối tượng này trong file của bạn.");
            }

            ProjectSettings settings = ComponentsRuntime.CurrentSettings();
            var result = new PartnerApplyResult();
            ObjectId target = myId;
            PartnerApplyResult? stop;
            switch (Kind)
            {
                case BimKinds.Column:
                    stop = ApplyColumn(tr, db, change, myId, settings, result, out target);
                    break;
                case BimKinds.Beam:
                    stop = ApplyBeam(tr, db, change, myId, settings, result, out target);
                    break;
                default:
                    stop = ApplySlab(tr, db, change, myId, settings, result, out target);
                    break;
            }

            if (stop != null)
            {
                return stop;
            }

            if (change.ChangeType != ChangeTypes.Deleted
                && (target.IsNull || target.IsErased || Fingerprints.Read(tr, tr.GetObject(target, OpenMode.ForRead)) is null))
            {
                return PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.");
            }

            return result;
        }

        private static PartnerApplyResult? ApplyColumn(Transaction tr, Database db, PartnerChange change, ObjectId myId, ProjectSettings settings,
            PartnerApplyResult result, out ObjectId target)
        {
            target = myId;
            if (!(ColumnReader.TryRead(tr, myId) is ColumnItem item))
            {
                return PartnerApplyResult.Failed("Cột trong file của bạn không đọc được dữ liệu BIM.");
            }

            var renderer = new ColumnRenderer(tr, db, settings);
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                renderer.Erase(Open(tr, myId));
            }
            else if (change.ChangeType == ChangeTypes.Copied)
            {
                if (InFile(db, change, out ObjectId copyId) && ColumnReader.TryRead(tr, copyId) is ColumnItem copyItem)
                {
                    renderer.Update(Open(tr, copyId), copyItem.Column); // nhận ra bản sao → mã mới
                    target = copyId;
                }
                else
                {
                    Column copy = item.Column.Clone();
                    copy.Id = ComponentObjects.NewId();
                    if (Pose(change, () => ComponentSync.MoveColumn(copy, change.Base!, change.Theirs!)) is PartnerApplyResult failed)
                    {
                        return failed;
                    }

                    target = renderer.Create(copy, tr.GetObject(myId, OpenMode.ForRead).OwnerId);
                }
            }
            else
            {
                bool changed = false;
                if (PoseFields(change) && !change.InOpenFile)
                {
                    if (Pose(change, () => ComponentSync.MoveColumn(item.Column, change.Base!, change.Theirs!)) is PartnerApplyResult failed)
                    {
                        return failed;
                    }
                }

                changed |= PoseFields(change);
                ComponentSyncResult edited = ComponentSync.ApplyColumn(item.Column, Edits(change), ColumnTypeStore.Read(tr, db, out _));
                if (!edited.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                }

                result.Warnings.AddRange(edited.Notes);
                if (!(changed || edited.Changed))
                {
                    return Nothing(change, result);
                }

                renderer.Update(Open(tr, myId), item.Column);
            }

            result.Warnings.AddRange(renderer.Warnings);
            new BeamRenderer(tr, db, settings).RetrimAll(); // tiết diện / vị trí cột đổi → nét dầm cắt lại
            return null;
        }

        private static PartnerApplyResult? ApplyBeam(Transaction tr, Database db, PartnerChange change, ObjectId myId, ProjectSettings settings,
            PartnerApplyResult result, out ObjectId target)
        {
            target = myId;
            if (!(BeamReader.TryRead(tr, myId) is BeamItem item))
            {
                return PartnerApplyResult.Failed("Dầm trong file của bạn không đọc được dữ liệu BIM.");
            }

            var renderer = new BeamRenderer(tr, db, settings);
            var changed = new Dictionary<long, Beam>();
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                renderer.Erase(Open(tr, myId));
            }
            else if (change.ChangeType == ChangeTypes.Copied)
            {
                if (InFile(db, change, out ObjectId copyId))
                {
                    target = copyId; // RetrimAll vẽ lại → nhận ra bản sao → mã mới
                }
                else
                {
                    Beam copy = TPArch.Core.Persistence.JsonCodec.Deserialize<Beam>(TPArch.Core.Persistence.JsonCodec.Serialize(item.Beam));
                    copy.Id = ComponentObjects.NewId();
                    if (Pose(change, () => ComponentSync.MoveBeam(copy, change.Base!, change.Theirs!)) is PartnerApplyResult failed)
                    {
                        return failed;
                    }

                    target = renderer.Create(copy, tr.GetObject(myId, OpenMode.ForRead).OwnerId);
                }
            }
            else
            {
                if (PoseFields(change) && !change.InOpenFile
                    && Pose(change, () => ComponentSync.MoveBeam(item.Beam, change.Base!, change.Theirs!)) is PartnerApplyResult failed)
                {
                    return failed;
                }

                ComponentSyncResult edited = ComponentSync.ApplyBeam(item.Beam, Edits(change), BeamTypeStore.Read(tr, db, out _));
                if (!edited.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                }

                result.Warnings.AddRange(edited.Notes);
                if (!(PoseFields(change) || edited.Changed))
                {
                    return Nothing(change, result);
                }

                changed[item.Handle] = item.Beam;
            }

            renderer.RetrimAll(changed);
            return null;
        }

        private static PartnerApplyResult? ApplySlab(Transaction tr, Database db, PartnerChange change, ObjectId myId, ProjectSettings settings,
            PartnerApplyResult result, out ObjectId target)
        {
            target = myId;
            if (!(SlabReader.TryRead(tr, myId) is SlabItem item))
            {
                return PartnerApplyResult.Failed("Sàn trong file của bạn không đọc được dữ liệu BIM.");
            }

            List<SlabType> types = SlabTypeStore.Read(tr, db, out _);
            var renderer = new SlabRenderer(tr, db, settings, types);
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                renderer.Erase(Open(tr, myId));
                return null;
            }

            if (change.ChangeType == ChangeTypes.Copied)
            {
                if (InFile(db, change, out ObjectId copyId) && SlabReader.TryRead(tr, copyId) is SlabItem copyItem)
                {
                    renderer.Update(Open(tr, copyId), copyItem.Slab);
                    target = copyId;
                    return null;
                }

                Slab copy = item.Slab.Clone();
                copy.Id = ComponentObjects.NewId();
                if (Pose(change, () => ComponentSync.MoveSlab(copy, change.Base!, change.Theirs!)) is PartnerApplyResult failed)
                {
                    return failed;
                }

                target = renderer.Create(copy, tr.GetObject(myId, OpenMode.ForRead).OwnerId);
                return null;
            }

            if (PoseFields(change) && !change.InOpenFile
                && Pose(change, () => ComponentSync.MoveSlab(item.Slab, change.Base!, change.Theirs!)) is PartnerApplyResult moveFailed)
            {
                return moveFailed;
            }

            ComponentSyncResult edited = ComponentSync.ApplySlab(item.Slab, Edits(change), types);
            if (!edited.Ok)
            {
                return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
            }

            result.Warnings.AddRange(edited.Notes);
            if (!(PoseFields(change) || edited.Changed))
            {
                return Nothing(change, result);
            }

            renderer.Update(Open(tr, myId), item.Slab);
            return null;
        }

        /// <summary>Áp dời / xoay / lật (cần vân tay gốc + hiện trạng); lỗi → kết quả dừng.</summary>
        private static PartnerApplyResult? Pose(PartnerChange change, Func<ComponentSyncResult> move)
        {
            if (change.Base is null || change.Theirs is null)
            {
                return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng trong file đối tác.");
            }

            ComponentSyncResult moved = move();
            return moved.Ok ? null : PartnerApplyResult.Failed(string.Join(" ", moved.Errors));
        }

        private static bool PoseFields(PartnerChange change) =>
            change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation
                || f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale);

        private static List<FieldChange> Edits(PartnerChange change) =>
            change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

        private static PartnerApplyResult Nothing(PartnerChange change, PartnerApplyResult result)
        {
            foreach (FieldChange field in change.Fields.Where(f => f.Field == ChangeFields.Layer || f.Field == ChangeFields.Block))
            {
                result.Warnings.Add($"Bỏ qua {field.Label}: cột / dầm / sàn trong file của bạn giữ layer, tên block đang có.");
            }

            return PartnerApplyResult.NotSupported(result.Warnings.Count > 0 ? string.Join(" ", result.Warnings) : "Không có thay đổi nào áp được.");
        }

        /// <summary>Quét file đang mở: bản sao của đối tác nằm ngay trong file.</summary>
        private static bool InFile(Database db, PartnerChange change, out ObjectId copyId)
        {
            copyId = change.InOpenFile ? Live(db, change.TheirHandle) : ObjectId.Null;
            return !copyId.IsNull;
        }

        private static BlockReference Open(Transaction tr, ObjectId id) => (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
