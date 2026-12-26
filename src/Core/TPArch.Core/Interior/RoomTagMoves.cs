using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Những gì nằm quanh phòng trên bản vẽ. Mỗi thứ chỉ đọc khi hỏi tới (dời tên phòng phải nhẹ).</summary>
    public interface IRoomSurroundings
    {
        /// <summary>Vùng kín theo tường tool của tầng.</summary>
        RoomRegions Walls(string levelId);

        /// <summary>Nét CAD bất kỳ quanh các đa giác.</summary>
        IReadOnlyList<Segment2> Lines(params IReadOnlyList<Vector2>[] areas);

        /// <summary>Vùng kín của nét CAD quanh điểm (như lệnh BOUNDARY); không có → null.</summary>
        List<Vector2>? Trace(Vector2 point);

        /// <summary>Chỗ này đã thuộc phòng khác cùng tầng.</summary>
        bool Taken(Room room, Vector2 point);
    }

    /// <summary>Phòng ra sao sau khi tag của nó đổi chỗ (<see cref="RoomTagMoves.Apply"/>).</summary>
    public enum RoomTagResult
    {
        /// <summary>Chỉ chữ đổi chỗ: biên, diện tích y nguyên.</summary>
        LabelOnly,

        /// <summary>Biên đi theo: cả phòng đi cùng tag, hoặc tag sang phòng khác.</summary>
        Moved,

        /// <summary>Quanh tag không có vùng kín nào: biên giữ như đang có.</summary>
        Outside,
    }

    /// <summary>
    /// Đọc ra người dùng vừa làm gì khi tag phòng đổi tư thế (MOVE, ROTATE, MIRROR, SCALE, STRETCH, COPY, dán): chỉ chỉnh chữ, dời cả phòng, hay mang tên sang phòng khác (AGENTS mục 29, 37). Thuần —
    /// test <c>RoomTagMovesTests</c>.
    /// </summary>
    public static class RoomTagMoves
    {
        /// <param name="room">Phòng đúng như lúc tool ghi; kết quả sửa thẳng vào nó.</param>
        /// <param name="map">Phép đưa tag từ chỗ cũ sang chỗ mới.</param>
        /// <param name="pasted">Tag là bản chép / dán (đối tượng mới).</param>
        /// <param name="alone">Cùng lượt này không có nét nào khác đổi: cả phòng không thể đi cùng.</param>
        public static RoomTagResult Apply(Room room, Func<Vector2, Vector2> map, bool pasted, bool alone, IRoomSurroundings around)
        {
            if (room is null || map is null || around is null)
            {
                throw new ArgumentNullException(room is null ? nameof(room) : map is null ? nameof(map) : nameof(around));
            }

            Vector2 to = map(room.Label);
            if (!pasted && alone && RoomRules.MoveTagInside(room, to))
            {
                return RoomTagResult.LabelOnly;
            }

            RoomRegions? walls = room.FixedBoundary ? null : around.Walls(room.LevelId);
            List<Vector2>? here = walls?.At(to);
            IReadOnlyList<Vector2> stored = room.Points;
            if (stored.Count < 3)
            {
                room.Label = to;
                return Take(room, here) ? RoomTagResult.Moved : RoomTagResult.LabelOnly;
            }

            // Cả phòng đi cùng: nét thật nằm ở biên dời theo tag, không còn ở biên cũ.
            List<Vector2> carried = stored.Select(map).ToList();
            bool whole = walls != null && Along(walls.Lines);
            IReadOnlyList<Segment2>? lines = null;
            if (!whole && (walls is null || room.CadSides || here is null))
            {
                lines = around.Lines(stored, carried).Concat(walls?.Lines ?? new Segment2[0]).ToList();
                whole = Along(lines);
            }

            if (whole || pasted)
            {
                RoomRules.MapPose(room, map, features: true);
                List<Vector2>? region = whole ? walls?.At(RoomRules.Seed(room)) : here;
                if (pasted && walls is null && (!whole || RoomCarry.HasBareSide(carried, lines!)))
                {
                    region = around.Trace(whole ? RoomRules.Seed(room) : to); // chép riêng TÊN sang vùng nét CAD khác
                }

                return Take(room, region) || whole || walls is null ? RoomTagResult.Moved : RoomTagResult.Outside;
            }

            if (RoomRules.MoveTagInside(room, to))
            {
                return RoomTagResult.LabelOnly;
            }

            // Chữ vừa ra khỏi phòng. Chỗ đó đã có phòng khác → chỉ là để chữ bên cạnh (phòng nhỏ); còn trống → tên này về vùng đó.
            if (around.Taken(room, to))
            {
                room.Label = to;
                return RoomTagResult.LabelOnly;
            }

            if (walls is null && RoomCarry.OnLines(carried, lines!) < 1)
            {
                here = around.Trace(to);
            }

            if (here is null && (!RoomCarry.Stays(stored, lines!) || RoomCarry.Stays(carried, lines!)))
            {
                RoomRules.MapPose(room, map, features: true); // vùng không bám nét nào, hoặc sang chỗ y hệt: biên đi theo tag
                return walls is null ? RoomTagResult.Moved : RoomTagResult.Outside;
            }

            room.Label = to;
            return Take(room, here) ? RoomTagResult.Moved : RoomTagResult.Outside;

            bool Along(IReadOnlyList<Segment2> drawn) => pasted ? RoomCarry.Stays(carried, drawn) : RoomCarry.Whole(stored, carried, drawn);
        }

        private static bool Take(Room room, List<Vector2>? region)
        {
            if (region is null)
            {
                return false;
            }

            RoomRules.SetBoundary(room, region);
            return true;
        }
    }
}
