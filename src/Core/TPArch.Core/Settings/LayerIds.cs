using System;
using System.Collections.Generic;
using System.Linq;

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

        // Layer theo tiêu chuẩn công ty (07/11). Không nằm trong All: bản vẽ cũ chưa có → dùng layer cũ tương ứng (xem chú thích từng id).

        /// <summary>
        /// Nét tim tường — vật mang dữ liệu tường nét rời (ADR-0021) — trên layer RIÊNG, TẮT sẵn (người dùng chốt 01/12: "xóa nét tim tường ra khỏi tool, tim tường chỉ hiện nét
        /// mảnh cam đứt khi chọn tường"). Trước dùng chung <see cref="WallAxis"/> (layer lưới trục). Thiếu trong thiết lập bản vẽ → <see cref="WallCenterFallback"/>.
        /// </summary>
        public const string WallCenter = "wall-center";

        public static readonly LayerDefinition WallCenterFallback = new LayerDefinition(WallCenter, "Tim tường (ẩn)", "A_Wall_Center", 30)
        {
            Linetype = "ACAD_ISO04W100",
            LineWeight = 5,
        };

        /// <summary>Tường BTCT (vật liệu bê tông) — thiếu → mép tường.</summary>
        public const string WallStructure = "wall-structure";

        /// <summary>Khung bản vẽ / khung tên — thiếu → text.</summary>
        public const string Sheet = "sheet";

        /// <summary>Nét thấy (mặt cắt / mặt đứng triển khai) — thiếu → layer triển khai cũ.</summary>
        public const string Seen = "seen";

        /// <summary>Nét khuất — thiếu → layer triển khai cũ.</summary>
        public const string Hidden = "hidden";

        /// <summary>Nét mảnh, diễn họa, nét phụ — thiếu → layer triển khai cũ.</summary>
        public const string Illustrator = "illustrator";

        /// <summary>Layer tiêu chuẩn chưa có đối tượng tool (tạo sẵn khi lưu Tiêu chuẩn để người dùng vẽ tay).</summary>
        public const string Border = "border";

        public const string Setback = "setback";

        public const string Elec = "elec";

        public const string Green = "green";

        public const string Water = "water";

        public const string Wood = "wood";

        /// <summary>Len chân tường / phào (spec deploy-components câu 5 — tool nhận nét trên layer này là len / phào).</summary>
        public const string Skirting = "skirting";

        public const string Cornice = "cornice";

        /// <summary>Trần nâng cao: mép giật cấp, khe rèm, khe LED (spec deploy-components "Trần nâng cao" câu 5 — tool nhận nét trên layer này).</summary>
        public const string CeilingStep = "ceiling-step";

        public const string CeilingCurtain = "ceiling-curtain";

        public const string CeilingLed = "ceiling-led";

        /// <summary>Layer mép tường cho tường dùng vật liệu <paramref name="materialId"/>: bê tông → tường BTCT (nếu bản vẽ có layer đó), còn lại → mép tường.</summary>
        public static string WallEdgeFor(ProjectSettings settings, string? materialId) =>
            string.Equals(materialId, ConstructionMaterials.Concrete, System.StringComparison.Ordinal) && settings?.FindLayer(WallStructure) != null
                ? WallStructure
                : WallEdge;

        /// <summary>
        /// Layer HỆ THỐNG (người dùng chốt 17/12, spec settings/system-layers.md): layer tool dựa vào để NHẬN nét — tim tường ẩn, len, phào, trần giật cấp, khe rèm, khe LED.
        /// Tab ⚙ Tiêu chuẩn xếp riêng nhóm dưới layer thường (không thêm / xóa); Áp chuẩn không tạo mới, chỉ cập nhật nếu bản vẽ đã có.
        /// </summary>
        public static readonly IReadOnlyList<string> SystemIds = new[] { WallCenter, Skirting, Cornice, CeilingStep, CeilingCurtain, CeilingLed };

        /// <summary>Layer hệ thống (<see cref="SystemIds"/>)?</summary>
        public static bool IsSystem(string? id) => id != null && SystemIds.Contains(id, StringComparer.Ordinal);

        /// <summary>Layer KHÔNG BAO GIỜ là biên phòng: chỉ / len / trần, đồ, lưới trục, hatch, chữ, dim, ký hiệu, thiết bị, khung tên.</summary>
        private static readonly string[] NeverRoomEdge =
        {
            Skirting, Cornice, CeilingStep, CeilingCurtain, CeilingLed, Furniture, WallAxis, WallCenter, WallHatch, WallTag, DoorTag, Room, Text, Dim, Elec, Sheet,
        };

        private static readonly string[] MaybeRoomEdge =
        {
            WallEdge, WallStructure, FinishInner, FinishOuter, Door, Column, Beam, Slab, Seen, Hidden, Illustrator, Wood, Border, Setback, Green, Water,
        };

        /// <summary>
        /// Tên layer bỏ qua khi dò vùng kín nét CAD làm phòng (24/12 — thử thật: chỉ trần vẽ trước làm phòng 12,00 m² đọc ra 11,17 m²; trục đi ngang cắt đôi phòng). Layer dùng chung với
        /// thứ có thể là biên phòng (tường, cửa, nét mảnh…) và layer 0 không bao giờ bỏ qua.
        /// </summary>
        public static IReadOnlyList<string> SkippedForRooms(ProjectSettings settings)
        {
            if (settings is null)
            {
                return Array.Empty<string>();
            }

            var edges = new HashSet<string>(Names(settings, MaybeRoomEdge), StringComparer.OrdinalIgnoreCase) { "0" };
            return Names(settings, NeverRoomEdge).Where(name => !edges.Contains(name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static IEnumerable<string> Names(ProjectSettings settings, IEnumerable<string> ids) =>
            ids.Select(id => settings.FindLayer(id)?.Layer ?? string.Empty).Where(name => name.Length > 0);

        public static readonly IReadOnlyList<string> All = new[]
        {
            WallAxis, WallEdge, FinishInner, FinishOuter, WallHatch, WallTag, Door, DoorTag, Column, Text, Dim, Beam,
        };
    }
}
