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

        /// <summary>
        /// Ghi chú vật liệu (Multileader, 25/11): điểm chấm + chữ tool đặt lần trước (<see cref="DeployNoteRules.Memory"/>) — lần vẽ sau nhận ra người dùng đã dời đầu chấm / sửa chữ
        /// chưa. Rỗng = không phải ghi chú. Giá trị XData thứ 10 (thứ 9 = <see cref="Ref"/>, có thể rỗng).
        /// </summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>
        /// Chữ ký đầu vào lúc vẽ (<see cref="DeployItemSignature"/> + "/thứ tự/số đối tượng") — lần vẽ sau trùng và đối tượng chưa sửa → giữ nguyên. Rỗng = bộ cũ.
        /// Giá trị XData thứ 11.
        /// </summary>
        public string Sig { get; set; } = string.Empty;

        /// <summary>Giá trị chuỗi để ghi XData (sau tên ứng dụng).</summary>
        public IReadOnlyList<string> ToValues()
        {
            var values = new List<string> { Version, DeployId, View, Role, SourceKind, SourceId, Key, Fingerprint };
            if (Ref.HasValue || Note.Length > 0 || Sig.Length > 0)
            {
                values.Add(Ref is Vector2 r ? r.X.ToString("R", CultureInfo.InvariantCulture) + ";" + r.Y.ToString("R", CultureInfo.InvariantCulture) : string.Empty);
            }

            if (Note.Length > 0 || Sig.Length > 0)
            {
                values.Add(Note);
            }

            if (Sig.Length > 0)
            {
                values.Add(Sig);
            }

            return values;
        }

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
                Note = values.Count > 9 ? values[9] ?? string.Empty : string.Empty,
                Sig = values.Count > 10 ? values[10] ?? string.Empty : string.Empty,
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

        public DeployTag WithDeploy(string deployId)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.DeployId = deployId ?? string.Empty;
            return copy;
        }

        /// <summary>Mặt cắt đổi tên (<see cref="DeployRenames"/>): cùng món, khóa hình mới.</summary>
        public DeployTag WithView(string view, string key)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.View = view ?? string.Empty;
            copy.Key = key ?? string.Empty;
            return copy;
        }

        public DeployTag WithRef(Vector2? point)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.Ref = point;
            return copy;
        }

        public DeployTag WithNote(string? note)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.Note = note ?? string.Empty;
            return copy;
        }

        public DeployTag WithSig(string? signature)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.Sig = signature ?? string.Empty;
            return copy;
        }

        public DeployTag WithFingerprint(string fingerprint)
        {
            var copy = (DeployTag)MemberwiseClone();
            copy.Fingerprint = fingerprint ?? string.Empty;
            return copy;
        }
    }

    /// <summary>
    /// Ghi chú vật liệu mặt cắt giữ điểm bắt (25/11 — người dùng: "người dùng có thể move tự do, tool cũng có chức năng tự động giữ điểm bắt của leader giống kí hiệu trích đoạn
    /// nhưng không được ràng buộc tuyệt đối"). Ghi chú người dùng đã sửa (dời chữ / đầu chấm / sửa chữ) gặp lần vẽ lại: CHỖ CHỮ luôn giữ; đầu chấm đi theo cấu kiện (điểm mới)
    /// trừ khi người dùng đã tự dời đầu chấm khỏi chỗ tool đặt lần trước; chữ theo dữ liệu mới trừ khi người dùng đã sửa chữ.
    /// </summary>
    public static class DeployNoteRules
    {
        /// <summary>Đầu leader: chấm tròn (mặc định, như ký hiệu trích đoạn), mũi tên, gạch chéo, không đầu.</summary>
        public const string ArrowDot = "";

        public const string ArrowClosed = "arrow";

        public const string ArrowTick = "tick";

        public const string ArrowNone = "none";

        /// <summary>Dáng leader: rỗng = tự (trần / sàn vuông góc, tường thẳng); thẳng; gãy vuông góc.</summary>
        public const string ShapeAuto = "";

        public const string ShapeStraight = "straight";

        public const string ShapeSquare = "square";

        /// <summary>Đầu leader đang dùng (chưa đặt = chấm tròn).</summary>
        public static string ArrowOf(DeployNoteSetting? setting) => setting?.Arrow ?? ArrowDot;

        /// <summary>Dáng leader thật của ghi chú loại <paramref name="kind"/> (tự: tường thẳng, trần / sàn vuông góc).</summary>
        public static string ShapeOf(DeployNoteSetting? setting, string kind) =>
            setting?.Shape is string shape && shape.Length > 0 ? shape : kind == RoomDeployRules.NoteWall ? ShapeStraight : ShapeSquare;

        /// <summary>Khóa thiết lập ghi chú: "&lt;hình&gt;/&lt;ghi chú&gt;".</summary>
        public static string Key(string view, string id) => (view ?? string.Empty) + "/" + (id ?? string.Empty);

        /// <summary>Tên block mũi tên AutoCAD cho đầu leader (rỗng = mũi tên đặc mặc định).</summary>
        public static string ArrowBlock(string arrow) => arrow == ArrowClosed ? string.Empty : arrow == ArrowTick ? "_ARCHTICK" : arrow == ArrowNone ? "_NONE" : "_DOT";

        /// <summary>Chuỗi nhớ: điểm chấm (toạ độ thật) + chữ tool đặt.</summary>
        public static string Memory(Vector2 anchor, string text) =>
            anchor.X.ToString("R", CultureInfo.InvariantCulture) + ";" + anchor.Y.ToString("R", CultureInfo.InvariantCulture) + ";" + (text ?? string.Empty);

        public static bool TryRead(string? memory, out Vector2 anchor, out string text)
        {
            anchor = Vector2.Zero;
            text = string.Empty;
            string[] parts = (memory ?? string.Empty).Split(new[] { ';' }, 3);
            if (parts.Length < 3
                || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y))
            {
                return false;
            }

            anchor = new Vector2(x, y);
            text = parts[2];
            return true;
        }

        /// <summary>
        /// Đầu chấm + chữ mới cho ghi chú người dùng đã sửa: <paramref name="arrow"/> / <paramref name="text"/> = đang có trên bản vẽ; <paramref name="memory"/> = lần tool vẽ trước
        /// (không đọc được → giữ nguyên hết). Đầu chấm lệch chỗ tool đặt quá <paramref name="tolerance"/> = người dùng đã dời → giữ.
        /// </summary>
        public static (Vector2 Arrow, string Text) Follow(Vector2 arrow, string text, string? memory, Vector2 newAnchor, string newText, double tolerance)
        {
            if (!TryRead(memory, out Vector2 placed, out string placedText))
            {
                return (arrow, text ?? string.Empty);
            }

            Vector2 nextArrow = (arrow - placed).Length <= Math.Max(tolerance, 1e-6) ? newAnchor : arrow;
            string nextText = string.Equals((text ?? string.Empty).Trim(), placedText.Trim(), StringComparison.Ordinal) ? newText ?? string.Empty : text ?? string.Empty;
            return (nextArrow, nextText);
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

        /// <summary>Len chân tường / phào (mặt bằng: polyline sửa được; mặt cắt: nét len / phào).</summary>
        public const string Skirting = "skirting";

        public const string Cornice = "cornice";

        /// <summary>Trần nâng cao (spec deploy-components "Trần nâng cao" câu 5): mép giật cấp, khe rèm, khe LED — polyline sửa được trên mặt bằng.</summary>
        public const string CeilingStep = "ceiling-step";

        public const string CeilingCurtain = "ceiling-curtain";

        public const string CeilingLed = "ceiling-led";

        /// <summary>Thiết bị điện (dây LED trong gờ hắt trên mặt cắt — người dùng 29/11 "dùng layer thiết bị điện theo tiêu chuẩn").</summary>
        public const string Elec = "elec";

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
            [Skirting] = new DeployLayerStyle("A_Len", 30, 13, string.Empty), // bản vẽ chưa có dòng len trong bảng layer → vẫn đúng tên chuẩn
            [Cornice] = new DeployLayerStyle("A_Phao", 40, 13, string.Empty),
            [CeilingStep] = new DeployLayerStyle("A_Tran_GiatCap", 150, 18, string.Empty),
            // 30/11 (người dùng): mọi layer trần CÙNG MÀU giật cấp (vẫn tách layer); màu mặc định cũ 161 / 2 tự đổi sang.
            [CeilingCurtain] = new DeployLayerStyle("A_Tran_KheRem", 150, 13, string.Empty, previousColor: 161),
            [CeilingLed] = new DeployLayerStyle("A_Tran_LED", 150, 13, "DASHED", previousColor: 2),
            [Elec] = new DeployLayerStyle("A_Elec", 13, 15, string.Empty),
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
            [Skirting] = Settings.LayerIds.Skirting,
            [Cornice] = Settings.LayerIds.Cornice,
            [CeilingStep] = Settings.LayerIds.CeilingStep,
            [CeilingCurtain] = Settings.LayerIds.CeilingCurtain,
            [CeilingLed] = Settings.LayerIds.CeilingLed,
            [Elec] = Settings.LayerIds.Elec,
        };

        /// <summary>Id layer chuẩn cho vai trò (null = không có, dùng layer TPA_TK_*).</summary>
        public static string? SettingsLayerFor(string role) => SettingsLayers.TryGetValue(role ?? string.Empty, out string? id) ? id : null;

        public static DeployLayerStyle For(DeployStroke stroke) => Styles[stroke.ToString()];

        public static DeployLayerStyle For(string role) => Styles.TryGetValue(role ?? string.Empty, out DeployLayerStyle? style) ? style : Styles[Text];

        /// <summary>Mọi lớp (để tạo trước).</summary>
        public static IEnumerable<DeployLayerStyle> All => Styles.Values;
    }
}
