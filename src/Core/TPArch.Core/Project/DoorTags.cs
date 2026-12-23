using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;

using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Cách hiện ký hiệu cửa (V8b, người dùng chốt 09/12 — spec <c>docs/specs/project/annotate-free.md</c> mục 2b): tỷ lệ, mẫu, ẩn / hiện dòng kích thước + cao độ. Một bản CHUNG
    /// cho cả bản vẽ (ký hiệu Đồng bộ theo nó) + bản riêng trên từng ký hiệu Riêng.
    /// </summary>
    [DataContract]
    public sealed class DoorTagLook
    {
        public DoorTagLook()
        {
            SetDefaults();
        }

        /// <summary>Mẫu số tỷ lệ (100 = 1/100); 0 = mặc định 1/100 (<see cref="DoorTagRules.DefaultScale"/> — người dùng chốt 09/12).</summary>
        [DataMember(Name = "scale", Order = 1, EmitDefaultValue = false)]
        public double Scale { get; set; }

        /// <summary>Mã mẫu ký hiệu (<see cref="DoorTagRules.StandardSymbol"/> hoặc một mẫu của tool <see cref="TagSymbolRules.PresetIds"/>).</summary>
        [DataMember(Name = "symbol", Order = 2)]
        public string Symbol { get; set; } = null!;

        [DataMember(Name = "size", Order = 3)]
        public bool ShowSize { get; set; }

        [DataMember(Name = "level", Order = 4)]
        public bool ShowLevel { get; set; }

        public DoorTagLook Clone() => new DoorTagLook { Scale = Scale, Symbol = Symbol, ShowSize = ShowSize, ShowLevel = ShowLevel };

        public bool SameAs(DoorTagLook? other) =>
            other != null && Math.Abs(Scale - other.Scale) < 1e-9 && Symbol == other.Symbol && ShowSize == other.ShowSize && ShowLevel == other.ShowLevel;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Symbol = DoorTagRules.NormalizeSymbol(Symbol);

        private void SetDefaults()
        {
            Symbol = DoorTagRules.StandardSymbol;
            ShowSize = true;
            ShowLevel = true;
        }
    }

    /// <summary>
    /// Dữ liệu trên MỘT ký hiệu cửa (XRecord của bản chèn): cửa nó ghi, cách hiện riêng (nếu đã sửa), chữ tool ghi lần trước (chữ người dùng sửa tay khác chữ này → tool không ghi đè —
    /// AGENTS mục 29).
    /// </summary>
    [DataContract]
    public sealed class DoorTagLink
    {
        public DoorTagLink()
        {
            SetDefaults();
        }

        /// <summary>Mã ô cửa ở bản vẽ này: cửa tool = mã ô cửa; cửa xref = mã ở file tổng (có hậu tố bản chèn).</summary>
        [DataMember(Name = "door", Order = 1)]
        public string DoorId { get; set; } = null!;

        /// <summary>Cửa tool vẽ ở bản vẽ này: handle tường chứa cửa (bộ theo dõi nhận ra tường vừa sửa); 0 = cửa xref.</summary>
        [DataMember(Name = "wall", Order = 2, EmitDefaultValue = false)]
        public long WallHandle { get; set; }

        /// <summary>Đã sửa: dùng <see cref="Look"/> của chính nó; false = theo cách hiện chung của bản vẽ.</summary>
        [DataMember(Name = "own", Order = 3, EmitDefaultValue = false)]
        public bool Own { get; set; }

        [DataMember(Name = "look", Order = 4, EmitDefaultValue = false)]
        public DoorTagLook? Look { get; set; }

        /// <summary>Chữ tool ghi lần trước theo tên thuộc tính.</summary>
        [DataMember(Name = "written", Order = 5)]
        public Dictionary<string, string> Written { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            DoorId ??= string.Empty;
            Written = new Dictionary<string, string>(Written ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        }

        private void SetDefaults()
        {
            DoorId = string.Empty;
            Written = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Số liệu của cửa cần ghi lên ký hiệu.</summary>
    public sealed class DoorTagValues
    {
        public DoorTagValues(string code, double width, double height, double sill)
        {
            Code = (code ?? string.Empty).Trim();
            Width = width;
            Height = height;
            Sill = sill;
        }

        public string Code { get; }

        public double Width { get; }

        public double Height { get; }

        public double Sill { get; }
    }

    /// <summary>Một dòng chữ (thuộc tính) của ký hiệu, toạ độ mm giấy trong block.</summary>
    public sealed class DoorTagRow
    {
        public string Tag { get; set; } = string.Empty;

        public string Prompt { get; set; } = string.Empty;

        public double Height { get; set; }

        public double WidthFactor { get; set; } = 1;

        /// <summary>Điểm căn: giữa đường chân chữ (<see cref="Baseline"/>) hoặc giữa chữ.</summary>
        public Vector2 Anchor { get; set; }

        public bool Baseline { get; set; }

        /// <summary>Chữ mẫu khi dựng block (ATTDEF).</summary>
        public string Sample { get; set; } = string.Empty;

        /// <summary>Bề rộng chữ tối đa (mm giấy) để nằm trong vòng tròn; chữ dài hơn → tool co hệ số rộng (người dùng 09/12: "3150x1500" tràn vòng). 0 = không giới hạn.</summary>
        public double MaxWidth { get; set; }
    }

    /// <summary>Hình ký hiệu cửa trong block, mm giấy (bản chèn có tỷ lệ = mẫu số tỷ lệ bản vẽ — AGENTS mục 31).</summary>
    public sealed class DoorTagShape
    {
        /// <summary>Khóa hình — phần riêng của tên block (cùng khóa = cùng block).</summary>
        public string Key { get; set; } = string.Empty;

        public double CircleRadius { get; set; }

        /// <summary>Che nền phía sau (wipeout) trong vòng tròn — như block mẫu công ty.</summary>
        public bool Wipeout { get; set; }

        public List<Vector2> Outline { get; } = new List<Vector2>();

        public List<double> Bulges { get; } = new List<double>();

        public double EllipseA { get; set; }

        public double EllipseB { get; set; }

        public List<Segment2> Dividers { get; } = new List<Segment2>();

        public List<DoorTagRow> Rows { get; } = new List<DoorTagRow>();

        /// <summary>Nửa chiều cao ký hiệu (mm giấy) — đặt tâm ký hiệu cách mặt tường.</summary>
        public double HalfHeight { get; set; }
    }

    /// <summary>
    /// Ký hiệu cửa quét chọn (V8b — người dùng 09/12: "nút tag cửa: chọn nút, quét chọn qua các cửa, tool tự tạo ra kí hiệu cửa như trong ảnh, kí hiệu trong file cad mẫu, có minitab
    /// điều chỉnh, có thể chỉnh tỉ lệ tự do, đúng quy chuẩn nét tỉ lệ"). Thuần — test <c>DoorTagsTests</c>.
    /// </summary>
    public static class DoorTagRules
    {
        /// <summary>Mẫu chuẩn = block "Ky hieu cua" của công ty người dùng (KIMTON_T3.dwg): tròn Ø12 mm giấy che nền, 2 vạch, mã 2,5 / kích thước + cao độ 1,8, chữ hẹp 0,8.</summary>
        public const string StandardSymbol = "cua-chuan";

        /// <summary>Tiền tố tên gốc block ký hiệu cửa (loại "TPA_TAG_" — đổi theo mã dự án).</summary>
        public const string BlockPrefix = "TPA_TAG_CUA_";

        public const string LinkType = "tpa.doortag";

        public const string LookType = "tpa.doortaglook";

        /// <summary>NOD chứa cách hiện chung.</summary>
        public const string NodKey = "TPA_DOOR_TAG_LOOK";

        /// <summary>XData đánh dấu bản chèn ký hiệu cửa (nhận ra nhanh lúc chọn, không đọc XRecord).</summary>
        public const string XDataApp = "TPA_DOORTAG";

        public const string TagCode = "MA";

        public const string TagSize = "KICHTHUOC";

        public const string TagLevel = "CAODO";

        /// <summary>
        /// Người dùng chốt 09/12 (lượt 2, ảnh W301): "giảm đồng bộ kích thước — mặc định 1/100 chữ mã 200, kích thước và cote bậu 150" → mã cao 2 mm giấy, hai dòng dưới 1,5;
        /// cả hình thu đều theo hệ số <see cref="Shrink"/> = 0,8 so với block mẫu (Ø12 → Ø9,6, vạch ±1,5 → ±1,2).
        /// </summary>
        public const double CodeHeight = 2;

        public const double SubHeight = 1.5;

        public const double WidthFactor = 0.8;

        /// <summary>Hệ số thu so với block mẫu "Ky hieu cua" (Ø12, chữ 2,5 / 1,8).</summary>
        public const double Shrink = 0.8;

        public const double Radius = 6 * Shrink;

        /// <summary>Hệ số rộng nhỏ nhất khi co chữ dài cho vừa vòng.</summary>
        public const double MinWidthFactor = 0.4;

        /// <summary>Tỷ lệ mặc định ban đầu (người dùng 09/12: "mặc định tool ban đầu để 1/100").</summary>
        public const double DefaultScale = 100;

        /// <summary>Tỷ lệ bấm sẵn trên mini panel (người dùng 09/12: 1/10, 20, 25, 50, 100, 200); ô gõ vẫn tự do.</summary>
        public static IReadOnlyList<double> ScalePresets { get; } = new double[] { 10, 20, 25, 50, 100, 200 };

        public static readonly EnvelopeSerializer<DoorTagLink> Links = new EnvelopeSerializer<DoorTagLink>(LinkType, 1);

        public static readonly EnvelopeSerializer<DoorTagLook> Looks = new EnvelopeSerializer<DoorTagLook>(LookType, 1);

        public static bool IsLink(DataEnvelope? envelope) => envelope != null && envelope.Type == LinkType;

        /// <summary>Các mẫu chọn được trên mini panel: mẫu chuẩn rồi các mẫu tag của tool.</summary>
        public static IReadOnlyList<string> Symbols { get; } = new[] { StandardSymbol }.Concat(TagSymbolRules.PresetIds).ToList();

        public static string NormalizeSymbol(string? symbol) => symbol != null && Symbols.Contains(symbol) ? symbol : StandardSymbol;

        public static string SymbolName(string? symbol)
        {
            string id = NormalizeSymbol(symbol);
            return id == StandardSymbol ? "Tròn 3 dòng (mẫu công ty)" : TagSymbolRules.Preset(id).Name;
        }

        /// <summary>Cách hiện của một ký hiệu: đã sửa → của nó, chưa sửa → chung.</summary>
        public static DoorTagLook Effective(DoorTagLink? link, DoorTagLook? shared) =>
            (link?.Own == true && link.Look != null ? link.Look : shared ?? new DoorTagLook()).Clone();

        /// <summary>
        /// Người dùng vừa sửa ký hiệu này → từ đây nó giữ cách hiện của chính nó (23/12 — bỏ nút gạt Đồng bộ | Riêng: sửa chỉ đổi ký hiệu đang chọn). Lần đầu chép cách đang thấy, cỡ =
        /// cỡ thật trên bản vẽ (<paramref name="scale"/>, kể cả đã SCALE tay). Trả cách hiện để sửa tiếp.
        /// </summary>
        public static DoorTagLook MakeOwn(DoorTagLink link, DoorTagLook? shared, double scale)
        {
            if (!link.Own || link.Look is null)
            {
                link.Look = Effective(link, shared);
                link.Look.Scale = scale > 1e-9 ? scale : ScaleOf(link.Look);
                link.Own = true;
            }

            return link.Look;
        }

        /// <summary>Mẫu số tỷ lệ thật: tỷ lệ riêng / chung; chưa đặt / không hợp lệ → <see cref="DefaultScale"/> (1/100).</summary>
        public static double ScaleOf(DoorTagLook? look)
        {
            double scale = look?.Scale ?? 0;
            return scale > 0 && !double.IsInfinity(scale) && !double.IsNaN(scale) ? scale : DefaultScale;
        }

        /// <summary>
        /// Hệ số rộng để chữ rộng <paramref name="measured"/> (đo ở hệ số <paramref name="current"/>) vừa <paramref name="room"/>: không vượt hệ số chuẩn của dòng, không dưới
        /// <see cref="MinWidthFactor"/>. room ≤ 0 → giữ hệ số chuẩn.
        /// </summary>
        public static double FitWidthFactor(double standard, double current, double measured, double room)
        {
            if (room <= 0 || measured <= 0 || current <= 0)
            {
                return standard;
            }

            double natural = measured / current; // bề rộng ở hệ số 1
            return Math.Max(MinWidthFactor, Math.Min(standard, room / natural));
        }

        /// <summary>Gõ tỷ lệ trên panel: "100", "1/100", "1:75" → 100 / 75; sai → null.</summary>
        public static double? ParseScale(string? text)
        {
            string s = (text ?? string.Empty).Trim().Replace(" ", string.Empty).Replace(',', '.');
            int cut = s.IndexOfAny(new[] { '/', ':' });
            if (cut >= 0)
            {
                if (s.Substring(0, cut) != "1")
                {
                    return null;
                }

                s = s.Substring(cut + 1);
            }

            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 1 && v <= 10000 ? v : (double?)null;
        }

        public static string ScaleText(double scale) => "1/" + scale.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>Kích thước "rộng x cao" (mm, như mẫu "980x2400").</summary>
        public static string SizeText(double width, double height) => Number(width) + "x" + Number(height);

        /// <summary>
        /// Cao độ bậu so với sàn viết kiểu cos theo mét (người dùng chốt 09/12 câu 2): 0 → "±0.000", 900 → "+0.900", −450 → "-0.450".
        /// </summary>
        public static string LevelText(double sill)
        {
            double m = Math.Round(sill) / 1000.0;
            if (Math.Abs(m) < 0.0005)
            {
                return "±0.000";
            }

            return (m > 0 ? "+" : "-") + Math.Abs(m).ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>Chữ của từng thuộc tính cho cửa <paramref name="values"/> theo hình <paramref name="shape"/> (thuộc tính không phải mã / kích thước / cao độ → rỗng).</summary>
        public static Dictionary<string, string> Texts(DoorTagShape shape, DoorTagValues values)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> keys = Keys(values);
            foreach (DoorTagRow row in shape?.Rows ?? new List<DoorTagRow>())
            {
                result[row.Tag] = row.Tag == TagCode ? values.Code
                    : row.Tag == TagSize ? SizeText(values.Width, values.Height)
                    : row.Tag == TagLevel ? LevelText(values.Sill)
                    : keys.TryGetValue(row.Tag.ToLowerInvariant(), out string? text) ? text : string.Empty;
            }

            return result;
        }

        /// <summary>
        /// Chữ cần ghi lên ký hiệu: chữ tính từ cửa, TRỪ thuộc tính người dùng đã sửa tay (chữ hiện khác chữ tool ghi lần trước) — giữ nguyên (AGENTS mục 29). Chỉ trả thuộc tính
        /// phải đổi; rỗng = không có gì đổi.
        /// </summary>
        public static Dictionary<string, string> Changes(IReadOnlyDictionary<string, string> wanted, IReadOnlyDictionary<string, string> current, IReadOnlyDictionary<string, string>? written)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> pair in wanted)
            {
                current.TryGetValue(pair.Key, out string? now);
                if (string.Equals(now ?? string.Empty, pair.Value, StringComparison.Ordinal))
                {
                    continue;
                }

                if (written != null && written.TryGetValue(pair.Key, out string? before) && now != null && !string.Equals(now, before, StringComparison.Ordinal))
                {
                    continue; // người dùng đã gõ chữ khác chữ tool ghi → giữ
                }

                result[pair.Key] = pair.Value;
            }

            return result;
        }

        /// <summary>Hình ký hiệu theo cách hiện (mm giấy).</summary>
        public static DoorTagShape Shape(DoorTagLook? look)
        {
            DoorTagLook l = look ?? new DoorTagLook();
            string symbol = NormalizeSymbol(l.Symbol);
            return symbol == StandardSymbol ? Standard(l.ShowSize, l.ShowLevel) : FromPreset(symbol, l.ShowSize, l.ShowLevel);
        }

        /// <summary>Tên gốc block của hình (chỉ chữ in hoa, số, "-", "_").</summary>
        public static string BlockName(DoorTagShape shape) => BlockPrefix + (shape?.Key ?? "X");

        /// <summary>
        /// Chỗ đặt ký hiệu cho các cửa <paramref name="wanted"/> (mã ô cửa) — luật tag cửa đã duyệt (<see cref="AnnotationRules.OpeningTags"/>: tâm ô cửa, phía không mở cánh,
        /// tường ngoài → vào trong nhà), mép ký hiệu hở mặt tường 0,5 × chữ. Ký hiệu luôn đứng thẳng (như bản chèn mẫu, góc 0).
        /// </summary>
        /// <param name="walls">Tường chứa cửa + tường quanh đó (để biết trong / ngoài nhà).</param>
        public static Dictionary<string, Vector2> Places(IReadOnlyList<Wall> walls, ICollection<string> wanted, DoorTagShape shape, double scale)
        {
            var result = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            if (walls is null || wanted is null || wanted.Count == 0 || shape is null)
            {
                return result;
            }

            double text = CodeHeight * scale;
            foreach (TagPlacement place in AnnotationRules.OpeningTags(walls, o => wanted.Contains(o.Id) ? "x" : string.Empty, text, shape.HalfHeight * scale))
            {
                if (place.Opening != null && !result.ContainsKey(place.Opening.Id))
                {
                    result[place.Opening.Id] = place.At;
                }
            }

            return result;
        }

        /// <summary>
        /// Mẫu chuẩn — block "Ky hieu cua" (Ø12, vạch y = ±1,5, chân chữ 2,04 / −0,96 / −3,96) thu đều × <see cref="Shrink"/>, chữ 2 / 1,5; bỏ dòng nào thì dồn lại cân trong vòng
        /// tròn. Khóa "CHUAN2" (bản thu nhỏ 09/12 — block "CHUAN-" cũ đổi sang bản này khi ⟳).
        /// </summary>
        public static DoorTagShape Standard(bool showSize, bool showLevel)
        {
            var shape = new DoorTagShape { Key = StandardKey + (showSize ? "K" : string.Empty) + (showLevel ? "C" : string.Empty) + "M", CircleRadius = Radius, Wipeout = true, HalfHeight = Radius };
            var subs = new List<(string Tag, string Prompt, string Sample)>();
            if (showSize)
            {
                subs.Add((TagSize, "Kích thước", "980x2400"));
            }

            if (showLevel)
            {
                subs.Add((TagLevel, "Cao độ", "±0.000"));
            }

            // Theo mẫu (× Shrink): chân mã cao hơn vạch trên 0,54; chữ dòng dưới cách vạch trên nó 0,66; vạch cách nhau 3.
            double step = 3 * Shrink;
            double firstDivider = subs.Count == 2 ? step / 2 : subs.Count == 1 ? -step / 6 : 0;
            if (subs.Count == 0)
            {
                shape.Rows.Add(Row(TagCode, "Mã", CodeHeight, -CodeHeight / 2, "D1"));
                return shape;
            }

            shape.Rows.Add(Row(TagCode, "Mã", CodeHeight, firstDivider + (0.54069 * Shrink), "D1"));
            double divider = firstDivider;
            foreach ((string tag, string prompt, string sample) in subs)
            {
                shape.Dividers.Add(Chord(divider));
                shape.Rows.Add(Row(tag, prompt, SubHeight, divider - (0.66 * Shrink) - SubHeight, sample));
                divider -= step;
            }

            return shape;
        }

        /// <summary>Khóa hình mẫu chuẩn (bản thu nhỏ 09/12).</summary>
        public const string StandardKey = "CHUAN2-";

        /// <summary>Khóa mẫu chuẩn bản đầu (Ø12, chữ 2,5 / 1,8) — ký hiệu còn dùng block này được đổi sang bản mới khi ⟳.</summary>
        public const string OldStandardKey = "CHUAN-";

        private static DoorTagRow Row(string tag, string prompt, double height, double baseline, string sample) => new DoorTagRow
        {
            Tag = tag, Prompt = prompt, Height = height, WidthFactor = WidthFactor, Anchor = new Vector2(0, baseline), Baseline = true, Sample = sample,
            MaxWidth = RoomAt(baseline, baseline + height),
        };

        /// <summary>Bề rộng trong vòng tròn cho dòng chữ từ <paramref name="bottom"/> tới <paramref name="top"/> (dây cung hẹp hơn), chừa mỗi bên 0,1 bán kính.</summary>
        private static double RoomAt(double bottom, double top)
        {
            double y = Math.Max(Math.Abs(bottom), Math.Abs(top));
            double half = Math.Sqrt(Math.Max(0, (Radius * Radius) - (y * y)));
            return Math.Max(0, 2 * (half - (0.1 * Radius)));
        }

        private static Segment2 Chord(double y)
        {
            double half = Math.Sqrt(Math.Max(0, (Radius * Radius) - (y * y)));
            return new Segment2(new Vector2(-half, y), new Vector2(half, y));
        }

        /// <summary>Mẫu tag của tool (bảng ký hiệu T3) dựng ở cỡ chữ 2,5 mm giấy theo chữ mẫu; dòng kích thước / cao độ bị tắt thì bỏ.</summary>
        private static DoorTagShape FromPreset(string id, bool showSize, bool showLevel)
        {
            TagSymbol symbol = TagSymbolRules.Preset(id).Clone().Normalize();
            symbol.Lines = symbol.Lines.Where(line =>
            {
                List<string> tokens = TagSymbolRules.Tokens(line);
                return (showSize || !(tokens.Contains("rong") || tokens.Contains("cao"))) && (showLevel || !tokens.Contains("caodo"));
            }).ToList();
            if (symbol.Lines.Count == 0)
            {
                symbol.Lines.Add("{ma}");
            }

            var sample = Keys(new DoorTagValues("D301", 1200, 2400, 900));
            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, TagSymbolRules.Rows(symbol, sample), CodeHeight);
            var shape = new DoorTagShape
            {
                Key = Clean(id) + "-" + (showSize ? "K" : string.Empty) + (showLevel ? "C" : string.Empty) + "M",
                CircleRadius = layout.CircleRadius,
                EllipseA = layout.EllipseA,
                EllipseB = layout.EllipseB,
                HalfHeight = layout.HalfHeight,
            };
            shape.Outline.AddRange(layout.Outline);
            shape.Bulges.AddRange(layout.Bulges);
            shape.Dividers.AddRange(layout.Dividers);
            foreach (TagRowLayout row in layout.Rows)
            {
                shape.Rows.Add(new DoorTagRow
                {
                    Tag = row.Tag, Prompt = row.Prompt, Height = row.Height, WidthFactor = 1, Anchor = row.Center, Baseline = false, Sample = row.Text,
                });
            }

            return shape;
        }

        /// <summary>Giá trị cho khoá mẫu <c>{ma} {rong} {cao} {caodo} {kichthuoc}</c> — cao độ viết kiểu cos (câu 2).</summary>
        private static Dictionary<string, string> Keys(DoorTagValues values) => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ma"] = values.Code,
            ["rong"] = Number(values.Width),
            ["cao"] = Number(values.Height),
            ["caodo"] = LevelText(values.Sill),
            ["kichthuoc"] = SizeText(values.Width, values.Height),
            ["ten"] = string.Empty,
        };

        private static string Clean(string text) =>
            new string((text ?? string.Empty).ToUpperInvariant().Select(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ? c : '-').ToArray());

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
