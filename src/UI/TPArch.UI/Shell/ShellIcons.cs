using System.Collections.Generic;
using System.Windows.Media;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Bộ icon TP-Arch (ADR-0007): nét 1,5 px trên lưới 20 × 20, vẽ bằng Path (Stroke = màu chữ / màu nhấn, tự đổi theo theme).
    /// Mã icon = mã tab (<c>PaletteTabIds</c>) + vài icon của đầu khung.
    /// </summary>
    public static class ShellIcons
    {
        private static readonly Dictionary<string, string> Data = new Dictionary<string, string>
        {
            ["project"] = "M3,9.5 L10,4 L17,9.5 V16 A1,1 0 0 1 16,17 H4 A1,1 0 0 1 3,16 Z M8,17 V13 H12 V17",
            ["levels"] = "M7.6,3.6 A1.6,1.6 0 1 1 4.4,3.6 A1.6,1.6 0 1 1 7.6,3.6 Z M15.6,3.6 A1.6,1.6 0 1 1 12.4,3.6 A1.6,1.6 0 1 1 15.6,3.6 Z M6,5.2 V17 M14,5.2 V17 M3,9 H17 M3,14 H17",
            ["draw"] = "M4,16 L4.6,12.6 L13.2,4 A1.4,1.4 0 0 1 15.2,4 L16,4.8 A1.4,1.4 0 0 1 16,6.8 L7.4,15.4 Z M12,5.2 L14.8,8 M3,17.5 H17",
            ["walls"] = "M3,5 H17 V15 H3 Z M3,10 H17 M10,5 V10 M6.5,10 V15 M13.5,10 V15",
            ["doors"] = "M3,16 H7 M13,16 H17 M7,16 V6 M7,6 A10,10 0 0 1 17,16",
            ["components"] = "M3,4 H17 V7 H3 Z M5.5,7 V17 M8,7 V17 M12,7 V17 M14.5,7 V17",
            ["interior"] = "M5,10 V8 A2,2 0 0 1 7,6 H13 A2,2 0 0 1 15,8 V10 M3,11 A1.5,1.5 0 0 1 6,11 V12 H14 V11 A1.5,1.5 0 0 1 17,11 V14 H3 Z M5,14 V16 M15,14 V16",
            ["views"] = "M7,3 H16 A1,1 0 0 1 17,4 V11 A1,1 0 0 1 16,12 H7 A1,1 0 0 1 6,11 V4 A1,1 0 0 1 7,3 Z M3,6 V15 A1,1 0 0 0 4,16 H13 M8.5,9.5 L10.5,7.5 L12,9 L14,6.5",
            ["deploy"] = "M3,3 H11 V11 H3 Z M8.5,7 A1.5,1.5 0 1 1 5.5,7 A1.5,1.5 0 1 1 8.5,7 Z M13,3 H17 V11 H13 Z M3,13 H11 V17 H3 Z M13,13 H17 V17 H13 Z",
            ["annotate"] = "M10.5,3 H16 A1,1 0 0 1 17,4 V9.5 L10,16.5 L3.5,10 Z M14.5,6.5 A1,1 0 1 1 12.5,6.5 A1,1 0 1 1 14.5,6.5 Z",
            ["schedules"] = "M4,4 H16 A1,1 0 0 1 17,5 V15 A1,1 0 0 1 16,16 H4 A1,1 0 0 1 3,15 V5 A1,1 0 0 1 4,4 Z M3,8 H17 M3,12 H17 M8,4 V16",
            ["publish"] = "M6,8 V3 H14 V8 M4,8 H16 A1,1 0 0 1 17,9 V13 A1,1 0 0 1 16,14 H4 A1,1 0 0 1 3,13 V9 A1,1 0 0 1 4,8 Z M6,12 H14 V17 H6 Z",
            ["partner"] = "M3,7 H15 M12,4 L15,7 L12,10 M17,13 H5 M8,10 L5,13 L8,16",
            // Tiêu chuẩn = chồng layer (người dùng 15/12 lượt 5: "icon khác dễ nhận biết đúng chức năng" — icon cũ giống mặt trời)
            ["standards"] = "M10,3 L17,6.5 L10,10 L3,6.5 Z M3,10 L10,13.5 L17,10 M3,13.5 L10,17 L17,13.5",
            // Ô đáy thanh dọc (phiên bản, module, nhật ký) = bánh răng (người dùng 15/12 lượt 5)
            ["help"] = "M8.48,4.51 L8.71,2.51 L11.29,2.51 L11.52,4.51 L12.81,5.04 L14.39,3.79 L16.21,5.61 L14.96,7.19 L15.49,8.48 L17.49,8.71 L17.49,11.29 L15.49,11.52 L14.96,12.81 L16.21,14.39 L14.39,16.21 L12.81,14.96 L11.52,15.49 L11.29,17.49 L8.71,17.49 L8.48,15.49 L7.19,14.96 L5.61,16.21 L3.79,14.39 L5.04,12.81 L4.51,11.52 L2.51,11.29 L2.51,8.71 L4.51,8.48 L5.04,7.19 L3.79,5.61 L5.61,3.79 L7.19,5.04 Z M12.4,10 A2.4,2.4 0 1 1 7.6,10 A2.4,2.4 0 1 1 12.4,10 Z",
            ["default"] = "M4,4 H16 V16 H4 Z M4,9 H16",
            ["refresh"] = "M16,10 A6,6 0 1 1 14.2,5.7 M16,3.5 V6.5 H13",
            ["moon"] = "M15.5,12.5 A6.5,6.5 0 0 1 7.5,4.5 A6.5,6.5 0 1 0 15.5,12.5 Z",
            ["theme-alt"] = "M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 Z M10,3 V17 M10,6.5 H15.6 M10,10 H17 M10,13.5 H15.6",
            ["sun"] = "M13,10 A3,3 0 1 1 7,10 A3,3 0 1 1 13,10 Z M10,2.5 V4 M10,16 V17.5 M2.5,10 H4 M16,10 H17.5 M4.7,4.7 L5.7,5.7 M14.3,14.3 L15.3,15.3 M4.7,15.3 L5.7,14.3 M14.3,5.7 L15.3,4.7",
            ["rail"] = "M4.5,4 H15.5 A1.5,1.5 0 0 1 17,5.5 V14.5 A1.5,1.5 0 0 1 15.5,16 H4.5 A1.5,1.5 0 0 1 3,14.5 V5.5 A1.5,1.5 0 0 1 4.5,4 Z M8,4 V16",
            ["rail-close"] = "M4.5,4 H15.5 A1.5,1.5 0 0 1 17,5.5 V14.5 A1.5,1.5 0 0 1 15.5,16 H4.5 A1.5,1.5 0 0 1 3,14.5 V5.5 A1.5,1.5 0 0 1 4.5,4 Z M8,4 V16 M13,8.5 L11.5,10 L13,11.5",
        };

        private static readonly Dictionary<string, Geometry> Cache = new Dictionary<string, Geometry>();

        /// <summary>Geometry của icon (đã freeze); mã lạ → icon chung.</summary>
        public static Geometry Get(string? id)
        {
            string key = id != null && Data.ContainsKey(id) ? id : "default";
            if (!Cache.TryGetValue(key, out Geometry? geometry))
            {
                geometry = Geometry.Parse(Data[key]);
                geometry.Freeze();
                Cache[key] = geometry;
            }

            return geometry;
        }
    }
}
