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

        public static readonly IReadOnlyList<string> All = new[] { None, Rect, Circle, Ellipse, Hexagon, Capsule };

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
    /// <c>{ten}</c>, <c>{day}</c>) — HOẶC một <b>block công ty</b> có thuộc tính (<see cref="Block"/>, tool điền theo tên thuộc tính,
    /// <see cref="TagSymbolRules.AttributeTemplate"/>). Spec docs/specs/project/tags-v2.md T3 / T4.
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

        /// <summary>Cỡ chữ = hệ số × chữ chuẩn của bản vẽ.</summary>
        [DataMember(Name = "textScale", Order = 4)]
        public double TextScale { get; set; }

        /// <summary>Khoảng đệm chữ → khung = hệ số × cỡ chữ.</summary>
        [DataMember(Name = "padding", Order = 5)]
        public double Padding { get; set; }

        /// <summary>Kẻ ngang giữa các dòng (ký hiệu cửa tròn 3 tầng của công ty).</summary>
        [DataMember(Name = "dividers", Order = 6)]
        public bool Dividers { get; set; }

        /// <summary>Tên block công ty (có thuộc tính); rỗng = vẽ theo hình + dòng. File <c>%AppData%\TPArch\Symbols\&lt;block&gt;.dwg</c>.</summary>
        [DataMember(Name = "block", Order = 7)]
        public string Block { get; set; } = null!;

        /// <summary>Tỷ lệ bản vẽ lúc vẽ block: chèn ở tỷ lệ S thì phóng S / DrawnScale (như ký hiệu cos).</summary>
        [DataMember(Name = "drawnScale", Order = 8)]
        public double DrawnScale { get; set; }

        public bool UsesBlock => !string.IsNullOrWhiteSpace(Block);

        public TagSymbol Clone()
        {
            var copy = (TagSymbol)MemberwiseClone();
            copy.Lines = new List<string>(Lines ?? new List<string>());
            return copy;
        }

        /// <summary>Giá trị hợp lệ (thiếu → mặc định, hình lạ → không khung, tối đa 3 dòng).</summary>
        public TagSymbol Normalize()
        {
            Name ??= string.Empty;
            Shape = TagShapes.Normalize(Shape);
            Lines = (Lines ?? new List<string>()).Select(l => l ?? string.Empty).Take(TagSymbolRules.MaxLines).ToList();
            if (Lines.Count == 0)
            {
                Lines.Add("{ma}");
            }

            TextScale = TextScale > 0 && TextScale <= 5 ? TextScale : 1;
            Padding = Padding >= 0 && Padding <= 3 ? Padding : 0.4;
            Block = (Block ?? string.Empty).Trim();
            DrawnScale = DrawnScale > 0 ? DrawnScale : 0;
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
            Block = string.Empty;
            DrawnScale = 0;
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

    /// <summary>Hình dựng sẵn của một tag, toạ độ CỤC BỘ: tâm tag tại gốc, trục X theo hướng chữ.</summary>
    public sealed class TagSymbolLayout
    {
        /// <summary>Khung là đường đa tuyến kín (chữ nhật, lục giác, viên thuốc): đỉnh + độ phình (bulge) của cạnh đi từ đỉnh đó.</summary>
        public List<Vector2> Outline { get; } = new List<Vector2>();

        public List<double> Bulges { get; } = new List<double>();

        /// <summary>Khung tròn: bán kính (0 = không).</summary>
        public double CircleRadius { get; set; }

        /// <summary>Khung elip: bán trục theo X / Y (0 = không).</summary>
        public double EllipseA { get; set; }

        public double EllipseB { get; set; }

        public List<Segment2> Dividers { get; } = new List<Segment2>();

        /// <summary>Dòng chữ: tâm (căn giữa) + nội dung.</summary>
        public List<(Vector2 Center, string Text)> Rows { get; } = new List<(Vector2, string)>();

        public double TextHeight { get; set; }

        /// <summary>Nửa bề rộng / nửa chiều cao khung bao (để tránh đè, xem trước).</summary>
        public double HalfWidth { get; set; }

        public double HalfHeight { get; set; }
    }

    /// <summary>Điền nội dung + dựng hình ký hiệu tag (thuần, test <c>TagSymbolTests</c>).</summary>
    public static class TagSymbolRules
    {
        public const int MaxLines = 3;

        public const string PresetRectCode = "rect-code";
        public const string PresetPlainCode = "plain-code";
        public const string PresetCircleDoor3 = "circle-door-3";
        public const string PresetEllipseCode = "ellipse-code";
        public const string PresetHexagonCode = "hexagon-code";
        public const string PresetCapsuleCodeSize = "capsule-code-size";

        /// <summary>Mã mẫu của tool (tên hiển thị = <see cref="TagSymbol.Name"/>).</summary>
        public static readonly IReadOnlyList<string> PresetIds = new[]
        {
            PresetRectCode, PresetPlainCode, PresetCircleDoor3, PresetEllipseCode, PresetHexagonCode, PresetCapsuleCodeSize,
        };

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
                    return Make("Mẫu tool: chỉ mã", TagShapes.None, false, "{ma}");
                case PresetCircleDoor3:
                    // Mẫu ký hiệu cửa của công ty người dùng (24/10): tròn 3 tầng D1 / 1200x1500 / 900.
                    return Make("Mẫu tool: tròn 3 dòng mã / kích thước / cao độ", TagShapes.Circle, true, "{ma}", "{rong}x{cao}", "{caodo}");
                case PresetEllipseCode:
                    return Make("Mẫu tool: elip mã", TagShapes.Ellipse, false, "{ma}");
                case PresetHexagonCode:
                    return Make("Mẫu tool: lục giác mã", TagShapes.Hexagon, false, "{ma}");
                case PresetCapsuleCodeSize:
                    return Make("Mẫu tool: viên thuốc mã + kích thước", TagShapes.Capsule, true, "{ma}", "{rong}x{cao}");
                default:
                    return Make("Mẫu tool: mã trong khung chữ nhật", TagShapes.Rect, false, "{ma}");
            }
        }

        public static List<TagSymbol> Presets() => PresetIds.Select(Preset).ToList();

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

        /// <summary>Các dòng đã điền của ký hiệu; dòng rỗng / chỉ còn dấu "x" (thiếu kích thước) bị bỏ.</summary>
        public static List<string> FillLines(TagSymbol symbol, IReadOnlyDictionary<string, string>? values) =>
            (symbol?.Lines ?? new List<string>())
                .Select(l => Fill(l, values).Trim())
                .Where(l => l.Trim('x', 'X', '×', ' ').Length > 0)
                .Take(MaxLines)
                .ToList();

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
        /// Mẫu nội dung cho một thuộc tính của block công ty theo TÊN thuộc tính (bỏ dấu, khoảng trắng, không phân biệt hoa thường):
        /// "Kich thuoc" / SIZE → <c>{rong}x{cao}</c>; "Cao do" / COS / SILL → <c>{caodo}</c>; RONG / WIDTH; CAO / HEIGHT; DAY; TEN / NAME;
        /// "Ky hieu cua" / KYHIEU / MA / CODE → <c>{ma}</c>. Không nhận ra → null (giữ giá trị mặc định của block).
        /// </summary>
        public static string? AttributeTemplate(string? tag)
        {
            string key = Simplify(tag);
            if (key.Length == 0)
            {
                return null;
            }

            if (key.Contains("KICHTHUOC") || key == "KT" || key.Contains("SIZE"))
            {
                return "{rong}x{cao}";
            }

            if (key.Contains("CAODO") || key.Contains("COS") || key.Contains("SILL") || key.Contains("BAU"))
            {
                return "{caodo}";
            }

            if (key.Contains("RONG") || key.Contains("WIDTH"))
            {
                return "{rong}";
            }

            if (key == "CAO" || key.Contains("HEIGHT"))
            {
                return "{cao}";
            }

            if (key == "DAY" || key.Contains("THICK"))
            {
                return "{day}";
            }

            if (key == "TEN" || key.Contains("NAME") || key.Contains("MOTA"))
            {
                return "{ten}";
            }

            if (key.Contains("KYHIEU") || key == "MA" || key.StartsWith("MA", StringComparison.Ordinal) || key.Contains("CODE")
                || key.Contains("SOHIEU") || key == "KH" || key == "TAG")
            {
                return "{ma}";
            }

            return null;
        }

        /// <summary>
        /// Dựng hình tag (cục bộ, tâm tại gốc) cho các dòng <paramref name="rows"/> với chữ chuẩn <paramref name="baseTextHeight"/>.
        /// Khung ôm chữ: chữ nhật / lục giác / viên thuốc theo bề rộng dòng dài nhất; tròn / elip đủ chứa góc mọi dòng.
        /// </summary>
        public static TagSymbolLayout Layout(TagSymbol symbol, IReadOnlyList<string> rows, double baseTextHeight)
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
            List<string> lines = (rows ?? Array.Empty<string>()).Where(r => r != null).Take(MaxLines).ToList();
            if (lines.Count == 0)
            {
                lines.Add(string.Empty);
            }

            double h = baseTextHeight * s.TextScale;
            double pad = s.Padding * h;
            double pitch = h * (s.Dividers ? 1.7 : 1.4);
            int n = lines.Count;
            var layout = new TagSymbolLayout { TextHeight = h };
            var halfWidths = new List<double>();
            var ys = new List<double>();
            for (int i = 0; i < n; i++)
            {
                double y = (((n - 1) / 2.0) - i) * pitch;
                ys.Add(y);
                halfWidths.Add(EstimateWidth(lines[i], h) / 2);
                layout.Rows.Add((new Vector2(0, y), lines[i]));
            }

            double textHalfW = halfWidths.Max();
            double textHalfH = (((n - 1) * pitch) + h) / 2;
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
                        double y = Math.Abs(ys[i]) + (h / 2);
                        r = Math.Max(r, Math.Sqrt((x * x) + (y * y)));
                    }

                    layout.CircleRadius = r;
                    layout.HalfWidth = layout.HalfHeight = r;
                    halfChord = y => Math.Sqrt(Math.Max((r * r) - (y * y), 0));
                    break;
                }

                case TagShapes.Ellipse:
                {
                    double b = textHalfH + pad + (h * 0.3);
                    double a = b;
                    for (int i = 0; i < n; i++)
                    {
                        double x = halfWidths[i] + (pad * 0.6);
                        double y = Math.Abs(ys[i]) + (h / 2);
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
                    layout.Bulges.AddRange(new[] { 0.0, 1.0, 0.0, 1.0 }); // hai đầu nửa tròn
                    layout.HalfWidth = hw + hh;
                    layout.HalfHeight = hh;
                    halfChord = y => hw + Math.Sqrt(Math.Max((hh * hh) - (y * y), 0));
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
                for (int i = 0; i + 1 < n; i++)
                {
                    double y = (ys[i] + ys[i + 1]) / 2;
                    double x = halfChord(y);
                    layout.Dividers.Add(new Segment2(new Vector2(-x, y), new Vector2(x, y)));
                }
            }

            return layout;
        }

        /// <summary>Bề rộng ước tính của chữ (~0,75 × cao mỗi ký tự, như <c>ViewRules.EstimateWidth</c>).</summary>
        public static double EstimateWidth(string text, double height) => (text ?? string.Empty).Length * height * 0.75;

        /// <summary>Bỏ dấu tiếng Việt, khoảng trắng, gạch; chữ HOA ("Kích thước" → "KICHTHUOC").</summary>
        public static string Simplify(string? value)
        {
            string text = (value ?? string.Empty).Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
            var result = new StringBuilder();
            foreach (char c in text)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
                {
                    result.Append(char.ToUpperInvariant(c));
                }
            }

            return result.ToString();
        }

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
            new TagSymbol { Name = name, Shape = shape, Dividers = dividers, Lines = lines.ToList() }.Normalize();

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
