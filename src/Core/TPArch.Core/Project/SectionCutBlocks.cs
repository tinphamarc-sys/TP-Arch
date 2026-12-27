using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Interop;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Bảng ánh xạ BLOCK ĐỘNG ký hiệu mặt cắt của công ty (ADR-0011 nguyên tắc 3, spec interop "Ghi chú I8d"; vd. <c>NT_Ky hieu cat doi</c>): tên
    /// tham số / thuộc tính trong block → thông số đường cắt. Tên rỗng = block không có. Lưu trong khung công trình (<see cref="ProjectModel.SectionCutBlock"/>).
    /// Quy ước block: gốc = điểm ĐẦU đường cắt, X dọc đường cắt về điểm cuối, tham số dài kéo về +X.
    /// </summary>
    [DataContract]
    public sealed class SectionCutBlockMap
    {
        public SectionCutBlockMap()
        {
            SetDefaults();
        }

        /// <summary>Tên block động trong bản vẽ; rỗng = dùng đường cắt của tool.</summary>
        [DataMember(Name = "block", Order = 1)]
        public string BlockName { get; set; } = null!;

        /// <summary>Tham số khoảng cách = chiều dài đường cắt (vd. "Distance").</summary>
        [DataMember(Name = "lengthParam", Order = 2)]
        public string LengthParam { get; set; } = null!;

        /// <summary>Tham số lật = đổi phía nhìn (vd. "Flip").</summary>
        [DataMember(Name = "flipParam", Order = 3)]
        public string FlipParam { get; set; } = null!;

        /// <summary>Thuộc tính ký hiệu mặt cắt ở đầu (vd. "ky hieu").</summary>
        [DataMember(Name = "nameAttribute", Order = 4)]
        public string NameAttribute { get; set; } = null!;

        /// <summary>Thuộc tính ký hiệu ở đầu kia (nếu block ghi riêng hai đầu).</summary>
        [DataMember(Name = "nameEndAttribute", Order = 5)]
        public string NameEndAttribute { get; set; } = null!;

        /// <summary>Block chưa lật nhìn về bên TRÁI chiều đầu → cuối (phía +Y cục bộ); false = nhìn bên phải.</summary>
        [DataMember(Name = "looksLeft", Order = 6)]
        public bool LooksLeft { get; set; }

        public bool Enabled => BlockName.Length > 0;

        public SectionCutBlockMap Clone() => (SectionCutBlockMap)MemberwiseClone();

        public SectionCutBlockMap Normalize()
        {
            BlockName = (BlockName ?? string.Empty).Trim();
            LengthParam = (LengthParam ?? string.Empty).Trim();
            FlipParam = (FlipParam ?? string.Empty).Trim();
            NameAttribute = (NameAttribute ?? string.Empty).Trim();
            NameEndAttribute = (NameEndAttribute ?? string.Empty).Trim();
            return this;
        }

        /// <summary>Mô tả ngắn cho dòng lệnh ("dài = Distance, lật = Flip, ký hiệu = ky hieu, chưa lật nhìn bên trái").</summary>
        public string Describe()
        {
            var parts = new List<string>();
            void Add(string label, string name)
            {
                if (name.Length > 0)
                {
                    parts.Add(label + " = " + name);
                }
            }

            Add("dài", LengthParam);
            Add("lật phía nhìn", FlipParam);
            Add("ký hiệu", NameAttribute);
            Add("ký hiệu đầu kia", NameEndAttribute);
            parts.Add("chưa lật nhìn bên " + (LooksLeft ? "trái" : "phải"));
            return string.Join(", ", parts);
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Normalize();

        private void SetDefaults()
        {
            BlockName = string.Empty;
            LengthParam = string.Empty;
            FlipParam = string.Empty;
            NameAttribute = string.Empty;
            NameEndAttribute = string.Empty;
            LooksLeft = true;
        }
    }

    /// <summary>Đường cắt vẽ bằng block động của công ty (ADR-0011 I8d): đề xuất ánh xạ, giá trị khi vẽ, đọc lại. Thuần — test <c>SectionCutBlocksTests</c>.</summary>
    public static class SectionCutBlocks
    {
        /// <summary>
        /// Đề xuất ánh xạ: dài = tham số khoảng cách tên DISTANCE / LENGTH / DAI / L… (không có thì khoảng cách đầu tiên), lật = tham số lật tên FLIP /
        /// LAT / HUONG… (không rõ thì lật đầu tiên), ký hiệu = thuộc tính KY HIEU / KYHIEU / TEN / MC / NAME (hai thuộc tính → đầu + đầu kia).
        /// Thuộc tính số bản vẽ (BANVE / SHEET) không ánh xạ — tool không ghi đè.
        /// </summary>
        public static SectionCutBlockMap Suggest(string blockName, IEnumerable<DynamicParameterInfo>? parameters, IEnumerable<string>? attributes)
        {
            List<DynamicParameterInfo> list = (parameters ?? Enumerable.Empty<DynamicParameterInfo>()).Where(p => p != null && p.Name.Length > 0).ToList();
            var map = new SectionCutBlockMap { BlockName = blockName ?? string.Empty };
            List<DynamicParameterInfo> distances = list.Where(p => p.Kind == DynamicParameterKind.Distance).ToList();
            map.LengthParam = (Named(distances, "DISTANCE", "LENGTH", "CHIEU DAI", "DAI", "L") ?? distances.FirstOrDefault())?.Name ?? string.Empty;
            List<DynamicParameterInfo> flips = list.Where(p => p.Kind == DynamicParameterKind.Flip).ToList();
            map.FlipParam = (Named(flips, "FLIP", "LAT", "HUONG NHIN", "HUONG") ?? flips.FirstOrDefault())?.Name ?? string.Empty;

            List<string> tags = (attributes ?? Enumerable.Empty<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t) && !IsSheetTag(t)).ToList();
            List<string> names = tags.Where(t => Matches(t, "KY HIEU", "KYHIEU", "TEN", "MC", "MAT CAT", "NAME", "MARK", "LABEL")).ToList();
            if (names.Count == 0 && tags.Count > 0)
            {
                names.Add(tags[0]);
            }

            map.NameAttribute = names.FirstOrDefault() ?? string.Empty;
            map.NameEndAttribute = names.Skip(1).FirstOrDefault() ?? string.Empty;
            return map.Normalize();
        }

        /// <summary>Giá trị tham số động khi vẽ: dài = chiều dài đường cắt (mm), lật = 1 khi phía nhìn khác phía chưa lật của block.</summary>
        public static Dictionary<string, double> Values(SectionCut cut, SectionCutBlockMap map)
        {
            if (cut is null)
            {
                throw new ArgumentNullException(nameof(cut));
            }

            var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (map is null)
            {
                return values;
            }

            if (map.LengthParam.Length > 0 && cut.Length > 0)
            {
                values[map.LengthParam] = cut.Length;
            }

            if (map.FlipParam.Length > 0)
            {
                values[map.FlipParam] = cut.LookLeft == map.LooksLeft ? 0 : 1;
            }

            return values;
        }

        /// <summary>Chữ thuộc tính ánh xạ: ký hiệu (cả hai đầu) = tên mặt cắt.</summary>
        public static Dictionary<string, string> Attributes(SectionCut cut, SectionCutBlockMap map)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (cut is null || map is null)
            {
                return values;
            }

            foreach ((string tag, string text) in new[] { (map.NameEndAttribute, cut.EndText), (map.NameAttribute, cut.StartText) }.Where(t => t.Item1.Length > 0))
            {
                values[tag] = text; // hai đầu có thể khác chữ (A – A')
            }

            return values;
        }

        /// <summary>
        /// Đọc chiều dài + phía nhìn từ block reference: dài = tham số dài × |tỷ lệ X| (không có tham số → <paramref name="fallbackLength"/> × |tỷ lệ
        /// X|), phía nhìn = phía chưa lật của block, đảo khi tham số lật bật, đảo tiếp khi reference bị MIRROR.
        /// </summary>
        public static (double Length, bool LookLeft) Read(SectionCutBlockMap map, IReadOnlyDictionary<string, double>? parameters, double scaleX,
            bool mirrored, double fallbackLength)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            double? length = Find(parameters, map.LengthParam);
            bool flipped = Find(parameters, map.FlipParam) is double flip && Math.Abs(flip) > 0.5;
            bool lookLeft = map.LooksLeft ^ flipped ^ mirrored;
            return ((length ?? fallbackLength) * Math.Abs(scaleX), lookLeft);
        }

        /// <summary>
        /// Sửa thuộc tính ký hiệu (block công ty hoặc đường cắt tool) → trường của đường cắt tool (<see cref="ViewSymbolAttributeTags.CutName"/> / <c>CutNameEnd</c>)
        /// để dùng chung <see cref="SymbolObjects.ApplyCutName"/>. Thuộc tính khác (số bản vẽ…) bỏ qua.
        /// </summary>
        public static List<FieldChange> ToCutFields(SectionCutBlockMap map, IEnumerable<FieldChange>? fields)
        {
            var result = new List<FieldChange>();
            if (map is null)
            {
                return result;
            }

            foreach (FieldChange field in fields ?? Enumerable.Empty<FieldChange>())
            {
                if (field?.Field is null || !field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string tag = field.Field.Substring(ChangeFields.AttributePrefix.Length);
                string? target = string.Equals(tag, ViewSymbolAttributeTags.CutName, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(tag, ViewSymbolAttributeTags.CutNameEnd, StringComparison.OrdinalIgnoreCase)
                    ? tag.ToUpperInvariant() // đường cắt của tool (vd. đối tác sửa bản cũ trước khi bạn đổi sang block công ty)
                    : DynamicDoors.Is(tag, map.NameAttribute) ? ViewSymbolAttributeTags.CutName
                    : DynamicDoors.Is(tag, map.NameEndAttribute) ? ViewSymbolAttributeTags.CutNameEnd
                    : null;
                if (target != null)
                {
                    result.Add(new FieldChange
                    {
                        Field = ChangeFields.AttributePrefix + target, Label = field.Label, Before = field.Before, After = field.After,
                    });
                }
            }

            return result;
        }

        private static double? Find(IReadOnlyDictionary<string, double>? parameters, string name)
        {
            if (parameters is null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            foreach (KeyValuePair<string, double> item in parameters)
            {
                if (DynamicDoors.Is(item.Key, name))
                {
                    return item.Value;
                }
            }

            return null;
        }

        private static DynamicParameterInfo? Named(List<DynamicParameterInfo> list, params string[] names) =>
            list.FirstOrDefault(p => names.Any(n => Key(p.Name) == Key(n)))
            ?? list.FirstOrDefault(p => names.Where(n => Key(n).Length >= 3).Any(n => Key(p.Name).Contains(Key(n))));

        private static bool IsSheetTag(string tag) => Matches(tag, "BANVE", "BAN VE", "SHEET", "SO BV", "SOBV", "DWG");

        private static bool Matches(string tag, params string[] names) =>
            names.Any(n => Key(tag) == Key(n)) || names.Where(n => Key(n).Length >= 3).Any(n => Key(tag).Contains(Key(n)));

        private static string Key(string? text) =>
            new string((text ?? string.Empty).ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
    }
}
