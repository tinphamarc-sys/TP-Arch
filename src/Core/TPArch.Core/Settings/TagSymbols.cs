using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;

namespace TPArch.Core.Settings
{
    /// <summary>Hình khung của ký hiệu tag (spec docs/specs/project/tags-v2.md T3).</summary>
    public static class TagShapes
    {
        public const string None = "none";
        public const string Rect = "rect";
        public const string Circle = "circle";
        public const string Ellipse = "ellipse";
        public const string Hexagon = "hexagon";
        public const string Capsule = "capsule";
        public const string Triangle = "triangle";

        public static readonly IReadOnlyList<string> All = new[] { None, Rect, Circle, Ellipse, Hexagon, Capsule, Triangle };

        public static string DisplayName(string? shape)
        {
            switch (shape)
            {
                case Rect:
                    return "Chữ nhật";
                case Circle:
                    return "Tròn";
                case Ellipse:
                    return "Elip";
                case Hexagon:
                    return "Lục giác";
                case Capsule:
                    return "Viên thuốc";
                case Triangle:
                    return "Tam giác";
                default:
                    return "Không khung";
            }
        }

        public static string Normalize(string? shape) => shape != null && All.Contains(shape) ? shape : None;
    }

    /// <summary>Loại đối tượng được tag — mỗi loại một ký hiệu trong hồ sơ Tiêu chuẩn.</summary>
    public static class TagKinds
    {
        public const string Wall = "wall";
        public const string Door = "door";
        public const string Window = "window";

        public static readonly IReadOnlyList<string> All = new[] { Wall, Door, Window };

        public static string DisplayName(string kind) => kind == Wall ? "Tường" : kind == Window ? "Cửa sổ" : "Cửa đi";
    }

    /// <summary>
    /// Một ký hiệu tag: <b>hình</b> (<see cref="TagShapes"/>) + 1–3 <b>dòng nội dung</b> theo mẫu (<c>{ma}</c>, <c>{rong}x{cao}</c>, <c>{caodo}</c>,
    /// <c>{ten}</c>, <c>{day}</c>), mỗi dòng một cỡ chữ. Chèn vào bản vẽ thành BLOCK CÓ THUỘC TÍNH (mỗi dòng một thuộc tính) — người không có
    /// TP-Arch vẫn sửa được chữ bằng lệnh AutoCAD (ADR-0010). Spec docs/specs/project/tags-v2.md T3 / T4.
    /// </summary>
    [DataContract]
    public sealed class TagSymbol
    {
        public TagSymbol()
        {
            SetDefaults();
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "shape", Order = 2)]
        public string Shape { get; set; } = null!;

        /// <summary>Dòng nội dung từ trên xuống (mẫu có <c>{…}</c>); dòng điền xong mà rỗng thì bỏ.</summary>
        [DataMember(Name = "lines", Order = 3)]
        public List<string> Lines { get; set; } = null!;

        /// <summary>Cũ (bản 24/10): cỡ chữ chung — khi đọc được nhân vào <see cref="LineScales"/> rồi về 1.</summary>
        [DataMember(Name = "textScale", Order = 4)]
        public double TextScale { get; set; }

        /// <summary>Khoảng đệm chữ → khung = hệ số × cỡ chữ lớn nhất.</summary>
        [DataMember(Name = "padding", Order = 5)]
        public double Padding { get; set; }

        /// <summary>Kẻ ngang giữa các dòng (ký hiệu cửa tròn 3 tầng của công ty).</summary>
        [DataMember(Name = "dividers", Order = 6)]
        public bool Dividers { get; set; }

        /// <summary>Cỡ chữ từng dòng = hệ số × chữ chuẩn của bản vẽ (cùng thứ tự <see cref="Lines"/>; thiếu = 1).</summary>
        [DataMember(Name = "lineScales", Order = 9)]
        public List<double> LineScales { get; set; } = null!;

        public double ScaleOf(int line) => LineScales != null && line >= 0 && line < LineScales.Count ? LineScales[line] : 1;

        public TagSymbol Clone()
        {
            var copy = (TagSymbol)MemberwiseClone();
            copy.Lines = new List<string>(Lines ?? new List<string>());
            copy.LineScales = new List<double>(LineScales ?? new List<double>());
            return copy;
        }

