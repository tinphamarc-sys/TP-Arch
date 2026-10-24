using System;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>Điểm bấm trên tường là tâm / mép phía điểm đầu / mép phía điểm cuối của ô cửa (spec opening.md).</summary>
    public static class OpeningPlacement
    {
        public const string Center = "center";
        public const string Start = "start";
        public const string End = "end";

        /// <summary>Station của TÂM ô cửa từ station điểm bấm.</summary>
        public static double CenterStation(string mode, double clickStation, double width)
        {
            switch (mode)
            {
                case Start:
                    return clickStation + (width / 2);
                case End:
                    return clickStation - (width / 2);
                default:
                    return clickStation;
            }
        }
    }

    /// <summary>
    /// Thông số cửa trên bảng "Thông tin cửa / lỗ mở" (và tab Shop Tường nhóm 4): loại, tên, B, H, cao độ đáy,
    /// kiểu ký hiệu, cánh trái / phải, mở vào / ra.
    /// </summary>
    public sealed class OpeningTemplate
    {
        public string DoorTypeId { get; set; } = string.Empty;

        /// <summary>Kiểu cửa (R2c); rỗng = thông số riêng (không theo kiểu).</summary>
        public string TypeId { get; set; } = string.Empty;

        /// <summary>Số hiệu / tên cửa (vd. "D1"); rỗng = để đánh số sau.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Kiểu ký hiệu (DoorSymbol); rỗng = theo loại cửa.</summary>
        public string Symbol { get; set; } = string.Empty;

        /// <summary>Bản lề bên TRÁI khi đứng ở phía cửa mở nhìn vào tường ("Cánh trái").</summary>
        public bool HingeOnViewerLeft { get; set; } = true;

        /// <summary>"Mở vào": cửa mở về phía con trỏ chuột khi đặt; false = "Mở ra" (phía đối diện).</summary>
        public bool OpenTowardCursor { get; set; } = true;

        public double Width { get; set; } = 900;

        public double Height { get; set; } = 2200;

        public double SillHeight { get; set; }

        /// <summary>Chi tiết vẽ + model thư viện (khuôn, cánh dày, góc mở, block).</summary>
        public OpeningStyle Style { get; set; } = new OpeningStyle();

        /// <summary>Kích thước mặc định theo kiểu ký hiệu (khi người dùng đổi loại cửa trên tab).</summary>
        public static OpeningTemplate DefaultFor(string doorTypeId, string symbol)
        {
            var t = new OpeningTemplate { DoorTypeId = doorTypeId ?? string.Empty };
            switch (symbol)
            {
                case DoorSymbol.Door2:
                    t.Width = 1400;
                    t.Height = 2200;
                    break;
                case DoorSymbol.Door4:
                    t.Width = 2400;
                    t.Height = 2200;
                    break;
                case DoorSymbol.Sliding:
                    t.Width = 1800;
                    t.Height = 2200;
                    break;
                case DoorSymbol.Window:
                    t.Width = 1200;
                    t.Height = 1400;
                    t.SillHeight = 900;
                    break;
                case DoorSymbol.Glass:
                    t.Width = 2000;
                    t.Height = 2400;
                    break;
                case DoorSymbol.Hole:
                    t.Width = 800;
                    t.Height = 2100;
                    break;
                default:
                    t.Width = 900;
                    t.Height = 2200;
                    break;
            }

            return t;
        }

        public static OpeningTemplate FromOpening(WallOpening opening)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            return new OpeningTemplate
            {
                DoorTypeId = opening.DoorTypeId,
                TypeId = opening.TypeId,
                Name = opening.Name,
                Symbol = opening.Symbol,
                Width = opening.Width,
                Height = opening.Height,
                SillHeight = opening.SillHeight,
                Style = opening.Style.Clone(),
            };
        }

        public OpeningTemplate Clone()
        {
            var copy = (OpeningTemplate)MemberwiseClone();
            copy.Style = (Style ?? new OpeningStyle()).Clone();
            return copy;
        }

        public WallOpening CreateOpening(double centerStation, string hinge, string swing)
        {
            WallOpening opening = WallOpening.CreateNew();
            ApplyTo(opening);
            opening.Station = centerStation;
            opening.Hinge = hinge == OpeningHinge.End ? OpeningHinge.End : OpeningHinge.Start;
            opening.Swing = swing == OpeningSwing.Right ? OpeningSwing.Right : OpeningSwing.Left;
            return opening;
        }

        /// <summary>Áp loại / tên / kiểu / B / H / cao độ đáy / chi tiết vẽ; giữ tâm, bản lề, hướng mở.</summary>
        public void ApplyTo(WallOpening opening)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            opening.DoorTypeId = DoorTypeId ?? string.Empty;
            opening.TypeId = TypeId ?? string.Empty;
            opening.Name = Name ?? string.Empty;
            opening.Symbol = Symbol ?? string.Empty;
            opening.Width = Width;
            opening.Height = Height;
            opening.SillHeight = SillHeight;
            opening.Style = (Style ?? new OpeningStyle()).Clone().Normalize();
        }
    }

    /// <summary>
    /// Đổi cách nói của người dùng (đứng phía cửa mở: cánh trái / phải; mở vào / ra so với con trỏ) sang dữ liệu
    /// (Swing trái / phải theo chiều vẽ, Hinge ở mép phía điểm đầu / cuối).
    /// </summary>
    public static class OpeningOrientation
    {
        /// <param name="cursorOnLeftOfPath">Con trỏ ở bên trái đường vẽ tường.</param>
        public static (string Swing, string Hinge) ToModel(bool cursorOnLeftOfPath, bool openTowardCursor, bool hingeOnViewerLeft)
        {
            bool swingLeft = cursorOnLeftOfPath == openTowardCursor;

            // Đứng bên trái đường vẽ nhìn vào tường: tay trái hướng về điểm CUỐI; đứng bên phải: tay trái hướng về điểm ĐẦU.
            bool hingeAtEnd = hingeOnViewerLeft == swingLeft;
            return (swingLeft ? OpeningSwing.Left : OpeningSwing.Right, hingeAtEnd ? OpeningHinge.End : OpeningHinge.Start);
        }

        /// <summary>Ngược lại: từ dữ liệu ra "cánh trái / phải" (nhìn từ phía cửa mở).</summary>
        public static bool HingeOnViewerLeft(WallOpening opening) =>
            (opening.Hinge == OpeningHinge.End) == (opening.Swing == OpeningSwing.Left);

        /// <summary>
        /// "Mở vào" (về phía con trỏ) đúng với cửa đang có khi con trỏ ở phía <paramref name="cursorOnLeftOfPath"/> —
        /// để lúc sửa cửa, rê / bấm Enter mà chưa lật thì cửa giữ nguyên hướng mở.
        /// </summary>
        public static bool OpenTowardCursor(WallOpening opening, bool cursorOnLeftOfPath) =>
            cursorOnLeftOfPath == (opening.Swing == OpeningSwing.Left);
    }
}
