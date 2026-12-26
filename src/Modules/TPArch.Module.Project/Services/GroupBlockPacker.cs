using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>Kết quả đóng / trả block tầng.</summary>
    internal sealed class GroupPackResult
    {
        /// <summary>Tên block → số đối tượng vừa đóng vào.</summary>
        public Dictionary<string, int> Packed { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public int Total => Packed.Values.Sum();
    }

    /// <summary>
    /// Đóng mặt bằng một tầng thành 3 block nhóm (ADR-0022, spec room-deploy "Workflow v3"): đối tượng tool vẽ nằm trong khung bao lưới của mặt bằng, đúng tầng (đối
    /// tượng có ghi tầng), chia theo <see cref="GroupBlockGroups.Of"/> — vùng tường (XData <c>TPA_VUNG_TUONG</c>) vào Tường. Chú thích (dim, tag, cos, ký hiệu, khung,
    /// bộ triển khai) ở ngoài. Chuyển bằng <c>AssumeOwnershipOf</c> (giữ handle); đóng lại lần sau = thêm đối tượng rời mới vào block có sẵn.
    /// </summary>
    internal static class GroupBlockPacker
    {
        public static GroupPackResult Pack(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, ObjectId gridId, PlacedGrid placed, BuildingLevel level)
        {
            // Tầng đang mở sửa (B3) → kết thúc sửa trước (trích đoạn trỏ lại block, bỏ bản chụp), rồi đóng lại như thường.
            long gridHandle = gridId.IsNull ? 0 : gridId.Handle.Value;
            var kept = new Dictionary<string, List<long>>(StringComparer.Ordinal); // thành viên lúc Mở → Lưu gom lại đủ (nét đối tác thêm, tường dời ra ngoài khung)
            var reopened = new HashSet<ObjectId>();
            foreach ((ObjectId blockId, GroupBlockData open) in Levels(tr, db))
            {
                if (open.Editing && open.LevelId == level.Id && open.GridHandle == gridHandle)
                {
                    kept[open.Group] = open.Members.ToList();
                    reopened.Add(blockId);
                    GroupBlockSpaces.Close(tr, db, blockId);
                }
            }

            SetOptOut(tr, db, level.Id, gridHandle, off: false); // đóng (lại) bằng tay / lưu → bỏ dấu "đã tách"

            Func<Vector2, bool> inside = ViewRules.Containment(placed, GridRenderer.BubbleRadius(settings, placed));
            var buckets = new Dictionary<string, ObjectIdCollection>(StringComparer.Ordinal);
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForRead);
            var walls = new HashSet<long>();
            var doors = new List<(ObjectId Id, long Host)>();
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || Fingerprints.IsDeployRepresentation(entity))
                {
                    continue;
                }

                string? group = GroupOf(tr, entity, out string? kind, out string? payload, out string? regionLevel);
                if (group is null || group == GroupBlockGroups.Grid)
                {
                    continue; // hệ trục: theo quan hệ neo → trục → bóng (dưới), không theo vị trí — neo là block rỗng ở gốc
                }

                if (kind == BimKinds.Door && GroupBlockMembers.HostHandleOf(payload) is long host && host != 0)
                {
                    doors.Add((id, host)); // cửa đi theo tường chủ
                    continue;
                }

                // Cửa tự do (10/12, không tường chủ): theo vị trí như đồ.

                bool onLevel = regionLevel != null ? regionLevel.Length == 0 || regionLevel == level.Id : GroupBlockMembers.OnLevel(payload, level.Id);
                if (!onLevel || !(Center(entity) is Vector2 center) || !inside(center))
                {
                    continue;
                }

                Add(buckets, group, id);
                if (kind == BimKinds.Wall)
                {
                    walls.Add(id.Handle.Value);
                }
            }

            if (kept.TryGetValue(GroupBlockGroups.Walls, out List<long>? keptWalls))
            {
                walls.UnionWith(keptWalls); // cửa của tường cũ bị dời ra ngoài khung vẫn đi theo tường
            }

            foreach ((ObjectId id, long host) in doors)
            {
                if (walls.Contains(host))
                {
                    Add(buckets, GroupBlockGroups.Walls, id);
                }
            }

            foreach (KeyValuePair<string, List<long>> members in kept)
            {
                foreach (long handle in members.Value)
                {
                    if (InModel(tr, db, modelId, handle) is ObjectId memberId)
                    {
                        Add(buckets, members.Key, memberId);
                    }
                }
            }

            if (!gridId.IsNull && tr.GetObject(gridId, OpenMode.ForRead) is BlockReference anchor && anchor.OwnerId == modelId)
            {
                Add(buckets, GroupBlockGroups.Grid, gridId);
                foreach (long axisHandle in placed.AxisRefs?.Values ?? Enumerable.Empty<long>())
                {
                    if (!(InModel(tr, db, modelId, axisHandle) is ObjectId axisId))
                    {
                        continue;
                    }

                    Add(buckets, GroupBlockGroups.Grid, axisId);
                    GridAxisRef? axisData = GridAxisReader.TryRead(tr, tr.GetObject(axisId, OpenMode.ForRead));
                    foreach (long part in (axisData?.Bubbles.Values ?? Enumerable.Empty<long>()).Concat(axisData?.Leaders ?? Enumerable.Empty<long>()) // bóng + đường gãy (Polyline riêng, 27/11)
                        .Concat(axisData?.Pieces?.Where(p => p != axisHandle) ?? Enumerable.Empty<long>())) // + các khúc của nét bị cắt
                    {
                        if (InModel(tr, db, modelId, part) is ObjectId partId)
                        {
                            Add(buckets, GroupBlockGroups.Grid, partId);
                        }
                    }
                }
            }

            var result = new GroupPackResult();
            if (buckets.Count == 0)
            {
                return result;
            }

            Vector2 origin = GroupBlockOrigin.Of(placed);
            string code = GroupBlockNames.ProjectCode(project.Info);
            string location = GroupBlockNames.LevelLocation(level.Name);

            // Đóng thêm vào khối cũ khi khối vừa mở ra sửa, hoặc bản chèn gốc còn trên bản vẽ. Người dùng đã xóa bản chèn → khối mới: đồ đã xóa không được hiện lại (AGENTS mục 29).
            List<(ObjectId Id, GroupBlockData Data)> existing = GroupBlockSpaces.Definitions(tr, db).Where(d => !PartnerBlockRules.IsPartner(d.Data)
                && (reopened.Contains(d.Id) || !GroupBlockSpaces.SourceReference(tr, db, (BlockTableRecord)tr.GetObject(d.Id, OpenMode.ForRead), d.Data).IsNull)).ToList();
            foreach (string group in GroupBlockGroups.All)
            {
                if (!buckets.TryGetValue(group, out ObjectIdCollection? ids))
                {
                    continue;
                }

                var data = new GroupBlockData
                {
                    LevelId = level.Id,
                    Group = group,
                    Location = location,
                    GridHandle = gridId.IsNull ? 0 : gridId.Handle.Value,
                    OriginX = origin.X,
                    OriginY = origin.Y,
                };

                // Đã đóng trước đó (cùng tầng + nhóm + lưới) → thêm vào block đó, giữ tên + gốc cũ.
                var same = existing.FirstOrDefault(e => e.Data.LevelId == data.LevelId && e.Data.Group == group && e.Data.GridHandle == data.GridHandle);
                string name;
                if (!same.Id.IsNull)
                {
                    name = ((BlockTableRecord)tr.GetObject(same.Id, OpenMode.ForRead)).Name;
                    data.OriginX = same.Data.OriginX;
                    data.OriginY = same.Data.OriginY;
                    data.SourceHandle = same.Data.SourceHandle;
                }
                else
                {
                    name = FreeName(table, GroupBlockNames.Compose(settings.Naming?.GroupBlock, code, location, group));
                }

                GroupBlockSpaces.Pack(tr, db, name, data, ids, db.LayerZero);
                result.Packed[name] = ids.Count;
            }

            return result;
        }

        /// <summary>Tầng / lưới của các block nhóm đang mở để sửa (B3) — kèm tên block để hiện trên thanh "Đang sửa".</summary>
        public static List<(string LevelId, long GridHandle, string Location, List<string> Names)> EditingLevels(Transaction tr, Database db)
        {
            var result = new List<(string, long, string, List<string>)>();
            foreach (var group in Levels(tr, db).Where(d => d.Data.Editing).GroupBy(d => (d.Data.LevelId, d.Data.GridHandle)))
            {
                List<string> names = group.Select(d => ((BlockTableRecord)tr.GetObject(d.Id, OpenMode.ForRead)).Name).ToList();
                result.Add((group.Key.LevelId, group.Key.GridHandle, group.First().Data.Location, names));
            }

            return result;
        }

        /// <summary>
        /// Block nhóm CỦA TẦNG (Tường / Hệ trục / Vật dụng) còn trên bản vẽ — không tính block đối tác mở tại chỗ (V7c: không tầng, không lưới; mở / đóng bằng
        /// <see cref="PartnerBlockSpaces"/>), không tính khối người dùng đã xóa bản chèn. Mọi đường "block tầng" đi qua đây.
        /// </summary>
        public static List<(ObjectId Id, GroupBlockData Data)> Levels(Transaction tr, Database db) =>
            GroupBlockSpaces.Standing(tr, db).Where(d => !PartnerBlockRules.IsPartner(d.Data)).ToList();

        /// <summary>Các block nhóm (tầng + lưới) của bản chèn / định nghĩa <paramref name="blockId"/>; không phải block tầng → null.</summary>
        public static (string LevelId, long GridHandle)? LevelOf(Transaction tr, ObjectId blockId) =>
            GroupBlockSpaces.Read(tr, blockId) is GroupBlockData data && !PartnerBlockRules.IsPartner(data) ? (data.LevelId, data.GridHandle) : ((string, long)?)null;

        /// <summary>
        /// Mở mọi block nhóm của tầng / lưới để sửa bằng tool (B3, ADR-0022): nội dung về Model giữ handle, trích đoạn hiện hình cũ tới khi Lưu. Trả số đối tượng đã mở
        /// (0 = không có block / đang mở rồi).
        /// </summary>
        public static int OpenLevel(Transaction tr, Database db, string levelId, long gridHandle)
        {
            int count = 0;
            foreach ((ObjectId id, GroupBlockData data) in Levels(tr, db))
            {
                if (data.LevelId == levelId && data.GridHandle == gridHandle && !data.Editing)
                {
                    count += GroupBlockSpaces.Open(tr, db, id);
                }
            }

            return count;
        }

        /// <summary>
        /// Lưu tầng đang sửa: trích đoạn trỏ lại block, rồi đóng lại theo đúng quy tắc chọn của Đóng block tầng — đối tượng cũ + tường / cửa / đồ mới vẽ trong khung
        /// lưới về block (giữ handle). Lưới đã bị xóa → không lưu được (giữ đang sửa) + <paramref name="problem"/>.
        /// </summary>
        public static GroupPackResult? SaveLevel(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, string levelId, long gridHandle, out string? problem)
        {
            problem = null;
            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == levelId);
            ObjectId gridId = ObjectId.Null;
            PlacedGrid? placed = null;
            if (gridHandle != 0 && db.TryGetObjectId(new Handle(gridHandle), out ObjectId id) && !id.IsErased)
            {
                gridId = id;
                placed = GridReader.TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
            }

            if (level is null || placed is null)
            {
                problem = level is null ? "tầng của block đã bị xóa khỏi công trình" : "lưới trục của mặt bằng đã bị xóa";
                return null;
            }

            return Pack(tr, db, project, settings, gridId, placed, level); // Pack tự kết thúc sửa (trích đoạn trỏ lại, bản chụp xóa) + gom đủ thành viên lúc Mở
        }

        /// <summary>
        /// Triển khai phòng lần đầu trên một tầng (người dùng chốt 11/11, câu 8): mặt bằng chứa <paramref name="at"/> CHƯA từng đóng block → đóng (Tường / Hệ trục / Vật
        /// dụng). Đã đóng (kể cả đang mở sửa) hoặc không có lưới ở đó → không làm gì (null).
        /// </summary>
        public static GroupPackResult? PackFirstTime(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, Vector2 at, string levelId)
        {
            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == levelId);
            var hit = new ViewRenderer(tr, db, settings, project).GridAt(at);
            if (level is null || hit is null)
            {
                return null;
            }

            long grid = hit.Value.Id.Handle.Value;
            if (Levels(tr, db).Any(d => d.Data.LevelId == levelId && d.Data.GridHandle == grid) || ReadOptOut(tr, db).Contains(levelId, grid))
            {
                return null; // đã đóng, hoặc người dùng đã tách tay
            }

            return Pack(tr, db, project, settings, hit.Value.Id, hit.Value.Grid, level);
        }

        /// <summary>Trả mọi block nhóm của tầng / lưới chứa <paramref name="blockId"/> về Model. Trả số đối tượng.</summary>
        public static int Unpack(Transaction tr, Database db, ObjectId blockId)
        {
            GroupBlockData? picked = GroupBlockSpaces.Read(tr, blockId);
            if (picked is null || PartnerBlockRules.IsPartner(picked))
            {
                return 0; // block đối tác: của đối tác — không tách (EXPLODE của AutoCAD vẫn dùng được)
            }

            int count = 0;
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            foreach ((ObjectId id, GroupBlockData data) in Levels(tr, db))
            {
                if (data.LevelId != picked.LevelId || data.GridHandle != picked.GridHandle)
                {
                    continue;
                }

                if (data.Editing)
                {
                    // Đang mở sửa: đối tượng đã ở Model — chỉ trả trích đoạn về block rồi bỏ block (không để bản chụp mồ côi).
                    count += data.Members.Count(h => InModel(tr, db, modelId, h) != null);
                    GroupBlockSpaces.Close(tr, db, id);
                }

                count += GroupBlockSpaces.Unpack(tr, db, id);
            }

            SetOptOut(tr, db, picked.LevelId, picked.GridHandle, off: true); // Triển khai phòng không tự đóng lại
            return count;
        }

        /// <summary>Người dùng tự tách khối của mặt bằng này (EXPLODE) → như nút Tách: Triển khai phòng không tự đóng lại.</summary>
        public static void LeaveOpen(Transaction tr, Database db, string levelId, long gridHandle) => SetOptOut(tr, db, levelId, gridHandle, off: true);

        private static GroupBlockOptOut ReadOptOut(Transaction tr, Database db)
        {
            try
            {
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, GroupBlockStorage.OptOutKey);
                return envelope is null ? new GroupBlockOptOut() : GroupBlockStorage.OptOut.Unwrap(envelope);
            }
            catch (System.Exception)
            {
                return new GroupBlockOptOut();
            }
        }

        private static void SetOptOut(Transaction tr, Database db, string levelId, long gridHandle, bool off)
        {
            GroupBlockOptOut list = ReadOptOut(tr, db);
            if (list.Set(levelId, gridHandle, off))
            {
                EnvelopeStore.WriteNamed(tr, db, GroupBlockStorage.OptOutKey, GroupBlockStorage.OptOut.Wrap(list));
            }
        }

        /// <summary>Nhóm của đối tượng: theo vân tay (loại BIM) hoặc XData vùng tường; null = không đóng (chú thích, nét tay…).</summary>
        private static string? GroupOf(Transaction tr, Entity entity, out string? kind, out string? payload, out string? regionLevel)
        {
            kind = null;
            payload = null;
            regionLevel = null;
            if (Fingerprints.Read(tr, entity) is BimFingerprint stamped)
            {
                kind = stamped.Kind;
                string? group = GroupBlockGroups.Of(stamped.Kind);
                if (group != null)
                {
                    payload = EnvelopeStore.Read(tr, entity)?.Payload;
                }

                return group;
            }

            // Vùng gộp / lỗ / hatch / nét trát của tường nét rời (ADR-0021): chỉ có thẻ XData — lọc theo tầng ghi trên thẻ (khóa "tầng|finish:…" → phần trước "|").
            if (TPArch.Cad.AutoCAD.Walls.WallEntities.RegionTag(entity) is { } tag)
            {
                int bar = tag.Level.IndexOf('|');
                regionLevel = bar >= 0 ? tag.Level.Substring(0, bar) : tag.Level;
                return GroupBlockGroups.Walls;
            }

            return null;
        }

        private static void Add(Dictionary<string, ObjectIdCollection> buckets, string group, ObjectId id)
        {
            if (!buckets.TryGetValue(group, out ObjectIdCollection? ids))
            {
                buckets[group] = ids = new ObjectIdCollection();
            }

            if (!ids.Contains(id))
            {
                ids.Add(id);
            }
        }

        /// <summary>Đối tượng sống ở Model có handle <paramref name="handle"/>; không có → null.</summary>
        private static ObjectId? InModel(Transaction tr, Database db, ObjectId modelId, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity e && e.OwnerId == modelId
                ? id : (ObjectId?)null;

        private static Vector2? Center(Entity entity)
        {
            try
            {
                Extents3d e = entity.GeometricExtents;
                return new Vector2((e.MinPoint.X + e.MaxPoint.X) / 2, (e.MinPoint.Y + e.MaxPoint.Y) / 2);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }

        /// <summary>Tên chưa dùng: trùng tên block có sẵn (của người dùng, hoặc block nhóm của mặt bằng khác) → thêm hậu tố -2, -3…</summary>
        private static string FreeName(BlockTable table, string name)
        {
            string candidate = name;
            for (int i = 2; table.Has(candidate); i++)
            {
                candidate = name + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return candidate;
        }
    }
}