        /// <summary>Giá trị hợp lệ (thiếu → mặc định, hình lạ → không khung, tối đa 3 dòng, mỗi dòng một cỡ chữ 0,1 – 5).</summary>
        public TagSymbol Normalize()
        {
            Name ??= string.Empty;
            Shape = TagShapes.Normalize(Shape);
            Lines = (Lines ?? new List<string>()).Select(l => l ?? string.Empty).Take(TagSymbolRules.MaxLines).ToList();
            if (Lines.Count == 0)
            {
                Lines.Add("{ma}");
            }

            double legacy = TextScale > 0 && TextScale <= 5 ? TextScale : 1;
            var scales = new List<double>();
            for (int i = 0; i < Lines.Count; i++)
            {
                double v = (LineScales != null && i < LineScales.Count ? LineScales[i] : 1) * legacy;
                scales.Add(v >= 0.1 && v <= 5 ? v : 1);
            }

            LineScales = scales;
            TextScale = 1;
            Padding = Padding >= 0 && Padding <= 3 ? Padding : 0.4;
            return this;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Normalize();

        private void SetDefaults()
        {
            Name = string.Empty;
            Shape = TagShapes.None;
            Lines = new List<string> { "{ma}" };
            TextScale = 1;
            Padding = 0.4;
            Dividers = false;
            LineScales = new List<double> { 1 };
        }
    }

    /// <summary>Ký hiệu tag của hồ sơ Tiêu chuẩn: một ký hiệu cho mỗi loại (standards/symbols.json).</summary>
    [DataContract]
    public sealed class TagSymbolSettings
    {
        public TagSymbolSettings()
        {
            SetDefaults();
        }

        [DataMember(Name = "wall", Order = 1)]
        public TagSymbol Wall { get; set; } = null!;

        [DataMember(Name = "door", Order = 2)]
        public TagSymbol Door { get; set; } = null!;

        [DataMember(Name = "window", Order = 3)]
        public TagSymbol Window { get; set; } = null!;

        public TagSymbol For(string kind) => kind == TagKinds.Wall ? Wall : kind == TagKinds.Window ? Window : Door;

        public void Set(string kind, TagSymbol symbol)
        {
            TagSymbol value = (symbol ?? throw new ArgumentNullException(nameof(symbol))).Clone().Normalize();
            if (kind == TagKinds.Wall)
            {
                Wall = value;
            }
            else if (kind == TagKinds.Window)
            {
                Window = value;
            }
            else
            {
                Door = value;
            }
        }

        public TagSymbolSettings Clone() => new TagSymbolSettings { Wall = Wall.Clone(), Door = Door.Clone(), Window = Window.Clone() };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            TagSymbolSettings defaults = new TagSymbolSettings();
            Wall = (Wall ?? defaults.Wall).Normalize();
            Door = (Door ?? defaults.Door).Normalize();
            Window = (Window ?? defaults.Window).Normalize();
        }

