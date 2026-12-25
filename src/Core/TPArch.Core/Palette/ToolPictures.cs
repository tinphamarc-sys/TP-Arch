using System;
using System.Collections.Generic;

namespace TPArch.Core.Palette
{
    /// <summary>Chữ nhỏ trong hình minh hoạ (số phòng, mã cửa, cos…): <see cref="X"/> = giữa chữ, <see cref="Y"/> = chân chữ.</summary>
    public sealed class ToolPictureText
    {
        public ToolPictureText(double x, double y, double size, string text, bool isMain)
        {
            X = x;
            Y = y;
            Size = size;
            Text = text ?? string.Empty;
            IsMain = isMain;
        }

        public double X { get; }

        public double Y { get; }

        public double Size { get; }

        public string Text { get; }

        /// <summary>Đúng = màu của phần công cụ vẽ ra; sai = màu mờ của phần đã có.</summary>
        public bool IsMain { get; }
    }

    /// <summary>
    /// Hình minh hoạ của một nút công cụ (giao diện kiểu E, ADR-0035, spec docs/specs/ui/picture-tabs.md): khung 64 × 40, nét viết bằng cú pháp Path chung của WPF và SVG.
    /// Quy ước đọc hình: phần ĐÃ CÓ vẽ mờ (<see cref="Back"/>, <see cref="Dash"/> nét đứt), phần công cụ VẼ RA vẽ sáng (<see cref="Main"/>, nền nhạt <see cref="Fill"/>);
    /// rê chuột / lệnh đang chạy → phần sáng chuyển cam. Tọa độ nét ngang / dọc để ở ,5 cho nét sắc.
    /// </summary>
    public sealed class ToolPicture
    {
        public ToolPicture(string main, string? fill, string? back, string? dash, string? hatch, IReadOnlyList<ToolPictureText> texts)
        {
            Main = main ?? throw new ArgumentNullException(nameof(main));
            Fill = fill;
            Back = back;
            Dash = dash;
            Hatch = hatch;
            Texts = texts ?? throw new ArgumentNullException(nameof(texts));
        }

        /// <summary>Nét phần công cụ vẽ ra.</summary>
        public string Main { get; }

        /// <summary>Nền nhạt của phần công cụ vẽ ra.</summary>
        public string? Fill { get; }

        /// <summary>Nét phần đã có sẵn (mờ).</summary>
        public string? Back { get; }

        /// <summary>Nét đứt mờ (trục, vùng quét).</summary>
        public string? Dash { get; }

        /// <summary>Nét mảnh (gạch chéo vật liệu, chi tiết nhỏ).</summary>
        public string? Hatch { get; }

        public IReadOnlyList<ToolPictureText> Texts { get; }

        /// <summary>Mọi nét của hình (để kiểm tra).</summary>
        public IEnumerable<string> Paths
        {
            get
            {
                foreach (string? path in new[] { Main, Fill, Back, Dash, Hatch })
                {
                    if (!string.IsNullOrEmpty(path))
                    {
                        yield return path!;
                    }
                }
            }
        }
    }

    /// <summary>Bảng hình minh hoạ của mọi nút công cụ — nút khai mã hình ở <see cref="CommandButton.Picture"/>, giao diện vẽ bằng <c>TPArch.UI.Controls.ToolPictureView</c>.</summary>
    public static class ToolPictures
    {
        public const double Width = 64;
        public const double Height = 40;

        /// <summary>Nền phủ đúng hình của nét chính.</summary>
        private const string Same = "=";

