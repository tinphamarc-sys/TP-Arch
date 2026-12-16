using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Một bộ cao độ đã lưu ★: tên + các tầng (tên + cos, dưới → trên).</summary>
    [DataContract]
    public sealed class PersonalLevelTemplate
    {
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "levels", Order = 2)]
        public List<BuildingLevel> Levels { get; set; } = new List<BuildingLevel>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            Levels ??= new List<BuildingLevel>();
        }
    }

    /// <summary>
    /// Cao độ đã lưu ★ (13/12, như Lưới đã lưu V4-3 — spec free-drawing "Cao độ như lưới trục"): ★ Lưu trên mini panel trục cos ghi bộ cos đang chọn vào file trên máy
    /// <c>%AppData%\TPArch\Levels\level-templates.json</c> (lớp giao diện đọc / ghi); thẻ trên tab sắp theo tên, dùng ở mọi bản vẽ. Lưu lại cùng tên → thay. Thuần — test
    /// <c>PersonalLevelLibraryTests</c>.
    /// </summary>
    [DataContract]
    public sealed class PersonalLevelLibrary
    {
        public const int CurrentVersion = 1;

        public const string Marker = "★ ";

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; } = CurrentVersion;

        [DataMember(Name = "templates", Order = 2)]
        public List<PersonalLevelTemplate> Templates { get; set; } = new List<PersonalLevelTemplate>();

        /// <summary>Thêm / thay bộ tên <paramref name="name"/> (bản sao, bỏ mã tầng, dưới → trên). Tên rỗng / không có tầng → lỗi tiếng Việt.</summary>
        public string? Save(string name, IEnumerable<BuildingLevel> levels)
        {
            string clean = (name ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                return "Gõ tên trước khi lưu.";
            }

            List<BuildingLevel> copy = ProjectRules.Sorted(levels ?? Enumerable.Empty<BuildingLevel>())
                .Select(l => new BuildingLevel { Id = string.Empty, Name = (l.Name ?? string.Empty).Trim(), Elevation = l.Elevation }).ToList();
            if (copy.Count == 0)
            {
                return "Chưa có trục cos nào — không lưu.";
            }

            Templates.RemoveAll(t => string.Equals(t.Name, clean, StringComparison.OrdinalIgnoreCase));
            Templates.Add(new PersonalLevelTemplate { Name = clean, Levels = copy });
            Templates.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return null;
        }

        /// <summary>Tên gợi ý: "Cao độ 5 tầng"; trùng → " (2)", " (3)"…</summary>
        public string SuggestName(IReadOnlyCollection<BuildingLevel> levels)
        {
            string name = $"Cao độ {(levels?.Count ?? 0).ToString(CultureInfo.InvariantCulture)} tầng";
            string candidate = name;
            for (int k = 2; Templates.Any(t => string.Equals(t.Name, candidate, StringComparison.OrdinalIgnoreCase)); k++)
            {
                candidate = $"{name} ({k})";
            }

            return candidate;
        }

        public bool Remove(string name) =>
            Templates.RemoveAll(t => string.Equals(t.Name, (name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)) > 0;

        public PersonalLevelTemplate? Find(string name) =>
            Templates.FirstOrDefault(t => string.Equals(t.Name, (name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Tóm tắt cho thẻ: "5 tầng · ±0.000 → +13.500".</summary>
        public static string Summary(IReadOnlyList<BuildingLevel> levels)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels ?? Array.Empty<BuildingLevel>());
            if (sorted.Count == 0)
            {
                return "Trống";
            }

            string count = $"{sorted.Count.ToString(CultureInfo.InvariantCulture)} tầng";
            return sorted.Count == 1
                ? $"{count} · {ProjectRules.FormatCos(sorted[0].Elevation)}"
                : $"{count} · {ProjectRules.FormatCos(sorted[0].Elevation)} → {ProjectRules.FormatCos(sorted[sorted.Count - 1].Elevation)}";
        }

        /// <summary>
        /// Tóm tắt ngắn cho THẺ cao độ đã lưu (kiểu C, 15/12): "5 cao độ · tầng 3 600" — chiều cao tầng hay gặp nhất (bằng nhau thì lấy số lớn hơn), số nghìn cách
        /// bằng dấu cách như thiết kế. Một cao độ → "1 cao độ · ±0.000".
        /// </summary>
        public static string CardSummary(IReadOnlyList<BuildingLevel> levels)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels ?? Array.Empty<BuildingLevel>());
            if (sorted.Count == 0)
            {
                return "Trống";
            }

            string count = $"{sorted.Count.ToString(CultureInfo.InvariantCulture)} cao độ";
            if (sorted.Count == 1)
            {
                return $"{count} · {ProjectRules.FormatCos(sorted[0].Elevation)}";
            }

            double typical = Enumerable.Range(1, sorted.Count - 1)
                .Select(i => Math.Round(sorted[i].Elevation - sorted[i - 1].Elevation))
                .GroupBy(step => step)
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.Key)
                .First().Key;
            string height = typical.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");
            return $"{count} · tầng {height}";
        }

        public string ToJson() => JsonCodec.Serialize(this);

        /// <summary>Đọc file; hỏng / rỗng → thư viện trống.</summary>
        public static PersonalLevelLibrary FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new PersonalLevelLibrary();
            }

            try
            {
                PersonalLevelLibrary library = JsonCodec.Deserialize<PersonalLevelLibrary>(json!);
                library.Templates ??= new List<PersonalLevelTemplate>();
                library.Templates.RemoveAll(t => t is null || t.Levels is null || t.Levels.Count == 0);
                return library;
            }
            catch (Exception)
            {
                return new PersonalLevelLibrary();
            }
        }
    }
}
