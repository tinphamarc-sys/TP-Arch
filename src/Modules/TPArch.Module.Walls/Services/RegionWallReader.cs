using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Đối tượng của vùng gộp (polyline biên / lỗ, hatch, nét trát — ADR-0021) → các tường của vùng, trong cùng không gian. Một lần chọn dùng MỘT bộ đọc: bản vẽ chỉ quét một lượt,
    /// mỗi tường chỉ đọc một lần (quét khung cả nhà = hàng trăm nét của cùng một vùng).
    /// </summary>
    internal sealed class RegionWallReader
    {
        private readonly Transaction _tr;
        private readonly List<string> _warnings;
        private readonly Dictionary<ObjectId, Space> _spaces = new Dictionary<ObjectId, Space>();

        public RegionWallReader(Transaction tr, List<string> warnings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _warnings = warnings ?? new List<string>();
        }

        /// <summary>Nét trát (không phải biên / hatch của thân tường).</summary>
        public bool IsFinish(ObjectId id) => Tag(id) is { } tag && (tag.WallId.Length > 0 || WallRegions.IsFinishKey(tag.Key));

        /// <summary>Các tường của vùng chứa đối tượng này (nét trát rời: đúng tường của nét); không phải đối tượng vùng → rỗng.</summary>
        public List<WallItem> Of(ObjectId id)
        {
            if (!(Tag(id) is { } tag))
            {
                return new List<WallItem>();
            }

            var entity = (Entity)_tr.GetObject(id, OpenMode.ForRead);
            Space space = In(entity.OwnerId);
            HashSet<string>? ids = tag.WallId.Length > 0 ? new HashSet<string>(StringComparer.Ordinal) { tag.WallId } : Region(space, entity, tag);
            return ids is null || ids.Count == 0 ? new List<WallItem>() : space.Walls.Where(w => ids.Contains(w.Wall.Id)).ToList();
        }

        private (string Level, string Key, string Role, string WallId)? Tag(ObjectId id) =>
            !id.IsNull && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Entity entity ? WallEntities.RegionTag(entity) : null;

        /// <summary>
        /// Dữ liệu nằm trên polyline biên ngoài: chính nó, biên ghi trong thẻ của vòng, biên liên kết của hatch; không có thì biên nhỏ nhất cùng tầng + khóa bao quanh (nhà nhỏ trong sân
        /// nhà lớn: lỗ của nhà nhỏ nằm trong cả hai biên).
        /// </summary>
        private static HashSet<string>? Region(Space space, Entity entity, (string Level, string Key, string Role, string WallId) tag)
        {
            List<Outer> level = space.Outers.Where(o => o.Level == tag.Level && o.Key == tag.Key).ToList();
            long drawn = WallEntities.RegionLoopTag(entity) is { } loop && loop.Self == entity.Handle.Value ? loop.Outer : 0;
            Outer? found = level.FirstOrDefault(o => o.Id == entity.ObjectId) ?? level.FirstOrDefault(o => drawn != 0 && o.Id.Handle.Value == drawn);
            if (found is null && entity is Hatch hatch && hatch.Associative)
            {
                var bounds = new HashSet<ObjectId>(hatch.GetAssociatedObjectIds().Cast<ObjectId>());
                found = level.FirstOrDefault(o => bounds.Contains(o.Id));
            }

            if (found is null && (tag.Role == WallEntities.RoleHole || entity is Hatch) && entity.Bounds is Extents3d inner)
            {
                found = level.Where(o => o.Box is Extents3d box && Contains(box, inner)).OrderBy(o => Area(o.Box!.Value)).FirstOrDefault();
            }

            return found?.WallIds;
        }

        private Space In(ObjectId spaceId)
        {
            if (_spaces.TryGetValue(spaceId, out Space? known))
            {
                return known;
            }

            var space = new Space();
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForRead))
            {
                if (id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead) is Curve curve))
                {
                    continue;
                }

                if (WallSelection.TryRead(_tr, id, _warnings) is WallItem item)
                {
                    space.Walls.Add(item);
                }
                else if (curve is Polyline && WallEntities.RegionTag(curve) is { } tag && tag.Role == WallEntities.RoleOuter && WallEntities.ReadRegion(_tr, curve) is WallRegionData data)
                {
                    space.Outers.Add(new Outer(id, tag.Level, tag.Key, curve.Bounds, new HashSet<string>(data.WallIds, StringComparer.Ordinal)));
                }
            }

            _spaces[spaceId] = space;
            return space;
        }

        private static bool Contains(Extents3d outer, Extents3d inner) =>
            inner.MinPoint.X >= outer.MinPoint.X - 1 && inner.MinPoint.Y >= outer.MinPoint.Y - 1 && inner.MaxPoint.X <= outer.MaxPoint.X + 1 && inner.MaxPoint.Y <= outer.MaxPoint.Y + 1;

        private static double Area(Extents3d box) => (box.MaxPoint.X - box.MinPoint.X) * (box.MaxPoint.Y - box.MinPoint.Y);

        private sealed class Space
        {
            public List<WallItem> Walls { get; } = new List<WallItem>();

            public List<Outer> Outers { get; } = new List<Outer>();
        }

        private sealed class Outer
        {
            public Outer(ObjectId id, string level, string key, Extents3d? box, HashSet<string> wallIds)
            {
                Id = id;
                Level = level;
                Key = key;
                Box = box;
                WallIds = wallIds;
            }

            public ObjectId Id { get; }

            public string Level { get; }

            public string Key { get; }

            public Extents3d? Box { get; }

            public HashSet<string> WallIds { get; }
        }
    }
}