        private static readonly Dictionary<string, ToolPicture> Table = new Dictionary<string, ToolPicture>(StringComparer.Ordinal)
        {
            // Kiến trúc
            ["Wall"] = Make(main: "M8.5,33.5 V8.5 H55.5 V16.5 H16.5 V33.5 Z", fill: Same,
                hatch: "M8.5,30 L16.5,22 M8.5,24 L16.5,16 M8.5,18 L18,8.5 M16.5,16 L24,8.5 M22,16.5 L30,8.5 M28,16.5 L36,8.5 M34,16.5 L42,8.5 M40,16.5 L48,8.5 M46,16.5 L54,8.5"),
            ["WallLines"] = Make(main: "M36.5,13.5 H60.5 V26.5 H36.5 Z M27.5,20 H32.5 M30.5,17.5 L33,20 L30.5,22.5", fill: "M36.5,13.5 H60.5 V26.5 H36.5 Z",
                back: "M3.5,13.5 H25 M3.5,26.5 H25", hatch: "M36.5,22 L45,13.5 M38,26.5 L51,13.5 M44,26.5 L57,13.5 M50,26.5 L60.5,16 M56,26.5 L60.5,22"),
            ["Niche"] = Make(main: "M19.5,10.5 V21.5 H44.5 V10.5", fill: "M19.5,10.5 V21.5 H44.5 V10.5 Z", back: "M3.5,29.5 H60.5 M3.5,10.5 H19.5 M44.5,10.5 H60.5"),
            ["SeenLines"] = Make(main: "M28,14.5 H36 M28,20 H36 M28,25.5 H36", back: "M4,8.5 H22 V31.5 H4 M42,8.5 H60 V31.5 H42"),
            ["Door"] = Make(main: "M18.5,27.5 V3.5 H21 V27.5 Z M21,3.5 A24,24 0 0 1 43.5,27.5", fill: "M18.5,27.5 V3.5 H21 A24,24 0 0 1 43.5,27.5 Z",
                back: "M3.5,27.5 H18.5 V34.5 H3.5 M60.5,27.5 H43.5 V34.5 H60.5"),
            ["DoorBlock"] = Make(main: "M40.5,28.5 V9.5 A19,19 0 0 1 59.5,28.5 M36,28.5 H40.5 V32.5 H36 M28,20 H33 M31,17.5 L33.5,20 L31,22.5",
                fill: "M40.5,28.5 V9.5 A19,19 0 0 1 59.5,28.5 Z", back: "M7.5,26.5 V13.5 A13,13 0 0 1 20.5,26.5", dash: "M3.5,8.5 H25.5 V31.5 H3.5 Z"),
            ["DoorCode"] = Make(main: "M9.5,5.5 H25.5 V34.5 H9.5 Z M12.5,8.5 H22.5 V34.5", fill: "M12.5,8.5 H22.5 V34.5 H12.5 Z",
                back: "M33.5,9.5 H58.5 M33.5,20 H58.5 M33.5,30.5 H58.5", texts: new[] { Ink(46, 17.5, 7, "D1"), Dim(46, 28, 7, "D2") }),
            ["DoorLib"] = Make(main: "M5.5,5.5 H19.5 V34.5 H5.5 Z M25.5,5.5 H39.5 V34.5 H25.5 Z M45.5,5.5 H59.5 V34.5 H45.5 Z", fill: "M28.5,8.5 H36.5 V31.5 H28.5 Z",
                back: "M8.5,9.5 H16.5 V19.5 H8.5 Z M8.5,23.5 H16.5 V31 H8.5 Z M28.5,8.5 H36.5 V31.5 H28.5 Z M28.5,20 L36.5,12 M28.5,28 L36.5,20 M52.5,5.5 V34.5 M50.5,19 V22 M54.5,19 V22"),
            ["Column"] = Make(main: "M24.5,12.5 H39.5 V27.5 H24.5 Z", fill: Same, dash: "M32,2 V38 M8,20 H56",
                hatch: "M24.5,19 L31,12.5 M24.5,25 L37,12.5 M28,27.5 L39.5,16 M34,27.5 L39.5,22"),
            ["ColumnLines"] = Make(main: "M42.5,12.5 H57.5 V27.5 H42.5 Z M27,20 H33.5 M31,17.5 L33.5,20 L31,22.5", fill: "M42.5,12.5 H57.5 V27.5 H42.5 Z",
                back: "M6.5,13.5 H19.5 V26.5 H6.5 Z", hatch: "M42.5,19 L49,12.5 M42.5,25 L55,12.5 M46,27.5 L57.5,16 M52,27.5 L57.5,22"),
            ["Beam"] = Make(main: "M15.5,16.5 H48.5 M15.5,23.5 H48.5", fill: "M15.5,16.5 H48.5 V23.5 H15.5 Z",
                back: "M4.5,13.5 H15.5 V26.5 H4.5 Z M48.5,13.5 H59.5 V26.5 H48.5 Z", dash: "M10,20 H54"),
            ["Slab"] = Make(main: "M32,6.5 L58.5,18.5 L32,30.5 L5.5,18.5 Z M5.5,18.5 V23 L32,35 L58.5,23 V18.5 M32,30.5 V35",
                fill: "M5.5,18.5 L32,30.5 L58.5,18.5 V23 L32,35 L5.5,23 Z"),

            // Cùng nút, vẽ trên mặt cắt (…S) / mặt đứng (…E) — spec docs/specs/ui/draw-any-view.md, chọn bằng DrawViews.Picture
            ["WallS"] = Make(main: "M26.5,8.5 H37.5 V35.5 H26.5 Z", fill: Same, back: "M4,35.5 H60 M4,4.5 H60 M4,8.5 H60 M24,8.5 V35.5 M40,8.5 V35.5",
                hatch: "M26.5,16 L34,8.5 M26.5,22 L37.5,11 M26.5,28 L37.5,17 M26.5,34 L37.5,23 M31,35.5 L37.5,29"),
            ["ColumnS"] = Make(main: "M25.5,5.5 H38.5 V35.5 H25.5 Z", fill: Same, back: "M4,35.5 H60 M4,5.5 H60 M4,12.5 H25.5 M38.5,12.5 H60",
                hatch: "M29,10 V10.1 M34.5,13 V13.1 M30.5,17 V17.1 M35,20.5 V20.6 M28.5,23.5 V23.6 M33.5,27 V27.1 M29.5,31 V31.1 M35.5,32.5 V32.6"),
            ["BeamS"] = Make(main: "M25.5,14.5 V31.5 H38.5 V14.5", fill: "M25.5,8.5 H38.5 V31.5 H25.5 Z", back: "M4,8.5 H60 M4,14.5 H25.5 M38.5,14.5 H60",
                hatch: "M29,12 V12.1 M34.5,15.5 V15.6 M30,19.5 V19.6 M35,22.5 V22.6 M29,26 V26.1 M33.5,28.8 V28.9"),
            ["SlabS"] = Make(main: "M4.5,15.5 H59.5 V22.5 H4.5 Z", fill: Same, back: "M10.5,3 V15.5 M16.5,3 V15.5 M10.5,22.5 V37 M16.5,22.5 V37 M20,12.5 H59.5",
                hatch: "M9,18 V18.1 M16,20.5 V20.6 M23,17.8 V17.9 M30,20.3 V20.4 M37,17.8 V17.9 M44,20.5 V20.6 M51,18 V18.1 M56,20.3 V20.4"),
            ["DoorS"] = Make(main: "M26.5,15.5 H37.5 V27.5 H26.5 Z M30.5,15.5 H33.5 V27.5 H30.5 Z", fill: "M30.5,15.5 H33.5 V27.5 H30.5 Z",
                back: "M4,35.5 H60 M4,4.5 H60 M4,8.5 H60 M26.5,8.5 V15.5 M37.5,8.5 V15.5 M26.5,27.5 V35.5 M37.5,27.5 V35.5",
                hatch: "M26.5,13 L31,8.5 M30,15.5 L37,8.5 M36,15.5 L37.5,14 M26.5,32 L31,27.5 M29,35.5 L37,27.5 M35,35.5 L37.5,33"),
            ["NicheS"] = Make(main: "M38.5,13.5 H31.5 V25.5 H38.5", fill: "M31.5,13.5 H38.5 V25.5 H31.5 Z",
                back: "M4,35.5 H60 M4,4.5 H60 M4,8.5 H60 M24.5,8.5 V35.5 M38.5,8.5 V13.5 M38.5,25.5 V35.5",
                hatch: "M24.5,16 L32,8.5 M24.5,22 L31.5,15 M33,13.5 L38,8.5 M24.5,28 L31.5,21 M24.5,34 L33,25.5 M29,35.5 L38.5,26 M35,35.5 L38.5,32"),
            ["WallE"] = Make(main: "M8.5,6.5 H55.5 V34.5 H8.5 Z", fill: Same, back: "M3,34.5 H61",
                hatch: "M8.5,13.5 H55.5 M8.5,20.5 H55.5 M8.5,27.5 H55.5 M20,6.5 V13.5 M36,6.5 V13.5 M28,13.5 V20.5 M44,13.5 V20.5 M20,20.5 V27.5 M36,20.5 V27.5 M28,27.5 V34.5 M44,27.5 V34.5"),
            ["DoorE"] = Make(main: "M11.5,8.5 H26.5 V34.5 H11.5 Z M23.5,20.5 V23.5 M36.5,11.5 H54.5 V24.5 H36.5 Z M45.5,11.5 V24.5",
                fill: "M11.5,8.5 H26.5 V34.5 H11.5 Z M36.5,11.5 H54.5 V24.5 H36.5 Z", back: "M3,34.5 H61"),
            ["NicheE"] = Make(main: "M20.5,12.5 H43.5 V25.5 H20.5 Z", fill: Same, back: "M3,34.5 H61 M8.5,34.5 V5.5 H55.5 V34.5",
                hatch: "M20.5,18 L26,12.5 M20.5,24 L32,12.5 M25,25.5 L38,12.5 M31,25.5 L43.5,13 M37,25.5 L43.5,19"),
            ["ColumnE"] = Make(main: "M27.5,9.5 H36.5 V31.5 H27.5 Z M25.5,6.5 H38.5 V9.5 H25.5 Z M25.5,31.5 H38.5 V34.5 H25.5 Z", fill: "M27.5,9.5 H36.5 V31.5 H27.5 Z",
                back: "M3,34.5 H61 M4,6.5 H60"),
            ["BeamE"] = Make(main: "M8.5,9.5 H55.5 V18.5 H8.5 Z", fill: Same,
                back: "M3,35.5 H61 M8.5,18.5 V35.5 M16.5,18.5 V35.5 M47.5,18.5 V35.5 M55.5,18.5 V35.5"),
            ["SlabE"] = Make(main: "M4.5,16.5 H59.5 V22.5 H4.5 Z", fill: Same, back: "M10.5,3 V16.5 M53.5,3 V16.5 M10.5,22.5 V37 M53.5,22.5 V37"),

            ["MoldingS"] = Make(main: "M9.5,17.5 H11.5 C11.5,13 17,13.5 18,9.5 C18.5,7.5 21.5,8 21.5,5.5 M54.5,17.5 H52.5 C52.5,13 47,13.5 46,9.5 C45.5,7.5 42.5,8 42.5,5.5 M11.5,17.5 H52.5 M18,9.5 H46",
                fill: "M9.5,17.5 H11.5 C11.5,13 17,13.5 18,9.5 C18.5,7.5 21.5,8 21.5,5.5 H9.5 Z M54.5,17.5 H52.5 C52.5,13 47,13.5 46,9.5 C45.5,7.5 42.5,8 42.5,5.5 H54.5 Z",
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60"),
            ["MoldingE"] = Make(main: "M8.5,5.5 H55.5 V14.5 H8.5 Z M8.5,8.5 H55.5 M8.5,11.5 H55.5", fill: "M8.5,5.5 H55.5 V14.5 H8.5 Z",
                back: "M3,34.5 H61 M8.5,14.5 V34.5 M55.5,14.5 V34.5 M24.5,34.5 V20.5 H38.5 V34.5"),
            ["SkirtingS"] = Make(main: "M9.5,24.5 H12 C12,27 14.5,27 14.5,29.5 V35.5 M54.5,24.5 H52 C52,27 49.5,27 49.5,29.5 V35.5 M12,24.5 H52",
                fill: "M9.5,24.5 H12 C12,27 14.5,27 14.5,29.5 V35.5 H9.5 Z M54.5,24.5 H52 C52,27 49.5,27 49.5,29.5 V35.5 H54.5 Z",
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60"),
            ["SkirtingE"] = Make(main: "M8.5,27.5 H24.5 V34.5 H8.5 Z M38.5,27.5 H55.5 V34.5 H38.5 Z", fill: Same,
                back: "M3,34.5 H61 M8.5,27.5 V5.5 H55.5 V27.5 M24.5,27.5 V12.5 H38.5 V27.5"),
            ["FurnitureS"] = Make(main: "M9.5,18.5 H12.5 V35.5 H9.5 Z M12.5,25.5 H40 A2.5,2.5 0 0 1 42.5,28 V32.5 H12.5 M40.5,32.5 V35.5 M14.5,25.5 C14.5,22 22.5,22 22.5,25.5",
                fill: "M12.5,25.5 H40 A2.5,2.5 0 0 1 42.5,28 V32.5 H12.5 Z", back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60"),
            ["FurnitureE"] = Make(main: "M20.5,27.5 V18.5 H43.5 V27.5 M18.5,27.5 H45.5 V33 H18.5 Z M23.5,27.5 V24 H30.5 V27.5 M33.5,27.5 V24 H40.5 V27.5 M11.5,28.5 H16.5 V34.5 H11.5 Z M47.5,28.5 H52.5 V34.5 H47.5 Z",
                fill: "M18.5,27.5 H45.5 V33 H18.5 Z", back: "M3,34.5 H61 M8.5,34.5 V5.5 H55.5 V34.5"),
            ["CeilingStepS"] = Make(main: "M9.5,17.5 H20.5 V12.5 H43.5 V17.5 H54.5 V20.5 H40.5 V15.5 H23.5 V20.5 H9.5 Z", fill: Same,
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60", hatch: "M9.5,14.5 L18.5,5.5 M13.5,17.5 L25.5,5.5 M25.5,12.5 L32.5,5.5 M32.5,12.5 L39.5,5.5 M39.5,12.5 L46.5,5.5 M43.5,15.5 L53.5,5.5 M48.5,17.5 L54.5,11.5"),
            ["CeilingStepE"] = Make(main: "M9.5,17.5 H20.5 V12.5 H43.5 V17.5 H54.5 V20.5 H40.5 V15.5 H23.5 V20.5 H9.5 Z", fill: Same,
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60 M15.5,35.5 V24.5 H25.5 V35.5 M33.5,25.5 H48.5 V31.5 H33.5 Z M41,25.5 V31.5"),
            ["CurtainS"] = Make(main: "M9.5,11.5 H22.5 V17.5 H54.5 V20.5 H19.5 V14.5 H9.5 Z", fill: Same,
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60 M14.5,14.5 C12,18 17,21 14.5,25 C12,29 17,32 14.5,35.5", hatch: "M9.5,11.5 L15.5,5.5 M16.5,11.5 L22.5,5.5 M22.5,12.5 L29.5,5.5 M24.5,17.5 L36.5,5.5 M31.5,17.5 L43.5,5.5 M38.5,17.5 L50.5,5.5 M45.5,17.5 L54.5,8.5 M52.5,17.5 L54.5,15.5"),
            ["CurtainE"] = Make(main: "M9.5,11.5 H22.5 V17.5 H54.5 V20.5 H19.5 V14.5 H9.5 Z", fill: Same,
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60 M14.5,14.5 C12,18 17,21 14.5,25 C12,29 17,32 14.5,35.5 M26.5,24.5 H47.5 V31.5 H26.5 Z M37,24.5 V31.5"),
            ["LedS"] = Make(main: "M9.5,17.5 H22.5 V10.5 H41.5 V17.5 H54.5 V20.5 H35.5 V17.5 H38.5 V13.5 H25.5 V17.5 H28.5 V20.5 H9.5 Z M29.5,23.5 L26.5,29.5 M32,23.5 V30.5 M34.5,23.5 L37.5,29.5",
                fill: "M9.5,17.5 H22.5 V10.5 H41.5 V17.5 H54.5 V20.5 H35.5 V17.5 H38.5 V13.5 H25.5 V17.5 H28.5 V20.5 H9.5 Z",
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60", hatch: "M9.5,14.5 L18.5,5.5 M13.5,17.5 L25.5,5.5 M20.5,17.5 L22.5,15.5 M27.5,10.5 L32.5,5.5 M34.5,10.5 L39.5,5.5 M41.5,10.5 L46.5,5.5 M41.5,17.5 L53.5,5.5 M48.5,17.5 L54.5,11.5"),
            ["LedE"] = Make(main: "M9.5,17.5 H22.5 V10.5 H41.5 V17.5 H54.5 V20.5 H35.5 V17.5 H38.5 V13.5 H25.5 V17.5 H28.5 V20.5 H9.5 Z M29.5,23.5 L26.5,29.5 M32,23.5 V30.5 M34.5,23.5 L37.5,29.5",
                fill: "M9.5,17.5 H22.5 V10.5 H41.5 V17.5 H54.5 V20.5 H35.5 V17.5 H38.5 V13.5 H25.5 V17.5 H28.5 V20.5 H9.5 Z",
                back: "M4,5.5 H60 M9.5,5.5 V35.5 M54.5,5.5 V35.5 M4,35.5 H60 M12.5,35.5 V24.5 H21.5 V35.5 M42.5,35.5 V24.5 H51.5 V35.5"),

            // Nội thất
            ["Room"] = Make(main: "M22.5,13.5 H41.5 V24.5 H22.5 Z", fill: Same,
                back: "M9.5,3.5 H54.5 V36.5 H40.5 M30.5,36.5 H9.5 V3.5 M12.5,6.5 H51.5 V33.5 H40.5 V36.5 M30.5,36.5 V33.5 H12.5 V6.5",
                texts: new[] { Ink(32, 21.8, 7.5, "P1"), Dim(32, 30.6, 5.5, "12 m²") }),
            ["Furniture"] = Make(main: "M16.5,6.5 H47.5 V35.5 H16.5 Z M16.5,19.5 H47.5 M16.5,19.5 L25,24 M20.5,9.5 H30 V15.5 H20.5 Z M34,9.5 H43.5 V15.5 H34 Z",
                fill: "M16.5,19.5 H47.5 V35.5 H16.5 Z", back: "M4.5,4 H59.5"),
            ["Skirting"] = Make(main: "M18.5,34.5 V17.5 H22 C22,21 25.5,21 25.5,24.5 V34.5 Z", fill: Same,
                back: "M18.5,2.5 V22.5 M9.5,2.5 V34.5 M9.5,34.5 H59.5 M9.5,8 L15,2.5 M9.5,15 L18.5,6 M9.5,22 L18.5,13 M9.5,29 L18.5,20"),
            ["CeilingStep"] = Make(main: "M6.5,22.5 H19.5 V14.5 H44.5 V22.5 H57.5 M6.5,25.5 H22.5 V17.5 H41.5 V25.5 H57.5",
                fill: "M6.5,22.5 H19.5 V14.5 H44.5 V22.5 H57.5 V25.5 H41.5 V17.5 H22.5 V25.5 H6.5 Z", back: "M6.5,3.5 V37 M57.5,3.5 V37 M6.5,6.5 H57.5"),
            ["Curtain"] = Make(main: "M24.5,17.5 V9.5 H10.5 M13,11.5 C10.5,16 15.5,20 13,24.5 C10.5,29 15.5,32 13,36.5 M18.5,11.5 C16,16 21,20 18.5,24.5 C16,29 21,32 18.5,36.5",
                back: "M6.5,3.5 V37 M6.5,6.5 H59 M24.5,14.5 H59 M24.5,17.5 H59"),
            ["Led"] = Make(main: "M20,24.5 H25 V21 H20 Z M22.5,17.5 V11 M27,19.5 L32.5,14 M28.5,22.7 H36.5 M18,19.5 L13,14.5", fill: "M20,21 L11,9.5 H43 L25,21 Z",
                back: "M6.5,3.5 V37 M6.5,6.5 H59 M6.5,29.5 H29.5 V24.5 M6.5,33 H33 V24.5"),
            ["Molding"] = Make(main: "M10.5,31.5 H14.5 C14.5,23 24.5,25 26.5,17.5 C28,12.5 36.5,14.5 36.5,9.5 V5.5",
                fill: "M10.5,31.5 H14.5 C14.5,23 24.5,25 26.5,17.5 C28,12.5 36.5,14.5 36.5,9.5 V5.5 H10.5 Z", back: "M10.5,38 V5.5 H60"),
            ["ApplyCeiling"] = Make(main: "M38.5,33.5 V16.5 H44.5 V11.5 H54.5 V16.5 H60.5 V33.5 M28,20 H34 M31.5,17.5 L34,20 L31.5,22.5",
                fill: "M38.5,16.5 H44.5 V11.5 H54.5 V16.5 H60.5 V19 H38.5 Z", back: "M4.5,6.5 H24.5 V33.5 H4.5 Z M8.5,10.5 H20.5 V29.5 H8.5 Z"),

            // Bản vẽ, 3D
            ["Plan"] = Make(main: "M10.5,4.5 H53.5 V35.5 H10.5 Z M10.5,19.5 H24 M31,19.5 H53.5 M35.5,4.5 V12 M35.5,17 V19.5", fill: "M10.5,4.5 H53.5 V35.5 H10.5 Z",
                back: "M24,19.5 V26.5 A7,7 0 0 0 31,19.5 M40,24.5 H49.5 V31.5 H40 Z M14.5,8.5 H22.5 V14.5 H14.5 Z"),
            ["PlanArch"] = Make(main: "M10.5,4.5 H53.5 V35.5 H10.5 Z M13.5,7.5 H50.5 V32.5 H13.5 Z M30.5,7.5 V17.5 M33.5,7.5 V17.5 H30.5 M30.5,32.5 V25.5 H33.5 V32.5",
                fill: "M10.5,4.5 H53.5 V35.5 H10.5 Z M13.5,7.5 H50.5 V32.5 H13.5 Z", back: "M30.5,17.5 H22.5 A8,8 0 0 0 30.5,25.5",
                texts: new[] { Dim(20.5, 15.5, 6, "P1"), Dim(42, 22, 6, "P2") }),
            ["PlanDims"] = Make(main: "M15,6.5 H59 M18.5,4 V9 M36.5,4 V9 M55.5,4 V9 M17,8 L20,5 M35,8 L38,5 M54,8 L57,5 M8.5,11 V38.5 M6,14.5 H11 M6,35.5 H11 M7,16 L10,13 M7,37 L10,34",
                back: "M18.5,14.5 H55.5 V35.5 H18.5 Z M36.5,14.5 V21 M36.5,29 V35.5"),
            ["PlanFurniture"] = Make(main: "M16.5,10.5 H29.5 V24.5 H16.5 Z M16.5,15.5 H29.5 M18.5,12 H22 V14 H18.5 Z M24,12 H27.5 V14 H24 Z M36.5,26.5 H48.5 V31 H36.5 Z M39.5,17.5 H45.5 V22.5 H39.5 Z",
                fill: "M16.5,15.5 H29.5 V24.5 H16.5 Z M36.5,26.5 H48.5 V31 H36.5 Z M39.5,17.5 H45.5 V22.5 H39.5 Z", back: "M10.5,4.5 H53.5 V35.5 H10.5 Z M13.5,7.5 H50.5 V32.5 H13.5 Z"),
            ["PlanFloor"] = Make(main: "M13.5,15.8 H50.5 M13.5,24.2 H50.5 M22.7,7.5 V32.5 M32,7.5 V32.5 M41.3,7.5 V32.5", fill: "M13.5,7.5 H50.5 V32.5 H13.5 Z",
                back: "M10.5,4.5 H53.5 V35.5 H10.5 Z M13.5,7.5 H50.5 V32.5 H13.5 Z"),
            ["PlanCeiling"] = Make(main: "M18.5,11.5 H45.5 V28.5 H18.5 Z M21.5,14.5 H42.5 V25.5 H21.5 Z M35,20 A3,3 0 1 1 29,20 A3,3 0 1 1 35,20 Z M32,15.8 V24.2 M27.8,20 H36.2",
                fill: "M18.5,11.5 H45.5 V28.5 H18.5 Z M21.5,14.5 H42.5 V25.5 H21.5 Z", back: "M10.5,4.5 H53.5 V35.5 H10.5 Z M13.5,7.5 H50.5 V32.5 H13.5 Z"),
            ["PlanStructure"] = Make(main: "M10.5,6.5 H17.5 V13.5 H10.5 Z M46.5,6.5 H53.5 V13.5 H46.5 Z M10.5,26.5 H17.5 V33.5 H10.5 Z M46.5,26.5 H53.5 V33.5 H46.5 Z", fill: Same,
                back: "M17.5,8.5 H46.5 M17.5,11.5 H46.5 M17.5,28.5 H46.5 M17.5,31.5 H46.5 M12.5,13.5 V26.5 M15.5,13.5 V26.5 M48.5,13.5 V26.5 M51.5,13.5 V26.5",
                dash: "M4,10 H60 M4,30 H60 M14,2 V38 M50,2 V38"),
            ["PlanEdit"] = Make(main: "M14,11.6 L16.3,14 L20.5,9.2 M14,20.6 L16.3,23 L20.5,18.2", back: "M8.5,4.5 H55.5 V35.5 H8.5 Z M26,11.7 H49 M26,20.7 H45 M26,29.7 H48",
                hatch: "M14.5,26.5 H20.5 V32.5 H14.5 Z"),
            ["Section"] = Make(main: "M13.5,34.5 V6.5 H46.5 V34.5 M13.5,8.5 H46.5 M13.5,20.5 H46.5 M13.5,22.5 H46.5 M10.5,6.5 H49.5 M30,22.5 V34.5",
                fill: "M13.5,6.5 H46.5 V8.5 H13.5 Z M13.5,20.5 H46.5 V22.5 H13.5 Z", back: "M2,34.5 H62 M52.5,8.5 H60 M52.5,21.5 H60",
                hatch: "M54.5,8.5 L56.2,5.8 H52.8 Z M54.5,21.5 L56.2,18.8 H52.8 Z"),
            ["Elevation"] = Make(main: "M12.5,34.5 V11.5 H51.5 V34.5 M9.5,11.5 L32,3.5 L54.5,11.5 Z", fill: "M12.5,11.5 H51.5 V34.5 H12.5 Z", back: "M2,34.5 H62",
                hatch: "M17.5,16.5 H25.5 V24.5 H17.5 Z M38.5,16.5 H46.5 V24.5 H38.5 Z M28.5,20.5 H35.5 V34.5 H28.5 Z M21.5,16.5 V24.5 M42.5,16.5 V24.5"),
            ["Callout"] = Make(main: "M59.5,20 A15.5,15.5 0 1 1 28.5,20 A15.5,15.5 0 1 1 59.5,20 Z M37.5,34 V14.5 H59 M43.5,35.5 V20.5 H59.5",
                fill: "M37.5,34 V14.5 H58 L59.5,20.5 H43.5 V35.5 Z", back: "M4.5,33.5 V14.5 H26.5 M10.5,33.5 V20.5 H26.5",
                dash: "M13.5,17.5 A6,6 0 1 1 1.5,17.5 A6,6 0 1 1 13.5,17.5 Z"),
            ["RoomDeploy"] = Make(main: "M23.5,12.5 H40.5 V27.5 H23.5 Z", fill: Same,
                back: "M25.5,2.5 H38.5 V8.5 H25.5 Z M25.5,31.5 H38.5 V37.5 H25.5 Z M4.5,14.5 H17.5 V25.5 H4.5 Z M46.5,14.5 H59.5 V25.5 H46.5 Z",
                hatch: "M32,16 L36,20 L32,24 L28,20 Z"),
            ["RoomPreset"] = Make(main: "M41.5,6.5 H57.5 V33.5 L49.5,27 L41.5,33.5 Z", fill: Same,
                back: "M13.5,14.5 H26.5 V25.5 H13.5 Z M14.5,5.5 H25.5 V10.5 H14.5 Z M14.5,29.5 H25.5 V34.5 H14.5 Z M4.5,15.5 H9.5 V24.5 H4.5 Z M30.5,15.5 H35.5 V24.5 H30.5 Z"),
            ["Cube"] = Make(main: "M32,4.5 L50.5,13 V28 L32,36.5 L13.5,28 V13 Z M13.5,13 L32,21.5 L50.5,13 M32,21.5 V36.5", fill: "M13.5,13 L32,21.5 V36.5 L13.5,28 Z"),
            ["Orbit"] = Make(main: "M14,24 C6,20 8,14 22,11.5 M50,16 C58,20 56,26.5 42,29 M45.5,25.5 L41.5,29 L46,32",
                back: "M32,11 L42,16 V25 L32,30 L22,25 V16 Z M22,16 L32,21 L42,16 M32,21 V30"),

            // Ghi chú
            ["Dim"] = Make(main: "M8,28.5 H56 M12.5,22 V32 M51.5,22 V32 M10,31 L15,26 M49,31 L54,26", back: "M12.5,4.5 H51.5 V17.5 H12.5 Z",
                texts: new[] { Ink(32, 26, 7.5, "3600") }),
            ["Levels"] = Make(main: "M22,30.5 L16.5,22.5 H27.5 Z M27.5,22.5 H54", fill: "M22,30.5 L16.5,22.5 H27.5 Z", back: "M4,30.5 H60",
                texts: new[] { Ink(41, 19.5, 8, "+3.300") }),
            ["TagWall"] = Make(main: "M24.5,5.5 H39.5 L43.5,11 L39.5,16.5 H24.5 L20.5,11 Z M32,16.5 V24.5", fill: "M24.5,5.5 H39.5 L43.5,11 L39.5,16.5 H24.5 L20.5,11 Z",
                back: "M3.5,24.5 H60.5 M3.5,33.5 H60.5 M8,33.5 L17,24.5 M18,33.5 L27,24.5 M28,33.5 L37,24.5 M38,33.5 L47,24.5 M48,33.5 L57,24.5",
                texts: new[] { Ink(32, 13.8, 7.5, "T1") }),
            ["TagDoor"] = Make(main: "M56.5,14 A9,9 0 1 1 38.5,14 A9,9 0 1 1 56.5,14 Z", fill: Same,
                back: "M3.5,28.5 H12.5 V34.5 H3.5 M12.5,28.5 V8.5 A20,20 0 0 1 32.5,28.5 M60.5,28.5 H32.5 V34.5 H60.5", texts: new[] { Ink(47.5, 16.8, 7.5, "D1") }),
            ["TagSymbols"] = Make(main: "M20.5,20 A8,8 0 1 1 4.5,20 A8,8 0 1 1 20.5,20 Z M27,12.5 H37 L41,20 L37,27.5 H27 L23,20 Z M52.5,11 L61,20 L52.5,29 L44,20 Z",
                fill: "M27,12.5 H37 L41,20 L37,27.5 H27 L23,20 Z", back: "M4.5,20 H20.5 M44,20 H61"),

            // Dự án
            ["TemplateSave"] = Make(main: "M27.5,20 H33.5 M31,17.5 L33.5,20 L31,22.5 M41.5,6.5 H58.5 V33.5 L50,26.5 L41.5,33.5 Z", fill: "M41.5,6.5 H58.5 V33.5 L50,26.5 L41.5,33.5 Z",
                back: "M4.5,8.5 H22.5 V31.5 H4.5 Z M17.5,8.5 V31.5 M17.5,15.5 H22.5 M17.5,24.5 H22.5"),
            ["TemplateImport"] = Make(main: "M27.5,20 H33.5 M31,17.5 L33.5,20 L31,22.5 M41.5,6.5 H58.5 V33.5 L50,26.5 L41.5,33.5 Z", fill: "M41.5,6.5 H58.5 V33.5 L50,26.5 L41.5,33.5 Z",
                back: "M5.5,6.5 H16.5 L22.5,12.5 V33.5 H5.5 Z M16.5,6.5 V12.5 H22.5 M9.5,18.5 H18.5 M9.5,23.5 H18.5 M9.5,28.5 H15"),
            ["TemplateReset"] = Make(main: "M41,24.5 A9.5,9.5 0 1 1 40.2,15 M41,9.5 V15.5 H35", back: "M8.5,4.5 H55.5 V35.5 H8.5 Z M46.5,4.5 V35.5 M46.5,12.5 H55.5 M46.5,27.5 H55.5"),

            // Trục & Cos
            ["Grid"] = Make(main: "M21.8,7.5 A3.8,3.8 0 1 1 14.2,7.5 A3.8,3.8 0 1 1 21.8,7.5 Z M37.8,7.5 A3.8,3.8 0 1 1 30.2,7.5 A3.8,3.8 0 1 1 37.8,7.5 Z M53.8,7.5 A3.8,3.8 0 1 1 46.2,7.5 A3.8,3.8 0 1 1 53.8,7.5 Z M9.5,18 A3.6,3.6 0 1 1 2.3,18 A3.6,3.6 0 1 1 9.5,18 Z M9.5,30 A3.6,3.6 0 1 1 2.3,30 A3.6,3.6 0 1 1 9.5,30 Z",
                dash: "M18,11.5 V36 M34,11.5 V36 M50,11.5 V36 M9.5,18 H58 M9.5,30 H58",
                texts: new[] { Ink(18, 9.7, 5.5, "1"), Ink(34, 9.7, 5.5, "2"), Ink(50, 9.7, 5.5, "3"), Ink(5.9, 20, 5.2, "B"), Ink(5.9, 32, 5.2, "A") }),
            ["GridOne"] = Make(main: "M37.5,7.5 A5.5,5.5 0 1 1 26.5,7.5 A5.5,5.5 0 1 1 37.5,7.5 Z", fill: Same,
                back: "M10,18.5 H26 M38,18.5 H54 M10,25.5 H26 M38,25.5 H54", dash: "M32,12.5 V38", texts: new[] { Ink(32, 10.2, 7, "1") }),
            ["GridLines"] = Make(main: "M28,20 H34 M31.5,17.5 L34,20 L31.5,22.5 M48.8,7.5 A3.8,3.8 0 1 1 41.2,7.5 A3.8,3.8 0 1 1 48.8,7.5 Z M59.8,7.5 A3.8,3.8 0 1 1 52.2,7.5 A3.8,3.8 0 1 1 59.8,7.5 Z",
                back: "M8.5,8 V34 M17.5,8 V34 M4,14.5 H23 M4,27.5 H23", dash: "M45,11.5 V36 M56,11.5 V36 M39,18 H61 M39,30 H61",
                texts: new[] { Ink(45, 9.7, 5.5, "1"), Ink(56, 9.7, 5.5, "2") }),
            ["GridNamed"] = Make(main: "M28,21 H34 M31.5,18.5 L34,21 L31.5,23.5 M48.8,8 A3.8,3.8 0 1 1 41.2,8 A3.8,3.8 0 1 1 48.8,8 Z M59.8,8 A3.8,3.8 0 1 1 52.2,8 A3.8,3.8 0 1 1 59.8,8 Z",
                back: "M12.8,8 A3.8,3.8 0 1 1 5.2,8 A3.8,3.8 0 1 1 12.8,8 Z M23.8,8 A3.8,3.8 0 1 1 16.2,8 A3.8,3.8 0 1 1 23.8,8 Z M9,12 V35 M20,12 V35",
                dash: "M45,12 V36 M56,12 V36", texts: new[] { Dim(9, 10.2, 5.5, "A"), Dim(20, 10.2, 5.5, "B"), Ink(45, 10.2, 5.5, "A"), Ink(56, 10.2, 5.5, "B") }),
            ["LevelSet"] = Make(main: "M50,10.5 L46.5,5.5 H53.5 Z M50,21.5 L46.5,16.5 H53.5 Z M50,32.5 L46.5,27.5 H53.5 Z", fill: Same,
                dash: "M4,10.5 H44 M4,21.5 H44 M4,32.5 H44", texts: new[] { Dim(14, 8.7, 5.5, "Mái"), Dim(15, 19.7, 5.5, "Tầng 2"), Dim(15, 30.7, 5.5, "Tầng 1") }),
            ["LevelOne"] = Make(main: "M46,26.5 L41,19.5 H51 Z M20,19.5 H41", fill: "M46,26.5 L41,19.5 H51 Z", dash: "M4,26.5 H60",
                texts: new[] { Ink(29, 17.2, 7, "±0.000") }),
            ["LevelLines"] = Make(main: "M28,20 H34 M31.5,17.5 L34,20 L31.5,22.5 M57,11.5 L53.5,6.5 H60.5 Z M57,29.5 L53.5,24.5 H60.5 Z",
                fill: "M57,11.5 L53.5,6.5 H60.5 Z M57,29.5 L53.5,24.5 H60.5 Z", back: "M4,11.5 H24 M4,20.5 H24 M4,29.5 H24", dash: "M38,11.5 H61 M38,29.5 H61"),

            // Thống kê
            ["TableDoor"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5", hatch: "M45.5,8.5 H58.5 V32 H45.5 Z M55,20 V22.5"),
            ["DoorBoard"] = Make(main: "M4.5,4.5 H59.5 V35.5 H4.5 Z M4.5,28.5 H59.5 M22.5,4.5 V35.5 M41.5,4.5 V35.5", fill: "M4.5,28.5 H59.5 V35.5 H4.5 Z",
                back: "M9.5,9.5 H17.5 V28.5 M9.5,9.5 V28.5 M27.5,9.5 H36.5 V28.5 M27.5,9.5 V28.5 M32,9.5 V28.5 M45.5,11.5 H55.5 V21.5 H45.5 Z M50.5,11.5 V21.5",
                texts: new[] { Ink(13.5, 34, 5, "D1"), Ink(32, 34, 5, "D2"), Ink(50.5, 34, 5, "S1") }),
            ["TableWall"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5",
                hatch: "M45.5,8.5 H58.5 V31.5 H45.5 Z M45.5,17 L54,8.5 M45.5,26 L58.5,13 M49,31.5 L58.5,22"),
            ["TableColumn"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5",
                hatch: "M45.5,13.5 H58.5 V26.5 H45.5 Z M45.5,20 L52,13.5 M45.5,26 L58,13.5 M52,26.5 L58.5,20"),
            ["TableRoom"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5", hatch: "M55.5,30.5 H59.5 V9.5 H44.5 V30.5 H48.5",
                texts: new[] { Ink(52, 23, 7, "P1") }),
            ["TableFurniture"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5",
                hatch: "M44.5,9.5 H59.5 V31.5 H44.5 Z M44.5,18.5 H59.5 M47,12 H51 V15.5 H47 Z M53,12 H57 V15.5 H53 Z"),
            ["TableMolding"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5",
                hatch: "M44.5,29 V9.5 H60 M44.5,25 H46.5 C46.5,20 52,21 53,16.5 C54,13.5 57.5,14.5 57.5,9.5"),
            ["TableSkirting"] = Make(main: "M4.5,5.5 H37.5 V34.5 H4.5 Z M4.5,12.5 H37.5", fill: "M4.5,5.5 H37.5 V12.5 H4.5 Z",
                back: "M4.5,20 H37.5 M4.5,27.5 H37.5 M15.5,5.5 V34.5 M26.5,5.5 V34.5", hatch: "M45.5,9.5 V31.5 H60 M45.5,18.5 H48 C48,21 50.5,21 50.5,23.5 V31.5"),

            // Hồ sơ
            ["Sheet"] = Make(main: "M4.5,4.5 H59.5 V35.5 H4.5 Z M46.5,4.5 V35.5 M46.5,11.5 H59.5 M46.5,24.5 H59.5 M46.5,29.5 H59.5",
                fill: "M46.5,4.5 H59.5 V35.5 H46.5 Z", back: "M12.5,12.5 H38.5 V27.5 H12.5 Z M12.5,20 H24 M28,20 H38.5"),
            ["SheetList"] = Make(main: "M8.5,4.5 H55.5 V35.5 H8.5 Z M8.5,11.5 H55.5 M19.5,4.5 V35.5", fill: "M8.5,4.5 H55.5 V11.5 H8.5 Z",
                back: "M8.5,19.5 H55.5 M8.5,27.5 H55.5 M23,15.5 H46 M23,23.5 H41 M23,31.5 H48",
                texts: new[] { Ink(14, 17.8, 5, "01"), Ink(14, 25.8, 5, "02"), Ink(14, 33.8, 5, "03") }),
            ["Renumber"] = Make(main: "M8,32.5 H56 M53,30 L56,32.5 L53,35",
                back: "M3.5,9.5 H20.5 V26.5 H3.5 Z M23.5,9.5 H40.5 V26.5 H23.5 Z M43.5,9.5 H60.5 V26.5 H43.5 Z",
                texts: new[] { Ink(12, 21, 7.5, "01"), Ink(32, 21, 7.5, "02"), Ink(52, 21, 7.5, "03") }),

            // Đối tác
            ["PartnerScan"] = Make(main: "M33,20 H40 M37.3,17 L40.3,20 L37.3,23 M46.5,8.5 H58.5 V31.5 H46.5 Z M46.5,14.5 H58.5", fill: "M46.5,8.5 H58.5 V31.5 H46.5 Z",
                back: "M6.5,4.5 H22 L28.5,11 V35.5 H6.5 Z M22,4.5 V11 H28.5 M11,18 H24 M11,23.5 H24 M11,29 H19"),
            ["PartnerSelf"] = Make(main: "M45,24.5 A6.5,6.5 0 1 1 32,24.5 A6.5,6.5 0 1 1 45,24.5 Z M43.2,29.2 L49.5,35.5",
                fill: "M45,24.5 A6.5,6.5 0 1 1 32,24.5 A6.5,6.5 0 1 1 45,24.5 Z", back: "M14.5,4.5 H40 L49.5,14 V35.5 H14.5 Z M40,4.5 V14 H49.5 M20,19 H31 M20,25 H28"),
            ["PartnerChanges"] = Make(main: "M13,9.6 L15.3,12 L19.5,7.2 M13,19.9 L15.3,22.3 L19.5,17.5 M13.5,28 L18.8,33 M18.8,28 L13.5,33",
                back: "M8.5,4.5 H55.5 V35.5 H8.5 Z M8.5,14.8 H55.5 M8.5,25.2 H55.5 M24,9.7 H49 M24,20 H45 M24,30.4 H48"),
            ["PartnerAdopt"] = Make(main: "M28,20 H34 M31.5,17.5 L34,20 L31.5,22.5 M39.5,9.5 H58.5 V30.5 H39.5 Z M44.5,20 L48,23.5 L54,16.5",
                fill: "M39.5,9.5 H58.5 V30.5 H39.5 Z", back: "M10,25.5 V15 H20 V25.5", dash: "M5.5,9.5 H24.5 V30.5 H5.5 Z"),
            ["OpenXref"] = Make(main: "M24.5,15.5 H57.5 V35.5 H24.5 Z M41,20.5 V30 M37.5,24 L41,20.5 L44.5,24", fill: "M24.5,15.5 H57.5 V35.5 H24.5 Z",
                back: "M6.5,7.5 H39.5 V27.5 H6.5 Z M11.5,12.5 H34.5 V22.5 H11.5 Z"),
        };

        /// <summary>Mã của mọi hình.</summary>
        public static IEnumerable<string> Keys => Table.Keys;

        public static bool Has(string? key) => key != null && Table.ContainsKey(key);

        /// <summary>Hình theo mã; mã lạ → null (nút dùng icon nét thay).</summary>
        public static ToolPicture? Find(string? key) => key != null && Table.TryGetValue(key, out ToolPicture? picture) ? picture : null;

        private static ToolPicture Make(string main, string? fill = null, string? back = null, string? dash = null, string? hatch = null, ToolPictureText[]? texts = null) =>
            new ToolPicture(main, fill == Same ? main : fill, back, dash, hatch, texts ?? Array.Empty<ToolPictureText>());

        private static ToolPictureText Ink(double x, double y, double size, string text) => new ToolPictureText(x, y, size, text, true);

        private static ToolPictureText Dim(double x, double y, double size, string text) => new ToolPictureText(x, y, size, text, false);
    }
}
