using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Icon nét của một nút công cụ (giao diện kiểu F, ADR-0037, spec docs/specs/ui/icon-tabs.md): lưới 20 × 20, nét viết bằng cú pháp Path chung của WPF và SVG.
    /// Quy ước đọc icon: thứ nút LÀM RA vẽ rõ (<see cref="Main"/>), thứ đã có quanh nó vẽ mờ (<see cref="Soft"/>), nét đứt mờ (<see cref="Dash"/>); bốn góc mờ = nhận từ nét có sẵn.
    /// Nét ngang, dọc để ở tọa độ ,5 cho sắc ở màn hình 100%.
    /// </summary>
    public sealed class ToolIcon
    {
        public ToolIcon(string main, string? soft = null, string? dash = null)
        {
            Main = main ?? throw new ArgumentNullException(nameof(main));
            Soft = soft;
            Dash = dash;
        }

        public string Main { get; }

        public string? Soft { get; }

        public string? Dash { get; }

        /// <summary>Mọi nét của icon (để kiểm tra).</summary>
        public IEnumerable<string> Paths => new[] { Main, Soft, Dash }.OfType<string>();
    }

    /// <summary>
    /// Bộ icon của các nút trên tab: khóa = mã icon của nút (<see cref="CommandButton.Icon"/>) và của thẻ mặt bằng (Core <c>ScenarioRules.Icon</c>). Một nguồn cho mọi chỗ vẽ nút
    /// (TPArch.UI <c>ToolIconView</c>); icon chung của khung, bảng nhỏ vẫn là <c>Tpa.Icon.*</c> trong Dark.xaml.
    /// </summary>
    public static class ToolIcons
    {
        /// <summary>Cạnh lưới icon (px).</summary>
        public const double Size = 20;

        /// <summary>Bốn góc khung quét: nút nhận đối tượng từ nét, block có sẵn.</summary>
        private const string FromLines = "M2.5,6 V2.5 H6 M14,2.5 H17.5 V6 M17.5,14 V17.5 H14 M6,17.5 H2.5 V14";

        /// <summary>Đáy sàn phía trên của các icon trần.</summary>
        private const string SlabAbove = "M2.5,2.5 H17.5 V5.5 H2.5 Z";

        /// <summary>Khung nhà của các icon mặt bằng.</summary>
        private const string House = "M2.5,3.5 H17.5 V16.5 H2.5 Z";

        private static readonly Dictionary<string, ToolIcon> Table = new Dictionary<string, ToolIcon>(StringComparer.Ordinal)
        {
            // Vẽ: tường, cửa, kết cấu
            ["Wall"] = new ToolIcon("M2.5,17.5 V2.5 H17.5 V7.5 H7.5 V17.5 Z", soft: "M2.5,7.5 L7.5,2.5 M2.5,11.5 L11.5,2.5 M2.5,15.5 L7.5,10.5 M10.5,7.5 L15.5,2.5 M4.5,17.5 L7.5,14.5 M14.5,7.5 L17.5,4.5"),
            ["Niche"] = new ToolIcon("M7.5,6.5 V11.5 H12.5 V6.5", soft: "M2.5,6.5 H7.5 M12.5,6.5 H17.5 M2.5,14.5 H17.5"),
            ["Door"] = new ToolIcon("M5.5,2.5 L11.5,4.5 V15.5 L5.5,17.5 Z M9.5,9.4 V11", soft: "M5.5,2.5 H15.5 V17.5 M2.5,17.5 H5 M12,17.5 H18"),
            ["DoorCode"] = new ToolIcon("M17.8,7 A3.3,3.3 0 1 1 11.2,7 A3.3,3.3 0 1 1 17.8,7 Z M13.4,7 H15.6", soft: "M3.5,17.5 V3.5 H10 M11.5,12 V17.5 M8.5,10 V11.5 M1.5,17.5 H13.5"),
            ["DoorLib"] = new ToolIcon("M12.2,4.9 L15.4,4.1 L18.1,15.6 L14.9,16.4 Z", soft: "M2.5,3.5 H6.5 V16.5 H2.5 Z M6.5,5.5 H10.5 V16.5 H6.5 Z"),
            ["Column"] = new ToolIcon("M5.5,5.5 H15.5 V15.5 H5.5 Z", soft: "M5.5,10.5 L10.5,5.5 M5.5,15.5 L15.5,5.5 M10.5,15.5 L15.5,10.5 M10.5,1.5 V3.5 M10.5,17.5 V19.5 M1.5,10.5 H3.5 M17.5,10.5 H19.5"),
            ["Beam"] = new ToolIcon("M2.5,3.5 H18.5 V8.5 H2.5 Z", soft: "M3.5,8.5 L8.5,3.5 M8,8.5 L13,3.5 M12.5,8.5 L17.5,3.5 M4.5,8.5 V17.5 H7.5 V8.5 M13.5,8.5 V17.5 H16.5 V8.5"),
            ["Slab"] = new ToolIcon("M2,8.5 L10,4.5 L18,8.5 L10,12.5 Z M2,8.5 V11.5 L10,15.5 L18,11.5 V8.5", soft: "M10,12.5 V15.5 M6,10.5 L14,6.5 M6,6.5 L14,10.5"),

            // Vẽ: nội thất, sàn, trần
            ["Room"] = new ToolIcon("M5.5,16.5 H2.5 V3.5 H17.5 V16.5 H10.5", soft: "M10.5,16.5 V11.5 A5,5 0 0 0 5.5,16.5 M7.5,6.5 H12.5 M8.5,8.5 H11.5"),
            ["Furniture"] = new ToolIcon("M4.5,2.5 H15.5 V17.5 H4.5 Z", soft: "M6.5,4.5 H13.5 V7.5 H6.5 Z M4.5,9.5 H15.5 M15.5,13.5 L11.5,17.5"),
            ["Skirting"] = new ToolIcon("M3.5,8.5 H5.5 L7.5,10.5 V17.5", soft: "M3.5,2.5 V17.5 H17.5"),
            ["CeilingStep"] = new ToolIcon("M2.5,9.5 H9.5 V14.5 H17.5", soft: SlabAbove),
            ["Curtain"] = new ToolIcon("M9.5,5.5 V10.5 H17.5 M6,5.5 V7 C4.2,9.8 7.8,12.6 6,16.8", soft: SlabAbove + " M2.5,5.5 V17.5"),
            ["Led"] = new ToolIcon("M2.5,14.5 H8.5 V9.5 H17.5 M6,12.5 H7", soft: SlabAbove + " M11,12.5 H14 M10.8,14.4 L13.2,16.6"),
            ["Molding"] = new ToolIcon("M12.5,2.5 V4.5 H10.5 C7,5 5,7.4 4.5,10.5 V12.5 H2.5", soft: "M2.5,17.5 V2.5 H17.5"),
            ["ApplyCeiling"] = new ToolIcon("M10.5,7 V11 M8.5,9.3 L10.5,11.3 L12.5,9.3 M3.5,13.5 H17.5", soft: SlabAbove + " M3.5,5.5 V17.5 M17.5,5.5 V17.5"),

            // Chuẩn hóa: bốn góc = nhận từ nét có sẵn
            ["WallLines"] = new ToolIcon("M6.5,14.5 V6.5 H14.5 V9.5 H9.5 V14.5 Z", soft: FromLines + " M6.5,10 L10,6.5 M6.5,13.5 L9.5,10.5 M11,9.5 L14,6.5"),
            ["DoorBlock"] = new ToolIcon("M6.5,14.5 V6 A8.5,8.5 0 0 1 14.8,14.5 Z", soft: FromLines),
            ["SeenLines"] = new ToolIcon("M5.5,7.5 H14.5 M5.5,10.5 H14.5 M5.5,13.5 H14.5", soft: FromLines),
            ["ColumnLines"] = new ToolIcon("M6.5,6.5 H13.5 V13.5 H6.5 Z", soft: FromLines + " M6.5,10 L10,6.5 M6.5,13.5 L13.5,6.5 M10,13.5 L13.5,10"),
            ["GridNamed"] = new ToolIcon("M13,7.5 A2.5,2.5 0 1 1 8,7.5 A2.5,2.5 0 1 1 13,7.5 Z M10.5,10 V15.5", soft: FromLines),
            ["OpenXref"] = new ToolIcon("M7.5,7.5 H17.5 V17.5 H7.5 Z M10.6,14.4 L14.4,10.6 M11.5,10.5 H14.5 V13.5", soft: "M5,12.5 H2.5 V2.5 H12.5 V5"),

            // Sửa
            ["Fillet"] = new ToolIcon("M3.5,17.5 V11.5 A8,8 0 0 1 11.5,3.5 H17.5 M7.5,17.5 V11.5 A4,4 0 0 1 11.5,7.5 H17.5", soft: "M3.5,7 V3.5 H7"),
            ["Chamfer"] = new ToolIcon("M3.5,17.5 V10.5 L10.5,3.5 H17.5 M7.5,17.5 V12.2 L12.2,7.5 H17.5", soft: "M3.5,7 V3.5 H7"),
            ["Cut"] = new ToolIcon("M2.5,10.5 H10.5 M13.5,8.5 L17.5,12.5 M17.5,8.5 L13.5,12.5", soft: "M10.5,2.5 V17.5"),
            ["Extend"] = new ToolIcon("M2.5,10.5 H14 M10.8,7.3 L14,10.5 L10.8,13.7", soft: "M16.5,2.5 V17.5"),
            ["Offset"] = new ToolIcon("M2.5,14.5 H17.5 M10.5,7 V11.8 M8.3,9.8 L10.5,12 L12.7,9.8", soft: "M2.5,4.5 H17.5"),
            ["Copy"] = new ToolIcon("M7.5,7.5 H17.5 V17.5 H7.5 Z", soft: "M5,12.5 H2.5 V2.5 H12.5 V5"),
            ["Array"] = new ToolIcon("M2.5,4.5 H5.5 V7.5 H2.5 Z", soft: "M8.5,4.5 H11.5 V7.5 H8.5 Z M14.5,4.5 H17.5 V7.5 H14.5 Z M2.5,12.5 H5.5 V15.5 H2.5 Z M8.5,12.5 H11.5 V15.5 H8.5 Z M14.5,12.5 H17.5 V15.5 H14.5 Z"),
            ["Split"] = new ToolIcon("M2.5,7.5 H7.5 V12.5 H2.5 M17.5,7.5 H12.5 V12.5 H17.5", dash: "M10,2.5 V17.5"),
            ["Merge"] = new ToolIcon("M3,6.5 H8 M6,4.5 L8,6.5 L6,8.5 M17,6.5 H12 M14,4.5 L12,6.5 L14,8.5", soft: "M2.5,11.5 H17.5 V15.5 H2.5 Z"),
            ["Explode"] = new ToolIcon("M2.5,9.5 H6.5 V17.5 H2.5 Z M10.5,2.5 H17.5 V6.5 H10.5 Z", soft: "M9.5,9.5 L12.5,12.5 M12.5,8.9 L15,9.6 M8.9,12.5 L9.6,15"),
            ["Trim"] = new ToolIcon("M2.5,10.5 H7.5 V17.5 M17.5,10.5 H12.5 V17.5", soft: "M2.5,5.5 H17.5"),

            // Bản vẽ: nội dung mặt bằng (Core ScenarioRules.Icon)
            ["Plan"] = new ToolIcon(House, soft: "M2.5,10.5 H9.5 V16.5 M12.5,3.5 V8.5 H17.5"),
            ["PlanArch"] = new ToolIcon(House + " M10.5,3.5 V8.5 M10.5,13.5 V16.5", soft: "M10.5,13.5 H5.5 A5,5 0 0 1 10.5,8.5"),
            ["PlanDims"] = new ToolIcon("M6.5,3.5 H17.5 M6.5,1.8 V5 M17.5,1.8 V5 M3.5,6.5 V17.5 M1.8,6.5 H5 M1.8,17.5 H5", soft: "M7.5,7.5 H17.5 V17.5 H7.5 Z"),
            ["PlanFurniture"] = new ToolIcon("M5.5,6.5 H10.5 V13.5 H5.5 Z M5.5,8.5 H10.5 M13.5,9.5 H15 M13.5,9.5 V13.5 H15", soft: House),
            ["PlanFloor"] = new ToolIcon("M2.5,7.5 H17.5 M2.5,12.5 H17.5 M7.5,3.5 V16.5 M12.5,3.5 V16.5", soft: House),
            ["PlanCeiling"] = new ToolIcon("M5.5,6.5 H14.5 V13.5 H5.5 Z M11.6,10 A1.6,1.6 0 1 1 8.4,10 A1.6,1.6 0 1 1 11.6,10 Z", soft: House),
            ["PlanStructure"] = new ToolIcon("M2.5,2.5 H6.5 V6.5 H2.5 Z M13.5,2.5 H17.5 V6.5 H13.5 Z M2.5,13.5 H6.5 V17.5 H2.5 Z M13.5,13.5 H17.5 V17.5 H13.5 Z", soft: "M6.5,4.5 H13.5 M6.5,15.5 H13.5 M4.5,6.5 V13.5 M15.5,6.5 V13.5"),
            ["PlanEdit"] = new ToolIcon("M9,4.5 A2,2 0 1 1 5,4.5 A2,2 0 1 1 9,4.5 Z M15,10.5 A2,2 0 1 1 11,10.5 A2,2 0 1 1 15,10.5 Z M10,16.5 A2,2 0 1 1 6,16.5 A2,2 0 1 1 10,16.5 Z", soft: "M2.5,4.5 H5 M9,4.5 H17.5 M2.5,10.5 H11 M15,10.5 H17.5 M2.5,16.5 H6 M10,16.5 H17.5"),

            // Bản vẽ: cắt, đứng, phòng, 3D
            ["Section"] = new ToolIcon("M4.5,17.5 V3.5 H15.5 V17.5 M4.5,5.5 H15.5 M4.5,10.5 H15.5 M4.5,12.5 H15.5", soft: "M1.5,17.5 H18.5 M10,12.5 V17.5"),
            ["Elevation"] = new ToolIcon("M4.5,16.5 V8.5 L10.5,3.5 L16.5,8.5 V16.5", soft: "M2.5,16.5 H18.5 M8.5,16.5 V11.5 H12.5 V16.5"),
            ["Callout"] = new ToolIcon("M17.8,7.5 A5.3,5.3 0 1 1 7.2,7.5 A5.3,5.3 0 1 1 17.8,7.5 Z", soft: "M12.5,5 V10 M10,7.5 H15 M6.4,13.6 L8.7,11.3", dash: "M6.8,15.2 A2.3,2.3 0 1 1 2.2,15.2 A2.3,2.3 0 1 1 6.8,15.2 Z"),
            ["RoomDeploy"] = new ToolIcon("M7.5,7.5 H12.5 V12.5 H7.5 Z", soft: "M7.5,2.5 H12.5 V4.5 H7.5 Z M7.5,15.5 H12.5 V17.5 H7.5 Z M2.5,7.5 H4.5 V12.5 H2.5 Z M15.5,7.5 H17.5 V12.5 H15.5 Z"),
            ["Cube"] = new ToolIcon("M10.5,2.5 L17.5,6.3 V13.7 L10.5,17.5 L3.5,13.7 V6.3 Z", soft: "M3.5,6.3 L10.5,10.2 L17.5,6.3 M10.5,10.2 V17.5"),
            ["Orbit"] = new ToolIcon("M4.4,5.4 A7.4,7.4 0 0 0 4.2,14.4 M15.6,14.6 A7.4,7.4 0 0 0 15.8,5.6 M4.6,11.9 L4.3,14.6 L1.7,14.1 M15.4,8.1 L15.7,5.4 L18.3,5.9", soft: "M10,5.8 L13.4,7.7 V11.8 L10,13.7 L6.6,11.8 V7.7 Z M6.6,7.7 L10,9.7 L13.4,7.7 M10,9.7 V13.7"),

            // Ghi chú, thống kê
            ["Dim"] = new ToolIcon("M1.5,10.5 H18.5 M2.7,12.3 L6.3,8.7 M13.7,12.3 L17.3,8.7", soft: "M4.5,4.5 V15.5 M15.5,4.5 V15.5"),
            ["LevelMark"] = new ToolIcon("M3.8,7.5 H11.2 L7.5,13 Z M11.2,7.5 H17.5", soft: "M2.5,13.5 H17.5 M12.5,4.5 H16.5"),
            ["TagWall"] = new ToolIcon("M6.5,2.5 H13.5 L16.2,5.5 L13.5,8.5 H6.5 L3.8,5.5 Z", soft: "M8.5,5.5 H11.5 M10,8.5 V12.5 M2.5,12.5 H17.5 M2.5,17.5 H17.5 M3.5,17.5 L8.5,12.5 M8,17.5 L13,12.5 M12.5,17.5 L17.5,12.5"),
            ["TagDoor"] = new ToolIcon("M17.8,6 A3.5,3.5 0 1 1 10.8,6 A3.5,3.5 0 1 1 17.8,6 Z M13,6 H15.6", soft: "M2.5,17.5 V7 A10.5,10.5 0 0 1 13,17.5 Z"),
            ["TagSymbols"] = new ToolIcon("M8.5,5.5 A3,3 0 1 1 2.5,5.5 A3,3 0 1 1 8.5,5.5 Z M14.5,2.2 L17.8,5.5 L14.5,8.8 L11.2,5.5 Z", soft: "M4,11.8 H7 L8.6,14.6 L7,17.4 H4 L2.4,14.6 Z M11.5,12.5 H17.5 V16.5 H11.5 Z"),
            ["DoorBoard"] = new ToolIcon("M2.5,3.5 H17.5 V16.5 H2.5 Z", soft: "M2.5,13.5 H17.5 M5.5,13.5 V6.5 H8.5 V13.5 M11.5,13.5 V6.5 H14.5 V13.5"),

            // Dự án, trục, cos
            ["TemplateSave"] = new ToolIcon("M4.5,3.5 H13.2 L16.5,6.8 V15.5 A1,1 0 0 1 15.5,16.5 H4.5 A1,1 0 0 1 3.5,15.5 V4.5 A1,1 0 0 1 4.5,3.5 Z", soft: "M7.5,3.5 V7.5 H12.5 V3.5 M6.5,16.5 V11.5 H13.5 V16.5"),
            ["TemplateImport"] = new ToolIcon("M10.5,2.5 V12 M7.2,8.9 L10.5,12.2 L13.8,8.9", soft: "M3.5,11.5 V16.5 H17.5 V11.5"),
            ["TemplateReset"] = new ToolIcon("M4.5,10 A5.7,5.7 0 1 0 6.4,5.8 M4.5,2.8 V6.5 H8.2"),
            ["Grid"] = new ToolIcon("M9.3,3.8 A1.8,1.8 0 1 1 5.7,3.8 A1.8,1.8 0 1 1 9.3,3.8 Z M16.3,3.8 A1.8,1.8 0 1 1 12.7,3.8 A1.8,1.8 0 1 1 16.3,3.8 Z M5.6,8.5 A1.8,1.8 0 1 1 2,8.5 A1.8,1.8 0 1 1 5.6,8.5 Z M5.6,14.5 A1.8,1.8 0 1 1 2,14.5 A1.8,1.8 0 1 1 5.6,14.5 Z", soft: "M7.5,5.6 V18 M14.5,5.6 V18 M5.6,8.5 H18 M5.6,14.5 H18"),
            ["GridOne"] = new ToolIcon("M13.3,5 A2.8,2.8 0 1 1 7.7,5 A2.8,2.8 0 1 1 13.3,5 Z", soft: "M10.5,7.8 V11 M10.5,12.8 V13.4 M10.5,15.2 V18.4"),
            ["GridLines"] = new ToolIcon("M7.5,5.5 V14.5 M12.5,5.5 V14.5 M5.5,7.5 H14.5 M5.5,12.5 H14.5", soft: FromLines),
            ["LevelSet"] = new ToolIcon("M13.2,3.5 H18.4 L15.8,6.9 Z", soft: "M2.5,7.5 H17.5 M2.5,11.5 H17.5 M2.5,15.5 H17.5"),
            ["LevelOne"] = new ToolIcon("M4.6,7.5 H11.4 L8,12 Z M11.4,7.5 H16.5", soft: "M2.5,12.5 H17.5"),
            ["LevelLines"] = new ToolIcon("M5.5,9.5 H14.5 M5.5,13.5 H14.5 M10.8,5.8 H14.6 L12.7,8.4 Z", soft: FromLines),

            // Hồ sơ, đối tác
            ["Sheet"] = new ToolIcon("M2.5,3.5 H17.5 V16.5 H2.5 Z", soft: "M11.5,3.5 V16.5 M11.5,11.5 H17.5 M11.5,14 H17.5 M4.5,6.5 H9 V11.5 H4.5 Z"),
            ["SheetList"] = new ToolIcon("M2.5,3.5 H17.5 V16.5 H2.5 Z", soft: "M2.5,7.5 H17.5 M2.5,12 H17.5 M7.5,3.5 V16.5"),
            ["Renumber"] = new ToolIcon("M7.8,2.8 L6.2,17.2 M13.8,2.8 L12.2,17.2 M3,7.5 H17.5 M2.5,12.5 H17"),
            ["PartnerScan"] = new ToolIcon("M1.5,10.5 H12 M8.8,7.2 L12.1,10.5 L8.8,13.8", soft: "M6.5,5 V2.5 H14 L17.5,6 V17.5 H6.5 V16 M14,2.5 V6 H17.5"),
            ["PartnerSelf"] = new ToolIcon("M6.5,6.5 H13.5 V13.5 H6.5 Z", soft: FromLines),
            ["PartnerChanges"] = new ToolIcon("M2.8,6 L4.6,7.8 L7.8,4.2 M3.2,12.2 L7.4,16.4 M7.4,12.2 L3.2,16.4", soft: "M10.5,6.5 H17.5 M10.5,14.5 H17.5"),
            ["PartnerAdopt"] = new ToolIcon("M6.2,10.4 L9,13.2 L14.2,7.2", dash: "M2.5,2.5 H17.5 V17.5 H2.5 Z"),
        };

        /// <summary>Mã của mọi icon.</summary>
        public static IEnumerable<string> Keys => Table.Keys;

        public static bool Has(string? key) => key != null && Table.ContainsKey(key);

        /// <summary>Icon theo mã; mã lạ → null.</summary>
        public static ToolIcon? Find(string? key) => key != null && Table.TryGetValue(key, out ToolIcon? icon) ? icon : null;
    }
}
