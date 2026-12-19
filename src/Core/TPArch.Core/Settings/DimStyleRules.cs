using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Persistence;

namespace TPArch.Core.Settings
{
    /// <summary>Một thông số của kiểu dim mà "Áp dim chọn" đặt riêng lên từng dim (spec docs/specs/settings/dim-style.md).</summary>
    public enum DimField
    {
        TextHeight,
        Arrow,
        ArrowSize,
        FixedExtension,
        BaselineSpacing,
        Decimals,
        LineColor,
        TextColor,
        TextAbove,
        TextGap,
        DimLineExtend,
        ExtensionExtend,
        ExtensionOffset,
        Rounding,
        TextStyle,
    }

    /// <summary>Một lựa chọn có mã + nhãn (mũi tên, kiểu chữ, màu) cho mục KIỂU DIM.</summary>
    public sealed class DimChoice
    {
        public DimChoice(string code, string label, string extra = "")
        {
            Code = code;
            Label = label;
            Extra = extra;
        }

        public string Code { get; }

        public string Label { get; }

        /// <summary>Kiểu chữ: file font; mũi tên / màu: rỗng.</summary>
        public string Extra { get; }
    }

    /// <summary>
    /// Luật mục KIỂU DIM của tab ⚙ Tiêu chuẩn (người dùng chốt 19/12, spec docs/specs/settings/dim-style.md): tên kiểu <c>&lt;tên&gt;_1.&lt;tỷ lệ&gt;</c>, các tỷ lệ Áp chuẩn tạo,
    /// ô nào khác bộ đã lưu (Áp dim chọn chỉ áp những ô đó), mẫu hút về → số đo trên giấy.
    /// </summary>
    public static class DimStyleRules
    {
        /// <summary>Đuôi tên kiểu: <c>_1.{0}</c> → M-Dim_1.100.</summary>
        public const string ScaleSuffix = "_1.{0}";

        public const string DefaultBaseName = "M-Dim";

        /// <summary>Đầu dim (DIMBLK): mã rỗng = mũi tên đặc mặc định của AutoCAD.</summary>
        public static IReadOnlyList<DimChoice> Arrows { get; } = new[]
        {
            new DimChoice("_ARCHTICK", "Gạch kiến trúc"),
            new DimChoice("_OBLIQUE", "Gạch chéo mảnh"),
            new DimChoice(string.Empty, "Mũi tên đặc"),
            new DimChoice("_DOT", "Chấm tròn"),
        };

        /// <summary>Kiểu chữ số dim: tên kiểu chữ → file font.</summary>
        public static IReadOnlyList<DimChoice> Fonts { get; } = new[]
        {
            new DimChoice("Arial", "Arial", "arial.ttf"),
            new DimChoice("romans", "romans.shx", "romans.shx"),
            new DimChoice("Times New Roman", "Times New Roman", "times.ttf"),
        };

        /// <summary>Màu nét / chữ dim hay dùng (ACI): ByBlock, ByLayer, xám 253, đỏ, vàng, xanh lá, xanh lơ, trắng.</summary>
        public static IReadOnlyList<short> Colors { get; } = new short[] { 0, 256, 253, 1, 2, 3, 4, 7 };

        /// <summary>Tên gốc từ mẫu tên: "M-Dim_1.{0}" → "M-Dim"; mẫu không có {0} → bỏ đuôi số; rỗng → M-Dim.</summary>
        public static string BaseName(string? pattern)
        {
            string text = (pattern ?? string.Empty).Trim();
            if (text.EndsWith(ScaleSuffix, StringComparison.Ordinal))
            {
                text = text.Substring(0, text.Length - ScaleSuffix.Length);
            }
            else
            {
                text = text.Replace("{0}", string.Empty);
            }

            text = text.Trim();
            return text.Length == 0 ? DefaultBaseName : text;
        }

        /// <summary>Mẫu tên từ tên gốc: "KT" → "KT_1.{0}". Bỏ khoảng trắng hai đầu và ký tự AutoCAD cấm trong tên kiểu.</summary>
        public static string Pattern(string? baseName)
        {
            string clean = Clean(baseName);
            return (clean.Length == 0 ? DefaultBaseName : clean) + ScaleSuffix;
        }