        /// <summary>Như trước T3: tường = mã trong khung chữ nhật, cửa / cửa sổ = mã không khung.</summary>
        private void SetDefaults()
        {
            Wall = TagSymbolRules.Preset(TagSymbolRules.PresetRectCode);
            Door = TagSymbolRules.Preset(TagSymbolRules.PresetPlainCode);
            Window = TagSymbolRules.Preset(TagSymbolRules.PresetPlainCode);
        }
    }

    /// <summary>Thư viện ký hiệu tag cá nhân (<c>%AppData%\TPArch\Symbols\tag-symbols.json</c>, T4).</summary>
    [DataContract]
    public sealed class TagSymbolLibraryData
    {
        public TagSymbolLibraryData()
        {
            Items = new List<TagSymbol>();
        }

        [DataMember(Name = "items", Order = 1)]
        public List<TagSymbol> Items { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Items ??= new List<TagSymbol>();
            Items.RemoveAll(i => i is null);
        }
    }

    /// <summary>Tên file trong thư viện ký hiệu cá nhân (<c>%AppData%\TPArch\Symbols</c>) — dùng chung cho ký hiệu cos và tag.</summary>
    public static class SymbolFiles
    {
        public const string TagLibraryFile = "tag-symbols.json";

        /// <summary>Ký tự không hợp lệ cho tên file / tên block (và dấu cách ; , = ` ') → "_"; rỗng → "KYHIEU".</summary>
        public static string SafeFileName(string? name)
        {
            char[] invalid = System.IO.Path.GetInvalidFileNameChars();
            string safe = new string((name ?? string.Empty).Select(c => invalid.Contains(c) || " ;,=`'".IndexOf(c) >= 0 ? '_' : c).ToArray());
            return safe.Length == 0 ? "KYHIEU" : safe;
        }
    }

    /// <summary>Một dòng đã điền của tag: chữ, cỡ chữ (× chữ chuẩn), tên + lời nhắc thuộc tính block.</summary>
    public sealed class TagRowContent
    {
        public TagRowContent(string text, double scale, string tag, string prompt)
        {
            Text = text ?? string.Empty;
            Scale = scale > 0 ? scale : 1;
            Tag = tag ?? string.Empty;
            Prompt = prompt ?? string.Empty;
        }

        public string Text { get; }

        public double Scale { get; }

        /// <summary>Tên thuộc tính (ATTDEF tag) — chữ HOA, không dấu, vd. MA, KICHTHUOC, CAODO.</summary>
        public string Tag { get; }

        /// <summary>Lời nhắc khi sửa thuộc tính (tiếng Việt), vd. "Kích thước".</summary>
        public string Prompt { get; }
    }

    /// <summary>Một dòng chữ đã dựng: tâm (căn giữa), cao chữ, nội dung, thuộc tính.</summary>
    public sealed class TagRowLayout
    {
        public Vector2 Center { get; set; }

        public double Height { get; set; }

        public string Text { get; set; } = string.Empty;

        public string Tag { get; set; } = string.Empty;

        public string Prompt { get; set; } = string.Empty;
    }

    /// <summary>Hình dựng sẵn của một tag, toạ độ CỤC BỘ: tâm tag tại gốc, trục X theo hướng chữ.</summary>
    public sealed class TagSymbolLayout
    {
        /// <summary>Khung là đường đa tuyến kín (chữ nhật, lục giác, viên thuốc, tam giác): đỉnh + độ phình (bulge) của cạnh đi từ đỉnh đó.</summary>
        public List<Vector2> Outline { get; } = new List<Vector2>();

        public List<double> Bulges { get; } = new List<double>();

        /// <summary>Khung tròn: bán kính (0 = không).</summary>
        public double CircleRadius { get; set; }

        /// <summary>Khung elip: bán trục theo X / Y (0 = không).</summary>
        public double EllipseA { get; set; }

        public double EllipseB { get; set; }

        public List<Segment2> Dividers { get; } = new List<Segment2>();

        public List<TagRowLayout> Rows { get; } = new List<TagRowLayout>();

        /// <summary>Nửa bề rộng / nửa bề sâu của khung bao quanh tâm tag (để tag đứng hở mặt tường, xem trước).</summary>
        public double HalfWidth { get; set; }

        public double HalfHeight { get; set; }
    }

    /// <summary>Điền nội dung + dựng hình + đặt tên block / thuộc tính cho ký hiệu tag (thuần, test <c>TagSymbolTests</c>).</summary>
    public static class TagSymbolRules
    {
        public const int MaxLines = 3;

        /// <summary>Tiền tố tên block ký hiệu tag do tool tạo trong bản vẽ.</summary>
        public const string BlockPrefix = "TPA_TAG_";

        public const string PresetRectCode = "rect-code";
        public const string PresetPlainCode = "plain-code";
        public const string PresetCircleDoor3 = "circle-door-3";
        public const string PresetEllipseCode = "ellipse-code";
        public const string PresetHexagonCode = "hexagon-code";
        public const string PresetCapsuleCodeSize = "capsule-code-size";
        public const string PresetTriangleCode = "triangle-code";

        /// <summary>Mã mẫu của tool (tên hiển thị = <see cref="TagSymbol.Name"/>).</summary>
        public static readonly IReadOnlyList<string> PresetIds = new[]
        {
            PresetRectCode, PresetPlainCode, PresetCircleDoor3, PresetEllipseCode, PresetHexagonCode, PresetCapsuleCodeSize, PresetTriangleCode,
        };

        /// <summary>Tên mẫu của tool bắt đầu bằng chuỗi này (không cho lưu vào thư viện cá nhân với tên đó).</summary>
        public const string PresetNamePrefix = "Mẫu tool: ";

        /// <summary>Giá trị mẫu cho ô xem trước (T4).</summary>
        public static readonly IReadOnlyDictionary<string, string> SampleValues = new Dictionary<string, string>
        {
            ["ma"] = "D1",
            ["rong"] = "1200",
            ["cao"] = "1500",
            ["caodo"] = "900",
            ["ten"] = "Cửa đi",
            ["day"] = "200",
        };

        /// <summary>Ký hiệu mẫu của tool theo mã (<see cref="PresetIds"/>); mã lạ → mã trong khung chữ nhật.</summary>
        public static TagSymbol Preset(string id)
        {
            switch (id)
            {
                case PresetPlainCode:
                    return Make("chỉ mã", TagShapes.None, false, "{ma}");
                case PresetCircleDoor3:
                    // Mẫu ký hiệu cửa của công ty người dùng (24/10): tròn 3 tầng D1 / 1200x1500 / 900.
                    return Make("tròn 3 dòng mã / kích thước / cao độ", TagShapes.Circle, true, "{ma}", "{rong}x{cao}", "{caodo}");
                case PresetEllipseCode:
                    return Make("elip mã", TagShapes.Ellipse, false, "{ma}");
                case PresetHexagonCode:
                    return Make("lục giác mã", TagShapes.Hexagon, false, "{ma}");
                case PresetCapsuleCodeSize:
                    return Make("viên thuốc mã + kích thước", TagShapes.Capsule, true, "{ma}", "{rong}x{cao}");
                case PresetTriangleCode:
                    return Make("tam giác mã", TagShapes.Triangle, false, "{ma}");
                default:
                    return Make("mã trong khung chữ nhật", TagShapes.Rect, false, "{ma}");
            }
        }

        public static List<TagSymbol> Presets() => PresetIds.Select(Preset).ToList();

        public static bool IsPresetName(string? name) => (name ?? string.Empty).StartsWith(PresetNamePrefix, StringComparison.Ordinal);

        /// <summary>Thay <c>{khoá}</c> (không phân biệt hoa thường) bằng giá trị; khoá không có giá trị → rỗng.</summary>
        public static string Fill(string? template, IReadOnlyDictionary<string, string>? values)
        {
            string text = template ?? string.Empty;
            var result = new StringBuilder();
            int i = 0;
            while (i < text.Length)
            {
                int open = text.IndexOf('{', i);
                int close = open < 0 ? -1 : text.IndexOf('}', open + 1);
                if (open < 0 || close < 0)
                {
                    result.Append(text, i, text.Length - i);
                    break;
                }

                result.Append(text, i, open - i);
                string key = text.Substring(open + 1, close - open - 1).Trim().ToLowerInvariant();
                result.Append(Lookup(values, key) ?? string.Empty);
                i = close + 1;
            }

            return result.ToString();
        }

        /// <summary>Các khoá <c>{…}</c> trong một dòng mẫu, theo thứ tự (chữ thường).</summary>
        public static List<string> Tokens(string? template)
        {
            var result = new List<string>();
            string text = template ?? string.Empty;
            int i = 0;
            while (true)
            {
                int open = text.IndexOf('{', i);
                int close = open < 0 ? -1 : text.IndexOf('}', open + 1);
                if (open < 0 || close < 0)
                {
                    return result;
                }

                result.Add(text.Substring(open + 1, close - open - 1).Trim().ToLowerInvariant());
                i = close + 1;
            }
        }

        /// <summary>
        /// Tên + lời nhắc thuộc tính cho dòng mẫu thứ <paramref name="index"/>: một khoá → tên khoá (MA, CAODO, DAY, TEN, RONG, CAO);
        /// <c>{rong}x{cao}</c> → KICHTHUOC; khác → DONG1 / DONG2 / DONG3.
        /// </summary>
        public static (string Tag, string Prompt) AttributeFor(string? template, int index)
        {
            List<string> tokens = Tokens(template);
            string tag = tokens.Count == 1 ? tokens[0].ToUpperInvariant()
                : tokens.Count == 2 && tokens[0] == "rong" && tokens[1] == "cao" ? "KICHTHUOC"
                : "DONG" + (index + 1).ToString(CultureInfo.InvariantCulture);
            tag = new string(tag.Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_').ToArray());
            if (tag.Length == 0)
            {
                tag = "DONG" + (index + 1).ToString(CultureInfo.InvariantCulture);
            }

            switch (tag)
            {
                case "MA":
                    return (tag, "Mã");
                case "KICHTHUOC":
                    return (tag, "Kích thước");
                case "CAODO":
                    return (tag, "Cao độ");
                case "DAY":
                    return (tag, "Dày");
                case "TEN":
                    return (tag, "Tên");
                case "RONG":
                    return (tag, "Rộng");
                case "CAO":
                    return (tag, "Cao");
                default:
                    return (tag, "Dòng " + (index + 1).ToString(CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// Các dòng đã điền của ký hiệu (kèm cỡ chữ + thuộc tính); dòng rỗng / chỉ còn dấu "x" (thiếu kích thước) bị bỏ. Hai dòng trùng tên
        /// thuộc tính → thêm số thứ tự dòng.
        /// </summary>
        public static List<TagRowContent> Rows(TagSymbol symbol, IReadOnlyDictionary<string, string>? values)
        {
            var result = new List<TagRowContent>();
            List<string> lines = symbol?.Lines ?? new List<string>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < lines.Count && i < MaxLines; i++)
            {
                string text = Fill(lines[i], values).Trim();
                if (text.Trim('x', 'X', '×', ' ').Length == 0)
                {
                    continue;
                }

                (string tag, string prompt) = AttributeFor(lines[i], i);
                if (!used.Add(tag))
                {
                    tag += (i + 1).ToString(CultureInfo.InvariantCulture);
                    used.Add(tag);
                }

                result.Add(new TagRowContent(text, symbol!.ScaleOf(i), tag, prompt));
            }

            return result;
        }

        /// <summary>Chỉ chữ của các dòng đã điền.</summary>
        public static List<string> FillLines(TagSymbol symbol, IReadOnlyDictionary<string, string>? values) =>
            Rows(symbol, values).Select(r => r.Text).ToList();

        /// <summary>Giá trị cho tag tường: mã kiểu, bề dày, mô tả kiểu.</summary>
        public static Dictionary<string, string> WallValues(string code, double thickness, string? name) => new Dictionary<string, string>
        {
            ["ma"] = code ?? string.Empty,
            ["day"] = Number(thickness),
            ["ten"] = name ?? string.Empty,
        };

        /// <summary>Giá trị cho tag cửa / cửa sổ: mã, rộng, cao, cao độ bậu (cao đáy cửa so sàn), tên.</summary>
        public static Dictionary<string, string> OpeningValues(string code, double width, double height, double sill, string? name) =>
            new Dictionary<string, string>
            {
                ["ma"] = code ?? string.Empty,
                ["rong"] = Number(width),
                ["cao"] = Number(height),
                ["caodo"] = Number(sill),
                ["ten"] = name ?? string.Empty,
            };

        /// <summary>Cửa sổ / vách kính dùng ký hiệu cửa sổ, còn lại dùng ký hiệu cửa đi.</summary>
        public static string OpeningKind(string? symbol) =>
            symbol == DoorSymbol.Window || symbol == DoorSymbol.Glass ? TagKinds.Window : TagKinds.Door;

        /// <summary>
        /// Dựng hình tag (cục bộ, tâm chữ tại gốc) cho các dòng <paramref name="rows"/> với chữ chuẩn <paramref name="baseTextHeight"/>.
        /// Mỗi dòng cao = hệ số dòng × chữ chuẩn; khe giữa hai dòng 0,4 × (0,7 × khi kẻ ngang) dòng cao hơn. Khung ôm chữ: chữ nhật / lục giác /
        /// viên thuốc theo dòng dài nhất; tròn / elip / tam giác đủ chứa góc mọi dòng; vạch ngang cắt đúng mép khung.
        /// </summary>
        public static TagSymbolLayout Layout(TagSymbol symbol, IReadOnlyList<TagRowContent> rows, double baseTextHeight)
        {
            if (symbol is null)
            {
                throw new ArgumentNullException(nameof(symbol));
            }

            if (!(baseTextHeight > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(baseTextHeight));
            }

            TagSymbol s = symbol.Clone().Normalize();
            List<TagRowContent> list = (rows ?? Array.Empty<TagRowContent>()).Where(r => r != null).Take(MaxLines).ToList();
            if (list.Count == 0)
            {
                list.Add(new TagRowContent(string.Empty, 1, "MA", "Mã"));
            }

            int n = list.Count;
            var heights = list.Select(r => baseTextHeight * r.Scale).ToList();
            var halfWidths = list.Select((r, i) => EstimateWidth(r.Text, heights[i]) / 2).ToList();
            double hMax = heights.Max();
            double pad = s.Padding * hMax;
            double gapFactor = s.Dividers ? 0.7 : 0.4;
            var gaps = new List<double>();
            for (int i = 0; i + 1 < n; i++)
            {
                gaps.Add(gapFactor * Math.Max(heights[i], heights[i + 1]));
            }

            double total = heights.Sum() + gaps.Sum();
            var layout = new TagSymbolLayout();
            var ys = new List<double>();
            double top = total / 2;
            for (int i = 0; i < n; i++)
            {
                double y = top - (heights[i] / 2);
                ys.Add(y);
                layout.Rows.Add(new TagRowLayout { Center = new Vector2(0, y), Height = heights[i], Text = list[i].Text, Tag = list[i].Tag, Prompt = list[i].Prompt });
                top -= heights[i] + (i < gaps.Count ? gaps[i] : 0);
            }

            double textHalfW = halfWidths.Max();
            double textHalfH = total / 2;

            // Góc xa nhất của mỗi dòng (theo X: nửa rộng + đệm × k; theo Y: |tâm| + nửa cao).
            double CornerY(int i) => Math.Abs(ys[i]) + (heights[i] / 2);
            Func<double, double> halfChord; // nửa bề rộng khung tại cao độ y (để kẻ ngang)
            switch (s.Shape)
            {
                case TagShapes.Rect:
                {
                    double hw = textHalfW + pad;
                    double hh = textHalfH + pad;
                    AddPolygon(layout, new[] { new Vector2(-hw, -hh), new Vector2(hw, -hh), new Vector2(hw, hh), new Vector2(-hw, hh) });
                    layout.HalfWidth = hw;
                    layout.HalfHeight = hh;
                    halfChord = _ => hw;
                    break;
                }

                case TagShapes.Circle:
                {
                    double r = textHalfH + pad;
                    for (int i = 0; i < n; i++)
                    {
                        double x = halfWidths[i] + pad;
                        double y = CornerY(i);
                        r = Math.Max(r, Math.Sqrt((x * x) + (y * y)));
                    }

                    layout.CircleRadius = r;
                    layout.HalfWidth = layout.HalfHeight = r;
                    halfChord = y => Math.Sqrt(Math.Max((r * r) - (y * y), 0));
                    break;
                }

                case TagShapes.Ellipse:
                {
                    double b = textHalfH + pad + (hMax * 0.3);
                    double a = b;
                    for (int i = 0; i < n; i++)
                    {
                        double x = halfWidths[i] + (pad * 0.6);
                        double y = CornerY(i);
                        a = Math.Max(a, x / Math.Sqrt(Math.Max(1 - ((y * y) / (b * b)), 0.05)));
                    }

                    layout.EllipseA = a;
                    layout.EllipseB = b;
                    layout.HalfWidth = a;
                    layout.HalfHeight = b;
                    halfChord = y => a * Math.Sqrt(Math.Max(1 - ((y * y) / (b * b)), 0));
                    break;
                }

                case TagShapes.Hexagon:
                {
                    double hh = textHalfH + pad;
                    double hw = textHalfW + (pad * 0.5);
                    double tip = hh * 0.6;
                    AddPolygon(layout, new[]
                    {
                        new Vector2(-hw - tip, 0), new Vector2(-hw, -hh), new Vector2(hw, -hh),
                        new Vector2(hw + tip, 0), new Vector2(hw, hh), new Vector2(-hw, hh),
                    });
                    layout.HalfWidth = hw + tip;
                    layout.HalfHeight = hh;
                    halfChord = y => hw + (tip * (1 - (Math.Abs(y) / hh)));
                    break;
                }

                case TagShapes.Capsule:
                {
                    double hh = textHalfH + pad;
                    double hw = Math.Max(textHalfW + pad - (hh * 0.5), 0);
                    layout.Outline.AddRange(new[] { new Vector2(-hw, -hh), new Vector2(hw, -hh), new Vector2(hw, hh), new Vector2(-hw, hh) });
                    layout.Bulges.AddRange(new[] { 0.0, 1.0, 0.0, 1.0 }); // hai đầu nửa tròn lồi ra ngoài (bulge dương = ngược chiều kim)
                    layout.HalfWidth = hw + hh;
                    layout.HalfHeight = hh;
                    halfChord = y => hw + Math.Sqrt(Math.Max((hh * hh) - (y * y), 0));
                    break;
                }

                case TagShapes.Triangle:
                {
                    // Tam giác đều đỉnh lên: đáy dưới chữ một khoảng đệm; đỉnh đủ cao để hai cạnh xiên không chạm góc trên của dòng nào.
                    double slope = Math.Sqrt(3); // cạnh xiên 60°: nửa rộng tại cao độ y = (đỉnh − y) / √3
                    double baseY = -(textHalfH + pad);
                    double apex = textHalfH + pad;
                    for (int i = 0; i < n; i++)
                    {
                        double x = halfWidths[i] + (pad * 0.5);
                        apex = Math.Max(apex, ys[i] + (heights[i] / 2) + (slope * x));
                        apex = Math.Max(apex, ys[i] - (heights[i] / 2) + (slope * x)); // góc dưới cũng phải trong (dòng dưới rộng)
                    }

                    double halfBase = (apex - baseY) / slope;
                    AddPolygon(layout, new[] { new Vector2(-halfBase, baseY), new Vector2(halfBase, baseY), new Vector2(0, apex) });
                    layout.HalfWidth = halfBase;
                    layout.HalfHeight = Math.Max(apex, -baseY);
                    halfChord = y => Math.Max((apex - y) / slope, 0);
                    break;
                }

                default:
                    layout.HalfWidth = textHalfW;
                    layout.HalfHeight = textHalfH;
                    halfChord = _ => textHalfW;
                    break;
            }

            if (s.Dividers)
            {
                double y = total / 2;
                for (int i = 0; i + 1 < n; i++)
                {
                    y -= heights[i];
                    double at = y - (gaps[i] / 2);
                    y -= gaps[i];
                    double x = halfChord(at);
                    layout.Dividers.Add(new Segment2(new Vector2(-x, at), new Vector2(x, at)));
                }
            }

            return layout;
        }

        /// <summary>
        /// Tên block có thuộc tính cho một hình tag đã dựng: <see cref="BlockPrefix"/> + 8 số hex băm từ hình học (làm tròn 0,01 mm) + tên / vị trí
        /// / cỡ thuộc tính — KHÔNG gồm chữ (giá trị thuộc tính). Cùng hình → cùng block, dùng lại; khác bề rộng chữ → block khác.
        /// </summary>
        public static string BlockName(TagSymbolLayout layout)
        {
            if (layout is null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            var key = new StringBuilder();
            void Num(double v) => key.Append(Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture)).Append(';');
            for (int i = 0; i < layout.Outline.Count; i++)
            {
                Num(layout.Outline[i].X);
                Num(layout.Outline[i].Y);
                Num(i < layout.Bulges.Count ? layout.Bulges[i] : 0);
            }

            key.Append('|');
            Num(layout.CircleRadius);
            Num(layout.EllipseA);
            Num(layout.EllipseB);
            foreach (Segment2 d in layout.Dividers)
            {
                Num(d.Start.X);
                Num(d.Start.Y);
                Num(d.End.X);
            }

            foreach (TagRowLayout row in layout.Rows)
            {
                key.Append(row.Tag).Append(':');
                Num(row.Center.Y);
                Num(row.Height);
            }

            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in key.ToString())
            {
                hash ^= c;
                hash *= 16777619;
            }

            return BlockPrefix + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Bề rộng ước tính của chữ: 0,8 × cao mỗi ký tự (chữ số Arial / romans rộng ~0,77 × cao, dư một chút cho khung). Tên dài toàn chữ hoa rộng hơn thế → theo bề rộng chữ Arial thật,
        /// để không lòi khỏi khung (robot 26/12: "TUONG NGAN"); trừ nửa khoảng đệm của khung nên mã ngắn (D1, T100) giữ khung như cũ.
        /// </summary>
        public static double EstimateWidth(string text, double height) =>
            height * Math.Max((text ?? string.Empty).Length * 0.8, LetterWidths.Of(text, 1) - 0.4);

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static string? Lookup(IReadOnlyDictionary<string, string>? values, string key)
        {
            if (values is null)
            {
                return null;
            }

            foreach (KeyValuePair<string, string> pair in values)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return pair.Value;
                }
            }

            return null;
        }

        private static TagSymbol Make(string name, string shape, bool dividers, params string[] lines) =>
            new TagSymbol { Name = PresetNamePrefix + name, Shape = shape, Dividers = dividers, Lines = lines.ToList() }.Normalize();

        private static void AddPolygon(TagSymbolLayout layout, IEnumerable<Vector2> points)
        {
            foreach (Vector2 p in points)
            {
                layout.Outline.Add(p);
                layout.Bulges.Add(0);
            }
        }
    }
}
