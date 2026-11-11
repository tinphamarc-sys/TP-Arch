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
            Func<Vector2, bool> inside = ViewRules.Containment(placed, GridRenderer.BubbleRadius(settings));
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

                if (kind == BimKinds.Door)
                {
                    doors.Add((id, GroupBlockMembers.HostHandleOf(payload))); // cửa đi theo tường chủ
                    continue;
                }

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

            foreach ((ObjectId id, long host) in doors)
            {
                if (walls.Contains(host))
                {
                    Add(buckets, GroupBlockGroups.Walls, id);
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
                    foreach (long bubble in GridAxisReader.TryRead(tr, tr.GetObject(axisId, OpenMode.ForRead))?.Bubbles.Values ?? Enumerable.Empty<long>())
                    {
                        if (InModel(tr, db, modelId, bubble) is ObjectId bubbleId)
                        {
                            Add(buckets, GroupBlockGroups.Grid, bubbleId);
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
            List<(ObjectId Id, GroupBlockData Data)> existing = GroupBlockSpaces.Definitions(tr, db);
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

        /// <summary>Trả mọi block nhóm của tầng / lưới chứa <paramref name="blockId"/> về Model. Trả số đối tượng.</summary>
        public static int Unpack(Transaction tr, Database db, ObjectId blockId)
        {
            GroupBlockData? picked = GroupBlockSpaces.Read(tr, blockId);
            if (picked is null)
            {
                return 0;
            }

            int count = 0;
            foreach ((ObjectId id, GroupBlockData data) in GroupBlockSpaces.Definitions(tr, db))
            {
                if (data.LevelId == picked.LevelId && data.GridHandle == picked.GridHandle)
                {
                    count += GroupBlockSpaces.Unpack(tr, db, id);
                }
            }

            return count;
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
