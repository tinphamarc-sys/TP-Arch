using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho CỬA / CỬA SỔ (block cửa riêng, ADR-0011 I3): dời / xoay / lật / sửa MA_KIEU · RONG · CAO · CAO_DO → sửa lỗ
    /// mở trong tường (<see cref="OpeningSync"/>); xóa → bỏ lỗ mở; bản sao → thêm lỗ mở. Dời tính theo ĐỘ DỜI của đối tác (so với lúc gửi) cộng
    /// vào vị trí cửa trong file của bạn — bạn có dời tường sau khi gửi thì cửa vẫn dời đúng. Áp xong vẽ lại tường, kiểm tra block cửa còn vân tay.
    /// </summary>
    internal sealed class DoorPartnerApplier : IPartnerApplier, IPartnerApplierPreparation
    {
        public string Kind => BimKinds.Door;

        /// <summary>
        /// Đổi MA_KIEU (hoặc chữ tên trên block động — I8a, ánh xạ sang MA_KIEU) sang kiểu dùng block thư viện → nạp block trước (ngoài giao dịch),
        /// như lệnh đặt cửa.
        /// </summary>
        public void Prepare(Database db, IReadOnlyList<PartnerChange> changes, ICollection<string> warnings)
        {
            if (!changes.Any(c => c.Field(ChangeFields.AttributePrefix + OpeningAttributeTags.TypeCode) != null
                || c.Fields.Any(f => f.Field.StartsWith(ChangeFields.AttributePrefix, System.StringComparison.OrdinalIgnoreCase)
                    && c.Theirs != null && c.Theirs.Dynamic.Count > 0)))
            {
                return;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            foreach (DoorType type in db.Run(tr => DoorTypeStore.Read(tr, db, settings, out _)))
            {
                DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings);
            }
        }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added)
            {
                return PartnerApplyResult.NotSupported("Cửa đối tác chèn thêm chưa có dữ liệu BIM — đặt cửa bằng tool (nhận nuôi block: bước I8).");
            }

            var warnings = new List<string>();
            ObjectId myId = Live(db, change.MyHandle);
            if (myId.IsNull && change.ChangeType == ChangeTypes.Deleted)
            {
                return RemoveErased(tr, db, change.MyHandle, warnings);
            }

            if (myId.IsNull && change.InOpenFile)
            {
                myId = Live(db, change.TheirHandle); // quét file đang mở: bản gốc đã bị thay bằng bản mới (MIRROR / cắt + dán)
            }

            if (myId.IsNull)
            {
                return PartnerApplyResult.Failed("Không còn cửa này trong file của bạn.");
            }

            (WallItem Item, string OpeningId)? hit = WallSelection.TryReadOpening(tr, myId, warnings);
            WallOpening? opening = hit?.Item.Wall.Openings.FirstOrDefault(o => o.Id == hit.Value.OpeningId);
            if (!hit.HasValue || opening is null)
            {
                return PartnerApplyResult.Failed("Cửa trong file của bạn không còn gắn với tường — đặt lại cửa bằng tool.");
            }

            WallItem item = hit.Value.Item;
            var myReference = (BlockReference)tr.GetObject(myId, OpenMode.ForRead);
            BimFingerprint mine = Fingerprints.Read(tr, myReference) ?? Fingerprints.Capture(tr, myReference);
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            var result = new PartnerApplyResult();
            switch (change.ChangeType)
            {
                case ChangeTypes.Deleted:
                    item.Wall.Openings.Remove(opening);
                    break;
                case ChangeTypes.Copied:
                {
                    Vector2 at = CopyPoint(item.Wall, opening, mine, change.Base, change.Theirs);
                    OpeningSyncResult copy = OpeningSync.AddCopy(item.Wall, opening, at);
                    if (!copy.Ok)
                    {
                        return PartnerApplyResult.Failed(string.Join(" ", copy.Errors));
                    }

                    break;
                }

                default:
                {
                    if (change.Theirs is null || change.Base is null)
                    {
                        return PartnerApplyResult.Failed("Thiếu vân tay gốc / hiện trạng của cửa trong file đối tác.");
                    }

                    BimFingerprint after = change.Theirs.Clone();
                    Vector2 moved = Shifted(mine, change.Base, change.Theirs);
                    after.X = moved.X;
                    after.Y = moved.Y;
                    BimFingerprint before = change.Base.Clone();
                    before.X = mine.X;
                    before.Y = mine.Y;
                    OpeningSyncResult sync = OpeningSync.Apply(item.Wall, opening, change.Fields, before, after,
                        DoorTypeStore.Read(tr, db, settings, out _));
                    if (!sync.Ok)
                    {
                        return PartnerApplyResult.Failed(string.Join(" ", sync.Errors));
                    }

                    result.Warnings.AddRange(sync.Notes);
                    if (!sync.Changed)
                    {
                        return PartnerApplyResult.NotSupported(sync.Notes.Count > 0 ? string.Join(" ", sync.Notes) : "Không có thay đổi nào của cửa áp được.");
                    }

                    break;
                }
            }

            var renderer = new WallRenderer(tr, db, settings);
            renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
            renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
            result.Warnings.AddRange(renderer.Warnings);

            // Kiểm tra sau: mọi lỗ mở của tường có block cửa đọc được vân tay (không thì bộ chạy hoàn tác).
            foreach (KeyValuePair<string, long> pair in item.Wall.OpeningRefs)
            {
                if (!db.TryGetObjectId(new Handle(pair.Value), out ObjectId doorId) || doorId.IsErased
                    || Fingerprints.Read(tr, tr.GetObject(doorId, OpenMode.ForRead)) is null)
                {
                    return PartnerApplyResult.Failed("Vẽ lại tường xong không thấy block cửa — đã hoàn tác.");
                }
            }

            return result;
        }

        /// <summary>
        /// "Quét file đang mở": block cửa đã bị xóa ngay trong file này → tìm tường còn giữ handle đó trong <see cref="Wall.OpeningRefs"/>, bỏ lỗ mở.
        /// </summary>
        private static PartnerApplyResult RemoveErased(Transaction tr, Database db, long handle, List<string> warnings)
        {
            foreach (WallItem item in WallSelection.All(tr, db, warnings))
            {
                string? openingId = item.Wall.OpeningRefs.FirstOrDefault(p => p.Value == handle && handle != 0).Key;
                if (openingId is null || item.Wall.Openings.RemoveAll(o => o.Id == openingId) == 0)
                {
                    continue;
                }

                item.Wall.OpeningRefs.Remove(openingId);
                var renderer = new WallRenderer(tr, db, WallsRuntime.Settings.GetCurrent());
                renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
                var result = new PartnerApplyResult();
                result.Warnings.AddRange(renderer.Warnings);
                return result;
            }

            return PartnerApplyResult.Failed("Không còn cửa này trong file của bạn.");
        }

        private static ObjectId Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : ObjectId.Null;

        /// <summary>
        /// Điểm neo bản sao: block thường = vị trí của bạn + độ dời của bản sao; block động (I8a, đặt tại mép bản lề) = neo cửa của bạn qua phép
        /// biến đổi gốc → bản sao (tính trong hệ toạ độ lúc gửi rồi cộng độ lệch của bạn).
        /// </summary>
        private static Vector2 CopyPoint(Wall wall, WallOpening opening, BimFingerprint mine, BimFingerprint? baseline, BimFingerprint? theirs)
        {
            (Vector2 Point, double Angle)? anchor = opening.Style.IsDynamic ? OpeningObjects.Anchor(wall, opening) : null;
            if (!anchor.HasValue || baseline is null || theirs is null)
            {
                return Shifted(mine, baseline, theirs);
            }

            var offset = new Vector2(mine.X - baseline.X, mine.Y - baseline.Y);
            Vector2 atSend = DynamicDoors.CopyAnchor(anchor.Value.Point - offset, baseline, theirs);
            return atSend + offset;
        }

        /// <summary>Vị trí cửa của bạn + độ dời của đối tác (hiện trạng − gốc).</summary>
        private static Vector2 Shifted(BimFingerprint mine, BimFingerprint? baseline, BimFingerprint? theirs)
        {
            if (baseline is null || theirs is null)
            {
                return new Vector2(mine.X, mine.Y);
            }

            return new Vector2(mine.X + (theirs.X - baseline.X), mine.Y + (theirs.Y - baseline.Y));
        }
    }
}
