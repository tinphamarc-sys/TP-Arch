using System.Collections.Generic;
using System.Windows.Media;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Icon của thanh tab và đầu khung (ADR-0007, nét lại theo kiểu F 28/12 — ADR-0037): lưới 20 × 20, vẽ bằng Path (Stroke = màu chữ / màu nhấn, tự đổi theo theme), nét ngang và dọc
    /// nằm giữa điểm ảnh. Mã icon = mã tab (<c>PaletteTabIds</c>) + vài icon của đầu khung. Icon của nút công cụ: Core <c>ToolIcons</c>.
    /// </summary>
    public static class ShellIcons
    {
        private static readonly Dictionary<string, string> Data = new Dictionary<string, string>
        {
            ["project"] = "M3.5,9 L10,3.6 L16.5,9 V15.5 A1,1 0 0 1 15.5,16.5 H4.5 A1,1 0 0 1 3.5,15.5 Z M8.5,16.5 V12.5 H11.5 V16.5",
            ["levels"] = "M8.2,3.6 A1.7,1.7 0 1 1 4.8,3.6 A1.7,1.7 0 1 1 8.2,3.6 Z M15.2,3.6 A1.7,1.7 0 1 1 11.8,3.6 A1.7,1.7 0 1 1 15.2,3.6 Z M6.5,5.3 V17.5 M13.5,5.3 V17.5 M3,9.5 H17 M3,14.5 H17",
            // Vẽ = bút chì trên nét
            ["draw"] = "M4,16 L4.6,12.6 L13.2,4 A1.4,1.4 0 0 1 15.2,4 L16,4.8 A1.4,1.4 0 0 1 16,6.8 L7.4,15.4 Z M12,5.2 L14.8,8 M3,17.5 H17",
            ["deploy"] = "M2.5,2.5 H11.5 V11.5 H2.5 Z M13.5,2.5 H17.5 V11.5 H13.5 Z M2.5,13.5 H11.5 V17.5 H2.5 Z M13.5,13.5 H17.5 V17.5 H13.5 Z",
            // Ghi chú = dim + chữ chú thích có mũi tên
            ["notes"] = "M2.5,14.5 H17.5 M4.5,12.5 V16.5 M15.5,12.5 V16.5 M6.4,8.8 L10,3.5 H17.5 M7,9.2 A1,1 0 1 1 5,9.2 A1,1 0 1 1 7,9.2 Z",
            ["schedules"] = "M3.5,3.5 H16.5 A1,1 0 0 1 17.5,4.5 V15.5 A1,1 0 0 1 16.5,16.5 H3.5 A1,1 0 0 1 2.5,15.5 V4.5 A1,1 0 0 1 3.5,3.5 Z M2.5,7.5 H17.5 M2.5,12 H17.5 M7.5,3.5 V16.5",
            // Hồ sơ = chồng tờ có khung tên (24/12, trước là máy in của tab Xuất bản)
            ["publish"] = "M2.5,6.5 H14.5 V16.5 H2.5 Z M5.5,6.5 V3.5 H17.5 V13.5 H14.5 M10.5,6.5 V16.5",
            ["partner"] = "M3,6.5 H15 M12,3.5 L15,6.5 L12,9.5 M17,13.5 H5 M8,10.5 L5,13.5 L8,16.5",
            // Tiêu chuẩn = chồng layer (người dùng 15/12 lượt 5: "icon khác dễ nhận biết đúng chức năng" — icon cũ giống mặt trời)
            ["standards"] = "M10,3 L17,6.5 L10,10 L3,6.5 Z M3,10 L10,13.5 L17,10 M3,13.5 L10,17 L17,13.5",
            // Ô đáy thanh dọc (phiên bản, module, nhật ký) = bánh răng (người dùng 15/12 lượt 5)
            ["help"] = "M8.48,4.51 L8.71,2.51 L11.29,2.51 L11.52,4.51 L12.81,5.04 L14.39,3.79 L16.21,5.61 L14.96,7.19 L15.49,8.48 L17.49,8.71 L17.49,11.29 L15.49,11.52 L14.96,12.81 L16.21,14.39 L14.39,16.21 L12.81,14.96 L11.52,15.49 L11.29,17.49 L8.71,17.49 L8.48,15.49 L7.19,14.96 L5.61,16.21 L3.79,14.39 L5.04,12.81 L4.51,11.52 L2.51,11.29 L2.51,8.71 L4.51,8.48 L5.04,7.19 L3.79,5.61 L5.61,3.79 L7.19,5.04 Z M12.4,10 A2.4,2.4 0 1 1 7.6,10 A2.4,2.4 0 1 1 12.4,10 Z",
            // Đầu khung: thanh bên trái, bấm = hiện / ẩn tên tab
            ["rail"] = "M4.5,3.5 H15.5 A1,1 0 0 1 16.5,4.5 V15.5 A1,1 0 0 1 15.5,16.5 H4.5 A1,1 0 0 1 3.5,15.5 V4.5 A1,1 0 0 1 4.5,3.5 Z M8.5,3.5 V16.5",
            ["default"] = "M4,4 H16 V16 H4 Z M4,9 H16",
            ["refresh"] = "M16,10 A6,6 0 1 1 14.2,5.7 M16,3.5 V6.5 H13",
            ["moon"] = "M15.5,12.5 A6.5,6.5 0 0 1 7.5,4.5 A6.5,6.5 0 1 0 15.5,12.5 Z",
            ["theme-alt"] = "M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 Z M10,3 V17 M10,6.5 H15.6 M10,10 H17 M10,13.5 H15.6",
            ["sun"] = "M13,10 A3,3 0 1 1 7,10 A3,3 0 1 1 13,10 Z M10,2.5 V4 M10,16 V17.5 M2.5,10 H4 M16,10 H17.5 M4.7,4.7 L5.7,5.7 M14.3,14.3 L15.3,15.3 M4.7,15.3 L5.7,14.3 M14.3,5.7 L15.3,4.7",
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
