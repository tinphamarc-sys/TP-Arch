using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Quanh các phòng của bản vẽ đang có gì: tường đọc MỘT lần, vùng kín dựng một lần mỗi tầng, nét CAD chỉ đọc khi cần. Dùng trong một lệnh.</summary>
    internal sealed class RoomSurroundings : IRoomSurroundings
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly Func<Vector2, List<Vector2>?>? _trace;
        private readonly Dictionary<string, RoomRegions> _levels = new Dictionary<string, RoomRegions>(StringComparer.Ordinal);
        private List<Wall>? _walls;

        /// <param name="trace">Dò vùng kín của nét CAD quanh điểm (cần màn hình bản vẽ); null = không dò.</param>
        public RoomSurroundings(Transaction tr, Database db, Func<Vector2, List<Vector2>?>? trace = null)
        {
            _tr = tr;
            _db = db;
            _trace = trace;
        }

        public RoomRegions Walls(string levelId)
        {
            if (!_levels.TryGetValue(levelId, out RoomRegions? regions))
            {
                _walls ??= RoomRenderer.AllWalls(_tr, _db);
                (List<Segment2> lines, double extend) = RoomRenderer.FaceLines(_tr, _db, levelId, _walls);
                _levels[levelId] = regions = new RoomRegions(lines, extend);
            }

            return regions;
        }

        public IReadOnlyList<Segment2> Lines(params IReadOnlyList<Vector2>[] areas) => CadLines.Near(_tr, _db.CurrentSpaceId, areas);

        public List<Vector2>? Trace(Vector2 point) => _trace?.Invoke(point);

        public bool Taken(Room room, Vector2 point) =>
            RoomReader.All(_tr, _db).Any(r => r.Room.Id != room.Id && r.Room.LevelId == room.LevelId && RoomRules.Covers(r.Room, point));
    }
}
