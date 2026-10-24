using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Lưới trục mặt bằng (spec docs/specs/walls/plan-walls.md mục 1). Trục dọc (1, 2, 3…) xếp theo X, trục ngang (A, B, C…)
    /// xếp theo Y; mỗi trục lưu khoảng cách tới trục trước (trục đầu = 0). Lưu trên BlockReference của lưới để sửa lại được.
    /// </summary>
    [DataContract]
    public sealed class AxisGrid
    {
        public AxisGrid()
        {
            SetDefaults();
        }

        [DataMember(Name = "originX", Order = 1)]
        public double OriginX { get; set; }

        [DataMember(Name = "originY", Order = 2)]
        public double OriginY { get; set; }

        /// <summary>Trục dọc (song song Y), đánh số 1, 2, 3… từ trái sang phải.</summary>
        [DataMember(Name = "vertical", Order = 3)]
        public List<GridAxis> Vertical { get; set; } = null!;

        /// <summary>Trục ngang (song song X), đánh chữ A, B, C… từ dưới lên.</summary>
        [DataMember(Name = "horizontal", Order = 4)]
        public List<GridAxis> Horizontal { get; set; } = null!;

        /// <summary>Đoạn trục thò ra ngoài trục biên (mm).</summary>
        [DataMember(Name = "overhang", Order = 5)]
        public double Overhang { get; set; }

        /// <summary>Bóng tên trục ở cả hai đầu (false = chỉ đầu dưới / đầu trái).</summary>
        [DataMember(Name = "bubbleBothEnds", Order = 6)]
        public bool BubbleBothEnds { get; set; }

        /// <summary>Góc xoay của lưới quanh điểm gốc (radian, ngược chiều kim đồng hồ) — gộp từ ROTATE của AutoCAD.</summary>
        [DataMember(Name = "angle", Order = 7)]
        public double Angle { get; set; }

        /// <summary>
        /// Đoạn thò riêng từng phía (mm, hệ lưới chưa xoay): đầu dưới / trên của trục dọc, đầu trái / phải của trục ngang; null = theo
        /// <see cref="Overhang"/>. Dim tự động đặt để bóng trục cách dim ngoài cùng đều 0,5 × dimspace mọi phía (người dùng 24/10).
        /// </summary>
        [DataMember(Name = "overhangBottom", Order = 8, EmitDefaultValue = false)]
        public double? OverhangBottom { get; set; }

        [DataMember(Name = "overhangTop", Order = 9, EmitDefaultValue = false)]
        public double? OverhangTop { get; set; }

        [DataMember(Name = "overhangLeft", Order = 10, EmitDefaultValue = false)]
        public double? OverhangLeft { get; set; }

        [DataMember(Name = "overhangRight", Order = 11, EmitDefaultValue = false)]
        public double? OverhangRight { get; set; }

        public double BottomOverhang => OverhangBottom ?? Overhang;

        public double TopOverhang => OverhangTop ?? Overhang;

        public double LeftOverhang => OverhangLeft ?? Overhang;

        public double RightOverhang => OverhangRight ?? Overhang;

        /// <summary>Bỏ đoạn thò riêng từng phía (mọi phía theo <see cref="Overhang"/>).</summary>
        public void ClearSideOverhangs()
        {
            OverhangBottom = OverhangTop = OverhangLeft = OverhangRight = null;
        }

        public Vector2 Origin => new Vector2(OriginX, OriginY);

        /// <summary>Toạ độ X của các trục dọc (tuyệt đối).</summary>
        public IReadOnlyList<double> VerticalPositions => Positions(Vertical, OriginX);

        public IReadOnlyList<double> HorizontalPositions => Positions(Horizontal, OriginY);

        /// <summary>Lưới 3 × 3 nhịp 3600 — giá trị mặc định khi mở form lần đầu.</summary>
        public static AxisGrid Default() => new AxisGrid
        {
            Vertical = GridSpacing.ToAxes(new[] { 3600.0, 3600.0, 3600.0 }, GridNames.Numbers(4)),
            Horizontal = GridSpacing.ToAxes(new[] { 4500.0, 4500.0 }, GridNames.Letters(3)),
        };

        public AxisGrid Clone() => new AxisGrid
        {
            OriginX = OriginX,
            OriginY = OriginY,
            Vertical = Vertical.Select(a => a.Clone()).ToList(),
            Horizontal = Horizontal.Select(a => a.Clone()).ToList(),
            Overhang = Overhang,
            BubbleBothEnds = BubbleBothEnds,
            Angle = Angle,
            OverhangBottom = OverhangBottom,
            OverhangTop = OverhangTop,
            OverhangLeft = OverhangLeft,
            OverhangRight = OverhangRight,
        };

        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (Vertical.Count + Horizontal.Count == 0)
            {
                errors.Add("Lưới cần ít nhất một trục.");
            }

            foreach ((string label, List<GridAxis> axes) in new[] { ("dọc", Vertical), ("ngang", Horizontal) })
            {
                for (int i = 1; i < axes.Count; i++)
                {
                    if (!(axes[i].Spacing > 0))
                    {
                        errors.Add($"Trục {label} \"{axes[i].Name}\": khoảng cách tới trục trước phải lớn hơn 0.");
                    }
                }

                var duplicates = axes.GroupBy(a => a.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Where(g => g.Key.Length > 0 && g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();
                if (duplicates.Count > 0)
                {
                    errors.Add($"Trùng tên trục {label}: {string.Join(", ", duplicates)}.");
                }
            }

            if (Overhang < 0 || new[] { OverhangBottom, OverhangTop, OverhangLeft, OverhangRight }.Any(o => o < 0))
            {
                errors.Add("Đoạn thò ra không được âm.");
            }

            return errors;
        }

        private static IReadOnlyList<double> Positions(List<GridAxis> axes, double origin)
        {
            var result = new List<double>(axes.Count);
            double current = origin;
            for (int i = 0; i < axes.Count; i++)
            {
                if (i > 0)
                {
                    current += axes[i].Spacing;
                }

                result.Add(current);
            }

            return result;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Vertical = (Vertical ?? new List<GridAxis>()).Where(a => a != null).ToList();
            Horizontal = (Horizontal ?? new List<GridAxis>()).Where(a => a != null).ToList();
        }

        private void SetDefaults()
        {
            OriginX = 0;
            OriginY = 0;
            Vertical = new List<GridAxis>();
            Horizontal = new List<GridAxis>();
            Overhang = 1500;
            BubbleBothEnds = true;
            Angle = 0;
        }
    }

    /// <summary>Serializer của lưới trục — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class GridStorage
    {
        public const string DataType = "tpa.grid";

        public const int CurrentVersion = 1;

        /// <summary>Khóa trong từ điển bản vẽ: lưới dùng lần cuối (để mở form lần sau thấy lại).</summary>
        public const string LastGridKey = "TPA_GRID_LAST";

        public static readonly EnvelopeSerializer<AxisGrid> Serializer =
            new EnvelopeSerializer<AxisGrid>(DataType, CurrentVersion);

        public static bool IsGrid(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    [DataContract]
    public sealed class GridAxis
    {
        public GridAxis()
        {
        }

        public GridAxis(string name, double spacing)
        {
            Name = name ?? string.Empty;
            Spacing = spacing;
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = string.Empty;

        /// <summary>Khoảng cách tới trục trước (mm); trục đầu = 0.</summary>
        [DataMember(Name = "spacing", Order = 2)]
        public double Spacing { get; set; }

        public GridAxis Clone() => new GridAxis(Name, Spacing);

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Name ??= string.Empty;
    }

    /// <summary>Nhập nhanh khoảng cách nhịp: "3x3600 4500" = 3600, 3600, 3600, 4500 (dấu cách / phẩy / chấm phẩy; x, X, * đều được).</summary>
    public static class GridSpacing
    {
        public static bool TryParse(string? text, out List<double> spans, out string error)
        {
            spans = new List<double>();
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            string[] tokens = text!.Split(new[] { ' ', ',', ';', '\t', '+' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in tokens)
            {
                string token = raw.Trim().Replace('X', 'x').Replace('*', 'x').Replace('×', 'x');
                int count = 1;
                string valueText = token;
                int x = token.IndexOf('x');
                if (x >= 0)
                {
                    if (!int.TryParse(token.Substring(0, x), NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count < 1 || count > 200)
                    {
                        error = $"\"{raw}\": số nhịp phải là số nguyên 1–200.";
                        return false;
                    }

                    valueText = token.Substring(x + 1);
                }

                if (!double.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !(value > 0))
                {
                    error = $"\"{raw}\": khoảng cách phải là số dương (mm).";
                    return false;
                }

                for (int i = 0; i < count; i++)
                {
                    spans.Add(value);
                }
            }

            return true;
        }

        /// <summary>Danh sách nhịp → chuỗi gọn ("3x3600 4500").</summary>
        public static string Format(IEnumerable<double> spans)
        {
            var parts = new List<string>();
            double? current = null;
            int count = 0;
            void Flush()
            {
                if (current.HasValue)
                {
                    string v = current.Value.ToString("0.##", CultureInfo.InvariantCulture);
                    parts.Add(count > 1 ? $"{count}x{v}" : v);
                }
            }

            foreach (double span in spans)
            {
                if (current.HasValue && Math.Abs(current.Value - span) < 1e-9)
                {
                    count++;
                    continue;
                }

                Flush();
                current = span;
                count = 1;
            }

            Flush();
            return string.Join(" ", parts);
        }

        /// <summary>Nhịp + tên → danh sách trục (số trục = số nhịp + 1; thiếu tên thì để trống).</summary>
        public static List<GridAxis> ToAxes(IReadOnlyList<double> spans, IReadOnlyList<string> names)
        {
            var axes = new List<GridAxis>(spans.Count + 1);
            for (int i = 0; i <= spans.Count; i++)
            {
                axes.Add(new GridAxis(i < names.Count ? names[i] : string.Empty, i == 0 ? 0 : spans[i - 1]));
            }

            return axes;
        }

        /// <summary>Nhịp của danh sách trục (bỏ trục đầu).</summary>
        public static List<double> Spans(IEnumerable<GridAxis> axes) => axes.Skip(1).Select(a => a.Spacing).ToList();
    }

    /// <summary>Gợi ý tên trục: số (1, 2, 3…) cho trục dọc, chữ (A, B, C…, bỏ I và O; sau Z là AA, AB…) cho trục ngang.</summary>
    public static class GridNames
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // bỏ I, O (dễ nhầm với 1, 0)

        public static List<string> Numbers(int count, int start = 1) =>
            Enumerable.Range(start, Math.Max(count, 0)).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToList();

        public static List<string> Letters(int count)
        {
            var names = new List<string>(Math.Max(count, 0));
            for (int i = 0; i < count; i++)
            {
                names.Add(Letter(i));
            }

            return names;
        }

        /// <summary>0 → A, 23 → Z, 24 → AA…</summary>
        public static string Letter(int index)
        {
            var sb = new StringBuilder();
            int n = index;
            do
            {
                sb.Insert(0, Alphabet[n % Alphabet.Length]);
                n = (n / Alphabet.Length) - 1;
            }
            while (n >= 0);
            return sb.ToString();
        }
    }
}
