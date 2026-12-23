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
                string stem = name.Substring(FilePrefix.Length);
                item.Source = FurnitureSource.File;
                item.Key = string.IsNullOrEmpty(libraryFile) ? stem + ".dwg" : libraryFile!;
                FurnitureChoice file = FurnitureLibraryRules.FromFile(item.Key);
                item.Name = string.IsNullOrEmpty(libraryFile) ? stem : file.Name;
                item.Category = file.Category;
                item.Width = width;
                item.Depth = depth;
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
