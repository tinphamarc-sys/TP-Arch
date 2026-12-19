using System;
using System.Globalization;
using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Đơn vị bản vẽ — số lẻ của đơn vị dài (biến LUPREC, ô Precision trong bảng UNITS của AutoCAD). Người dùng chốt 19/12 (spec settings/drawing-units.md): dòng "Số lẻ" trong
    /// khối Tỷ lệ &amp; chữ có nút gạt — bật = bản vẽ theo số của tool, tắt = bản vẽ giữ số riêng; tool vẫn nhớ số đã chọn.
    /// </summary>
    [DataContract]
    public sealed class UnitsSettings
    {
        /// <summary>Bật: tool đặt LUPREC = <see cref="Precision"/> khi mở / tạo bản vẽ, khi Lưu và khi Áp chuẩn.</summary>
        [DataMember(Name = "follow", Order = 1)]
        public bool Follow { get; set; }

        /// <summary>Số chữ số lẻ (0 = 1250, 2 = 1250.00), 0–<see cref="UnitRules.MaxPrecision"/>.</summary>
        [DataMember(Name = "precision", Order = 2)]
        public int Precision { get; set; }
    }

    /// <summary>Luật số lẻ đơn vị dài (LUPREC).</summary>
    public static class UnitRules
    {
        /// <summary>LUPREC lớn nhất AutoCAD nhận.</summary>
        public const int MaxPrecision = 8;

        /// <summary>Số lẻ kẹp trong [0, <see cref="MaxPrecision"/>].</summary>
        public static int Normalize(int precision) => precision < 0 ? 0 : precision > MaxPrecision ? MaxPrecision : precision;

        /// <summary>Chữ trên ô chọn như bảng UNITS: 0 → "0", 2 → "0.00".</summary>
        public static string Label(int precision)
        {
            int n = Normalize(precision);
            return n == 0 ? "0" : "0." + new string('0', n);
        }

        /// <summary>Số mẫu theo số lẻ (dấu chấm như AutoCAD): 1250, 2 → "1250.00".</summary>
        public static string Format(double value, int precision) =>
            value.ToString("F" + Normalize(precision).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        /// <summary>
        /// LUPREC tool cần đặt cho bản vẽ đang có <paramref name="current"/>: null khi không theo tool (chưa thiết lập / nút gạt tắt) hoặc đã đúng.
        /// </summary>
        public static int? PrecisionToApply(UnitsSettings? units, int current)
        {
            if (units is null || !units.Follow)
            {
                return null;
            }

            int target = Normalize(units.Precision);
            return target == current ? (int?)null : target;
        }

        /// <summary>Ghi vào bộ chuẩn: tắt + số mặc định 0 → null (không thêm trường vào JSON, dấu bộ cũ không đổi).</summary>
        public static UnitsSettings? ToSettings(bool follow, int precision)
        {
            int n = Normalize(precision);
            return !follow && n == 0 ? null : new UnitsSettings { Follow = follow, Precision = n };
        }
    }
}
