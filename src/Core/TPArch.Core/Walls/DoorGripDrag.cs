using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Chỗ cửa sẽ nằm nếu thả tay nắm bây giờ (<see cref="DoorGripDrag.Drop"/>).</summary>
    public sealed class DoorDrop
    {
        internal DoorDrop(Wall host, WallOpening opening, Vector2 shift, bool standing)
        {
            Host = host;
            Opening = opening;
            Shift = shift;
            Standing = standing;
        }

        /// <summary>Tường mang cửa ở chỗ mới, chỉ để vẽ hình tạm: bản sao của tường khác đã thêm ô cửa, hoặc tường mang ảo quanh cửa đứng riêng.</summary>
        public Wall Host { get; }

        public WallOpening Opening { get; }

        /// <summary>Véc-tơ dời block cửa (toạ độ bản vẽ).</summary>
        public Vector2 Shift { get; }

        /// <summary>Không có tường nào ở đó: cửa đứng riêng theo con trỏ.</summary>
        public bool Standing { get; }
    }

    /// <summary>
    /// Kéo cửa bằng TAY NẮM ra khỏi tường của nó (spec walls/wall-grips.md): gần tường khác → hút vào tường đó bằng đúng bộ hút của Đặt cửa; không → đứng riêng theo con trỏ. Thả ra = dời
    /// block cửa theo <see cref="DoorDrop.Shift"/> rồi đồng bộ như lệnh MOVE (<see cref="StandingDoors.Loosen"/> → <see cref="StandingDoors.Attach"/>) nên hình tạm trùng kết quả. Thuần —
    /// test <c>DoorGripDragTests</c>.
    /// </summary>
    public static class DoorGripDrag
    {
        /// <summary>
        /// Con trỏ còn cách tim tường chừng này (mm) thì cửa vẫn trượt dọc tường; xa hơn mới rời tường. Tính cả cỡ cửa, bề dày tường và sai số bấm (<paramref name="pick"/> — theo mức phóng) để
        /// tay rê hơi lệch không làm cửa vuột khỏi tường.
        /// </summary>
        public static double SlideReach(double thickness, double width, double pick) => Math.Max(Math.Max(thickness * 1.5, width / 2), pick * 2);

        /// <summary>Khoảng cách từ <paramref name="cursor"/> tới tim THÂN tường.</summary>
        public static double Distance(Wall wall, Vector2 cursor)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            WallPathFrame frame = WallGripRules.FrameOf(wall);
            return WallGripRules.PointAtStation(frame, frame.Project(cursor, out _), wall.CenterOffset) is Vector2 on ? on.DistanceTo(cursor) : double.MaxValue;
        }

        /// <param name="home">Tường đang chứa cửa.</param>
        /// <param name="others">Tường khác cửa có thể sang (cùng tầng, không phải vùng tự do).</param>
        /// <param name="cursor">Chỗ con trỏ — tâm ô cửa khi đứng riêng.</param>
        /// <param name="pick">Sai số bấm (mm).</param>
        /// <param name="options">Kiểu hút như lúc Đặt cửa (bước, giữa, cách nách).</param>
        /// <returns>Null khi không thấy cửa trong <paramref name="home"/>.</returns>
        public static DoorDrop? Drop(Wall home, string openingId, IEnumerable<Wall> others, Vector2 cursor, double pick, OpeningSnapOptions options)
        {
            WallOpening? source = home?.Openings.FirstOrDefault(o => o.Id == openingId);
            if (home is null || source is null || !(OpeningObjects.Anchor(home, source) is (Vector2 from, double angle)))
            {
                return null;
            }

            FreeDoor door = FreeDoor.CreateNew(source.Clone(), home.Thickness);
            var near = new List<(Wall Wall, double Distance)>();
            foreach (Wall wall in others ?? Enumerable.Empty<Wall>())
            {
                double distance = Distance(wall, cursor);
                if (distance <= Math.Max(pick, wall.Thickness * 1.5))
                {
                    near.Add((wall, distance));
                }
            }

            foreach ((Wall wall, double _) in near.OrderBy(w => w.Distance))
            {
                if (!(Snap(wall, door.Opening, cursor, pick, options) is Vector2 at))
                {
                    continue;
                }

                Wall host = WallStorage.Clone(wall);
                if (StandingDoors.Attach(new[] { host }, door, FreeDoors.Placed(door, at, angle, 1, 1, 0), out int _, turn: true) == StandingAttach.Attached)
                {
                    return new DoorDrop(host, host.Openings.First(o => o.Id == source.Id), at - from, false);
                }
            }

            Wall carrier = FreeDoors.Placed(door, cursor, angle, 1, 1, 0);
            return new DoorDrop(carrier, carrier.Openings[0], cursor - from, true);
        }

        /// <summary>Tâm ô cửa trên tim tường, hút như lúc Đặt cửa rồi dừng ở chỗ còn vừa. Null = quanh con trỏ không đủ chỗ.</summary>
        private static Vector2? Snap(Wall wall, WallOpening opening, Vector2 cursor, double pick, OpeningSnapOptions options)
        {
            WallPathFrame frame = WallGripRules.FrameOf(wall);
            double under = frame.Project(cursor, out _);
            OpeningSpot spot = OpeningPlacementSolver.Solve(frame, WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), cursor, opening.Width, options);
            return WallGripRules.NearestFit(wall, opening, spot.Valid ? spot.Center : under) is double station && Math.Abs(station - under) <= Math.Max(pick, opening.Width)
                ? WallGripRules.PointAtStation(frame, station, wall.CenterOffset)
                : null;
        }
    }
}
