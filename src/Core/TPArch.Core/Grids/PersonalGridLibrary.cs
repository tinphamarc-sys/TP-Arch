using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>Một mẫu lưới cá nhân: tên + lưới (toạ độ lưới, gốc 0).</summary>
    [DataContract]
    public sealed class PersonalGridTemplate
    {
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "grid", Order = 2)]
        public GridSystem Grid { get; set; } = new GridSystem();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            Grid ??= new GridSystem();
        }
    }

    /// <summary>
    /// Thư viện mẫu lưới cá nhân (G7, spec grid-v2 mục Giao diện 2 "mẫu cá nhân"): theo người dùng Windows, file <c>%AppData%\TPArch\Grids\grid-templates.json</c>
    /// (lớp giao diện đọc / ghi file). Lưu lại cùng tên → thay mẫu cũ. Bảng lưới hiện sau các mẫu có sẵn, tên có dấu ★.
    /// </summary>
    [DataContract]
    public sealed class PersonalGridLibrary
    {
        public const int CurrentVersion = 1;

        public const string Marker = "★ ";

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; } = CurrentVersion;

        [DataMember(Name = "templates", Order = 2)]
        public List<PersonalGridTemplate> Templates { get; set; } = new List<PersonalGridTemplate>();

        /// <summary>Thêm / thay mẫu tên <paramref name="name"/> bằng bản sao của <paramref name="grid"/>. Tên rỗng / lưới không có trục → lỗi tiếng Việt.</summary>
        public string? Save(string name, GridSystem grid)
        {
            string clean = (name ?? string.Empty).Trim();
            if (clean.Length == 0)
            {
                return "Gõ tên mẫu trước khi lưu.";
            }

            if (grid is null || grid.Axes.Count == 0)
            {
                return "Lưới chưa có trục — không lưu mẫu.";
            }

            Templates.RemoveAll(t => string.Equals(t.Name, clean, StringComparison.OrdinalIgnoreCase));
            Templates.Add(new PersonalGridTemplate { Name = clean, Grid = grid.Clone() });
            Templates.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return null;
        }

        /// <summary>
        /// Tên gợi ý khi người dùng lưu mẫu mà chưa gõ tên: "Lưới 5 × 4 trục" (số trục từng nhóm, "+ n" trục lẻ); trùng mẫu đã có → thêm " (2)", " (3)"…
        /// </summary>
        public string SuggestName(GridSystem grid)
        {
            GridSystem system = grid ?? new GridSystem();
            List<string> parts = system.Groups.Select(g => system.AxesOf(g.Id).Count).Where(n => n > 0).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
            int free = system.Axes.Count(a => string.IsNullOrEmpty(a.Group) || system.FindGroup(a.Group) is null);
            string counts = parts.Count == 0 ? free.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Join(" × ", parts) + (free > 0 ? $" + {free}" : string.Empty);
            string name = $"Lưới {counts} trục";
            string candidate = name;
            for (int k = 2; Templates.Any(t => string.Equals(t.Name, candidate, StringComparison.OrdinalIgnoreCase)); k++)
            {
                candidate = $"{name} ({k})";
            }

            return candidate;
        }

        public bool Remove(string name) =>
            Templates.RemoveAll(t => string.Equals(t.Name, (name ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)) > 0;

        /// <summary>Mẫu cho bảng lưới: tên "★ tên", mô tả = tóm tắt lưới, mỗi lần dùng là một bản sao.</summary>
        public List<GridTemplate> ToTemplates() =>
            Templates.Select(t =>
            {
                GridSystem grid = t.Grid.Clone();
                return new GridTemplate("personal:" + t.Name, Marker + t.Name, "Mẫu cá nhân — " + GridTable.Summary(grid), () => grid.Clone(), personal: true);
            }).ToList();

        /// <summary>Tên mẫu từ tên hiển thị (bỏ dấu ★).</summary>
        public static string NameOf(GridTemplate template) =>
            template is null ? string.Empty : template.Name.StartsWith(Marker, StringComparison.Ordinal) ? template.Name.Substring(Marker.Length) : template.Name;

        public string ToJson() => JsonCodec.Serialize(this);

        /// <summary>Đọc file; hỏng / rỗng → thư viện trống (không làm hỏng bảng lưới).</summary>
        public static PersonalGridLibrary FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new PersonalGridLibrary();
            }

            try
            {
                PersonalGridLibrary library = JsonCodec.Deserialize<PersonalGridLibrary>(json!);
                library.Templates ??= new List<PersonalGridTemplate>();
                library.Templates.RemoveAll(t => t is null || t.Grid is null);
                return library;
            }
            catch (Exception)
            {
                return new PersonalGridLibrary();
            }
        }
    }
}