        /// <summary>Tên mẫu từ tên kiểu dim đã có: "M-Dim_1.100" → "M-Dim"; "KT-DIM" → "KT-DIM".</summary>
        public static string SampleName(string? styleName)
        {
            string name = (styleName ?? string.Empty).Trim();
            int at = name.LastIndexOf("_1.", StringComparison.Ordinal);
            if (at > 0 && double.TryParse(name.Substring(at + 3), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                name = name.Substring(0, at);
            }

            name = Clean(name);
            return name.Length == 0 ? DefaultBaseName : name;
        }

        /// <summary>Tỷ lệ "Tạo cho" hợp lệ: số dương, không trùng, tăng dần.</summary>
        public static List<double> NormalizeScales(IEnumerable<double>? scales) =>
            (scales ?? Enumerable.Empty<double>()).Where(s => s > 0 && !double.IsInfinity(s) && !double.IsNaN(s))
                .Select(s => Math.Round(s, 3)).Distinct().OrderBy(s => s).ToList();

        /// <summary>Các tỷ lệ Áp chuẩn tạo / ghi đè kiểu dim: danh sách "Tạo cho" + tỷ lệ bản vẽ (luôn có — kiểu hiện hành).</summary>
        public static List<double> ScalesToApply(DimStyleSpec spec, double drawingScale)
        {
            var scales = new List<double>(spec?.Scales ?? new List<double>());
            if (drawingScale > 0)
            {
                scales.Add(drawingScale);
            }

            return NormalizeScales(scales);
        }

        /// <summary>Nhãn tỷ lệ "1:50".</summary>
        public static string ScaleLabel(double scale) => "1:" + scale.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Bản sao độc lập.</summary>
        public static DimStyleSpec Clone(DimStyleSpec spec) => JsonCodec.Deserialize<DimStyleSpec>(JsonCodec.Serialize(spec));

        /// <summary>Chọn mẫu: mọi thông số hình dáng lấy theo <paramref name="sample"/>, giữ tên kiểu + tỷ lệ "Tạo cho" của <paramref name="draft"/>. Bản mới, không đổi đầu vào.</summary>
        public static DimStyleSpec WithLook(DimStyleSpec draft, DimStyleSpec sample)
        {
            DimStyleSpec spec = Clone(sample ?? new DimStyleSpec());
            spec.Name = draft?.Name ?? spec.Name;
            spec.Scales = new List<double>(draft?.Scales ?? spec.Scales);
            return spec;
        }

        /// <summary>Các ô của <paramref name="draft"/> khác <paramref name="saved"/> — "Áp dim chọn" chỉ áp những ô này (nhãn cam trên tab).</summary>
        public static List<DimField> Changes(DimStyleSpec saved, DimStyleSpec draft)
        {
            var fields = new List<DimField>();
            if (saved is null || draft is null)
            {
                return fields;
            }

            Add(fields, DimField.TextHeight, !Same(saved.TextHeight, draft.TextHeight));
            Add(fields, DimField.Arrow, !string.Equals(saved.Arrow ?? string.Empty, draft.Arrow ?? string.Empty, StringComparison.OrdinalIgnoreCase));
            Add(fields, DimField.ArrowSize, !Same(saved.ArrowSize, draft.ArrowSize));
            Add(fields, DimField.FixedExtension, !Same(saved.FixedExtension, draft.FixedExtension));
            Add(fields, DimField.BaselineSpacing, !Same(saved.BaselineSpacing, draft.BaselineSpacing));
            Add(fields, DimField.Decimals, saved.Decimals != draft.Decimals);
            Add(fields, DimField.LineColor, saved.LineColor != draft.LineColor || saved.ExtensionColor != draft.ExtensionColor);
            Add(fields, DimField.TextColor, saved.TextColor != draft.TextColor);
            Add(fields, DimField.TextAbove, saved.TextAbove != draft.TextAbove);
            Add(fields, DimField.TextGap, !Same(saved.TextGap, draft.TextGap));
            Add(fields, DimField.DimLineExtend, !Same(saved.DimLineExtend, draft.DimLineExtend));
            Add(fields, DimField.ExtensionExtend, !Same(saved.ExtensionExtend, draft.ExtensionExtend));
            Add(fields, DimField.ExtensionOffset, !Same(saved.ExtensionOffset, draft.ExtensionOffset));
            Add(fields, DimField.Rounding, !Same(saved.Rounding, draft.Rounding));
            Add(fields, DimField.TextStyle, !string.Equals(saved.TextStyle ?? string.Empty, draft.TextStyle ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(saved.Font ?? string.Empty, draft.Font ?? string.Empty, StringComparison.OrdinalIgnoreCase) || !Same(saved.TextWidth, draft.TextWidth));
            return fields;
        }

        /// <summary>Tên ngắn của ô cho thông báo: "mũi tên, màu nét".</summary>
        public static string Describe(IEnumerable<DimField> fields) => string.Join(", ", (fields ?? Enumerable.Empty<DimField>()).Select(Label).Distinct());

        public static string Label(DimField field)
        {
            switch (field)
            {
                case DimField.TextHeight: return "chữ dim";
                case DimField.Arrow: return "kiểu mũi tên";
                case DimField.ArrowSize: return "cỡ mũi tên";
                case DimField.FixedExtension: return "gióng cố định";
                case DimField.BaselineSpacing: return "khoảng lớp";
                case DimField.Decimals: return "số lẻ";
                case DimField.LineColor: return "màu nét";
                case DimField.TextColor: return "màu chữ";
                case DimField.TextAbove: return "vị trí chữ";
                case DimField.TextGap: return "chữ cách đường";
                case DimField.DimLineExtend: return "đường dim thò";
                case DimField.ExtensionExtend: return "gióng thò qua";
                case DimField.ExtensionOffset: return "gióng cách điểm đo";
                case DimField.Rounding: return "làm tròn";
                default: return "kiểu chữ";
            }
        }

        /// <summary>
        /// Mẫu hút từ một dim → thông số trên giấy (mm khi in). Dim dùng DIMSCALE (&gt; 1) đã là số giấy; dim vẽ thẳng cỡ thật (DIMSCALE ≤ 1, chữ cao hơn 20 mm) → chia cho
        /// tỷ lệ bản vẽ. Gióng cố định luôn bật (người dùng chốt): dim gốc không bật → lấy số mặc định. Tên kiểu, tỷ lệ "Tạo cho" giữ của <paramref name="current"/>.
        /// </summary>
        public static DimStyleSpec FromDimension(DimReading reading, DimStyleSpec current, double drawingScale)
        {
            DimStyleSpec spec = Clone(current ?? new DimStyleSpec());
            if (reading is null)
            {
                return spec;
            }

            double k = 1 / ModelFactor(reading.DimScale, reading.TextHeight, drawingScale);

            spec.Sample = SampleName(reading.StyleName);
            spec.TextHeight = Positive(reading.TextHeight * k, spec.TextHeight);
            spec.Arrow = NormalizeArrow(reading.Arrow, reading.TickSize > 0);
            spec.ArrowSize = Positive((reading.TickSize > 0 ? reading.TickSize : reading.ArrowSize) * k, spec.ArrowSize);
            spec.FixedExtension = reading.FixedExtensionOn ? Positive(reading.FixedExtension * k, spec.FixedExtension) : new DimStyleSpec().FixedExtension;
            spec.BaselineSpacing = Positive(reading.BaselineSpacing * k, spec.BaselineSpacing);
            spec.Decimals = Math.Max(0, Math.Min(8, reading.Decimals));
            spec.LineColor = reading.LineColor;
            spec.ExtensionColor = reading.ExtensionColor;
            spec.TextColor = reading.TextColor;
            spec.TextAbove = reading.TextAbove;
            spec.TextGap = Math.Abs(reading.TextGap) * k;
            spec.DimLineExtend = Math.Max(0, reading.DimLineExtend * k);
            spec.ExtensionExtend = Math.Max(0, reading.ExtensionExtend * k);
            spec.ExtensionOffset = Math.Max(0, reading.ExtensionOffset * k);
            spec.Rounding = Math.Max(0, reading.Rounding);
            if (!string.IsNullOrWhiteSpace(reading.TextStyle))
            {
                spec.TextStyle = reading.TextStyle!.Trim();
                spec.Font = string.IsNullOrWhiteSpace(reading.Font) ? spec.Font : reading.Font!.Trim();
                spec.TextWidth = reading.TextWidth > 0 ? reading.TextWidth : spec.TextWidth;
            }

            return spec;
        }

        /// <summary>
        /// Số giấy → số trên dim: dim có DIMSCALE (&gt; 1) nhân sẵn → 1; dim vẽ cỡ thật (DIMSCALE ≤ 1, chữ cao hơn 20) → tỷ lệ bản vẽ. Dùng khi hút mẫu (chia) và Áp dim chọn (nhân).
        /// </summary>
        public static double ModelFactor(double dimScale, double textHeight, double drawingScale) =>
            dimScale <= 1 + 1e-9 && textHeight > 20 && drawingScale > 0 ? drawingScale : 1;

        /// <summary>Tên block đầu dim đọc từ bản vẽ → mã chuẩn (chữ hoa, có "_"); gạch chéo vẽ bằng DIMTSZ → _OBLIQUE.</summary>
        public static string NormalizeArrow(string? blockName, bool tick)
        {
            if (tick)
            {
                return "_OBLIQUE";
            }

            string name = (blockName ?? string.Empty).Trim();
            if (name.Length == 0 || string.Equals(name, "_CLOSEDFILLED", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return name.ToUpperInvariant();
        }

        /// <summary>Số lẻ của số dim: 1250 / 1250.0 / 1250.00.</summary>
        public static string DecimalsLabel(int decimals) => decimals <= 0 ? "0" : "0." + new string('0', Math.Min(decimals, 8));

        private static string Clean(string? name)
        {
            const string forbidden = "<>/\\\":;?*|,=`";
            var chars = (name ?? string.Empty).Trim().Where(c => forbidden.IndexOf(c) < 0 && !char.IsControl(c)).ToArray();
            return new string(chars).Trim();
        }

        private static double Positive(double value, double fallback) => value > 1e-9 && !double.IsNaN(value) && !double.IsInfinity(value) ? value : fallback;

        private static bool Same(double a, double b) => Math.Abs(a - b) < 1e-9;

        private static void Add(List<DimField> fields, DimField field, bool changed)
        {
            if (changed)
            {
                fields.Add(field);
            }
        }
    }

    /// <summary>Thông số đọc từ một dim trên bản vẽ (giá trị thật của dim, gồm cả thiết lập riêng) — Cad điền, Core đổi ra số giấy.</summary>
    public sealed class DimReading
    {
        public string StyleName { get; set; } = string.Empty;

        public double DimScale { get; set; } = 1;

        public double TextHeight { get; set; }

        public string Arrow { get; set; } = string.Empty;

        public double ArrowSize { get; set; }

        /// <summary>DIMTSZ &gt; 0 = đầu dim là gạch chéo cỡ này.</summary>
        public double TickSize { get; set; }

        public bool FixedExtensionOn { get; set; }

        public double FixedExtension { get; set; }

        public double BaselineSpacing { get; set; }

        public int Decimals { get; set; }

        public short LineColor { get; set; } = 256;

        public short ExtensionColor { get; set; } = 256;

        public short TextColor { get; set; } = 256;

        public bool TextAbove { get; set; } = true;

        public double TextGap { get; set; }

        public double DimLineExtend { get; set; }

        public double ExtensionExtend { get; set; }

        public double ExtensionOffset { get; set; }

        public double Rounding { get; set; }

        public string? TextStyle { get; set; }

        public string? Font { get; set; }

        public double TextWidth { get; set; } = 1;
    }
}
