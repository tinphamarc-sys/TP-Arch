using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Kiểu dim mẫu của tool (người dùng chốt 11/11: lấy kiểu "M-Dim_1.100" trong file thử làm chuẩn). Mọi dim tool vẽ (dim tự động mặt bằng, dim triển khai phòng)
    /// dùng MỘT kiểu theo tỷ lệ: tên <see cref="NameFor"/> (vd. M-Dim_1.100, M-Dim_1.50), số đo trên giấy (mm) giống nhau, chỉ DIMSCALE = tỷ lệ.
    /// Bản vẽ đã có kiểu cùng tên (template công ty) → tool dùng nguyên, không ghi đè. Spec docs/specs/project/annotations.md "Kiểu dim mẫu".
    /// </summary>
    [DataContract]
    public sealed class DimStyleSpec
    {
        /// <summary>Tiền tố kiểu dim cũ của tool (trước 11/11) — hết dim dùng thì xóa.</summary>
        private static readonly string[] LegacyPrefixes = { "TPA_DIM_", "TPA_TK_DIM_" };

        public DimStyleSpec()
        {
            SetDefaults();
        }

        /// <summary>Mẫu tên, <c>{0}</c> = mẫu số tỷ lệ: "M-Dim_1.{0}" → M-Dim_1.100.</summary>
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = null!;

        /// <summary>Kiểu chữ của số dim (tạo nếu bản vẽ chưa có).</summary>
        [DataMember(Name = "textStyle", Order = 2)]
        public string TextStyle { get; set; } = null!;

        [DataMember(Name = "font", Order = 3)]
        public string Font { get; set; } = null!;

        /// <summary>Hệ số rộng chữ của kiểu chữ khi tool tạo mới.</summary>
        [DataMember(Name = "textWidth", Order = 4)]
        public double TextWidth { get; set; }

        /// <summary>Cao chữ trên giấy (mm) — DIMTXT.</summary>
        [DataMember(Name = "textHeight", Order = 5)]
        public double TextHeight { get; set; }

        /// <summary>Block đầu mũi tên của AutoCAD (DIMBLK), vd. _ARCHTICK; bản vẽ không tạo được → gạch chéo DIMTSZ cùng cỡ.</summary>
        [DataMember(Name = "arrow", Order = 6)]
        public string Arrow { get; set; } = null!;

        /// <summary>Cỡ đầu mũi tên trên giấy (mm) — DIMASZ.</summary>
        [DataMember(Name = "arrowSize", Order = 7)]
        public double ArrowSize { get; set; }

        /// <summary>Đường dim thò qua đường gióng (mm giấy) — DIMDLE.</summary>
        [DataMember(Name = "dimLineExtend", Order = 8)]
        public double DimLineExtend { get; set; }

        /// <summary>Khoảng cách hai lớp dim nối tiếp (mm giấy) — DIMDLI.</summary>
        [DataMember(Name = "baselineSpacing", Order = 9)]
        public double BaselineSpacing { get; set; }

        /// <summary>Gióng cách điểm đo (mm giấy) — DIMEXO.</summary>
        [DataMember(Name = "extensionOffset", Order = 10)]
        public double ExtensionOffset { get; set; }

        /// <summary>Gióng thò qua đường dim (mm giấy) — DIMEXE.</summary>
        [DataMember(Name = "extensionExtend", Order = 11)]
        public double ExtensionExtend { get; set; }

        /// <summary>Gióng dài cố định (mm giấy, tính từ đường dim) — DIMFXL; 0 = tắt (DIMFXLON).</summary>
        [DataMember(Name = "fixedExtension", Order = 12)]
        public double FixedExtension { get; set; }

        /// <summary>Chữ cách đường dim (mm giấy) — DIMGAP.</summary>
        [DataMember(Name = "textGap", Order = 13)]
        public double TextGap { get; set; }

        /// <summary>Màu (ACI) đường dim — DIMCLRD; 256 = ByLayer, 0 = ByBlock.</summary>
        [DataMember(Name = "lineColor", Order = 14)]
        public short LineColor { get; set; }

        /// <summary>Màu (ACI) đường gióng — DIMCLRE.</summary>
        [DataMember(Name = "extensionColor", Order = 15)]
        public short ExtensionColor { get; set; }

        /// <summary>Màu (ACI) chữ — DIMCLRT.</summary>
        [DataMember(Name = "textColor", Order = 16)]
        public short TextColor { get; set; }

        /// <summary>Dấu tâm cung / tròn (mm giấy) — DIMCEN.</summary>
        [DataMember(Name = "centerMark", Order = 17)]
        public double CenterMark { get; set; }

        /// <summary>Chữ nằm TRÊN đường dim (DIMTAD = 1); false = chữ giữa đường, cắt đường dim (DIMTAD = 0). Mục KIỂU DIM 19/12.</summary>
        [DataMember(Name = "textAbove", Order = 18)]
        public bool TextAbove { get; set; }

        /// <summary>Số lẻ của số dim — DIMDEC (0 = 1250, 1 = 1250.0…).</summary>
        [DataMember(Name = "decimals", Order = 19)]
        public int Decimals { get; set; }

        /// <summary>Làm tròn số đo (mm thật) — DIMRND; 0 = không làm tròn.</summary>
        [DataMember(Name = "rounding", Order = 20)]
        public double Rounding { get; set; }

        /// <summary>Áp chuẩn tạo / ghi đè kiểu dim cho các tỷ lệ này (mẫu số; tỷ lệ bản vẽ luôn được thêm) — ô "Tạo cho".</summary>
        [DataMember(Name = "scales", Order = 21)]
        public List<double> Scales { get; set; } = null!;

        /// <summary>Tên mẫu dim đang chọn ở ô "Mẫu" (rỗng = mẫu của tool) — chỉ để hiện, số đo nằm ở các trường trên.</summary>
        [DataMember(Name = "sample", Order = 22)]
        public string Sample { get; set; } = null!;

        /// <summary>Tên kiểu dim cho tỷ lệ 1:<paramref name="scale"/> (tỷ lệ ≤ 0 → 100).</summary>
        public string NameFor(double scale)
        {
            string denominator = (scale > 0 ? scale : 100).ToString("0.##", CultureInfo.InvariantCulture);
            string pattern = string.IsNullOrWhiteSpace(Name) ? DefaultName : Name;
            return pattern.Contains("{0}") ? pattern.Replace("{0}", denominator) : pattern + denominator;
        }

        /// <summary>Kiểu dim cũ của tool (TPA_DIM_…, TPA_TK_DIM_…) — không gồm kiểu leader TPA_TK_LEADER_.</summary>
        public static bool IsLegacyToolStyle(string? name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            foreach (string prefix in LegacyPrefixes)
            {
                if (name!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private const string DefaultName = "M-Dim_1.{0}";

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Scales ??= DefaultScales();
            Sample ??= string.Empty;
        }

        /// <summary>Tỷ lệ "Tạo cho" mặc định: 1:20, 1:25, 1:50, 1:100, 1:200.</summary>
        public static List<double> DefaultScales() => new List<double> { 20, 25, 50, 100, 200 };

        /// <summary>Thông số kiểu M-Dim_1.100 của người dùng (đọc từ file thử 11/11).</summary>
        private void SetDefaults()
        {
            Name = DefaultName;
            TextStyle = "Arial";
            Font = "arial.ttf";
            TextWidth = 0.8;
            TextHeight = 2.5;
            Arrow = "_ARCHTICK";
            ArrowSize = 0.9;
            DimLineExtend = 1;
            BaselineSpacing = 7;
            ExtensionOffset = 1;
            ExtensionExtend = 1;
            FixedExtension = 7;
            TextGap = 1;
            LineColor = 253;
            ExtensionColor = 253;
            TextColor = 2;
            CenterMark = 1.5;
            TextAbove = true;
            Decimals = 0;
            Rounding = 0;
            Scales = DefaultScales();
            Sample = string.Empty;
        }
    }
}
