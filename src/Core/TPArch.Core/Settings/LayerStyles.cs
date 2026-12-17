using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Quy tắc thuộc tính layer theo tiêu chuẩn công ty (07/11): màu RGB, kiểu nét, độ dày nét in, độ trong suốt. Thuần — lớp AutoCAD chỉ đặt giá trị.
    /// </summary>
    public static class LayerStyles
    {
        /// <summary>Độ dày nét "Default" của AutoCAD (LineWeight.ByLineWeightDefault).</summary>
        public const int DefaultLineWeight = -3;

        public const int MaxTransparency = 90;

        /// <summary>Các độ dày nét AutoCAD cho phép (1/100 mm).</summary>
        public static readonly IReadOnlyList<int> LineWeights = new[]
        {
            0, 5, 9, 13, 15, 18, 20, 25, 30, 35, 40, 50, 53, 60, 70, 80, 90, 100, 106, 120, 140, 158, 200, 211,
        };

        /// <summary>Kiểu nét hay dùng — danh sách chọn ở bảng sửa layer (chuột phải ô layer, 17/12); bảng công ty có kiểu khác thì vẫn giữ và thêm vào danh sách.</summary>
        public static readonly IReadOnlyList<string> CommonLinetypes = new[]
        {
            "Continuous", "DASHED", "HIDDEN", "CENTER", "DASHDOT", "PHANTOM", "DOT", "ACAD_ISO02W100", "ACAD_ISO04W100", "ACAD_ISO05W100",
        };

        /// <summary>Chữ hiện độ dày nét: âm → "Mặc định", 35 → "0.35 mm".</summary>
        public static string LineWeightText(int hundredths) =>
            hundredths < 0 ? "Mặc định" : (hundredths / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + " mm";

        /// <summary>Áp chuẩn lên layer (<paramref name="existed"/> = đã có trong bản vẽ): có đặt kiểu nét không — layer mới, đã chỉnh ở tab, hoặc khai báo khác nét liền.</summary>
        public static bool AppliesLinetype(bool existed, LayerDefinition definition) =>
            !existed || definition.StyleSet || !string.IsNullOrWhiteSpace(definition.Linetype);

        /// <summary>Có đặt độ dày nét không — layer mới, đã chỉnh ở tab, hoặc khai báo khác Mặc định.</summary>
        public static bool AppliesLineWeight(bool existed, LayerDefinition definition) =>
            !existed || definition.StyleSet || definition.LineWeight != DefaultLineWeight;

        /// <summary>Có đặt độ trong suốt không — layer mới, đã chỉnh ở tab, hoặc khai báo &gt; 0.</summary>
        public static bool AppliesTransparency(bool existed, LayerDefinition definition) =>
            !existed || definition.StyleSet || definition.Transparency > 0;

        /// <summary>Độ trong suốt kẹp trong 0–<see cref="MaxTransparency"/> (%).</summary>
        public static int ClampTransparency(int percent) => Math.Max(0, Math.Min(MaxTransparency, percent));

        /// <summary>"R,G,B" → màu; rỗng / sai → null.</summary>
        public static (byte R, byte G, byte B)? ParseTrueColor(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            string[] parts = text!.Split(',');
            if (parts.Length != 3)
            {
                return null;
            }

            var values = new byte[3];
            for (int i = 0; i < 3; i++)
            {
                if (!byte.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                {
                    return null;
                }
            }

            return (values[0], values[1], values[2]);
        }

        /// <summary>Tên kiểu nét cần nạp; null = nét liền (rỗng, Continuous, cả lỗi gõ "CONTINOUS" trong bảng công ty).</summary>
        public static string? LinetypeToLoad(string? linetype)
        {
            if (string.IsNullOrWhiteSpace(linetype))
            {
                return null;
            }

            string name = linetype!.Trim();
            return name.StartsWith("CONTIN", StringComparison.OrdinalIgnoreCase) ? null : name;
        }

        /// <summary>Độ dày hợp lệ gần nhất (1/100 mm); âm = mặc định.</summary>
        public static int NearestLineWeight(int hundredths) =>
            hundredths < 0 ? DefaultLineWeight : LineWeights.OrderBy(w => Math.Abs(w - hundredths)).First();

        /// <summary>Độ trong suốt (%) → alpha AutoCAD (255 = đặc).</summary>
        public static byte Alpha(int transparencyPercent)
        {
            int percent = Math.Max(0, Math.Min(MaxTransparency, transparencyPercent));
            return (byte)Math.Round(255 * (100 - percent) / 100.0);
        }
    }
}
