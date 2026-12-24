using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Chỉ trần / len thuộc phòng nào khi phòng được đặt SAU (vẽ trước, định nghĩa sau — AGENTS mục 34; 24/12): vẽ chế độ Phòng ở chỗ chưa có tag → <see cref="CeilingMolding.AwaitRoom"/>;
    /// đặt phòng quanh đó → chỉ gắn vào phòng, lên triển khai phòng. Chỉ người dùng để Tự do không bao giờ bị gắn. Thuần — test <c>MoldingRoomsTests</c>.
    /// </summary>
    public static class MoldingRooms
    {
        /// <summary>Phần chiều dài chạy trong phòng từ chừng này trở lên thì là của phòng (còn lại: chỉ chạy qua nhiều phòng, chỉ của phòng khác).</summary>
        public const double MinShare = 0.75;

        /// <summary>Len nằm đúng trên biên phòng → xét điểm dời vào phía phòng chừng này (mm); nhỏ hơn bề dày tường mỏng nhất nên không lọt sang phòng bên.</summary>
        private const double Inset = 20;

        /// <summary>Lấy mẫu dọc đường không thưa hơn chừng này (mm).</summary>
        private const double Step = 250;

        /// <summary>
        /// Chỉ đang chờ phòng: vẽ chế độ Phòng khi chưa có tag, hoặc phòng đã gắn không còn trong bản vẽ (xóa tag rồi đặt lại). <paramref name="roomExists"/> chỉ được hỏi khi chỉ đang
        /// gắn một phòng.
        /// </summary>
        public static bool Waits(CeilingMolding? molding, Func<string, bool> roomExists)
        {
            if (molding is null || !molding.IsPlan)
            {
                return false;
            }

            return molding.InRoom ? !(roomExists ?? throw new ArgumentNullException(nameof(roomExists)))(molding.RoomId) : molding.AwaitRoom;
        }

        /// <summary>
        /// Chỉ mặt bằng thuộc phòng <paramref name="room"/>: đang gắn phòng này, hoặc đang chờ phòng và nằm theo biên của nó (xem trước triển khai của phòng nháp — tag chưa đặt, đặt
        /// xong mới gắn thật). <paramref name="path"/> = đường chỉ trên bản vẽ.
        /// </summary>
        public static bool IsOf(CeilingMolding molding, IReadOnlyList<Vector2> path, bool closed, Room room)
        {
            if (molding is null || room is null)
            {
                return false;
            }

            return molding.InRoom ? string.Equals(molding.RoomId, room.Id, StringComparison.Ordinal) : molding.IsPlan && molding.AwaitRoom && Follows(path, closed, room.Points);
        }

        /// <summary>
        /// Phòng của một chỉ cho bảng thống kê: phòng đang gắn (còn trong bản vẽ); chỉ tự do → phòng mà nó nằm theo biên, hoặc phòng chứa giữa đoạn dài nhất. Không phòng nào → null.
        /// </summary>
        public static Room? OwnerOf(CeilingMolding molding, IReadOnlyList<Vector2> path, bool closed, IReadOnlyList<Room> rooms)
        {
            if (molding is null || rooms is null)
            {
                return null;
            }

            if (molding.InRoom)
            {
                return rooms.FirstOrDefault(r => string.Equals(r.Id, molding.RoomId, StringComparison.Ordinal));
            }

            if (path is null || path.Count < 2)
            {
                return null;
            }

            Vector2 middle = Polyline2.Segments(path, closed).OrderByDescending(s => s.Length).First().PointAt(0.5);
            return rooms.FirstOrDefault(r => Follows(path, closed, r.Points)) ?? rooms.FirstOrDefault(r => RoomRules.Covers(r, middle));
        }

        /// <summary>Tên phòng trên mini panel chỉ / len: "Phòng ngủ P1"; chưa có số → tên.</summary>
        public static string Label(Room room) => string.IsNullOrWhiteSpace(room?.Number) ? room?.Name ?? string.Empty : room!.Name + " " + room.Number;

        /// <summary>Chữ sau tên biên dạng ở đầu mini panel: tên phòng đang gắn, "chờ tag phòng", hoặc rỗng (Tự do).</summary>
        public static string Caption(CeilingMolding? molding)
        {
            if (molding is null)
            {
                return string.Empty;
            }

            return molding.InRoom ? (molding.RoomName ?? string.Empty).Trim() : molding.IsPlan && molding.AwaitRoom ? "chờ tag phòng" : string.Empty;
        }

        /// <summary>Ghi phòng + cos theo phòng vào dữ liệu chỉ. <paramref name="point"/> = chỗ bấm: trần giật cấp lấy cos vùng đó.</summary>
        public static void Attach(CeilingMolding molding, Room room, Vector2? point)
        {
            if (molding is null)
            {
                throw new ArgumentNullException(nameof(molding));
            }

            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            molding.AwaitRoom = false;
            molding.RoomId = room.Id;
            molding.RoomName = Label(room);
            molding.Elevation = molding.IsFloor ? room.FloorElevation : MoldingRules.RoomCeilingElevation(room, point); // len: mặt sàn hoàn thiện (spec skirting.md câu 7)
        }

        /// <summary>Chỉ như khi đã gắn <paramref name="room"/> (bản chép nếu còn đang chờ) — cho hình triển khai.</summary>
        public static CeilingMolding InRoom(CeilingMolding molding, Room room)
        {
            if (molding is null || molding.InRoom)
            {
                return molding!;
            }

            CeilingMolding copy = molding.Clone();
            Attach(copy, room, null);
            return copy;
        }

        /// <summary>Đường chỉ (mép chỉ trần / mặt tường của len) chạy dọc theo biên hoặc nằm trong phòng.</summary>
        public static bool Follows(IReadOnlyList<Vector2>? path, bool closed, IReadOnlyList<Vector2>? room)
        {
            if (path is null || path.Count < 2 || room is null || room.Count < 3)
            {
                return false;
            }

            double total = 0, left = 0, right = 0;
            foreach (Segment2 segment in Polyline2.Segments(path, closed))
            {
                double length = segment.Length;
                if (length < Tolerance.Length)
                {
                    continue;
                }

                Vector2 side = segment.LeftNormal * Inset;
                int count = Math.Max(1, (int)Math.Ceiling(length / Step));
                for (int i = 0; i < count; i++)
                {
                    Vector2 at = segment.PointAt((i + 0.5) / count);
                    left += RegionFinder.Contains(room, at + side) ? length / count : 0;
                    right += RegionFinder.Contains(room, at - side) ? length / count : 0;
                }

                total += length;
            }

            return total > 0 && Math.Max(left, right) >= total * MinShare; // một phía của đường nằm trong phòng (phía kia của len là thân tường)
        }
    }
}
