using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Sổ tay của một bản vẽ đang mở: MẶT TƯỜNG vừa đổi ở đâu (kéo, dời, thêm, xóa, đổi bề dày — bằng tool hay bằng lệnh AutoCAD). Phòng nào chạm chỗ đó thì dò lại biên và diện tích, phòng khác để yên
    /// (AGENTS mục 33). Đổi cửa, màu, kiểu mà mặt tường y nguyên → không ghi. Thuần — test <c>RoomRegionsTests</c>.
    /// </summary>
    public sealed class WallFaceChanges
    {
        /// <summary>Phòng cách chỗ đổi tới đây (mm) vẫn dò lại: bề dày tường kéo dài + khe tự khép (<see cref="RoomRules.MaxClosedGap"/>).</summary>
        private const double Reach = 2000;

        private const double Same = 0.01;

        private const int MaxSpots = 64;

        private readonly List<(string Level, Vector2 Min, Vector2 Max)> _spots = new List<(string, Vector2, Vector2)>();

        private readonly List<(string Level, Vector2 Min, Vector2 Max)> _freed = new List<(string, Vector2, Vector2)>();

        public bool Any => _spots.Count > 0;

        /// <param name="before">Tường lần ghi trước; null = tường mới.</param>
        /// <param name="after">Tường vừa ghi; null = tường vừa mất.</param>
        public void Note(Wall? before, Wall? after)
        {
            List<Segment2> old = Faces(before), now = Faces(after);
            if (before != null && after != null && before.LevelId == after.LevelId && old.Count == now.Count
                && old.Zip(now, (a, b) => a.Start.DistanceTo(b.Start) <= Same && a.End.DistanceTo(b.End) <= Same).All(x => x))
            {
                return;
            }

            Add(_spots, before?.LevelId, old);
            Add(_spots, after?.LevelId, now);
        }

        /// <summary>Tường (cả hay một đoạn) vừa EXPLODE / đóng block: nét vẫn ở đó nhưng là của người dùng.</summary>
        /// <param name="wall">Tường lúc còn nguyên.</param>
        public void Free(Wall wall) => Add(_freed, wall.LevelId, Faces(wall));

        /// <summary>Phòng này nằm cạnh chỗ tường vừa đổi.</summary>
        public bool Touches(Room room) => Near(_spots, room);

        /// <summary>Phòng này nằm cạnh tường vừa tách thành nét người dùng.</summary>
        public bool Freed(Room room) => Near(_freed, room);

        private static bool Near(List<(string Level, Vector2 Min, Vector2 Max)> spots, Room room)
        {
            List<Vector2> points = room.Points.ToList();
            points.Add(room.Label);
            double x0 = points.Min(p => p.X) - Reach, x1 = points.Max(p => p.X) + Reach, y0 = points.Min(p => p.Y) - Reach, y1 = points.Max(p => p.Y) + Reach;
            return spots.Any(s => (s.Level.Length == 0 || room.LevelId.Length == 0 || s.Level == room.LevelId)
                && s.Min.X <= x1 && s.Max.X >= x0 && s.Min.Y <= y1 && s.Max.Y >= y0);
        }

        public void Clear()
        {
            _spots.Clear();
            _freed.Clear();
        }

        private static List<Segment2> Faces(Wall? wall)
        {
            try
            {
                return wall is null ? new List<Segment2>() : RoomRules.FaceLines(wall);
            }
            catch (ArgumentException)
            {
                return new List<Segment2>(); // tường hỏng dữ liệu: không có mặt nào
            }
        }

        private static void Add(List<(string Level, Vector2 Min, Vector2 Max)> spots, string? level, List<Segment2> faces)
        {
            if (faces.Count == 0)
            {
                return;
            }

            IEnumerable<Vector2> points = faces.SelectMany(f => new[] { f.Start, f.End }).ToList();
            var spot = (Level: level ?? string.Empty, Min: new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), Max: new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
            spots.Add(spot);
            if (spots.Count > MaxSpots)
            {
                // Dời cả nhà: gộp mỗi tầng một vùng.
                var merged = spots.GroupBy(s => s.Level).Select(g => (g.Key, new Vector2(g.Min(s => s.Min.X), g.Min(s => s.Min.Y)), new Vector2(g.Max(s => s.Max.X), g.Max(s => s.Max.Y)))).ToList();
                spots.Clear();
                spots.AddRange(merged);
            }
        }
    }
}
