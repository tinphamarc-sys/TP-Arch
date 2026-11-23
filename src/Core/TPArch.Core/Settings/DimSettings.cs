using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Thiết lập dim tự động của hồ sơ công ty (standards/project-defaults.json mục "dim"; spec docs/specs/project/annotations.md).
    /// <b>dimspace</b> = khoảng giữa hai lớp dim (mm bản vẽ): lớp trong cùng cách tường 1,5 × dimspace, lớp ngoài cùng cách bóng trục
    /// 0,5 × dimspace. Người dùng chốt 24/10: 700 cho tỷ lệ 1:100; tỷ lệ khác theo thiết lập (mặc định = mm giấy × tỷ lệ).
    /// </summary>
    [DataContract]
    public sealed class DimSettings
    {
        public DimSettings()
        {
            SetDefaults();
        }

        /// <summary>dimspace trên giấy (mm) cho tỷ lệ không khai báo riêng — 7 mm = 700 ở 1:100.</summary>
        [DataMember(Name = "spacingPaper", Order = 1)]
        public double SpacingPaper { get; set; }

        /// <summary>dimspace (mm bản vẽ) theo mẫu số tỷ lệ: { "100": 700 }.</summary>
        [DataMember(Name = "spacingByScale", Order = 2)]
        public Dictionary<string, double> SpacingByScale { get; set; } = null!;

        /// <summary>Kiểu dim mẫu (M-Dim_1.&lt;tỷ lệ&gt;) cho mọi dim tool vẽ.</summary>
        [DataMember(Name = "style", Order = 3)]
        public DimStyleSpec Style { get; set; } = null!;

        /// <summary>dimspace (mm bản vẽ) cho tỷ lệ 1:<paramref name="scale"/>.</summary>
        public double Spacing(double scale)
        {
            string key = scale.ToString("0.##", CultureInfo.InvariantCulture);
            if (SpacingByScale != null && SpacingByScale.TryGetValue(key, out double value) && value > 0)
            {
                return value;
            }

            return Math.Max(SpacingPaper, 1) * (scale > 0 ? scale : 100);
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            SpacingByScale ??= new Dictionary<string, double>();
            Style ??= new DimStyleSpec();
        }

        private void SetDefaults()
        {
            SpacingPaper = 7;
            SpacingByScale = new Dictionary<string, double> { ["100"] = 700 };
            Style = new DimStyleSpec();
        }
    }
}
