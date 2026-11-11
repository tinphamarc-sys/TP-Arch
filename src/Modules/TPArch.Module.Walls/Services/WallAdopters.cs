using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Nhận nuôi BLOCK CỬA chưa có dữ liệu BIM (ADR-0011 I8b): <c>TPA_CUA_…</c> dán từ file khác, block của model thư viện / kiểu cửa (thường hoặc
    /// động — vd. block công ty). Đọc block (Core <see cref="DoorAdoption"/>) → lỗ mở trên tường gần nhất → vẽ lại tường (cửa chuẩn của tool); block
    /// gốc nằm ngay trong file thì xóa. Không nằm trên tường nào / không đủ chỗ → lỗi, giữ nguyên.
    /// </summary>
    internal sealed class DoorAdopter : IAdopter, IPartnerApplierPreparation
    {
        public string Kind => BimKinds.Door;

        public IEnumerable<string> BlockPrefixes => new[] { OpeningObjects.BlockPrefix };

        public IEnumerable<string> BlockNames(Transaction tr, Database mine)
        {
            var names = new List<string>();
            names.AddRange(WallsRuntime.Library.Load().Models.Where(m => m.Style.HasBlock).Select(m => m.Style.BlockName));
            names.AddRange(DoorTypeStore.Read(tr, mine, WallsRuntime.Settings.GetCurrent(), out _)
                .Where(t => t.Style != null && t.Style.HasBlock).Select(t => t.Style.BlockName));
            return names;
        }

        public IEnumerable<string> CurveLayers(Transaction tr, Database mine) => Array.Empty<string>();

        /// <summary>Cửa từ file đối tác (không nằm trong file đang mở): nạp block thư viện trước (ngoài giao dịch) để vẽ đúng block.</summary>
        public void Prepare(Database db, IReadOnlyList<PartnerChange> changes, ICollection<string> warnings)
        {
            foreach (string name in changes.Where(c => !c.InOpenFile && c.Theirs != null).Select(c => c.Theirs!.Block).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!name.StartsWith(OpeningObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    DoorBlocks.Ensure(db, WallsRuntime.Library, name, warnings);
                }
            }
        }

        public PartnerApplyResult Adopt(Transaction tr, Database db, PartnerChange change)
        {
            if (change.Theirs is null)
            {
                return PartnerApplyResult.Failed("Thiếu hiện trạng của block cửa.");
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
            AdoptedDoor? door = DoorAdoption.Read(change.Theirs, types, WallsRuntime.Library.Load().Models, WallsRuntime.CurrentOpening(settings));
            if (door is null)
            {
                return PartnerApplyResult.Failed($"Block \"{change.Theirs.Block}\" không phải block của model / kiểu cửa nào — gắn block vào model (Thư viện cửa) rồi làm lại.");
            }

            var warnings = new List<string>();
            List<WallItem> walls = WallSelection.All(tr, db, warnings);
            int? index = DoorAdoption.FindWall(walls.Select(w => w.Wall).ToList(), door.Center);
            if (!index.HasValue)
            {
                return PartnerApplyResult.Failed("Cửa không nằm trên tường nào của tool — dời cửa vào tường (hoặc nhận nuôi nét tim tường trước) rồi làm lại.");
            }

            WallItem item = walls[index.Value];
            OpeningSyncResult added = DoorAdoption.Add(item.Wall, door);
            if (!added.Ok)
            {
                return PartnerApplyResult.Failed(string.Join(" ", added.Errors));
            }

            if (change.InOpenFile && Live(db, change.TheirHandle) is ObjectId source && !source.IsNull)
            {
                tr.GetObject(source, OpenMode.ForWrite, false, true).Erase(); // block gốc → thay bằng cửa của tool
            }

            var renderer = new WallRenderer(tr, db, settings);
            renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
            renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
            var result = new PartnerApplyResult();
            result.Warnings.AddRange(added.Notes);
            result.Warnings.AddRange(renderer.Warnings);

            WallOpening opening = item.Wall.Openings[item.Wall.Openings.Count - 1];
            if (!item.Wall.OpeningRefs.TryGetValue(opening.Id, out long handle) || Live(db, handle) is not ObjectId doorId || doorId.IsNull
                || Fingerprints.Read(tr, tr.GetObject(doorId, OpenMode.ForRead)) is null)
            {
                return PartnerApplyResult.Failed("Vẽ lại tường xong không thấy block cửa — đã hoàn tác.");
            }

            return result;
        }

        internal static ObjectId? Live(Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? id : (ObjectId?)null;
    }

    /// <summary>
    /// Nhận nuôi NÉT trên layer TIM TƯỜNG (ADR-0011 I8b, Q3): line / polyline thẳng đối tác vẽ thêm → tường theo kiểu tường đang chọn (nét = đường
    /// vẽ). Nét nằm ngay trong file thì xóa. Chỗ nối với tường khác cập nhật ở lần vẽ lại sau (⟳ / Trim giao).
    /// </summary>
    internal sealed class WallLineAdopter : IAdopter
    {
        public string Kind => BimKinds.WallLine;

        public IEnumerable<string> BlockPrefixes => Array.Empty<string>();

        public IEnumerable<string> BlockNames(Transaction tr, Database mine) => Array.Empty<string>();

        public IEnumerable<string> CurveLayers(Transaction tr, Database mine) =>
            new[] { WallsRuntime.Settings.GetCurrent().GetLayer(LayerIds.WallAxis).Layer };

        public PartnerApplyResult Adopt(Transaction tr, Database db, PartnerChange change)
        {
            if (change.Theirs is null)
            {
                return PartnerApplyResult.Failed("Thiếu đường của nét.");
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            Wall wall;
            try
            {
                wall = WallLineAdoption.Create(change.Theirs, WallsRuntime.CurrentTemplate(settings), settings);
            }
            catch (ArgumentException ex)
            {
                return PartnerApplyResult.Failed(ex.Message);
            }

            ObjectId space = ObjectId.Null;
            if (change.InOpenFile && DoorAdopter.Live(db, change.TheirHandle) is ObjectId source && !source.IsNull)
            {
                DBObject line = tr.GetObject(source, OpenMode.ForWrite, false, true);
                space = line.OwnerId;
                line.Erase();
            }

            var renderer = new WallRenderer(tr, db, settings);
            ObjectId id = space.IsNull ? renderer.Create(wall) : renderer.Create(wall, space);
            renderer.FlushRegions(); // vùng gộp polyline + hatch (ADR-0021)
            var result = new PartnerApplyResult();
            result.Warnings.AddRange(renderer.Warnings);
            result.Warnings.Add($"Tường mới theo kiểu đang chọn (dày {wall.Thickness:0}) — chỗ nối với tường khác cập nhật khi bấm ⟳ / Trim giao.");
            return Fingerprints.Read(tr, tr.GetObject(id, OpenMode.ForRead)) is null
                ? PartnerApplyResult.Failed("Vẽ tường xong không đọc được dữ liệu BIM — đã hoàn tác.")
                : result;
        }
    }
}
