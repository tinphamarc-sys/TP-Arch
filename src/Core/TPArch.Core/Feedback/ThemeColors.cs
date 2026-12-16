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

        /// <summary>Pha màu: <paramref name="t"/> = 0 → <paramref name="from"/>, 1 → <paramref name="to"/> (vd. nền dịu = màu nhóm 14 % trên Surface).</summary>
        public static ThemeColor Mix(ThemeColor from, ThemeColor to, double t)
        {
            double k = t < 0 ? 0 : (t > 1 ? 1 : t);
            return new ThemeColor(Blend(from.R, to.R, k), Blend(from.G, to.G, k), Blend(from.B, to.B, k));
        }

        public string ToHex() => "#" + R.ToString("X2", CultureInfo.InvariantCulture) + G.ToString("X2", CultureInfo.InvariantCulture) + B.ToString("X2", CultureInfo.InvariantCulture);

        public bool Equals(ThemeColor other) => R == other.R && G == other.G && B == other.B;

        public override bool Equals(object? obj) => obj is ThemeColor other && Equals(other);

        public override int GetHashCode() => (R << 16) | (G << 8) | B;

        public override string ToString() => ToHex();

        private static byte Blend(byte a, byte b, double t) => (byte)Math.Round(a + ((b - a) * t), MidpointRounding.AwayFromZero);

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
        private ThemeColors(string id)
        {
            Id = id;
            IsDark = id != ThemeIds.Light;
            if (id == ThemeIds.GitHub)
            {
                // Tông giao diện tối của trang web GitHub (bảng màu Primer "dark" — người dùng chốt 15/12, thay tông AutoCAD xanh xám): nền #0D1117, thanh trên cùng
                // #010409, khung #161B22, nút / ô #21262D, viền #30363D, chữ #E6EDF3 / #9198A1, màu báo xanh lá / vàng / đỏ / xanh dương của GitHub.
                // Màu nhấn GIỮ cam TP-Arch #F2603D (người dùng chọn giữ cam) — trên nền gần đen vẫn đọc rõ (≥ 4,5:1).
                Background = ThemeColor.Parse("#0D1117");
                Rail = ThemeColor.Parse("#010409");
                Surface = ThemeColor.Parse("#161B22");
                SurfaceAlt = ThemeColor.Parse("#21262D");
                Overlay = ThemeColor.Parse("#1C2128");
                Border = ThemeColor.Parse("#30363D");
                Text = ThemeColor.Parse("#E6EDF3");
                TextMuted = ThemeColor.Parse("#9198A1");
                Accent = ThemeColor.Parse("#F2603D");
                AccentSoft = ThemeColor.Parse("#2D1D16");
                OnAccent = ThemeColor.Parse("#1A1A1A");
                Good = ThemeColor.Parse("#3FB950");
                GoodSoft = ThemeColor.Parse("#12261E");
                Warn = ThemeColor.Parse("#D29922");
                WarnSoft = ThemeColor.Parse("#272115");
                Danger = ThemeColor.Parse("#F85149");
                DangerSoft = ThemeColor.Parse("#25171C");
                Info = ThemeColor.Parse("#4493F8");
                InfoSoft = ThemeColor.Parse("#121D2F");
            }
            else if (IsDark)
            {
                Background = ThemeColor.Parse("#222326"); // 15/12 lượt 6: xám nghiêng lạnh một chút — cạnh nền xanh xám AutoCAD bớt "ám nâu"
                Rail = ThemeColor.Parse("#1B1C1F");
                Surface = ThemeColor.Parse("#2D2E32");
                SurfaceAlt = ThemeColor.Parse("#37383D");
                Overlay = ThemeColor.Parse("#434449");
                Border = ThemeColor.Parse("#46474D");
                Text = ThemeColor.Parse("#EDEDED");
                TextMuted = ThemeColor.Parse("#A8A8A8");
                Accent = ThemeColor.Parse("#F2603D");
                AccentSoft = ThemeColor.Parse("#33292A");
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

        public static ThemeColors Dark { get; } = new ThemeColors(ThemeIds.Dark);

        public static ThemeColors Light { get; } = new ThemeColors(ThemeIds.Light);

        /// <summary>Tông GitHub: nền tối như trang web GitHub (Primer dark), nhấn cam TP-Arch (người dùng 15/12).</summary>
        public static ThemeColors GitHub { get; } = new ThemeColors(ThemeIds.GitHub);

        public static ThemeColors For(bool dark) => dark ? Dark : Light;

        /// <summary>Bảng màu theo mã (<see cref="ThemeIds"/>); mã lạ / rỗng → tối.</summary>
        public static ThemeColors For(string? id) => ThemeIds.Normalize(id) switch
        {
            ThemeIds.Light => Light,
            ThemeIds.GitHub => GitHub,
            _ => Dark,
        };

        /// <summary>Mã theme (<see cref="ThemeIds"/>).</summary>
        public string Id { get; }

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

    /// <summary>
    /// Mã theme palette TP-Arch, lưu trong ui.json (<c>ShellPreferences.Theme</c>): Tối (xám, mặc định), GitHub (nền tối như trang web GitHub — 15/12; mã cũ "autocad"
    /// của bản 0.4.4 đọc thành GitHub), Sáng. Nút theme ở đầu palette đổi vòng Tối → GitHub → Sáng → Tối (<see cref="Next"/>).
    /// </summary>
    public static class ThemeIds
    {
        public const string Dark = "dark";

        public const string GitHub = "github";

        /// <summary>Mã theme xanh xám AutoCAD của bản 0.4.4 — đã thay bằng <see cref="GitHub"/>; ui.json cũ ghi mã này vẫn ra theme thứ ba.</summary>
        public const string LegacyAutoCad = "autocad";

        public const string Light = "light";

        /// <summary>Thứ tự vòng đổi theme.</summary>
        public static readonly string[] Cycle = { Dark, GitHub, Light };

        /// <summary>Mã chuẩn (chữ thường); mã lạ / rỗng → <see cref="Dark"/>.</summary>
        public static string Normalize(string? id)
        {
            string value = (id ?? string.Empty).Trim().ToLowerInvariant();
            if (value == LegacyAutoCad)
            {
                return GitHub;
            }

            return value == GitHub || value == Light ? value : Dark;
        }

        /// <summary>Theme kế tiếp trong vòng đổi.</summary>
        public static string Next(string? id)
        {
            int index = Array.IndexOf(Cycle, Normalize(id));
            return Cycle[(index + 1) % Cycle.Length];
        }

        /// <summary>Tên hiện cho người dùng: "Tối", "GitHub", "Sáng".</summary>
        public static string Title(string? id) => Normalize(id) switch
        {
            GitHub => "GitHub",
            Light => "Sáng",
            _ => "Tối",
        };
    }
}
