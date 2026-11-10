using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho TƯỜNG (block <c>TPA_TUONG_…</c>, ADR-0011 I4):
    /// <list type="bullet">
    /// <item>dời / xoay / lật cả block → phép biến đổi gốc → đối tác áp vào đường vẽ tường của bạn (cửa, chỗ nối đi theo);</item>
    /// <item>sửa thuộc tính MA_KIEU / DAY / CAO / CAO_DO_CHAN → dữ liệu tường (<see cref="WallSync"/>);</item>
    /// <item>xóa → xóa tường (cả block cửa của nó); bản sao → tường mới (mã mới);</item>
    /// <item>block tường đối tác chèn thêm (không vân tay) / sửa nét bên trong block → chưa hỗ trợ (nhận nuôi: I8).</item>
    /// </list>
    /// Quét file đang mở: dời / xoay đã gộp vào dữ liệu khi đọc tường → chỉ vẽ lại. Áp xong kiểm tra tường còn vân tay + đọc được dữ liệu.
    /// Chỗ nối với tường khác cập nhật ở lần vẽ lại sau (⟳ / TPA_WALL_REGEN / sửa tường).
    /// </summary>
    internal sealed class WallPartnerApplier : IPartnerApplier
    {
        public string Kind => BimKinds.Wall;

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Tường đối tác chèn thêm chưa có dữ liệu BIM — vẽ bằng tool (nhận nuôi nét / block: bước I8).");
            }

            var warnings = new List<string>();
            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    return EraseOrphanDoors(tr, db, change.MyHandle);
                }

                myId = Live(db, change.TheirHandle); // quét file đang mở: bản gốc đã bị thay bằng bản mới
                if (!myId.IsNull && WallSelection.TryRead(tr, myId, warnings) is WallItem standIn)
                {
                    // Cửa của bản gốc (đi theo bản mới) còn trỏ tới tường đã mất → xóa; vẽ lại sinh cửa mới.
                    EraseDoors(tr, db, d => d.Link.WallId == standIn.Wall.Id && Live(db, d.Link.WallHandle).IsNull);
                }
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn tường này trong file của bạn.");
            }

            WallItem? item = WallSelection.TryRead(tr, myId, warnings);
            if (item is null)
            {
                return PartnerApplyResult.Failed("Tường trong file của bạn không đọc được dữ liệu BIM — sửa bằng tool.");
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            var renderer = new WallRenderer(tr, db, settings);
            var result = new PartnerApplyResult();
            switch (change.ChangeType)
            {
                case ChangeTypes.Deleted:
                    renderer.Erase((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true));
                    renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
                    result.Warnings.AddRange(renderer.Warnings);
                    return result;
                case ChangeTypes.Copied:
                    return Copy(tr, db, change, item, renderer);
                default:
                {
                    PartnerApplyResult? failed = Modify(tr, db, change, item, result);
                    if (failed != null)
                    {
                        return failed;
                    }

                    break;
                }
            }

            ObjectId drawn = renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
            renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
            result.Warnings.AddRange(renderer.Warnings);
            return Verify(tr, drawn) ?? result;
        }

        /// <summary>Dời / xoay / lật + thuộc tính; null = áp được (vẽ lại ở ngoài), khác null = dừng với kết quả đó.</summary>
        private static PartnerApplyResult? Modify(Transaction tr, Database db, PartnerChange change, WallItem item, PartnerApplyResult result)
        {
            if (change.Base is null || change.Theirs is null)
            {
                return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của tường trong file đối tác.");
            }

            bool changed = false;
            bool pose = change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation
                || f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale);
            if (pose && !change.InOpenFile)
            {
                WallSyncResult moved = WallSync.ApplyPose(item.Wall, change.Base, change.Theirs);
                if (!moved.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", moved.Errors));
                }

                changed |= moved.Changed;
            }
            else if (pose)
            {
                changed = true; // file đang mở: đã gộp khi đọc tường
            }

            List<FieldChange> edits = change.Fields
                .Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
            if (edits.Count > 0)
            {
                var warnings = new List<string>();
                List<Wall> all = WallSelection.All(tr, db, warnings).Select(w => w.Wall).ToList();
                List<WallType> types = WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);
                WallSyncResult edited = WallSync.ApplyAttributes(item.Wall, edits, types, WallExterior.ExteriorSideOnLevel(item.Wall, all));
                if (!edited.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", edited.Errors));
                }

                result.Warnings.AddRange(edited.Notes);
                changed |= edited.Changed;
            }

            foreach (FieldChange field in change.Fields.Where(f => f.Field == ChangeFields.Layer || f.Field == ChangeFields.Block))
            {
                result.Warnings.Add($"Bỏ qua {field.Label} (tường luôn theo layer / block chuẩn của tool).");
            }

            return changed ? null : PartnerApplyResult.NotSupported(
                result.Warnings.Count > 0 ? string.Join(" ", result.Warnings) : "Không có thay đổi nào của tường áp được.");
        }

        private static PartnerApplyResult Copy(Transaction tr, Database db, PartnerChange change, WallItem item, WallRenderer renderer)
        {
            ObjectId newId;
            if (change.InOpenFile && !Live(db, change.TheirHandle).IsNull)
            {
                // Bản sao nằm ngay trong file: vẽ lại chính nó (Update nhận ra bản sao → tường mới).
                newId = Live(db, change.TheirHandle);
                var warnings = new List<string>();
                WallItem? copyItem = WallSelection.TryRead(tr, newId, warnings);
                if (copyItem is null)
                {
                    return PartnerApplyResult.Failed("Bản sao tường không đọc được dữ liệu BIM.");
                }

                // Cửa đi kèm bản sao (bảng đã bỏ dòng của chúng) → xóa; vẽ lại sinh cửa riêng cho tường bản sao.
                BimFingerprint? copyStored = Fingerprints.Read(tr, tr.GetObject(newId, OpenMode.ForRead));
                if (copyStored != null && tr.GetObject(newId, OpenMode.ForRead) is BlockReference copyReference) // tường block cũ; tường nét rời: bộ áp làm ở W4
                {
                    BimFingerprint copyActual = Fingerprints.Capture(tr, copyReference);
                    Func<TPArch.Core.Geometry.Vector2, TPArch.Core.Geometry.Vector2> map = BimPose.Map(copyStored, copyActual);
                    bool mirrored = BimPose.MirrorChanged(copyStored, copyActual);
                    EraseDoors(tr, db, d => d.IsCopy && d.Stored != null && d.Link.WallId == copyItem.Wall.Id
                        && BimPose.FollowsMap(map, mirrored, d.Stored, d.Actual, 1.0));
                }

                renderer.Update((Entity)tr.GetObject(newId, OpenMode.ForWrite, false, true), copyItem.Wall);
                renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
            }
            else
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của bản sao tường.");
                }

                Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(item.Wall));
                WallObjects.MakeCopy(copy);
                WallSyncResult placed = WallSync.ApplyPose(copy, change.Base, change.Theirs);
                if (!placed.Ok)
                {
                    return PartnerApplyResult.Failed(string.Join(" ", placed.Errors));
                }

                newId = renderer.Create(copy, tr.GetObject(item.Id, OpenMode.ForRead).OwnerId);
                renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
            }

            var result = new PartnerApplyResult();
            result.Warnings.AddRange(renderer.Warnings);
            return Verify(tr, newId) ?? result;
        }

        private static void EraseDoors(Transaction tr, Database db, Func<DoorRefState, bool> match)
        {
            foreach (DoorRefState door in OpeningRefScanner.All(tr, db).Where(match))
            {
                tr.GetObject(door.Id, OpenMode.ForWrite, false, true).Erase();
            }
        }

        /// <summary>Quét file đang mở, tường bị xóa ngay trong file: dọn block cửa còn trỏ tới tường đó.</summary>
        private static PartnerApplyResult EraseOrphanDoors(Transaction tr, Database db, long wallHandle)
        {
            int erased = 0;
            foreach (DoorRefState door in OpeningRefScanner.All(tr, db).Where(d => wallHandle != 0 && d.Link.WallHandle == wallHandle))
            {
                tr.GetObject(door.Id, OpenMode.ForWrite, false, true).Erase();
                erased++;
            }

            var result = new PartnerApplyResult();
            if (erased > 0)
            {
                result.Warnings.Add($"Đã xóa {erased} block cửa còn sót của tường đó.");
            }

            return result;
        }

        /// <summary>Kiểm tra sau: tường còn vân tay + đọc được (không thì bộ chạy hoàn tác).</summary>
        private static PartnerApplyResult? Verify(Transaction tr, ObjectId wallId)
        {
            var warnings = new List<string>();
            DBObject wall = tr.GetObject(wallId, OpenMode.ForRead);
            return Fingerprints.Read(tr, wall) is null || WallSelection.TryRead(tr, wallId, warnings) is null
                ? PartnerApplyResult.Failed("Vẽ lại tường xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : null;
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;
    }
}
