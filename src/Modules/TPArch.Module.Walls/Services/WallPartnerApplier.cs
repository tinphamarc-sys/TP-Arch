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

            if (change.Payload.Length > 0)
            {
                return ApplyRegionPatch(tr, db, change); // vùng gộp bị sửa → hình tường mới (W4b)
            }

            var warnings = new List<string>();
            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.InOpenFile)
            {
                if (change.ChangeType == ChangeTypes.Deleted)
                {
                    PartnerApplyResult orphans = EraseOrphanDoors(tr, db, change.MyHandle);
                    // Nét tim tường nét rời đã bị xóa trong file (file đã lưu không còn đối tượng) → dựng lại vùng của tầng có vùng chứa tường đó (mọi Model / Layout).
                    List<(ObjectId Space, string Level)> levels = WallRegionScanner.LevelsOf(tr, db, change.BimId);
                    if (levels.Count > 0)
                    {
                        var cleaner = new WallRenderer(tr, db, WallsRuntime.Settings.GetCurrent());
                        foreach ((ObjectId space, string level) in levels)
                        {
                            cleaner.TouchLevel(space, level);
                        }

                        cleaner.FlushRegions();
                        orphans.Warnings.AddRange(cleaner.Warnings);
                    }

                    return orphans;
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
                DBObject copyObject = tr.GetObject(newId, OpenMode.ForRead);
                BimFingerprint? copyStored = Fingerprints.Read(tr, copyObject);
                BimFingerprint? copyActual = copyStored is null ? null
                    : copyObject is BlockReference copyReference ? Fingerprints.Capture(tr, copyReference) // tường block cũ
                    : copyObject is Curve copyCarrier ? Fingerprints.CaptureCarrier(copyCarrier, copyStored) // tường nét rời (W4b)
                    : null;
                if (copyStored != null && copyActual != null)
                {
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

        /// <summary>
        /// Vùng gộp bị sửa (W4b): tường của bạn nhận hình đối tác sửa (<see cref="WallRegionPatch"/>) — kiểm tra trước: tường còn, chưa bị sửa từ lúc gửi / lúc quét;
        /// sau: hợp lệ, vẽ lại + tự trim các tường cùng không gian, còn đọc được.
        /// </summary>
        private static PartnerApplyResult ApplyRegionPatch(Transaction tr, Database db, PartnerChange change)
        {
            WallRegionPatch? patch = WallRegionPatch.FromJson(change.Payload);
            if (patch?.After is null || patch.Before is null)
            {
                return PartnerApplyResult.Failed("Dữ liệu dòng này hỏng — quét lại.");
            }

            var warnings = new List<string>();
            ObjectId myId = Live(db, change.MyHandle);
            WallItem? item = myId.IsNull ? null : WallSelection.TryRead(tr, myId, warnings);
            if (item is null)
            {
                return PartnerApplyResult.Failed("Không còn tường này trong file của bạn.");
            }

            if (!WallRegionChanges.SameShape(item.Wall, patch.Before))
            {
                return PartnerApplyResult.Failed(change.InOpenFile
                    ? "Tường đã đổi sau lần quét — quét lại."
                    : "Bạn cũng đã sửa tường này sau khi gửi — không tự áp; sửa bằng tool nếu cần.");
            }

            Wall merged = WallRegionChanges.Merge(item.Wall, patch.After);
            IReadOnlyList<string> errors = WallValidator.Validate(merged);
            if (errors.Count > 0)
            {
                return PartnerApplyResult.Failed($"Tường {merged.Name}: {errors[0]}");
            }

            var renderer = new WallRenderer(tr, db, WallsRuntime.Settings.GetCurrent());
            ObjectId drawn = renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), merged);

            // Tự trim các tường cùng không gian (dày / dời / dài ra đổi chỗ giao) — như sau lệnh sửa tường.
            ObjectId space = tr.GetObject(drawn, OpenMode.ForRead).OwnerId;
            // Bản COPY nét tim chưa đồng bộ trùng mã tường → chỉ giữ bản gốc (vân tay đúng handle), không thì hai tường nhận chung chỗ nối.
            List<WallItem> neighbours = WallSelection.All(tr, db, new List<string>())
                .Where(w => tr.GetObject(w.Id, OpenMode.ForRead).OwnerId == space)
                .GroupBy(w => w.Wall.Id, StringComparer.Ordinal)
                .Select(g => g.OrderBy(w => Fingerprints.Read(tr, tr.GetObject(w.Id, OpenMode.ForRead))?.Handle == w.Id.Handle.Value ? 0 : 1)
                    .ThenBy(w => w.Id.Handle.Value).First())
                .ToList();
            var rejoined = new List<WallItem>();
            Commands.WallCommands.JoinChanges(neighbours, new HashSet<WallItem>(), rejoined, warnings);
            foreach (WallItem other in rejoined)
            {
                renderer.Update((Entity)tr.GetObject(other.Id, OpenMode.ForWrite, false, true), other.Wall);
            }

            renderer.FlushRegions();
            var result = new PartnerApplyResult();
            result.Warnings.AddRange(warnings.Concat(renderer.Warnings).Distinct());
            return Verify(tr, drawn) ?? result;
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
