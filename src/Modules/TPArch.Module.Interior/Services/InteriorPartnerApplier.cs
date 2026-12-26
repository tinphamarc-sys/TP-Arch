using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho PHÒNG (tag <c>TPA_PHONG_…</c>) và ĐỒ NỘI THẤT (block thư viện), ADR-0011 I6 — một lớp, đăng ký hai loại:
    /// <list type="bullet">
    /// <item>phòng: sửa TEN_PHONG / SO_PHONG / vật liệu / cao trần; dời tag → biên tính lại theo tường; xóa; bản sao → phòng mới;</item>
    /// <item>đồ: dời / xoay / lật (tư thế block của bạn theo phép biến đổi của đối tác); TEN / RONG / SAU (đồ dựng sẵn); xóa; bản sao;</item>
    /// <item>đổi sang block khác / block đối tác chèn thêm → chưa hỗ trợ (đổi bằng tool; nhận nuôi: I8).</item>
    /// </list>
    /// Quét file đang mở: tư thế đã có trong file → chỉ đồng bộ dữ liệu. Áp xong vẽ lại bảng thống kê, kiểm tra còn vân tay.
    /// </summary>
    internal sealed class InteriorPartnerApplier : IPartnerApplier
    {
        public InteriorPartnerApplier(string kind)
        {
            Kind = kind;
        }

        public string Kind { get; }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Đối tác chèn thêm chưa có dữ liệu BIM — đặt bằng tool (nhận nuôi block: bước I8).");
            }

            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    return new PartnerApplyResult(); // đã xóa ngay trong file này
                }

                myId = Live(db, change.TheirHandle);
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn đối tượng này trong file của bạn.");
            }

            ProjectSettings settings = InteriorRuntime.CurrentSettings();
            var result = new PartnerApplyResult();
            ObjectId target;
            PartnerApplyResult? stop;
            if (Kind == BimKinds.Room)
            {
                stop = ApplyRoom(tr, db, change, myId, settings, result, out target);
            }
            else
            {
                stop = ApplyFurniture(tr, db, change, myId, settings, result, out target);
            }

            if (stop != null)
            {
                return stop;
            }

            RoomTables.UpdateAll(tr, db, settings);
            if (change.ChangeType != ChangeTypes.Deleted
                && (target.IsNull || target.IsErased || Fingerprints.Read(tr, tr.GetObject(target, OpenMode.ForRead)) is null))
            {
                return PartnerApplyResult.Failed("Vẽ lại xong không đọc được dữ liệu BIM — đã hoàn tác.");
            }

            return result;
        }

        private static PartnerApplyResult? ApplyRoom(Transaction tr, Database db, PartnerChange change, ObjectId myId, ProjectSettings settings,
            PartnerApplyResult result, out ObjectId target)
        {
            target = myId;
            if (!(RoomReader.TryRead(tr, myId) is RoomItem item))
            {
                return PartnerApplyResult.Failed("Phòng trong file của bạn không đọc được dữ liệu BIM.");
            }

            var renderer = new RoomRenderer(tr, db, settings);
            var notes = new List<string>();
            if (change.ChangeType == ChangeTypes.Deleted)
            {
                renderer.Erase(Open(tr, myId));
                return null;
            }

            if (change.ChangeType == ChangeTypes.Copied)
            {
                if (InFile(db, change, out ObjectId copyId) && RoomReader.TryRead(tr, copyId) is RoomItem copyItem)
                {
                    InteriorEditSync.RefreshBoundary(tr, db, copyItem.Room, notes);
                    renderer.Update(Open(tr, copyId), copyItem.Room); // nhận ra bản sao → mã mới
                    target = copyId;
                }
                else
                {
                    if (change.Base is null || change.Theirs is null)
                    {
                        return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của bản sao phòng.");
                    }

                    Room copy = item.Room.Clone();
                    copy.Id = Guid.NewGuid().ToString("D");
                    InteriorSync.MoveRoom(copy, change.Base, change.Theirs);
                    InteriorEditSync.RefreshBoundary(tr, db, copy, notes);
                    target = renderer.Create(copy, tr.GetObject(myId, OpenMode.ForRead).OwnerId);
                }

                result.Warnings.AddRange(notes);
                return null;
            }

            bool moved = Pose(change) || change.Fields.Any(f => f.Field == ChangeFields.Scale);
            BlockReference tag = Open(tr, myId);
            if (moved && !change.InOpenFile)
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của phòng.");
                }

                InteriorSync.MoveRoom(item.Room, change.Base, change.Theirs);
                BlockPose from = BlockPose.Of(change.Base), to = BlockPose.Of(change.Theirs);
                if (from.Uniform && to.Uniform && from.Size > 0 && to.Size > 0)
                {
                    tag.TransformBy(Matrix(from, to)); // đối tác xoay / lật / phóng tên phòng → tên phòng của bạn cũng vậy; chỗ đứng: Update đưa về đúng điểm tag
                }
            }

            InteriorSyncResult edited = InteriorSync.ApplyRoom(item.Room, Edits(change));
            if (!edited.Ok)
            {
                return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
            }

            result.Warnings.AddRange(edited.Notes);
            if (!(moved || edited.Changed))
            {
                return PartnerApplyResult.NotSupported(edited.Notes.Count > 0 ? string.Join(" ", edited.Notes) : "Không có thay đổi nào của phòng áp được.");
            }

            if (moved)
            {
                InteriorEditSync.RefreshBoundary(tr, db, item.Room, notes);
            }

            result.Warnings.AddRange(notes);
            renderer.Update(tag, item.Room);
            return null;
        }

        private static PartnerApplyResult? ApplyFurniture(Transaction tr, Database db, PartnerChange change, ObjectId myId, ProjectSettings settings,
            PartnerApplyResult result, out ObjectId target)
        {
            target = myId;
            BlockReference reference = Open(tr, myId);
            if (!(FurnitureStore.TryRead(tr, reference) is Furniture item))
            {
                return PartnerApplyResult.Failed("Đồ trong file của bạn không đọc được dữ liệu BIM.");
            }

            if (change.ChangeType == ChangeTypes.Deleted)
            {
                reference.Erase();
                return null;
            }

            if (change.ChangeType == ChangeTypes.Copied)
            {
                if (InFile(db, change, out ObjectId copyId) && FurnitureStore.TryRead(tr, tr.GetObject(copyId, OpenMode.ForRead)) is Furniture copied)
                {
                    copied.Id = Guid.NewGuid().ToString("D");
                    FurnitureStore.Save(tr, Open(tr, copyId), copied);
                    target = copyId;
                    return null;
                }

                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của bản sao đồ.");
                }

                Furniture copy = JsonCodec.Deserialize<Furniture>(JsonCodec.Serialize(item));
                copy.Id = Guid.NewGuid().ToString("D");
                (Vector2 at, double rotation, double scaleY) = NewPose(reference, change);
                ObjectId definition = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord; // block động: giữ tính động
                target = FurnitureStore.Create(tr, db, settings, copy, definition, at.ToPoint3d(), rotation, reference.OwnerId);
                ((BlockReference)tr.GetObject(target, OpenMode.ForWrite)).ScaleFactors = new Scale3d(1, scaleY, 1);
                FurnitureStore.Save(tr, (BlockReference)tr.GetObject(target, OpenMode.ForWrite), copy); // vân tay sau khi lật
                return null;
            }

            bool moved = Pose(change);
            if (moved && !change.InOpenFile)
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của đồ.");
                }

                (Vector2 at, double rotation, double scaleY) = NewPose(reference, change);
                reference.Position = at.ToPoint3d();
                reference.Rotation = rotation;
                reference.ScaleFactors = new Scale3d(1, scaleY, 1);
            }

            FurnitureModel? model = item.Source == FurnitureSource.File ? FurnitureLibrary.ModelOf(tr, reference.BlockTableRecord) : null;
            InteriorSyncResult edited = InteriorSync.ApplyFurniture(item, Edits(change), model?.Fixed == false);
            if (!edited.Ok)
            {
                return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
            }

            foreach (FieldChange field in change.Fields.Where(f => f.Field == ChangeFields.Block))
            {
                result.Warnings.Add($"Bỏ qua {field.Label} (đổi mẫu đồ bằng tool).");
            }

            // Block động (I8c): tham số đối tác kéo → đặt lên block của bạn (quét file đang mở: đã nằm sẵn), kích thước đồ theo hình mới.
            bool dynamicChanged = false;
            if (change.Fields.Any(f => f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase)))
            {
                var dynamicWarnings = new List<string>();
                if (!change.InOpenFile)
                {
                    DynamicBlocks.ApplyChanges(reference, change.Fields, dynamicWarnings);
                }

                result.Warnings.AddRange(dynamicWarnings);
                dynamicChanged = FurnitureAdopter.ResizeFromBlock(tr, reference, item) || change.InOpenFile || dynamicWarnings.Count == 0;
            }

            if (!(moved || edited.Changed || dynamicChanged))
            {
                return PartnerApplyResult.NotSupported(result.Warnings.Count > 0 ? string.Join(" ", result.Warnings) : "Không có thay đổi nào của đồ áp được.");
            }

            if (edited.Resized)
            {
                reference.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null, model);
            }

            FurnitureStore.Save(tr, reference, item);
            return null;
        }

        /// <summary>Tư thế block đồ của bạn sau phép biến đổi gốc → đối tác.</summary>
        private static (Vector2 At, double Rotation, double ScaleY) NewPose(BlockReference reference, PartnerChange change)
        {
            Func<Vector2, Vector2> map = BimPose.Map(change.Base!, change.Theirs!);
            return BimPose.Apply(map, new Vector2(reference.Position.X, reference.Position.Y), reference.Rotation,
                reference.ScaleFactors.X, reference.ScaleFactors.Y);
        }

        /// <summary>Phép đưa vật đứng ở <paramref name="from"/> sang <paramref name="to"/>.</summary>
        private static Matrix3d Matrix(BlockPose from, BlockPose to)
        {
            Func<Vector2, Vector2> map = BlockPose.Map(from, to);
            Vector2 origin = map(Vector2.Zero), x = map(new Vector2(1, 0)) - origin, y = map(new Vector2(0, 1)) - origin;
            double size = x.Length;
            return Matrix3d.AlignCoordinateSystem(Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                origin.ToPoint3d(), new Vector3d(x.X, x.Y, 0), new Vector3d(y.X, y.Y, 0), new Vector3d(0, 0, size));
        }

        private static bool Pose(PartnerChange change) =>
            change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror);

        private static List<FieldChange> Edits(PartnerChange change) =>
            change.Fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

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
