using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Interop;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Nhận nuôi block đồ nội thất chưa có dữ liệu BIM (đối tác chèn thêm / dán từ file khác — ADR-0011 I8b): block đồ dựng sẵn
    /// <c>TPA_NT_&lt;LOẠI&gt;_&lt;R&gt;x&lt;S&gt;</c> (thuộc tính TEN / RONG / SAU), block thư viện file <c>TPA_NTF_…</c>, hoặc block đã dùng làm đồ trong bản vẽ →
    /// dữ liệu <see cref="Furniture"/> (mã mới). Tư thế giữ nguyên block (quy ước đồ: gốc = giữa cạnh sát tường). Thuần — test <c>FurnitureAdoptionTests</c>.
    /// </summary>
    public static class FurnitureAdoption
    {
        public const string FilePrefix = "TPA_NTF_";

        /// <summary>
        /// Tên gốc của block nạp từ file: file ở gốc thư viện = tên file (như trước 23/12); trong thư mục phòng / loại = cả đường dẫn, để hai phòng trùng tên file không đè nhau.
        /// Mẫu đủ ba mặt thêm cỡ + dấu nội dung ở cuối (<see cref="FurnitureModelRules.BlockName"/>).
        /// </summary>
        public static string FileBlock(string? file)
        {
            string name = file ?? string.Empty;
            name = name.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name;
            char[] bad = { '<', '>', '/', '\\', '"', ':', ';', '?', '*', '|', ',', '=', '`' };
            return FilePrefix + Plain(new string(name.Select(c => bad.Contains(c) ? '_' : c).ToArray()));
        }

        /// <summary>Tên block không dấu (quy chuẩn tương thích đối tác); bản vẽ trước 23/12 còn tên có dấu → so cũng bỏ dấu.</summary>
        private static string Plain(string text) => new string(text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());

        /// <summary>Block này nạp / dựng từ file thư viện <paramref name="file"/>.</summary>
        public static bool IsFromFile(string? blockName, string? file)
        {
            string name = Plain(ToolBlockNames.Canonical(blockName ?? string.Empty)), stem = FileBlock(file);
            return string.Equals(name, stem, StringComparison.OrdinalIgnoreCase)
                || (name.StartsWith(stem + "_", StringComparison.OrdinalIgnoreCase) && string.Equals(WithoutSize(name), stem, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Bỏ đuôi <c>_&lt;R&gt;x&lt;S&gt;_&lt;dấu&gt;</c> của block dựng từ mẫu ba mặt.</summary>
        private static string WithoutSize(string name) => SizeTail.Replace(name, string.Empty);

        private static readonly System.Text.RegularExpressions.Regex SizeTail = new System.Text.RegularExpressions.Regex(
            @"_([0-9]+(?:[.][0-9]+)?)x([0-9]+(?:[.][0-9]+)?)_[0-9a-f]{8}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>
        /// Dữ liệu đồ từ tên block + thuộc tính. <paramref name="libraryFile"/> = tên file thư viện ứng với block <c>TPA_NTF_…</c> (module tìm);
        /// <paramref name="width"/> / <paramref name="depth"/> = kích thước đo từ hình block (đồ thư viện / bản vẽ). Tên rỗng → null.
        /// </summary>
        public static Furniture? FromBlock(string? blockName, IReadOnlyDictionary<string, string>? attributes, double width, double depth,
            string? libraryFile = null)
        {
            string name = ToolBlockNames.Canonical((blockName ?? string.Empty).Trim()); // tên theo mã dự án (27/11) → tên gốc
            if (name.Length == 0)
            {
                return null;
            }

            var item = new Furniture { Id = Guid.NewGuid().ToString("D") };
            if (name.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                string stem = WithoutSize(name).Substring(FilePrefix.Length);
                item.Source = FurnitureSource.File;
                item.Key = string.IsNullOrEmpty(libraryFile) ? stem + ".dwg" : libraryFile!;
                FurnitureChoice file = FurnitureLibraryRules.FromFile(item.Key);
                item.Name = string.IsNullOrEmpty(libraryFile) ? stem : file.Name;
                item.Category = file.Category;
                item.Width = width;
                item.Depth = depth;
                if ((width <= 0 || depth <= 0) && SizeTail.Match(name) is { Success: true } size) // chưa có hình để đo: cỡ ghi trong tên block mẫu ba mặt
                {
                    item.Width = double.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture);
                    item.Depth = double.Parse(size.Groups[2].Value, CultureInfo.InvariantCulture);
                }

                item.Name = Text(attributes, FurnitureAttributeTags.Name) ?? item.Name;
                item.Code = Text(attributes, FurnitureAttributeTags.Code) ?? item.Code;
                item.Height = Positive(attributes, FurnitureAttributeTags.Height) ?? item.Height;
                item.Elevation = Positive(attributes, FurnitureAttributeTags.Elevation) ?? item.Elevation;
                return item;
            }

            if (TryParseBuiltin(name, out string kind, out double builtinWidth, out double builtinDepth))
            {
                FurnitureDefinition? definition = FurnitureRules.Find(kind);
                item.Source = FurnitureSource.Builtin;
                item.Key = kind;
                item.Name = Text(attributes, FurnitureAttributeTags.Name) ?? definition?.Name ?? kind;
                item.Category = definition?.Category ?? string.Empty;
                item.Width = Positive(attributes, FurnitureAttributeTags.Width) ?? builtinWidth;
                item.Depth = Positive(attributes, FurnitureAttributeTags.Depth) ?? builtinDepth;
                FurnitureRules.FillFromCatalog(item);
                item.Code = Text(attributes, FurnitureAttributeTags.Code) ?? item.Code;
                item.Height = Positive(attributes, FurnitureAttributeTags.Height) ?? item.Height;
                if (AttributeValues.TryParseNumber(Text(attributes, FurnitureAttributeTags.Elevation), out double elevation) && elevation >= 0)
                {
                    item.Elevation = elevation;
                }

                return item;
            }

            item.Source = FurnitureSource.Drawing;
            item.Key = name;
            item.Name = name;
            item.Category = "Block trong bản vẽ";
            item.Width = width;
            item.Depth = depth;
            return item;
        }

        /// <summary>Tên block đồ dựng sẵn <c>TPA_NT_&lt;LOẠI&gt;_&lt;R&gt;x&lt;S&gt;</c> (<see cref="FurnitureRules.BlockName"/>) → loại (chữ thường) + kích thước.</summary>
        public static bool TryParseBuiltin(string? blockName, out string kind, out double width, out double depth)
        {
            kind = string.Empty;
            width = 0;
            depth = 0;
            const string prefix = "TPA_NT_";
            string name = ToolBlockNames.Canonical(blockName ?? string.Empty);
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || name.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string rest = name.Substring(prefix.Length);
            int split = rest.LastIndexOf('_');
            if (split <= 0)
            {
                return false;
            }

            string[] size = rest.Substring(split + 1).Split('x', 'X');
            if (size.Length != 2
                || !double.TryParse(size[0], NumberStyles.Float, CultureInfo.InvariantCulture, out width)
                || !double.TryParse(size[1], NumberStyles.Float, CultureInfo.InvariantCulture, out depth))
            {
                return false;
            }

            string code = rest.Substring(0, split);
            kind = FurnitureRules.Catalog.FirstOrDefault(d => string.Equals(d.Kind, code, StringComparison.OrdinalIgnoreCase))?.Kind
                ?? code.ToLowerInvariant();
            return true;
        }

        private static string? Text(IReadOnlyDictionary<string, string>? attributes, string tag)
        {
            if (attributes is null)
            {
                return null;
            }

            string? value = attributes.FirstOrDefault(a => string.Equals(a.Key, tag, StringComparison.OrdinalIgnoreCase)).Value;
            return string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
        }

        private static double? Positive(IReadOnlyDictionary<string, string>? attributes, string tag) =>
            AttributeValues.TryParseNumber(Text(attributes, tag), out double value) && value > 0 ? value : (double?)null;
    }
}
