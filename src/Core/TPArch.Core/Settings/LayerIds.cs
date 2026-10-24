using System.Collections.Generic;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Id chuẩn của các layer trong cài đặt (khớp standards/layers.json). Code dùng id, KHÔNG dùng tên layer —
    /// người dùng đổi tên layer ở tab Cài đặt thì code vẫn đúng.
    /// </summary>
    public static class LayerIds
    {
        public const string WallAxis = "wall-axis";
        public const string WallEdge = "wall-edge";
        public const string FinishInner = "finish-inner";
        public const string FinishOuter = "finish-outer";
        public const string WallHatch = "wall-hatch";
        public const string WallTag = "wall-tag";
        public const string Door = "door";
        public const string DoorTag = "door-tag";
        public const string Column = "column";
        public const string Text = "text";
        public const string Dim = "dim";
        public const string Beam = "beam";

        /// <summary>Sàn (R3c). KHÔNG nằm trong <see cref="All"/> để cài đặt đã lưu trong bản vẽ cũ (chưa có layer này) vẫn hợp lệ —
        /// thiếu thì dùng <see cref="SlabFallback"/>.</summary>
        public const string Slab = "slab";

        public static readonly LayerDefinition SlabFallback = new LayerDefinition(Slab, "Sàn", "TPA_SAN", 140);

        /// <summary>Phòng: tag + bảng (R4a). Không nằm trong <see cref="All"/> (như <see cref="Slab"/>).</summary>
        public const string Room = "room";

        public static readonly LayerDefinition RoomFallback = new LayerDefinition(Room, "Phòng", "TPA_PHONG", 3);

        /// <summary>Đồ nội thất (R4b). Không nằm trong <see cref="All"/>.</summary>
        public const string Furniture = "furniture";

        public static readonly LayerDefinition FurnitureFallback = new LayerDefinition(Furniture, "Đồ nội thất", "TPA_NOITHAT", 8);

        public static readonly IReadOnlyList<string> All = new[]
        {
            WallAxis, WallEdge, FinishInner, FinishOuter, WallHatch, WallTag, Door, DoorTag, Column, Text, Dim, Beam,
        };
    }
}
