using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Thẻ nguồn trên mỗi đối tượng rời của bộ triển khai (TK6, ADR-0016) — ghi bằng XData ứng dụng <see cref="App"/>: mã bộ, hình, vai trò, cấu kiện nguồn (loại + Id),
    /// khóa nét (ổn định giữa các lần vẽ), vân tay hình học lúc tool vẽ. Vân tay khác lúc ⟳ = người dùng đã sửa tay → giữ lại. Thuần — test <c>RoomDeployTagTests</c>.
    /// </summary>
    public sealed class DeployTag
    {
        public const string App = "TPA_REPR";

        /// <summary>Phiên bản thẻ (đổi cấu trúc → tăng).</summary>
        public const string Version = "1";

        public string DeployId { get; set; } = string.Empty;

        public string View { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        public string SourceKind { get; set; } = string.Empty;

        public string SourceId { get; set; } = string.Empty;

        /// <summary>Khóa nét trong bộ: "&lt;hình&gt;/&lt;loại&gt;/&lt;thứ tự&gt;".</summary>
        public string Key { get; set; } = string.Empty;

        public string Fingerprint { get; set; } = string.Empty;

        /// <summary>
        /// Điểm mốc của nét lúc tool vẽ (góc trái dưới khung bao, toạ độ thật — 24/11): mọi nét của một hình lệch CÙNG một vectơ = người dùng dời nguyên hình (sắp bố cục).
        /// null = thẻ cũ / chưa ghi. Giá trị XData thứ 9 — bản cũ chỉ đọc 8 giá trị đầu.
        /// </summary>
        public Vector2? Ref { get; set; }

        /// <summary>Giá trị chuỗi để ghi XData (sau tên ứng dụng).</summary>
        public IReadOnlyList<string> ToValues() => Ref is Vector2 r
            ? new[] { Version, DeployId, View, Role, SourceKind, SourceId, Key, Fingerprint,
                r.X.ToString("R", CultureInfo.InvariantCulture) + ";" + r.Y.ToString("R", CultureInfo.InvariantCulture) }
            : new[] { Version, DeployId, View, Role, SourceKind, SourceId, Key, Fingerprint };

        /// <summary>Đọc lại từ chuỗi XData; sai dạng → null.</summary>
        public static DeployTag? FromValues(IReadOnlyList<string>? values)
        {
            if (values is null || values.Count < 8 || values[0] != Version || string.IsNullOrEmpty(values[1]))
            {
                return null;
            }

            return new DeployTag
            {
                DeployId = values[1],
                View = values[2],
                Role = values[3],
                SourceKind = values[4],
                SourceId = values[5],
                Key = values[6],
                Fingerprint = values[7],
                Ref = values.Count > 8 ? ParseRef(values[8]) : null,
            };
        }

        private static Vector2? ParseRef(string? text)
        {
            string[] parts = (text ?? string.Empty).Split(';');
            return parts.Length == 2
                && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y)
                ? new Vector2(x, y)
                : (Vector2?)null;
        }

        public DeployTag WithRef(Vector2? point)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.Ref = point;
            return copy;
        }

        public DeployTag WithFingerprint(string fingerprint)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.Fingerprint = fingerprint ?? string.Empty;
            return copy;
        }
    }

    /// <summary>Vân tay hình học (chuỗi): loại entity + layer + số làm tròn 0,1 mm + chữ.</summary>
    public static class DeployFingerprint
    {
        public static string Of(string type, string layer, IEnumerable<double> numbers, string? text = null)
        {
            var sb = new StringBuilder();
            sb.Append(type ?? string.Empty).Append('|').Append(layer ?? string.Empty).Append('|');
            foreach (double n in numbers ?? Enumerable.Empty<double>())
            {
                sb.Append(Math.Round(n, 1).ToString("0.0", CultureInfo.InvariantCulture)).Append(',');
            }

            sb.Append('|').Append(text ?? string.Empty);
            return Hash(sb.ToString());
        }

        /// <summary>Băm FNV-1a 64 bit → 16 ký tự hex.</summary>
        public static string Hash(string value)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in value ?? string.Empty)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }

            return hash.ToString("X16", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Lớp vẽ theo vai trò nét (TK10 — phân cấp nét in rõ: cắt đậm, nhìn trung bình, hatch / dim / trục mảnh).</summary>
    public sealed class DeployLayerStyle
    {
        public DeployLayerStyle(string name, short color, int lineWeight, string linetype, short previousColor = 0)
        {
            Name = name;
            Color = color;
            LineWeight = lineWeight;
            Linetype = linetype;
            PreviousColor = previousColor;
        }

        /// <summary>Màu mặc định cũ (bản trước) — layer còn đúng màu cũ thì đổi sang màu mới; người dùng đã đổi màu thì giữ.</summary>
        public short PreviousColor { get; }

        public string Name { get; }

        public short Color { get; }

        /// <summary>Nét in (1/100 mm).</summary>
        public int LineWeight { get; }

        /// <summary>Kiểu nét; rỗng = liền.</summary>
        public string Linetype { get; }
    }

    public static class DeployLayers
    {
        public const string Hatch = "hatch";

        public const string Dim = "dim";

        public const string Text = "text";

        /// <summary>Ký hiệu (hướng nhìn, trích đoạn): nét vẽ block trên layer ký hiệu (A_Symbol / A_Room).</summary>
        public const string Symbol = "symbol";

        /// <summary>Vai trò nét theo loại cấu kiện (24/11 — "Layer chưa đúng theo thiết lập"): sàn / dầm / cột (A_Structure slab), cửa (A_Door and Window), tag phòng.</summary>
        public const string Slab = "slab";

        public const string Beam = "beam";

        public const string Column = "column";

        public const string Door = "door";

        public const string Room = "room";

        public static readonly DeployLayerStyle CutStyle = new DeployLayerStyle("TPA_TK_CAT", 7, 50, string.Empty);

        private static readonly Dictionary<string, DeployLayerStyle> Styles = new Dictionary<string, DeployLayerStyle>(StringComparer.Ordinal)
        {
            [nameof(DeployStroke.Cut)] = CutStyle,
            [nameof(DeployStroke.Outline)] = new DeployLayerStyle("TPA_TK_BAO", 7, 35, string.Empty),
            [nameof(DeployStroke.Visible)] = new DeployLayerStyle("TPA_TK_NHIN", 4, 25, string.Empty),
            [nameof(DeployStroke.Thin)] = new DeployLayerStyle("TPA_TK_MANH", 8, 13, string.Empty),
            [nameof(DeployStroke.Hidden)] = new DeployLayerStyle("TPA_TK_KHUAT", 8, 18, "HIDDEN"),
            [nameof(DeployStroke.Furniture)] = new DeployLayerStyle("TPA_TK_NOITHAT", 8, 18, string.Empty, previousColor: 6), // TK13: nội thất xám, không nổi hơn tường
            [nameof(DeployStroke.Axis)] = new DeployLayerStyle("TPA_TK_TRUC", 1, 13, "CENTER"),
            [nameof(DeployStroke.Frame)] = new DeployLayerStyle(DeployFrameSettings.DefaultLayer, 8, 18, "DASHED"),
            [Hatch] = new DeployLayerStyle("TPA_TK_HATCH", 8, 9, string.Empty),
            [Dim] = new DeployLayerStyle("TPA_TK_DIM", 8, 13, string.Empty, previousColor: 3), // TK13: dim dịu (xám)
            [Text] = new DeployLayerStyle("TPA_TK_CHU", 7, 18, string.Empty, previousColor: 2),
            [Symbol] = new DeployLayerStyle("TPA_TK_KYHIEU", 56, 9, string.Empty),
            [Slab] = new DeployLayerStyle("TPA_TK_SAN", 6, 50, string.Empty), // chỉ khi bản vẽ chưa có bảng layer công ty
            [Beam] = new DeployLayerStyle("TPA_TK_DAM", 6, 50, string.Empty),
            [Column] = new DeployLayerStyle("TPA_TK_COT", 6, 50, string.Empty),
            [Door] = new DeployLayerStyle("TPA_TK_CUA", 5, 25, string.Empty),
            [Room] = new DeployLayerStyle("TPA_TK_PHONG", 56, 9, string.Empty),
        };

        /// <summary>
        /// Vai trò nét → layer trong ⚙ Tiêu chuẩn (bảng layer công ty, 07/11): bản vẽ có layer đó thì nét triển khai vẽ lên layer chuẩn; chưa có (bản vẽ cũ) → layer
        /// TPA_TK_* ở trên.
        /// </summary>
        private static readonly Dictionary<string, string> SettingsLayers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [nameof(DeployStroke.Cut)] = Settings.LayerIds.WallEdge,
            [nameof(DeployStroke.Outline)] = Settings.LayerIds.WallEdge,
            [nameof(DeployStroke.Visible)] = Settings.LayerIds.Seen,
            [nameof(DeployStroke.Thin)] = Settings.LayerIds.Illustrator,
            [nameof(DeployStroke.Hidden)] = Settings.LayerIds.Hidden,
            [nameof(DeployStroke.Furniture)] = Settings.LayerIds.Furniture,
            [nameof(DeployStroke.Axis)] = Settings.LayerIds.WallAxis,
            [Hatch] = Settings.LayerIds.WallHatch,
            [Dim] = Settings.LayerIds.Dim,
            [Text] = Settings.LayerIds.Text,
            [Symbol] = Settings.LayerIds.WallTag,
            [nameof(DeployStroke.Frame)] = Settings.LayerIds.Border, // viền = đường bao (A_Border); nét đứt bao phòng có layer riêng thì theo nó
            [Slab] = Settings.LayerIds.Slab,
            [Beam] = Settings.LayerIds.Beam,
            [Column] = Settings.LayerIds.Column,
            [Door] = Settings.LayerIds.Door,
            [Room] = Settings.LayerIds.Room,
        };

        /// <summary>Id layer chuẩn cho vai trò (null = không có, dùng layer TPA_TK_*).</summary>
        public static string? SettingsLayerFor(string role) => SettingsLayers.TryGetValue(role ?? string.Empty, out string? id) ? id : null;

        public static DeployLayerStyle For(DeployStroke stroke) => Styles[stroke.ToString()];

        public static DeployLayerStyle For(string role) => Styles.TryGetValue(role ?? string.Empty, out DeployLayerStyle? style) ? style : Styles[Text];

        /// <summary>Mọi lớp (để tạo trước).</summary>
        public static IEnumerable<DeployLayerStyle> All => Styles.Values;
    }
}
