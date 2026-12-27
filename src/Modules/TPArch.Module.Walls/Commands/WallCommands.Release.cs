using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Người dùng tách tường / cửa thành thứ khác bằng lệnh AutoCAD (EXPLODE, đóng block, REGION… — AGENTS mục 29, 37): thứ thấy ngay sau lệnh là thứ nằm lại. Tool thôi quản, không vẽ tường
    /// cũ đè lên.
    /// </summary>
    public sealed partial class WallCommands
    {
        /// <summary>
        /// Biên của các vùng <paramref name="outers"/> (handle → vùng) đã tách ra: nét trong, hatch, nét trát của đúng đoạn tường đó thành nét AutoCAD thường, nằm nguyên chỗ. Nét trát chung
        /// với tường còn lại (tool sẽ vẽ lại phần của tường còn lại) → phần của đoạn đã tách chép thành nét riêng. <paramref name="rest"/> = tường sau khi bỏ các đoạn đó.
        /// </summary>
        private static void Release(Transaction tr, WallRenderer renderer, ObjectId space, string level, Dictionary<long, WallRegion> outers, Dictionary<string, Wall> walls, WallRegionApplyResult rest)
        {
            Dictionary<string, Wall> left = walls.Where(w => !rest.Removed.Contains(w.Key)).ToDictionary(w => w.Key, w => rest.Updated.TryGetValue(w.Key, out Wall? next) ? next : w.Value,
                StringComparer.Ordinal);
            foreach (Wall piece in rest.Added)
            {
                left[piece.Id] = piece;
            }

            List<WallRegionLoop> finishes = Finishes(renderer, space, level, left.Values);
            var gone = new HashSet<long>(outers.Keys);
            foreach ((Entity entity, long outer, string role, string wallId) in RegionEntities(tr, space, level, outers))
            {
                if (outer == entity.Handle.Value && role == WallEntities.RoleOuter && WallEntities.ReadRegion(tr, entity) is WallRegionData data && WallRegions.IsFinishKey(data.Key)
                    && data.WallIds.Any(id => rest.Removed.Contains(id) || rest.Updated.ContainsKey(id)) && Plaster(tr, space, entity, data, finishes))
                {
                    gone.Add(outer);
                }
            }

            Disown(tr, space, level, outers, gone, rest.Removed);
        }

        /// <summary>Nét trát tool sẽ vẽ cho các tường <paramref name="walls"/> của một tầng; có tường dữ liệu hỏng → rỗng (giữ trọn nét trát đang có).</summary>
        private static List<WallRegionLoop> Finishes(WallRenderer renderer, ObjectId space, string level, IReadOnlyCollection<Wall> walls)
        {
            try
            {
                return WallRegions.BuildFinishes(walls.Select(w => (w, renderer.Shape(w, space, walls))).ToList(), renderer.ColumnOutlines(space, level)).SelectMany(r => r.Loops).ToList();
            }
            catch (ArgumentException)
            {
                return new List<WallRegionLoop>();
            }
        }

        /// <summary>
        /// Các mặt trát <paramref name="faces"/> ("mã tường|trái / phải") thôi trát vì nét trát ở đó vừa bị xóa, tách ra hay dời đi riêng. Nét trát khác của mặt đó (cửa chia lớp trát thành
        /// nhiều nét) nằm nguyên chỗ, thành nét của người dùng; phần thuộc mặt còn trát vẫn là lớp trát của tool. Trả handle các nét thôi là nét của tool.
        /// </summary>
        /// <param name="strays">Nét trát người dùng vừa dời / xoay / lật / phóng riêng.</param>
        private static HashSet<long> Unplaster(Transaction tr, Database db, WallRenderer renderer, ObjectId space, string level, ICollection<string> faces, IEnumerable<long> strays,
            IReadOnlyCollection<WallItem> items, IReadOnlyCollection<(Wall Wall, ObjectId Space)> created, HashSet<long> dirty, List<string> messages)
        {
            var bare = new HashSet<string>(StringComparer.Ordinal);
            foreach (string face in faces)
            {
                (string wallId, string role) = WallRegionRoles.Parse(face);
                WallItem? item = items.FirstOrDefault(w => w.Wall.Id == wallId);
                Wall? wall = item?.Wall ?? created.FirstOrDefault(c => c.Space == space && c.Wall.Id == wallId).Wall;
                if (wall is null || (role != WallRegionRoles.Left && role != WallRegionRoles.Right))
                {
                    continue;
                }

                bare.Add(face);
                WallFinish finish = role == WallRegionRoles.Left ? wall.Finishes.Left : wall.Finishes.Right;
                if (!finish.IsApplied)
                {
                    continue;
                }

                finish.Type = FinishType.None;
                wall.TypeId = string.Empty;
                if (item != null)
                {
                    dirty.Add(item.Id.Handle.Value);
                }

                messages.Add($"tường {wall.Name}: bỏ trát mặt {(role == WallRegionRoles.Left ? "trái" : "phải")}");
            }

            var gone = new HashSet<long>(strays);
            if (bare.Count + gone.Count == 0)
            {
                return gone; // nét trát mất cùng tường của nó
            }

            List<WallRegionLoop> left = Finishes(renderer, space, level, items.Select(w => w.Wall).Concat(created.Where(c => c.Space == space && (c.Wall.LevelId ?? string.Empty) == level)
                .Select(c => c.Wall)).ToList());
            WallEraseLog log = WallEraseLog.Of(db);
            foreach ((Entity entity, long outer, string role, string _) in RegionEntities(tr, space, level, new Dictionary<long, WallRegion>()))
            {
                if (outer == entity.Handle.Value && role == WallEntities.RoleOuter && !gone.Contains(outer) && WallEntities.ReadRegion(tr, entity) is WallRegionData data
                    && WallRegions.IsFinishKey(data.Key) && data.Loops.SelectMany(l => l.Sources).Any(bare.Contains) && Plaster(tr, space, entity, data, left, log.Own))
                {
                    log.Free(tr, entity);
                    gone.Add(outer);
                }
            }

            Disown(tr, space, level, new Dictionary<long, WallRegion>(), gone, Array.Empty<string>());
            return gone;
        }

        /// <summary>
        /// Nét trát <paramref name="entity"/>: true = không còn tường nào cần nét này (cả nét thành của người dùng); còn tường khác cần một phần → chép phần của đoạn tường đã tách thành nét
        /// riêng (<paramref name="own"/> nhận nét đó), trả false.
        /// </summary>
        private static bool Plaster(Transaction tr, ObjectId space, Entity entity, WallRegionData data, List<WallRegionLoop> finishes, Action<Polyline>? own = null)
        {
            List<(WallRegionLoop Loop, List<(List<Vector2> Points, bool Closed)> Missing)> parts = data.Loops.Select(l => l.ToLoop()).Select(l => (l, WallRegionReuse.Missing(l, finishes))).ToList();
            if (parts.All(p => p.Missing.Count == 1 && (p.Missing[0].Closed || p.Loop.Open) && p.Missing[0].Points.Count == p.Loop.Points.Count))
            {
                return true;
            }

            foreach ((List<Vector2> points, bool closed) in parts.SelectMany(p => p.Missing))
            {
                Polyline part = EntityFactory.CreateArcPolyline(points, closed);
                part.SetDatabaseDefaults(entity.Database);
                tr.AppendTo((BlockTableRecord)tr.GetObject(space, OpenMode.ForWrite), part);
                part.SetPropertiesFrom(entity);
                own?.Invoke(part);
            }

            return false;
        }

        /// <summary>
        /// Nét, hatch của các vùng có biên ngoài trong <paramref name="gone"/> và nét trát rời của các tường <paramref name="walls"/> thành nét AutoCAD thường — tool không xóa, không vẽ lại.
        /// </summary>
        private static void Disown(Transaction tr, ObjectId space, string level, IReadOnlyDictionary<long, WallRegion> outers, HashSet<long> gone, ICollection<string> walls)
        {
            foreach ((Entity entity, long outer, string role, string wallId) in RegionEntities(tr, space, level, outers))
            {
                if (gone.Contains(outer) || (role == WallEntities.RoleFinish && walls.Contains(wallId)))
                {
                    WallEntities.Untag(tr, entity);
                }
            }
        }

        /// <summary>
        /// Nét vùng, hatch, nét trát rời của một tầng + handle biên ngoài của nó (0 = không rõ). Hatch vẽ trước 25/12 chưa ghi biên: còn liên kết → theo nét liên kết, mất liên kết → vùng
        /// trong <paramref name="outers"/> có cùng khung bao.
        /// </summary>
        private static List<(Entity Entity, long Outer, string Role, string WallId)> RegionEntities(Transaction tr, ObjectId space, string level, IReadOnlyDictionary<long, WallRegion> outers)
        {
            var list = new List<(Entity, long, string, string)>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(space, OpenMode.ForRead))
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(entity is Curve || entity is Hatch) || !(WallEntities.RegionTag(entity) is { } tag) || tag.Level != level)
                {
                    continue;
                }

                long outer = WallEntities.RegionLoopTag(entity)?.Outer ?? WallEntities.Drawn(entity)?.Outer ?? 0;
                if (outer == 0 && entity is Hatch hatch)
                {
                    outer = hatch.GetAssociatedObjectIds().Cast<ObjectId>().Where(i => !i.IsNull && !i.IsErased).Select(i => WallEntities.RegionLoopTag(tr.GetObject(i, OpenMode.ForRead))?.Outer ?? 0)
                        .FirstOrDefault(h => h != 0);
                    if (outer == 0 && Extents(hatch) is Extents3d box)
                    {
                        outer = outers.FirstOrDefault(o => Near(o.Value.Outer.Points.Min(p => p.X), box.MinPoint.X) && Near(o.Value.Outer.Points.Min(p => p.Y), box.MinPoint.Y)
                            && Near(o.Value.Outer.Points.Max(p => p.X), box.MaxPoint.X) && Near(o.Value.Outer.Points.Max(p => p.Y), box.MaxPoint.Y)).Key;
                    }
                }

                list.Add((entity, outer, tag.Role, tag.WallId));
            }

            return list;

            bool Near(double a, double b) => Math.Abs(a - b) <= 2;
        }

        private static Extents3d? Extents(Entity entity)
        {
            try
            {
                return entity.GeometricExtents;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // hatch rỗng
            }
        }

        /// <summary>
        /// Block cửa <paramref name="openingId"/> vừa bị tách / đóng vào block khác: cửa thôi là của tool, chỗ trống trên tường để nguyên như đang thấy (Core
        /// <see cref="WallRegionFree.Open"/>). <paramref name="emptied"/> nhận tường không còn đoạn nào. false = không dựng được → bỏ ô cửa như khi xóa cửa.
        /// </summary>
        private static bool LeaveGap(Transaction tr, WallItem item, string openingId, List<WallType> types, HashSet<long> dirty, HashSet<long> emptied, List<(Wall Wall, ObjectId Space)> created,
            ref bool newTypes)
        {
            ObjectId space = tr.GetObject(item.Id, OpenMode.ForRead, false, true).OwnerId;
            int part = item.Wall.Openings.Any(o => o.Id == openingId) ? -1 : created.FindIndex(c => c.Space == space && c.Wall.Openings.Any(o => o.Id == openingId)); // cửa trước đó đã chia tường
            Wall wall = part < 0 ? item.Wall : created[part].Wall;
            WallRegionApplyResult gap = WallRegionFree.Open(wall, openingId, types);
            Wall? left = null;
            if (gap.Unknown || !(gap.Updated.TryGetValue(wall.Id, out left) || gap.Removed.Contains(wall.Id)))
            {
                return false;
            }

            if (part >= 0)
            {
                created.RemoveAt(part);
                if (left != null)
                {
                    created.Add((left, space));
                }
            }
            else if (left != null)
            {
                item.Wall = left;
                dirty.Add(item.Id.Handle.Value);
            }
            else
            {
                emptied.Add(item.Id.Handle.Value);
            }

            created.AddRange(gap.Added.Select(w => (w, space)));
            newTypes |= gap.TypesChanged;
            return true;
        }
    }
}
