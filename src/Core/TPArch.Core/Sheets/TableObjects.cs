using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Sheets
{
    /// <summary>
    /// Phần người dùng / đối tác sửa tay trên một bảng của tool, giữ qua các lần vẽ lại (ADR-0011 I7d). Lưu trên đối tượng Table, khóa
    /// <see cref="TableObjects.OverrideKey"/> (bên cạnh dữ liệu của bảng — module nào vẽ bảng cũng dùng chung).
    /// </summary>
    [DataContract]
    public sealed class TableOverride
    {
        public TableOverride()
        {
            SetDefaults();
        }

        /// <summary>Tiêu đề riêng; rỗng = tiêu đề tool tự đặt. Từ 26/12 chỉ để bản tool cũ mở lại vẫn thấy: chữ người dùng gõ nằm ngay trên ô, nhận ra nhờ <see cref="Memory"/>.</summary>
        [DataMember(Name = "title", Order = 1)]
        public string Title { get; set; } = null!;

        /// <summary>Sổ lần vẽ trước (<see cref="TableKeeper"/>); rỗng = bảng do bản cũ vẽ.</summary>
        [DataMember(Name = "memory", Order = 2, EmitDefaultValue = false)]
        public TableMemory Memory { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => (Title, Memory) = (Title ?? string.Empty, Memory ?? new TableMemory());

        private void SetDefaults() => (Title, Memory) = (string.Empty, new TableMemory());
    }

    /// <summary>Một ô dữ liệu đối tác / người dùng sửa (không phải tiêu đề, đầu cột).</summary>
    public sealed class TableCellEdit
    {
        public TableCellEdit(int row, int column, string columnKey, string before, string after, IReadOnlyDictionary<string, string> rowValues, string rowKey = "")
        {
            RowKey = rowKey;
            Row = row;
            Column = column;
            ColumnKey = columnKey ?? string.Empty;
            Before = before ?? string.Empty;
            After = after ?? string.Empty;
            RowValues = rowValues ?? new Dictionary<string, string>();
        }

        /// <summary>Khóa của dòng (<see cref="TableSpec.RowKeys"/>); rỗng = sửa đọc từ file đối tác, chỉ biết <see cref="RowValues"/>.</summary>
        public string RowKey { get; }

        /// <summary>Dòng (1 = dòng đầu dưới hàng đầu cột; dòng tổng là dòng cuối).</summary>
        public int Row { get; }

        /// <summary>Cột (từ 0); -1 = không tìm thấy cột trong vân tay gốc.</summary>
        public int Column { get; }

        public string ColumnKey { get; }

        public string Before { get; }

        public string After { get; }

        /// <summary>Các ô cùng dòng lúc tool ghi (khóa cột → chữ) — để biết dòng đó là gì (vd. số hiệu bản vẽ).</summary>
        public IReadOnlyDictionary<string, string> RowValues { get; }

        public string Value(string columnKey) => RowValues.TryGetValue(columnKey, out string? value) ? value ?? string.Empty : string.Empty;
    }

    /// <summary>Các sửa trên một bảng, đã phân loại.</summary>
    public sealed class TableEdits
    {
        /// <summary>Tiêu đề mới (null = không sửa tiêu đề).</summary>
        public string? Title { get; set; }

        /// <summary>Đầu cột bị sửa (dòng 0).</summary>
        public List<TableCellEdit> Heads { get; } = new List<TableCellEdit>();

        public List<TableCellEdit> Cells { get; } = new List<TableCellEdit>();

        public bool IsEmpty => Title is null && Heads.Count == 0 && Cells.Count == 0;
    }

    /// <summary>
    /// Bảng của tool là đối tượng AutoCAD Table (ADR-0011 I7d, spec docs/specs/interop/README.md "Ghi chú I7d"): mỗi ô thành một "thuộc tính" của
    /// vân tay — tiêu đề <c>TIEU_DE</c>, đầu cột <c>DAU_COT_&lt;n&gt;</c>, ô <c>&lt;KHÓA CỘT&gt;_&lt;dòng&gt;</c> (khóa cột = tên cột không dấu, vd.
    /// <c>TEN_BAN_VE_3</c>). Bộ quét so 3 chiều như block thuộc tính.
    /// </summary>
    public static class TableObjects
    {
        public const string TitleKey = "TIEU_DE";

        public const string HeadPrefix = "DAU_COT_";

        /// <summary>"Tên block" trong vân tay của bảng (Table không có block có tên — block *T của AutoCAD đổi theo file).</summary>
        public const string BlockName = "TABLE";

        /// <summary>Khóa Extension Dictionary của <see cref="TableOverride"/>.</summary>
        public const string OverrideKey = "TPA_TBL";

        public const string OverrideType = "tpa.tableoverride";

        public static readonly EnvelopeSerializer<TableOverride> Overrides = new EnvelopeSerializer<TableOverride>(OverrideType, 1);

        public static bool IsOverride(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, OverrideType, StringComparison.Ordinal);

        /// <summary>Tên cột → khóa không dấu, chữ HOA, nối bằng "_" ("TÊN BẢN VẼ" → TEN_BAN_VE, "DT (m²)" → DT_M2); rỗng → COT_&lt;n&gt;.</summary>
        public static string ColumnKey(string? head, int index)
        {
            var key = new StringBuilder();
            foreach (char raw in (head ?? string.Empty).Replace('Đ', 'D').Replace('đ', 'd').Normalize(NormalizationForm.FormKD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                char c = char.ToUpperInvariant(raw);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    key.Append(c);
                }
                else if (key.Length > 0 && key[key.Length - 1] != '_')
                {
                    key.Append('_');
                }
            }

            string result = key.ToString().TrimEnd('_');
            return result.Length > 0 ? result : "COT_" + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Khóa từng cột, không trùng (cột trùng tên thêm "_2", "_3"…).</summary>
        public static List<string> ColumnKeys(IReadOnlyList<string>? heads)
        {
            var keys = new List<string>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < (heads?.Count ?? 0); c++)
            {
                string key = ColumnKey(heads![c], c);
                string unique = key;
                for (int n = 2; !used.Add(unique); n++)
                {
                    unique = key + "_" + n.ToString(CultureInfo.InvariantCulture);
                }

                keys.Add(unique);
            }

            return keys;
        }

        /// <summary>Khóa một ô dữ liệu (dòng từ 1).</summary>
        public static string CellKey(string columnKey, int row) => columnKey + "_" + row.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Giá trị "thuộc tính" của bảng cho vân tay: tiêu đề, đầu cột, mọi ô. <paramref name="grid"/>: hàng 0 = đầu cột, sau đó các dòng (lớp Cad
        /// đọc từ Table, <see cref="Values(TableSpec, string)"/> tính từ nội dung tool vẽ — hai đường cho cùng khóa).
        /// </summary>
        public static Dictionary<string, string> Values(string? title, IReadOnlyList<IReadOnlyList<string>>? grid)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [TitleKey] = title ?? string.Empty };
            if (grid is null || grid.Count == 0)
            {
                return values;
            }

            IReadOnlyList<string> heads = grid[0] ?? Array.Empty<string>();
            List<string> keys = ColumnKeys(heads);
            for (int c = 0; c < keys.Count; c++)
            {
                values[HeadPrefix + (c + 1).ToString(CultureInfo.InvariantCulture)] = heads[c] ?? string.Empty;
            }

            for (int r = 1; r < grid.Count; r++)
            {
                for (int c = 0; c < keys.Count; c++)
                {
                    IReadOnlyList<string>? row = grid[r];
                    values[CellKey(keys[c], r)] = row != null && c < row.Count ? row[c] ?? string.Empty : string.Empty;
                }
            }

            return values;
        }

        /// <summary>Ngược của <see cref="Values(string, IReadOnlyList{IReadOnlyList{string}})"/>: vân tay → chữ từng ô, hàng 0 = tiêu đề. null = không phải vân tay của bảng.</summary>
        public static List<IReadOnlyList<string>>? Grid(IReadOnlyDictionary<string, string>? values)
        {
            var heads = new List<string>();
            for (int c = 1; values != null && values.TryGetValue(HeadPrefix + c.ToString(CultureInfo.InvariantCulture), out string? head); c++)
            {
                heads.Add(head ?? string.Empty);
            }

            if (heads.Count == 0)
            {
                return null;
            }

            string[] Line(Func<int, string?> text) => Enumerable.Range(0, heads.Count).Select(c => text(c) ?? string.Empty).ToArray();
            string? Value(string key) => values!.TryGetValue(key, out string? value) ? value : null;
            List<string> keys = ColumnKeys(heads);
            var grid = new List<IReadOnlyList<string>> { Line(c => c == 0 ? Value(TitleKey) : null), heads };
            for (int r = 1; Value(CellKey(keys[0], r)) != null; r++)
            {
                int row = r;
                grid.Add(Line(c => Value(CellKey(keys[c], row))));
            }

            return grid;
        }

        public static Dictionary<string, string> Values(TableSpec spec, string? title = null)
        {
            if (spec is null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            return Values(string.IsNullOrEmpty(title) ? spec.Title : title, spec.Grid());
        }

        /// <summary>
        /// Phân loại các trường "Chữ …" (<see cref="ChangeFields.AttributePrefix"/>) đổi trên bảng. <paramref name="baseValues"/> = thuộc tính vân
        /// tay lúc tool ghi (để biết cột, dòng). Trường khác (vị trí, layer…) bỏ qua.
        /// </summary>
        public static TableEdits Classify(IEnumerable<FieldChange>? fields, IReadOnlyDictionary<string, string>? baseValues)
        {
            var edits = new TableEdits();
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> pair in baseValues ?? new Dictionary<string, string>())
            {
                values[pair.Key] = pair.Value ?? string.Empty;
            }

            var heads = new List<string>();
            for (int c = 1; values.TryGetValue(HeadPrefix + c.ToString(CultureInfo.InvariantCulture), out string? head); c++)
            {
                heads.Add(head);
            }

            List<string> keys = ColumnKeys(heads);
            foreach (FieldChange field in fields ?? Enumerable.Empty<FieldChange>())
            {
                if (field is null || !field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string key = field.Field.Substring(ChangeFields.AttributePrefix.Length);
                if (string.Equals(key, TitleKey, StringComparison.OrdinalIgnoreCase))
                {
                    edits.Title = field.After ?? string.Empty;
                    continue;
                }

                if (key.StartsWith(HeadPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    int at = int.TryParse(key.Substring(HeadPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n - 1 : -1;
                    edits.Heads.Add(new TableCellEdit(0, at, at >= 0 && at < keys.Count ? keys[at] : string.Empty, field.Before ?? string.Empty, field.After ?? string.Empty,
                        new Dictionary<string, string>(), TableKeys.Heads));
                    continue;
                }

                int split = key.LastIndexOf('_');
                if (split <= 0 || !int.TryParse(key.Substring(split + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int row) || row < 1)
                {
                    continue;
                }

                string columnKey = key.Substring(0, split);
                int column = keys.FindIndex(k => string.Equals(k, columnKey, StringComparison.OrdinalIgnoreCase));
                var rowValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string k in keys)
                {
                    rowValues[k] = values.TryGetValue(CellKey(k, row), out string? cell) ? cell : string.Empty;
                }

                edits.Cells.Add(new TableCellEdit(row, column, columnKey.ToUpperInvariant(), field.Before ?? string.Empty, field.After ?? string.Empty, rowValues));
            }

            return edits;
        }

        /// <summary>Báo ngắn các ô bảng giữ theo chữ người dùng gõ (mô hình không hiểu được); null = không có ô nào.</summary>
        public static string? KeptNote(IReadOnlyList<TableCellEdit> cells, TableSpec spec)
        {
            const int most = 3;
            if (cells is null || cells.Count == 0)
            {
                return null;
            }

            string Head(string key) => spec.Text(TableKeys.Heads, key) is string head && head.Length > 0 ? head : key;
            IEnumerable<string> shown = cells.Take(most).Select(c => c.After.Trim().Length == 0 ? $"{Head(c.ColumnKey)} để trống" : $"{Head(c.ColumnKey)}: {c.Before.Trim()} → {c.After.Trim()}");
            return $"giữ {cells.Count.ToString(CultureInfo.InvariantCulture)} ô bạn gõ ({string.Join(", ", shown)}{(cells.Count > most ? "…" : string.Empty)}); muốn lại chữ của tool thì bấm vào bảng, nút ↺";
        }

        /// <summary>Ghi chú cho ô số liệu tool tự tính (không áp ngược được vào mô hình).</summary>
        public static string ComputedNote(TableCellEdit cell) =>
            $"ô {cell.ColumnKey} dòng {cell.Row.ToString(CultureInfo.InvariantCulture)} (\"{cell.Before}\" → \"{cell.After}\") do tool tự tính theo mô hình — sửa ở mô hình, bảng vẽ lại theo mô hình";
    }
}
