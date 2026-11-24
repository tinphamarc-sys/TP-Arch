using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Module Nội thất cho bảng Triển khai phòng (TK3, ADR-0015): tạo / ghi lại phòng. Gọi TRONG lệnh, NGOÀI transaction (tự mở transaction, vẽ lại tag) —
    /// cùng lệnh = một bước UNDO.
    /// </summary>
    public interface IRoomBuilder
    {
        /// <summary>
        /// Tạo phòng (toạ độ thật) — biên cố định theo <see cref="Room.FixedBoundary"/> bên gọi đặt (polyline = cố định; bấm điểm = theo tường). Chỗ đó đã có phòng /
        /// biên lỗi → false + lý do.
        /// </summary>
        bool CreateRoom(Room room, out string error);

        /// <summary>Ghi lại thông số phòng có sẵn (tên, số, cao trần, hạ cos, dày lớp sàn / trần…) theo <see cref="Room.Id"/>.</summary>
        bool SaveRoom(Room room, out string error);

        /// <summary>
        /// Biên thông thủy quanh điểm bấm (toạ độ thật): vùng kín nhỏ nhất của mặt tường cùng tầng — cùng cách dò với Đặt phòng (R4a). null = tầng chưa có tường
        /// hoặc tường chưa khép kín quanh điểm (<paramref name="error"/> nói lý do). Workflow triển khai v2 (bấm 1 điểm trong phòng).
        /// </summary>
        IReadOnlyList<Vector2>? FindBoundary(Vector2 point, string levelId, out string error);
    }

    /// <summary>
    /// Module Cấu kiện cho Triển khai phòng (24/11 — người dùng chốt: tầng chưa có dầm → tool tạo dầm THẬT theo trục lưới qua phòng, kiểu 200×400, đỉnh = sàn tầng trên).
    /// Gọi trong lệnh, NGOÀI transaction (tự mở transaction + trim lại dầm).
    /// </summary>
    public interface IBeamBuilder
    {
        /// <summary>
        /// Tầng <paramref name="levelId"/> chưa có dầm nào → tạo dầm trên mọi nhịp trục đi qua các phòng <paramref name="areas"/> (biên phòng, toạ độ thật) nới
        /// <paramref name="margin"/> (dày tường). Trả số dầm đã tạo (0 = tầng đã có dầm / không có lưới / không nhịp nào qua phòng — đã xét xong); <see cref="NotNow"/> = chưa xét được
        /// lúc này (đang ở layout giấy, đang REFEDIT / BEDIT, tầng khác đang đóng block) — để lần sau; lỗi → −1 + <paramref name="error"/>.
        /// </summary>
        int AddGridBeams(string levelId, IReadOnlyList<IReadOnlyList<Vector2>> areas, double margin, out string error);
    }

    /// <summary>Mã trả của <see cref="IBeamBuilder.AddGridBeams"/>.</summary>
    public static class BeamBuilderResults
    {
        /// <summary>Chưa xét được lúc này — không ghi cờ "đã xét", thử lại lần sau.</summary>
        public const int NotNow = -2;
    }

    /// <summary>Module Tường cho bảng Triển khai phòng (TK3): tường bao quanh biên, sửa cửa trong phòng. Gọi trong lệnh, ngoài transaction.</summary>
    public interface IWallBuilder
    {
        /// <summary>Kiểu tường của bản vẽ đang mở.</summary>
        IReadOnlyList<WallType> WallTypes();

        /// <summary>Kiểu tường đang chọn trên tab Tường.</summary>
        string CurrentWallTypeId { get; }

        /// <summary>Một tường kín PHÍA NGOÀI biên (mặt trong thông thủy, toạ độ thật, có cung), kiểu <paramref name="wallTypeId"/>; tự nối tường có sẵn.</summary>
        bool BuildAround(IReadOnlyList<Vector2> points, IReadOnlyList<double> bulges, string wallTypeId, out string error);

        /// <summary>Đổi rộng (giữ khoảng tới nách gần), cao, bậu của một cửa.</summary>
        bool EditOpening(string wallId, string openingId, double width, double height, double sill, out string error);

        /// <summary>
        /// Đặt lại một cửa theo mặt cắt sửa tay (B5): tâm = chiếu <paramref name="center"/> (toạ độ thật) lên tim tường, rộng / cao / bậu như cho. Gọi trong lệnh, ngoài
        /// transaction.
        /// </summary>
        bool PlaceOpening(string wallId, string openingId, Vector2 center, double width, double height, double sill, out string error);
    }
}
