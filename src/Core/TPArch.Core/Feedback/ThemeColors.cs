using System;
using System.Globalization;

namespace TPArch.Core.Feedback
{
    /// <summary>Màu RGB 8 bit (không phụ thuộc WPF) + độ sáng / độ tương phản theo WCAG 2.</summary>
    public struct ThemeColor : IEquatable<ThemeColor>
    {
        public ThemeColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public byte R { get; }

        public byte G { get; }

        public byte B { get; }

        public static ThemeColor Parse(string hex)
        {
            string s = (hex ?? string.Empty).Trim().TrimStart('#');
            if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value))
            {
                throw new FormatException("Màu phải dạng #RRGGBB: " + hex);
            }

            return new ThemeColor((byte)(value >> 16), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF));
        }

        /// <summary>Độ sáng tương đối 0–1 (WCAG 2).</summary>
        public double Luminance => 0.2126 * Channel(R) + 0.7152 * Channel(G) + 0.0722 * Channel(B);

        /// <summary>Tỷ lệ tương phản 1–21 giữa hai màu (chữ thường cần ≥ 4,5).</summary>
        public static double Contrast(ThemeColor a, ThemeColor b)
        {
            double la = a.Luminance;
            double lb = b.Luminance;
            double hi = Math.Max(la, lb);
            double lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        public string ToHex() => "#" + R.ToString("X2", CultureInfo.InvariantCulture) + G.ToString("X2", CultureInfo.InvariantCulture) + B.ToString("X2", CultureInfo.InvariantCulture);

        public bool Equals(ThemeColor other) => R == other.R && G == other.G && B == other.B;

        public override bool Equals(object? obj) => obj is ThemeColor other && Equals(other);

        public override int GetHashCode() => (R << 16) | (G << 8) | B;

        public override string ToString() => ToHex();

        private static double Channel(byte value)
        {
            double c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }

    /// <summary>
    /// Bảng màu TP-Arch (ADR-0007, Quy chuẩn UI v2 — ADR-0017): xám trung tính + cam đỏ, hai chế độ. Nền 4 cấp: <see cref="Background"/> (0, nền palette)
    /// → <see cref="Surface"/> (1, nhóm) → <see cref="SurfaceAlt"/> (2, ô nhập / dòng chọn) → <see cref="Overlay"/> (3, chú thích / thông báo).
    /// Màu báo đi kèm nền dịu (*Soft) cho khung gợi ý / cảnh báo / lỗi. Một nguồn duy nhất: TPArch.UI.Themes.TpaPalette đọc từ đây.
    /// Test <c>ThemeColorsTests</c> kiểm tra độ tương phản.
    /// </summary>
    public sealed class ThemeColors
    {
        private ThemeColors(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Background = ThemeColor.Parse("#232323");
                Rail = ThemeColor.Parse("#1C1C1C");
                Surface = ThemeColor.Parse("#2E2E2E");
                SurfaceAlt = ThemeColor.Parse("#383838");
                Overlay = ThemeColor.Parse("#444444");
                Border = ThemeColor.Parse("#474747");
                Text = ThemeColor.Parse("#EDEDED");
                TextMuted = ThemeColor.Parse("#A8A8A8");
                Accent = ThemeColor.Parse("#F2603D");
                AccentSoft = ThemeColor.Parse("#352723");
                OnAccent = ThemeColor.Parse("#1A1A1A");
                Good = ThemeColor.Parse("#5BD16B");
                GoodSoft = ThemeColor.Parse("#22382A");
                Warn = ThemeColor.Parse("#F2B33D");
                WarnSoft = ThemeColor.Parse("#3A3222");
                Danger = ThemeColor.Parse("#F2685D");
                DangerSoft = ThemeColor.Parse("#3A2523");
                Info = ThemeColor.Parse("#6AA8F2");
                InfoSoft = ThemeColor.Parse("#22303F");
            }
            else
            {
                Background = ThemeColor.Parse("#F5F5F4");
                Rail = ThemeColor.Parse("#EBEBEA");
                Surface = ThemeColor.Parse("#FFFFFF");
                SurfaceAlt = ThemeColor.Parse("#E4E4E2");
                Overlay = ThemeColor.Parse("#FFFFFF");
                Border = ThemeColor.Parse("#D6D6D4");
                Text = ThemeColor.Parse("#1A1A1A");
                TextMuted = ThemeColor.Parse("#5E5E5E");
                Accent = ThemeColor.Parse("#BF4426");
                AccentSoft = ThemeColor.Parse("#F8EEEA");
                OnAccent = ThemeColor.Parse("#FFFFFF");
                Good = ThemeColor.Parse("#2E7D3A");
                GoodSoft = ThemeColor.Parse("#E3F1E5");
                Warn = ThemeColor.Parse("#9A6200");
                WarnSoft = ThemeColor.Parse("#FBF1DC");
                Danger = ThemeColor.Parse("#C42B2B");
                DangerSoft = ThemeColor.Parse("#FBE6E4");
                Info = ThemeColor.Parse("#2563EB");
                InfoSoft = ThemeColor.Parse("#EAF0FD");
            }
        }

        public static ThemeColors Dark { get; } = new ThemeColors(true);

        public static ThemeColors Light { get; } = new ThemeColors(false);

        public static ThemeColors For(bool dark) => dark ? Dark : Light;

        public bool IsDark { get; }

        public ThemeColor Background { get; }

        public ThemeColor Rail { get; }

        public ThemeColor Surface { get; }

        public ThemeColor SurfaceAlt { get; }

        public ThemeColor Overlay { get; }

        public ThemeColor Border { get; }

        public ThemeColor Text { get; }

        public ThemeColor TextMuted { get; }

        public ThemeColor Accent { get; }

        public ThemeColor AccentSoft { get; }

        public ThemeColor OnAccent { get; }

        public ThemeColor Good { get; }

        public ThemeColor GoodSoft { get; }

        public ThemeColor Warn { get; }

        public ThemeColor WarnSoft { get; }

        public ThemeColor Danger { get; }

        public ThemeColor DangerSoft { get; }

        public ThemeColor Info { get; }

        public ThemeColor InfoSoft { get; }
    }
}
