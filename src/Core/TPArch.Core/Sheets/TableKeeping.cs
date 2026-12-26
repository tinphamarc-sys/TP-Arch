using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;

namespace TPArch.Core.Sheets
{
    /// <summary>
    /// Khóa hàng của bảng: <c>món</c> hoặc <c>món¦biến thể</c>. Phần món giữ nguyên khi món đổi cỡ, đổi giá (cửa D1 từ 900 sang 1000 vẫn là hàng của D1): chữ người
    /// dùng gõ trên hàng đó không mất.
    /// </summary>
    public static class TableKeys
    {
        public const string Title = "#TIEU_DE";

        public const string Heads = "#DAU_COT";

        public const string Totals = "#TONG";

        /// <summary>Khóa cột số thứ tự (<see cref="TableObjects.ColumnKey"/>).</summary>
        public const string Number = "STT";

        /// <summary>Hàng, cột do người dùng thêm. Cột thêm có số riêng (<c>+1</c>, <c>+2</c>…): chữ trên đó tìm lại được khi hàng đi rồi về.</summary>
        public const string Own = "+";

        private const char Variant = '¦';

        public static string Row(string item, params object[] variant) =>
            variant.Length == 0 ? item : item + Variant + string.Join("|", variant.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture)));

        public static string Item(string key)
        {
            int cut = key.IndexOf(Variant);
            return cut < 0 ? key : key.Substring(0, cut);
        }

        public static bool IsOwn(string? key) => key is null || key.StartsWith(Own, StringComparison.Ordinal);

        internal static int OwnNumber(string key) =>
            IsOwn(key) && int.TryParse(key.Substring(Own.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;

        /// <summary>Hàng dữ liệu của tool (không phải tiêu đề, đầu cột, dòng tổng, hàng người dùng thêm).</summary>
        public static bool IsData(string? key) => !IsOwn(key) && key!.Length > 0 && key[0] != '#';
    }

    /// <summary>Một chữ của người dùng trên bảng, theo khóa hàng + khóa cột.</summary>
    [DataContract]
    public sealed class TableText
    {
        private static readonly Regex Symbols = new Regex("%%[a-z]", RegexOptions.CultureInvariant);

        [DataMember(Name = "row", Order = 1)]
        public string Row { get; set; } = string.Empty;

        [DataMember(Name = "col", Order = 2)]
        public string Column { get; set; } = string.Empty;

        [DataMember(Name = "text", Order = 3)]
        public string Text { get; set; } = string.Empty;

        public static bool Same(string? a, string? b) => string.Equals(Plain(a), Plain(b), StringComparison.Ordinal);

        /// <summary>Chữ thường → chữ ghi vào ô (ô hiểu theo MText: \ { } là mã định dạng, xuống dòng là \P).</summary>
        public static string Escape(string? text) =>
            (text ?? string.Empty).Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}").Replace("\r\n", "\\P").Replace("\n", "\\P");

        private static readonly char[] Codes = { '\\', '{', '}' };

        /// <summary>
        /// Chữ đọc được của một ô đang mang mã định dạng MText. Không nhờ AutoCAD bỏ mã hộ: nó nuốt mất \ { } của người dùng và nhân ba dấu xuống dòng (đo 26/12).
        /// </summary>
        public static string Read(string? raw)
        {
            if (string.IsNullOrEmpty(raw) || raw!.IndexOfAny(Codes) < 0)
            {
                return raw ?? string.Empty;
            }

            var text = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] != '\\' || i + 1 == raw.Length)
                {
                    text.Append(raw[i] == '{' || raw[i] == '}' ? string.Empty : raw[i].ToString());
                    continue;
                }

                char code = raw[++i];
                if ("\\{}".IndexOf(code) >= 0)
                {
                    text.Append(code);
                }
                else if ("PXN".IndexOf(code) >= 0)
                {
                    text.Append('\n');
                }
                else if (code == '~')
                {
                    text.Append(' ');
                }
                else if (code == 'U' && i + 5 < raw.Length && raw[i + 1] == '+' && int.TryParse(raw.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int letter))
                {
                    text.Append((char)letter);
                    i += 5;
                }
                else if ("LlOoKk".IndexOf(code) < 0)
                {
                    int end = raw.IndexOf(';', i);
                    if (end < 0)
                    {
                        text.Append('\\').Append(code); // không phải mã: để nguyên
                        continue;
                    }

                    text.Append(code == 'S' ? raw.Substring(i + 1, end - i - 1).Replace('^', '/').Replace('#', '/') : string.Empty); // phân số xếp chồng
                    i = end;
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// Chữ ghi vào ô đang mang <paramref name="raw"/> (kèm mã định dạng): chữ cũ <paramref name="plain"/> nằm trọn trong đó thì chỉ thay đúng chữ, giữ định dạng
        /// người dùng đặt trong ô (đậm, màu, gạch chân…).
        /// </summary>
        public static string Rewrite(string? raw, string? plain, string? text)
        {
            string old = Escape((plain ?? string.Empty).Trim());
            string next = Escape(text);
            int at = string.IsNullOrEmpty(raw) || old.Length == 0 || raw == old ? -1 : raw!.IndexOf(old, StringComparison.Ordinal);
            return at < 0 || raw!.IndexOf(old, at + 1, StringComparison.Ordinal) >= 0 ? next : raw.Substring(0, at) + next + raw.Substring(at + old.Length);
        }

        /// <summary>AutoCAD trả chữ trong ô hơi khác lúc ghi: %%c thành %%C, xuống dòng thành \r\n.</summary>
        private static string Plain(string? text) =>
            Symbols.Replace((text ?? string.Empty).Replace("\r", string.Empty).Trim(), m => m.Value.ToUpperInvariant());

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => (Row, Column, Text) = (Row ?? string.Empty, Column ?? string.Empty, Text ?? string.Empty);
    }

    /// <summary>
    /// Sổ của một bảng: lần ghi trước trên bảng có những hàng, cột nào và tool đã ghi chữ gì vào từng ô. So với bảng đang có là biết người dùng đã gõ ô nào, xóa hàng,
    /// cột nào, thêm gì.
    /// </summary>
    [DataContract]
    public sealed class TableMemory
    {
        /// <summary>Khóa từng hàng, đúng thứ tự trên bảng (hàng người dùng thêm = <see cref="TableKeys.Own"/>).</summary>
        [DataMember(Name = "rows", Order = 1)]
        public List<string> Rows { get; set; } = new List<string>();

        [DataMember(Name = "cols", Order = 2)]
        public List<string> Columns { get; set; } = new List<string>();

        /// <summary>Chữ tool tính cho từng ô (kể cả ô người dùng đang gõ đè; ô của người dùng = rỗng; ô đang khuất dưới ô gộp = null: tách ra là tool ghi lại chữ).</summary>
        [DataMember(Name = "texts", Order = 3)]
        public List<List<string?>> Texts { get; set; } = new List<List<string?>>();

        /// <summary>Hàng, cột của tool mà người dùng đã xóa: thôi vẽ.</summary>
        [DataMember(Name = "goneRows", Order = 4, EmitDefaultValue = false)]
        public List<string> GoneRows { get; set; } = new List<string>();

        [DataMember(Name = "goneCols", Order = 5, EmitDefaultValue = false)]
        public List<string> GoneColumns { get; set; } = new List<string>();

        /// <summary>Chữ của người dùng trên hàng, cột đang vắng (mô hình hết món đó, người dùng xóa / ẩn): hàng, cột quay lại thì chữ quay lại.</summary>
        [DataMember(Name = "kept", Order = 6, EmitDefaultValue = false)]
        public List<TableText> Kept { get; set; } = new List<TableText>();

        /// <summary>Chữ của người dùng trên các hàng của tool: ô gõ đè (đã xét rồi, không hỏi lại mô hình mỗi lần bảng đổi) và ô ở cột người dùng thêm.</summary>
        [DataMember(Name = "typed", Order = 7, EmitDefaultValue = false)]
        public List<TableText> Typed { get; set; } = new List<TableText>();

        public bool IsEmpty => Rows.Count == 0 || Columns.Count == 0;

        /// <summary>Chữ tool đã tính cho ô này lần trước; null = lần trước chưa có ô này, hoặc nó khuất dưới ô gộp. Hàng tiêu đề chỉ có một chữ, không theo cột nào (ô gộp cả bề ngang).</summary>
        public string? Wrote(string? row, string? column)
        {
            (int r, int c) = Place(row, column);
            return r < 0 || c < 0 || r >= Texts.Count || c >= Texts[r].Count ? null : Texts[r][c];
        }

        /// <summary>Mô hình đã nhận chữ người dùng gõ ở ô này (hoặc người dùng đòi lại chữ của tool): từ nay ô lại theo mô hình.</summary>
        public void Accept(string row, string column, string text)
        {
            if (Wrote(row, column) != null)
            {
                (int r, int c) = Place(row, column);
                Texts[r][c] = text;
            }
        }

        private (int Row, int Column) Place(string? row, string? column) =>
            (row is null || TableKeys.IsOwn(row) ? -1 : Rows.IndexOf(row), row == TableKeys.Title ? 0 : column is null || TableKeys.IsOwn(column) ? -1 : Columns.IndexOf(column));

        internal TableMemory Copy() => new TableMemory
        {
            Rows = Rows.ToList(), Columns = Columns.ToList(), Texts = Texts.Select(r => r.ToList()).ToList(), GoneRows = GoneRows.ToList(), GoneColumns = GoneColumns.ToList(),
            Kept = Kept.ToList(), Typed = Typed.ToList(),
        };

        /// <summary>Hiện lại hàng, cột người dùng đã xóa; không nói cái nào = hiện hết.</summary>
        public void Show(params string[] keys)
        {
            GoneRows = keys.Length == 0 ? new List<string>() : GoneRows.Except(keys).ToList();
            GoneColumns = keys.Length == 0 ? new List<string>() : GoneColumns.Except(keys).ToList();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Rows ??= new List<string>();
            Columns ??= new List<string>();
            Texts ??= new List<List<string?>>();
            Texts = Texts.Select(t => t ?? new List<string?>()).ToList();
            GoneRows ??= new List<string>();
            GoneColumns ??= new List<string>();
            Kept ??= new List<TableText>();
            Typed ??= new List<TableText>();
        }
    }

    /// <summary>Một ô đang có trên bản vẽ.</summary>
    public readonly struct TableCell
    {
        public TableCell(string? text, bool locked = false)
        {
            Text = text ?? string.Empty;
            Locked = locked;
        }

        public string Text { get; }

        /// <summary>Tool không ghi vào ô này: công thức, ô bị khóa, ô khuất dưới ô gộp.</summary>
        public bool Locked { get; }

        /// <summary>Khuất dưới ô gộp (không đọc chữ của nó).</summary>
        internal bool Covered => Locked && Text.Length == 0;
    }

    /// <summary>Một vùng ô gộp, tính cả hàng, cột ở hai đầu.</summary>
    public readonly struct TableMerge
    {
        public TableMerge(int top, int left, int bottom, int right)
        {
            Top = top;
            Left = left;
            Bottom = bottom;
            Right = right;
        }

        public int Top { get; }

        public int Left { get; }

        public int Bottom { get; }

        public int Right { get; }

        /// <summary>Ô khuất: chữ của vùng gộp nằm ở ô đầu.</summary>
        public bool Hides(int row, int column) => row >= Top && row <= Bottom && column >= Left && column <= Right && (row != Top || column != Left);
    }

    /// <summary>Bảng đang có trên bản vẽ: chữ từng ô + khóa tool đã đánh trên từng hàng, cột (null = không có khóa: người dùng thêm).</summary>
    public sealed class TableGrid
    {
        public TableGrid(IReadOnlyList<string?> rows, IReadOnlyList<string?> columns, IReadOnlyList<IReadOnlyList<TableCell>> cells, IReadOnlyList<TableMerge>? merges = null)
        {
            Rows = rows;
            Columns = columns;
            Cells = cells;
            Merges = merges ?? Array.Empty<TableMerge>();
        }

        public IReadOnlyList<string?> Rows { get; }

        public IReadOnlyList<string?> Columns { get; }

        public IReadOnlyList<IReadOnlyList<TableCell>> Cells { get; }

        public IReadOnlyList<TableMerge> Merges { get; }

        /// <summary>Cột mang chữ của hàng tiêu đề (ô gộp: ô đầu của nó; các ô khuất phía sau bị khóa).</summary>
        public int TitleAt(int row)
        {
            IReadOnlyList<TableCell> cells = Cells[row];
            int first = -1;
            for (int c = 0; c < cells.Count; c++)
            {
                if (!cells[c].Locked || cells[c].Text.Length > 0)
                {
                    if (cells[c].Text.Length > 0)
                    {
                        return c;
                    }

                    first = first < 0 ? c : first;
                }
            }

            return Math.Max(0, first);
        }
    }

    public enum TableStepKind
    {
        DeleteRow,
        DeleteColumn,
        InsertRow,
        InsertColumn,

        /// <summary>Hàng <see cref="TableStep.From"/> dời tới chỗ <see cref="TableStep.At"/> (tính sau khi dời), mang theo mọi định dạng.</summary>
        MoveRow,
    }

    /// <summary>Một bước đổi hàng / cột, làm lần lượt; chỉ số tính trên bảng ngay trước bước đó.</summary>
    public sealed class TableStep
    {
        public TableStep(TableStepKind kind, int at, int from = -1, string key = "")
        {
            Kind = kind;
            At = at;
            From = from;
            Key = key;
        }

        public TableStepKind Kind { get; }

        public int At { get; }

        /// <summary>Hàng / cột lấy định dạng (chèn) hoặc hàng được dời; -1 = không có hàng nào để lấy.</summary>
        public int From { get; }

        public string Key { get; }
    }

    public sealed class TableWrite
    {
        /// <summary><see cref="Column"/> = ô tiêu đề của hàng, dù nó nằm ở cột nào.</summary>
        public const int TitleCell = -1;

        public TableWrite(int row, int column, string text)
        {
            Row = row;
            Column = column;
            Text = text;
        }

        public int Row { get; }

        public int Column { get; }

        public string Text { get; }
    }

    /// <summary>Việc phải làm trên bảng đang có để nó đúng với mô hình mà vẫn giữ mọi thứ người dùng đã sửa.</summary>
    public sealed class TablePlan
    {
        public List<TableStep> Steps { get; } = new List<TableStep>();

        /// <summary>Chữ phải ghi, sau khi đã làm hết <see cref="Steps"/>.</summary>
        public List<TableWrite> Writes { get; } = new List<TableWrite>();

        /// <summary>Khóa từng hàng, cột đang có, trước mọi bước.</summary>
        public List<string> Was { get; } = new List<string>();

        public List<string> WasColumns { get; } = new List<string>();

        /// <summary>Khóa từng hàng, cột sau khi làm xong (hàng, cột của người dùng = <see cref="TableKeys.Own"/>…).</summary>
        public List<string> Rows { get; } = new List<string>();

        public List<string> Columns { get; } = new List<string>();

        /// <summary>Chữ từng ô sau khi làm xong (cho bảng nhỏ vẽ hình thu nhỏ).</summary>
        public List<List<string>> Texts { get; } = new List<List<string>>();

        /// <summary>Ô gộp phải có sau khi làm xong (không kể hàng tiêu đề: AutoCAD tự nới, rút theo số cột).</summary>
        public List<TableMerge> Merges { get; } = new List<TableMerge>();

        /// <summary>Dòng tổng của từng cột trong <see cref="Columns"/> theo số đang thấy, kể cả khi dòng tổng đang ẩn.</summary>
        public List<string> Totals { get; } = new List<string>();

        /// <summary>
        /// Nét người dùng vừa làm lệch loại khi chèn, xóa hàng / cột (số n = nét bên trên hàng n, bên trái cột n, trước mọi bước): hai bên hàng, cột vừa chèn; mép bảng
        /// mới lộ ra khi hàng, cột ngoài cùng bị xóa. AutoCAD chép nét đậm vào giữa bảng, để nét mảnh làm khung.
        /// </summary>
        public List<int> RowLines { get; } = new List<int>();

        public List<int> ColumnLines { get; } = new List<int>();

        public TableMemory Memory { get; } = new TableMemory();

        /// <summary>Bảng không còn nhận ra được (bản cũ bị đổi số cột ngoài tool): đổ lại cả bảng.</summary>
        public bool Rebuild { get; internal set; }
    }

    /// <summary>
    /// Vẽ lại bảng mà không đổ lại từ đầu (spec interop "Bảng: sửa tay"): cỡ cột, cao hàng, kiểu chữ, màu, viền, ô gộp để nguyên; chữ người dùng gõ giữ; hàng, cột
    /// người dùng xóa thôi vẽ, thêm vào thì ở yên. Thuần, test <c>TableKeepingTests</c>.
    /// </summary>
    public static class TableKeeper
    {
        private const int MostKept = 400;

        /// <summary>Hai hàng coi như cùng một hàng khi ít nhất chừng này phần ô giống chữ (chỉ dùng khi bảng mất khóa).</summary>
        private const double Alike = 0.5;

        /// <param name="now">Bảng đang có.</param>
        /// <param name="memory">Sổ lần trước; rỗng = không biết gì về bảng này (<see cref="TablePlan.Rebuild"/>).</param>
        /// <param name="spec">Nội dung theo mô hình lúc này.</param>
        /// <param name="change">Người dùng vừa bấm gì ở bảng nhỏ; null = chỉ vẽ lại theo mô hình.</param>
        public static TablePlan Plan(TableGrid now, TableMemory memory, TableSpec spec, TableChange? change = null)
        {
            if (change != null)
            {
                (now, memory) = Ask(now, memory, change);
            }

            var plan = new TablePlan();
            if (memory.IsEmpty)
            {
                plan.Rebuild = true;
                Fill(plan.Memory, spec, plan.Rows, plan.Columns);
                plan.Texts.AddRange(plan.Memory.Texts.Select(r => r.Select(t => t ?? string.Empty).ToList()));
                return plan;
            }

            (List<string> rowKeys, List<string> columnKeys) = Identify(now, memory);
            plan.Was.AddRange(rowKeys);
            plan.WasColumns.AddRange(columnKeys);
            plan.RowLines.AddRange(Disturbed(now.Rows, rowKeys, memory.Rows));
            plan.ColumnLines.AddRange(Disturbed(now.Columns, columnKeys, memory.Columns));

            // Hàng, cột có ở lần ghi trước mà nay không thấy: người dùng đã xóa.
            List<string> Gone(List<string> gone, List<string> known, List<string> present) =>
                gone.Concat(known.Where(k => !TableKeys.IsOwn(k))).Where(k => !present.Contains(k)).Concat(present.Where(k => change?.Hide.Contains(k) == true && !TableKeys.IsOwn(k))).Distinct().ToList();
            List<string> goneRows = Gone(memory.GoneRows, memory.Rows, rowKeys);
            List<string> goneColumns = Gone(memory.GoneColumns, memory.Columns, columnKeys);

            // Khóa cũ → khóa mới của mô hình: đúng khóa trước, rồi cùng món mà khác cỡ, khác giá.
            Dictionary<string, string> renamed = Match(rowKeys.Where(k => !TableKeys.IsOwn(k)).ToList(), goneRows, spec.AllRowKeys);
            goneRows = goneRows.Where(renamed.ContainsKey).Select(k => renamed[k]).Distinct().ToList();
            goneColumns = goneColumns.Where(spec.ColumnKeys.Contains).ToList();
            if (goneColumns.Count == spec.ColumnCount && !columnKeys.Any(TableKeys.IsOwn))
            {
                goneColumns.Remove(columnKeys.Find(goneColumns.Contains) ?? goneColumns[0]); // bảng phải còn ít nhất một cột
            }

            if (goneRows.Any(TableKeys.IsData))
            {
                spec = spec.Without(goneRows); // số thứ tự, dòng tổng tính theo hàng còn trên bảng
            }

            List<string> target = spec.AllRowKeys.Where(k => !goneRows.Contains(k)).ToList();
            if (target.Count == 0 && !rowKeys.Any(TableKeys.IsOwn))
            {
                target.Add(TableKeys.Title); // bảng không thể trống trơn: hết món mà tiêu đề, đầu cột đều đã xóa
                goneRows.Remove(TableKeys.Title);
            }

            List<Line> lines = PlanRows(plan, rowKeys, renamed, target);
            List<Line> across = PlanColumns(plan, columnKeys, spec, goneColumns);
            List<TableText> kept = Kept(now, memory, rowKeys, columnKeys, k => renamed.TryGetValue(k, out string? next) && target.Contains(next), k => !goneColumns.Contains(k));
            List<(TableMerge Was, TableMerge Now)> merges = Merges(now, spec, rowKeys, lines, across);
            plan.Merges.AddRange(merges.Select(m => m.Now).Where(m => m.Top < m.Bottom || m.Left < m.Right));

            for (int r = 0; r < lines.Count; r++)
            {
                Line row = lines[r];
                var texts = new List<string?>();
                var shown = new List<string>();
                if (row.Key == TableKeys.Totals)
                {
                    plan.Totals.AddRange(Totals(plan, now, spec, lines, across));
                }

                if (row.Key == TableKeys.Title)
                {
                    texts.AddRange(across.Select((_, c) => c == 0 ? spec.Title : string.Empty));
                    bool lost = row.Old >= 0 && !columnKeys.Contains(memory.Columns[0]) && now.Cells[row.Old].All(c => c.Text.Length == 0);
                    TableText? title = row.Old < 0 || lost // người dùng xóa cột đầu: AutoCAD bỏ luôn chữ của ô tiêu đề gộp → trả lại
                        ? PlanNew(plan, r, TableWrite.TitleCell, spec.Title, lost ? memory.Typed.Find(t => t.Row == row.Key) : Take(kept, row.Key, row.Key))
                        : PlanOld(plan, r, TableWrite.TitleCell, spec.Title, now.Cells[row.Old][now.TitleAt(row.Old)], memory.Wrote(rowKeys[row.Old], null), ownRow: false);
                    if (title != null)
                    {
                        plan.Memory.Typed.Add(new TableText { Row = row.Key, Column = row.Key, Text = title.Text });
                    }

                    shown.AddRange(across.Select((_, c) => c == 0 ? title?.Text ?? spec.Title : string.Empty));
                }

                for (int c = 0; c < across.Count && row.Key != TableKeys.Title; c++)
                {
                    Line column = across[c];
                    if (plan.Merges.Any(m => m.Hides(r, c)))
                    {
                        texts.Add(null);
                        shown.Add(string.Empty);
                        continue;
                    }

                    string? Tool(int at) =>
                        TableKeys.IsOwn(row.Key) || TableKeys.IsOwn(across[at].Key) ? null : row.Key == TableKeys.Totals ? plan.Totals[at] : spec.Text(row.Key, across[at].Key);
                    (TableMerge Was, TableMerge Now)? merge = merges.Where(m => m.Now.Top == r && m.Now.Left == c).Cast<(TableMerge, TableMerge)?>().FirstOrDefault();
                    string? tool = Tool(c);
                    if (tool?.Length == 0 && merge != null)
                    {
                        tool = Enumerable.Range(c, merge.Value.Now.Right - c + 1).Select(Tool).FirstOrDefault(t => !string.IsNullOrEmpty(t)) ?? tool; // gộp STT với KIỂU ở dòng tổng: vẫn thấy chữ TỔNG
                    }

                    bool bare = row.Old < 0 || column.Old < 0 || now.Merges.Any(m => m.Hides(row.Old, column.Old)); // vừa chèn, hoặc đang khuất nay lộ ra
                    TableCell? cell = bare ? (TableCell?)null : now.Cells[row.Old][column.Old];
                    texts.Add(cell?.Covered == true ? null : tool ?? string.Empty);
                    TableText? mine = cell is TableCell there
                        ? PlanOld(plan, r, c, tool, there, memory.Wrote(rowKeys[row.Old], columnKeys[column.Old]), TableKeys.IsOwn(row.Key))
                        : PlanNew(plan, r, c, tool, Handed(now, memory, rowKeys, columnKeys, merge?.Was) ?? (TableKeys.IsOwn(row.Key) ? null : Take(kept, row.Key, column.Key)));
                    if (mine != null && !TableKeys.IsOwn(row.Key))
                    {
                        plan.Memory.Typed.Add(new TableText { Row = row.Key, Column = column.Key, Text = mine.Text });
                    }

                    shown.Add(mine?.Text ?? (cell is TableCell old && (old.Locked || tool is null) ? old.Text : tool ?? string.Empty));
                }

                plan.Memory.Texts.Add(texts);
                plan.Texts.Add(shown);
            }

            if (plan.Totals.Count == 0)
            {
                plan.Totals.AddRange(Totals(plan, now, spec, lines, across));
            }

            plan.Rows.AddRange(lines.Select(l => l.Key));
            plan.Columns.AddRange(across.Select(l => l.Key));
            plan.Memory.Rows.AddRange(plan.Rows);
            plan.Memory.Columns.AddRange(plan.Columns);
            plan.Memory.GoneRows.AddRange(goneRows);
            plan.Memory.GoneColumns.AddRange(goneColumns);
            plan.Memory.Kept.AddRange(kept.Skip(Math.Max(0, kept.Count - MostKept)));
            return plan;
        }

        /// <summary>
        /// Ô gộp của người dùng sau khi hàng, cột đổi: các hàng, cột của nó còn liền nhau thì vẫn gộp, mất bớt thì rút lại; cột hiện lại ở giữa thì gộp luôn. Dòng lạ chen vào
        /// giữa mà mang chữ khác thì tách ra: để gộp là bảng giấu mất số liệu của dòng đó. Rút còn một ô vẫn trả về, để ô ấy nhận chữ của cả vùng.
        /// </summary>
        private static List<(TableMerge Was, TableMerge Now)> Merges(TableGrid now, TableSpec spec, IReadOnlyList<string> rowKeys, List<Line> lines, List<Line> across)
        {
            var result = new List<(TableMerge, TableMerge)>();
            foreach (TableMerge was in now.Merges.Where(m => rowKeys[m.Top] != TableKeys.Title))
            {
                List<int> rows = Enumerable.Range(0, lines.Count).Where(r => lines[r].Old >= was.Top && lines[r].Old <= was.Bottom).ToList();
                List<int> columns = Enumerable.Range(0, across.Count).Where(c => across[c].Old >= was.Left && across[c].Old <= was.Right).ToList();
                if (rows.Count == 0 || columns.Count == 0)
                {
                    continue;
                }

                var next = new TableMerge(rows[0], columns[0], rows[rows.Count - 1], columns[columns.Count - 1]);
                string text = now.Cells[was.Top][was.Left].Text;
                bool Differs(int r) => columns.Count > 1 || !TableText.Same(lines[r].Old >= 0 ? now.Cells[lines[r].Old][was.Left].Text : spec.Text(lines[r].Key, across[next.Left].Key), text);
                bool behind = TableKeys.IsOwn(rowKeys[was.Top]) && lines[next.Top].Old != was.Top; // chữ của người dùng ở lại dòng của họ, không sang dòng khác
                if (!behind && !Enumerable.Range(next.Top, next.Bottom - next.Top + 1).Except(rows).Any(Differs))
                {
                    result.Add((was, next));
                }
            }

            return result;
        }

        /// <summary>Chữ người dùng gõ trong ô gộp <paramref name="merge"/>, trao cho ô đầu mới của nó; null = ô đó đang theo tool.</summary>
        private static TableText? Handed(TableGrid now, TableMemory memory, IReadOnlyList<string> rows, IReadOnlyList<string> columns, TableMerge? merge)
        {
            if (!(merge is TableMerge was))
            {
                return null;
            }

            TableCell cell = now.Cells[was.Top][was.Left];
            bool own = TableKeys.IsOwn(rows[was.Top]) || TableKeys.IsOwn(columns[was.Left]);
            return (own ? cell.Text.Length > 0 : IsTyped(cell, memory, rows[was.Top], columns[was.Left])) ? new TableText { Text = cell.Text } : null;
        }

        /// <summary>
        /// Dòng tổng theo số đang thấy ở các dòng đã xếp xong trong <see cref="TablePlan.Texts"/>. Công thức trên dòng người dùng thêm không cộng: nó có thể đang lấy từ
        /// chính dòng tổng.
        /// </summary>
        private static IEnumerable<string> Totals(TablePlan plan, TableGrid now, TableSpec spec, List<Line> lines, List<Line> across)
        {
            int heads = lines.FindIndex(l => l.Key == TableKeys.Heads);
            List<int> rows = Enumerable.Range(0, plan.Texts.Count)
                .Where(r => TableKeys.IsData(lines[r].Key) || (r > heads && TableKeys.IsOwn(lines[r].Key) && !TableTotals.IsSum(plan.Texts[r]))).ToList();
            bool Counts(int r, int c) => !TableKeys.IsOwn(lines[r].Key) || across[c].Old < 0 || !now.Cells[lines[r].Old][across[c].Old].Locked;
            return across.Select((column, c) => TableKeys.IsOwn(column.Key) ? string.Empty : spec.Total(
                column.Key, rows.Where(r => Counts(r, c)).Select(r => (plan.Texts[r][c], TableKeys.IsOwn(lines[r].Key) ? null : spec.Text(lines[r].Key, column.Key)))));
        }

        private static IEnumerable<int> Disturbed(IReadOnlyList<string?> marks, IReadOnlyList<string> keys, IReadOnlyList<string> known)
        {
            if (marks.All(m => m is null) || keys.Count == 0)
            {
                return Array.Empty<int>(); // bảng mất dấu: không biết hàng nào vừa chèn
            }

            IEnumerable<int> added = Enumerable.Range(0, keys.Count).Where(i => TableKeys.IsOwn(keys[i]) && marks[i] != keys[i]).SelectMany(i => new[] { i, i + 1 });
            return added.Concat(keys[0] != known[0] ? new[] { 0 } : Array.Empty<int>()).Concat(keys[keys.Count - 1] != known[known.Count - 1] ? new[] { keys.Count } : Array.Empty<int>())
                .Distinct().OrderBy(n => n);
        }

        /// <summary>Có ô của tool từng khuất dưới ô gộp, nay người dùng đã tách ra: chữ trên bảng không đổi (vẫn trống) mà tool phải ghi lại.</summary>
        public static bool HasUncovered(TableGrid now, TableMemory memory)
        {
            if (memory.IsEmpty || memory.Texts.All(r => r.All(t => t != null)))
            {
                return false;
            }

            (List<string> rows, List<string> columns) = Identify(now, memory);
            bool Known(string key, List<string> known) => !TableKeys.IsOwn(key) && known.Contains(key);
            return Enumerable.Range(0, rows.Count).Where(r => rows[r] != TableKeys.Title && Known(rows[r], memory.Rows)).Any(r => Enumerable.Range(0, columns.Count)
                .Any(c => !now.Cells[r][c].Locked && Known(columns[c], memory.Columns) && memory.Wrote(rows[r], columns[c]) is null));
        }

        /// <summary>Đổi bảng + sổ thành như chưa có điều người dùng vừa bỏ (hàng, cột đã ẩn; chữ gõ đè): phần còn lại của <see cref="Plan"/> tự vẽ đúng.</summary>
        private static (TableGrid Now, TableMemory Memory) Ask(TableGrid now, TableMemory memory, TableChange change)
        {
            memory = memory.Copy();
            if (change.ShowAll || change.Show.Count > 0)
            {
                memory.Show(change.ShowAll ? Array.Empty<string>() : change.Show.ToArray());
            }

            var free = new HashSet<(int R, int C)>();
            foreach ((int r, int c, string row, string column) in TypedCells(now, memory).Where(t => change.ResetAll || change.Reset.Contains((t.Row, t.Column))))
            {
                memory.Accept(row, column, now.Cells[r][c].Text);
                memory.Typed.RemoveAll(t => t.Row == row && t.Column == column);
                free.Add((r, c));
            }

            if (change.ResetAll)
            {
                memory.Kept.RemoveAll(t => !TableKeys.IsOwn(t.Column));
            }

            IReadOnlyList<TableCell> Open(IReadOnlyList<TableCell> cells, int r) => cells.Select((cell, c) => free.Contains((r, c)) ? new TableCell(cell.Text) : cell).ToList();
            return (free.Count == 0 ? now : new TableGrid(now.Rows, now.Columns, now.Cells.Select(Open).ToList(), now.Merges), memory);
        }

        /// <summary>Ô vừa chèn: chữ cũ của người dùng nếu có, không thì chữ của tool. Trả chữ của người dùng.</summary>
        private static TableText? PlanNew(TablePlan plan, int row, int column, string? tool, TableText? back)
        {
            string text = back?.Text ?? tool ?? string.Empty;
            if (text.Length > 0)
            {
                plan.Writes.Add(new TableWrite(row, column, text));
            }

            return back is null || TableText.Same(back.Text, tool) ? null : back;
        }

        /// <summary>Ô đang có: người dùng gõ thì để nguyên, không thì theo mô hình. Trả chữ của người dùng.</summary>
        private static TableText? PlanOld(TablePlan plan, int row, int column, string? tool, TableCell cell, string? wrote, bool ownRow)
        {
            bool mine = tool is null ? !ownRow : cell.Locked || (wrote != null && !TableText.Same(cell.Text, wrote));
            if (tool != null && TableText.Same(cell.Text, tool))
            {
                return null;
            }

            if (mine)
            {
                return cell.Text.Length > 0 || (tool != null && !cell.Locked) ? new TableText { Text = cell.Text } : null;
            }

            if (tool != null)
            {
                plan.Writes.Add(new TableWrite(row, column, tool));
            }

            return null;
        }

        /// <summary>Sổ của một bảng vừa vẽ mới.</summary>
        public static TableMemory Fresh(TableSpec spec)
        {
            var memory = new TableMemory();
            Fill(memory, spec, memory.Rows, memory.Columns);
            return memory;
        }

        /// <summary>
        /// Sổ dựng lại cho bảng do bản cũ vẽ (chưa có sổ). null = số cột khác hẳn, không nhận ra được.
        /// </summary>
        /// <param name="wrote">Chữ tool ghi lần cuối, đủ mọi hàng kể cả tiêu đề (đọc từ vân tay; không có thì lấy chữ đang có trên bảng).</param>
        /// <param name="ownTitle">Tiêu đề trong đó là của người dùng.</param>
        public static TableMemory? FromOld(IReadOnlyList<IReadOnlyList<string>> wrote, TableSpec spec, bool ownTitle)
        {
            if (wrote.Count < 2 || wrote.Any(r => r.Count != spec.ColumnCount))
            {
                return null;
            }

            int totals = spec.Totals != null && wrote.Count > 2 ? 1 : 0;
            var memory = new TableMemory { Rows = { TableKeys.Title, TableKeys.Heads }, Columns = spec.ColumnKeys.ToList(), Texts = wrote.Select(r => r.Select(t => (string?)t).ToList()).ToList() };
            List<string> free = spec.RowKeys.ToList();
            for (int r = 2; r < wrote.Count - totals; r++)
            {
                string key = free.FirstOrDefault(k => Enumerable.Range(1, spec.ColumnCount - 1).All(c => TableText.Same(wrote[r][c], spec.Text(k, spec.ColumnKeys[c])))) ?? string.Empty;
                free.Remove(key);
                memory.Rows.Add(key);
            }

            for (int r = 2; r < memory.Rows.Count; r++)
            {
                if (memory.Rows[r].Length == 0)
                {
                    memory.Rows[r] = free.Count > 0 ? free[0] : "?" + r.ToString(CultureInfo.InvariantCulture); // thừa hàng: mô hình không có → rút đi
                    free.Remove(memory.Rows[r]);
                }
            }

            if (totals > 0)
            {
                memory.Rows.Add(TableKeys.Totals);
            }

            if (ownTitle)
            {
                memory.Texts[0][0] = spec.Title;
            }

            return memory;
        }

        /// <summary>Ô người dùng vừa gõ (khác chữ tool ghi và chưa xét lần nào). Đầu cột, tiêu đề không kể.</summary>
        public static List<TableCellEdit> NewEdits(TableGrid now, TableMemory memory)
        {
            var edits = new List<TableCellEdit>();
            foreach ((int r, int c, string row, string column) in TypedCells(now, memory))
            {
                string text = now.Cells[r][c].Text;
                TableText? before = memory.Typed.FirstOrDefault(t => t.Row == row && t.Column == column);
                if (!TableKeys.IsData(row) || now.Cells[r][c].Locked || (before != null && TableText.Same(before.Text, text)))
                {
                    continue;
                }

                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string key in memory.Columns.Where(k => !TableKeys.IsOwn(k)))
                {
                    values[key] = memory.Wrote(row, key) ?? string.Empty;
                }

                edits.Add(new TableCellEdit(r - 1, c, column, before?.Text ?? memory.Wrote(row, column) ?? string.Empty, text, values, row));
            }

            return edits;
        }

        /// <summary>Số ô đang mang chữ người dùng gõ đè lên chữ của tool (kể cả tiêu đề, đầu cột).</summary>
        public static int CountTyped(TableGrid now, TableMemory memory) => TypedCells(now, memory).Count;

        private static List<(int R, int C, string Row, string Column)> TypedCells(TableGrid now, TableMemory memory)
        {
            var result = new List<(int R, int C, string Row, string Column)>();
            if (memory.IsEmpty)
            {
                return result;
            }

            (List<string> rows, List<string> columns) = Identify(now, memory);
            for (int r = 0; r < rows.Count; r++)
            {
                bool title = rows[r] == TableKeys.Title;
                int only = title ? now.TitleAt(r) : -1;
                for (int c = 0; c < columns.Count && !TableKeys.IsOwn(rows[r]); c++)
                {
                    TableCell cell = now.Cells[r][c];
                    if ((title ? c == only : !TableKeys.IsOwn(columns[c])) && (!cell.Locked || cell.Text.Length > 0) && IsTyped(cell, memory, rows[r], columns[c]))
                    {
                        result.Add((r, c, rows[r], title ? TableKeys.Title : columns[c]));
                    }
                }
            }

            return result;
        }

        private static bool IsTyped(TableCell cell, TableMemory memory, string? row, string column) =>
            memory.Wrote(row, column) is string wrote && !TableText.Same(cell.Text, wrote);

        private static TableText? Take(List<TableText> kept, string row, string column)
        {
            TableText? found = kept.FirstOrDefault(t => t.Row == row && t.Column == column)
                ?? (TableKeys.IsData(row) ? kept.FirstOrDefault(t => TableKeys.Item(t.Row) == TableKeys.Item(row) && t.Column == column) : null);
            if (found != null)
            {
                kept.Remove(found);
            }

            return found;
        }

        private static void Fill(TableMemory memory, TableSpec spec, List<string> rows, List<string> columns)
        {
            rows.AddRange(spec.AllRowKeys);
            columns.AddRange(spec.ColumnKeys);
            memory.Texts.AddRange(spec.AllRowKeys.Select(r => spec.ColumnKeys.Select(c => (string?)(spec.Text(r, c) ?? string.Empty)).ToList()));
            if (!ReferenceEquals(rows, memory.Rows))
            {
                memory.Rows.AddRange(rows);
                memory.Columns.AddRange(columns);
            }
        }

        /// <summary>Chữ của người dùng trên hàng, cột đang vắng: cái cất từ trước + hàng, cột người dùng vừa xóa (chữ theo sổ) + hàng mô hình vừa hết (chữ đang có).</summary>
        private static List<TableText> Kept(TableGrid now, TableMemory memory, IReadOnlyList<string> rows, IReadOnlyList<string> columns, Func<string, bool> stays, Func<string, bool> columnStays)
        {
            var kept = new List<TableText>();
            void Keep(string row, string column, string text)
            {
                if (!TableKeys.IsOwn(column) || columns.Contains(column)) // cột người dùng thêm rồi xóa: hết hẳn
                {
                    kept.RemoveAll(t => t.Row == row && t.Column == column);
                    kept.Add(new TableText { Row = row, Column = column, Text = text });
                }
            }

            foreach (TableText text in memory.Kept.Concat(memory.Typed.Where(t => !rows.Contains(t.Row) || (t.Row != TableKeys.Title && !columns.Contains(t.Column)))))
            {
                Keep(text.Row, text.Column, text.Text);
            }

            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; !TableKeys.IsOwn(rows[r]) && rows[r] != TableKeys.Title && c < columns.Count; c++)
                {
                    if ((stays(rows[r]) || !TableKeys.IsData(rows[r])) && columnStays(columns[c]))
                    {
                        continue;
                    }

                    TableCell cell = now.Cells[r][c];
                    if (TableKeys.IsOwn(columns[c]) ? cell.Text.Length > 0 : !cell.Locked && IsTyped(cell, memory, rows[r], columns[c]))
                    {
                        Keep(rows[r], columns[c], cell.Text);
                    }
                }
            }

            return kept;
        }

        // ---- hàng, cột

        /// <summary>Một hàng / cột trên bảng: chỗ cũ (-1 = mới chèn) + khóa. Hàng, cột sắp rút còn nằm đó tới bước cuối: hàng mới lấy dáng của nó, bảng không lúc nào trống trơn.</summary>
        private sealed class Line
        {
            public Line(int old, string key, bool leaving = false)
            {
                Old = old;
                Key = key;
                Leaving = leaving;
            }

            public int Old { get; }

            public string Key { get; }

            public bool Leaving { get; }
        }

        private static List<Line> PlanRows(TablePlan plan, IReadOnlyList<string> rows, IReadOnlyDictionary<string, string> renamed, List<string> target)
        {
            var lines = new List<Line>();
            var place = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < target.Count; i++)
            {
                place[target[i]] = i;
            }

            for (int r = 0; r < rows.Count; r++)
            {
                string? next = TableKeys.IsOwn(rows[r]) ? rows[r] : renamed.TryGetValue(rows[r], out string? renewed) && place.ContainsKey(renewed) ? renewed : null;
                lines.Add(new Line(r, next ?? rows[r], next is null));
            }

            int Rank(Line line) => !line.Leaving && place.TryGetValue(line.Key, out int at) ? at : -1;
            int After(int rank)
            {
                int best = -1;
                int bestRank = -1;
                for (int i = 0; i < lines.Count; i++)
                {
                    int here = Rank(lines[i]);
                    if (here >= 0 && here < rank && here > bestRank)
                    {
                        (best, bestRank) = (i, here);
                    }
                }

                if (best >= 0)
                {
                    return best + 1;
                }

                int next = lines.FindIndex(l => Rank(l) > rank);
                return next < 0 ? lines.Count : next;
            }

            // Hàng đổi thứ tự: chỉ dời những hàng thật sự lệch.
            var tool = lines.Where(l => Rank(l) >= 0).ToList();
            HashSet<Line> still = Increasing(tool, Rank);
            foreach (Line line in tool.Where(l => !still.Contains(l)).OrderBy(Rank))
            {
                int from = lines.IndexOf(line);
                lines.RemoveAt(from);
                int at = After(Rank(line));
                lines.Insert(at, line);
                if (at != from)
                {
                    plan.Steps.Add(new TableStep(TableStepKind.MoveRow, at, from, line.Key));
                }
            }

            for (int i = 0; i < target.Count; i++)
            {
                if (lines.Any(l => !l.Leaving && l.Key == target[i]))
                {
                    continue;
                }

                int at = After(i);
                plan.Steps.Add(new TableStep(TableStepKind.InsertRow, at, Pattern(lines, at, target[i]), target[i]));
                lines.Insert(at, new Line(-1, target[i]));
            }

            Leave(plan, lines, TableStepKind.DeleteRow);
            return lines;
        }

        /// <summary>Hàng lấy định dạng cho hàng mới: hàng dữ liệu sát trên, sát dưới, hàng dữ liệu bất kỳ (còn lại, rồi sắp rút), rồi dòng tổng.</summary>
        private static int Pattern(List<Line> lines, int at, string key)
        {
            bool Data(int i) => i >= 0 && i < lines.Count && !lines[i].Leaving && TableKeys.IsData(lines[i].Key);
            if (!TableKeys.IsData(key))
            {
                return -1;
            }

            if (Data(at - 1) || Data(at))
            {
                return Data(at - 1) ? at - 1 : at;
            }

            foreach (Predicate<Line> kind in new Predicate<Line>[] { l => !l.Leaving && TableKeys.IsData(l.Key), l => TableKeys.IsData(l.Key), l => l.Key == TableKeys.Totals })
            {
                int found = lines.FindIndex(kind);
                if (found >= 0)
                {
                    return found;
                }
            }

            return -1;
        }

        private static List<Line> PlanColumns(TablePlan plan, IReadOnlyList<string> columns, TableSpec spec, ICollection<string> gone)
        {
            List<Line> lines = columns.Select((key, c) => new Line(c, key, !TableKeys.IsOwn(key) && (gone.Contains(key) || !spec.ColumnKeys.Contains(key)))).ToList();
            int last = -1;
            foreach (string key in spec.ColumnKeys)
            {
                int here = lines.FindIndex(l => l.Key == key);
                if (here < 0 && !gone.Contains(key))
                {
                    here = last + 1;
                    plan.Steps.Add(new TableStep(TableStepKind.InsertColumn, here, last >= 0 ? last : lines.Count > 0 ? 0 : -1, key));
                    lines.Insert(here, new Line(-1, key));
                }

                last = here >= 0 ? here : last;
            }

            Leave(plan, lines, TableStepKind.DeleteColumn);
            return lines;
        }

        private static void Leave(TablePlan plan, List<Line> lines, TableStepKind kind)
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].Leaving)
                {
                    plan.Steps.Add(new TableStep(kind, i));
                    lines.RemoveAt(i);
                }
            }
        }

        /// <summary>Dãy con tăng dài nhất: những hàng đứng yên khi thứ tự đổi.</summary>
        private static HashSet<Line> Increasing(IReadOnlyList<Line> lines, Func<Line, int> rank)
        {
            var length = new int[lines.Count];
            var before = new int[lines.Count];
            int best = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                (length[i], before[i]) = (1, -1);
                for (int j = 0; j < i; j++)
                {
                    if (rank(lines[j]) < rank(lines[i]) && length[j] + 1 > length[i])
                    {
                        (length[i], before[i]) = (length[j] + 1, j);
                    }
                }

                best = best < 0 || length[i] > length[best] ? i : best;
            }

            var result = new HashSet<Line>();
            for (int i = best; i >= 0; i = before[i])
            {
                result.Add(lines[i]);
            }

            return result;
        }

        /// <summary>Khóa cũ (hàng đang có trước, hàng đã xóa sau) → khóa của mô hình; không có trong kết quả = mô hình hết món đó.</summary>
        private static Dictionary<string, string> Match(IReadOnlyList<string> present, IReadOnlyList<string> gone, IReadOnlyList<string> target)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var free = new HashSet<string>(target, StringComparer.Ordinal);
            List<string> old = present.Concat(gone).ToList();
            foreach (string key in old.Where(free.Remove).ToList())
            {
                result[key] = key;
            }

            ILookup<string, string> rest = target.Where(free.Contains).Where(TableKeys.IsData).ToLookup(TableKeys.Item);
            foreach (string key in old.Where(k => TableKeys.IsData(k) && !result.ContainsKey(k)))
            {
                string? next = rest[TableKeys.Item(key)].FirstOrDefault(free.Contains);
                if (next != null)
                {
                    free.Remove(next);
                    result[key] = next;
                }
            }

            return result;
        }

        // ---- nhận ra hàng, cột

        /// <summary>Khóa từng hàng, cột đang có. Bảng mất khóa (bản cũ vẽ, chương trình khác ghi lại file) thì dò chữ theo sổ.</summary>
        private static (List<string> Rows, List<string> Columns) Identify(TableGrid now, TableMemory memory)
        {
            if (now.Rows.Any(k => k != null) && now.Columns.Any(k => k != null))
            {
                return (Known(now.Rows, memory.Rows, (a, b) => Likeness(now, memory, a, b)), Numbered(Known(now.Columns, memory.Columns, null), memory));
            }

            List<string> columns = Align(memory.Columns, now.Columns.Count, (m, c) => LikeColumn(now, memory, m, c));
            var where = columns.Select(k => TableKeys.IsOwn(k) ? -1 : memory.Columns.IndexOf(k)).ToList();
            return (Align(memory.Rows, now.Rows.Count, (m, r) => LikeRow(now, memory, m, r, where)), Numbered(columns, memory));
        }

        /// <summary>Cột người dùng vừa thêm được số riêng, không dùng lại số của cột nào từng có.</summary>
        private static List<string> Numbered(List<string> columns, TableMemory memory)
        {
            int last = columns.Concat(memory.Columns).Concat(memory.Kept.Select(t => t.Column)).Max(TableKeys.OwnNumber);
            return columns.Select(k => k == TableKeys.Own ? TableKeys.Own + (++last).ToString(CultureInfo.InvariantCulture) : k).ToList();
        }

        /// <summary>Khóa trùng (người dùng chép cả hàng) → chỉ một hàng là của tool: hàng giống lần ghi trước nhất. Khóa lạ → của người dùng.</summary>
        private static List<string> Known(IReadOnlyList<string?> marks, List<string> known, Func<int, int, double>? likeness)
        {
            var result = marks.Select(k => k != null && known.Contains(k) ? k : TableKeys.Own).ToList();
            foreach (IGrouping<string, int> same in Enumerable.Range(0, marks.Count).Where(i => result[i] != TableKeys.Own).GroupBy(i => result[i]).ToList())
            {
                int keep = likeness is null ? same.First() : same.OrderByDescending(i => likeness(known.IndexOf(same.Key), i)).First();
                foreach (int i in same.Where(i => i != keep))
                {
                    result[i] = TableKeys.Own;
                }
            }

            return result;
        }

        private static double Likeness(TableGrid now, TableMemory memory, int row, int at)
        {
            int same = 0;
            for (int c = 0; memory.Rows[row] != TableKeys.Title && c < now.Columns.Count; c++)
            {
                same += now.Columns[c] is string key && memory.Wrote(memory.Rows[row], key) is string wrote && TableText.Same(wrote, now.Cells[at][c].Text) ? 1 : 0;
            }

            return memory.Rows[row] == TableKeys.Title && TableText.Same(memory.Wrote(TableKeys.Title, null), now.Cells[at][now.TitleAt(at)].Text) ? 1 : same;
        }

        /// <summary>Phần chữ giống nhau của một hàng; ô trống ở cả hai bên không nói lên điều gì (hàng ghi chú và hàng tiêu đề đều gần như trống).</summary>
        private static double LikeRow(TableGrid now, TableMemory memory, int row, int at, IReadOnlyList<int> where)
        {
            if (memory.Rows[row] == TableKeys.Title)
            {
                return TableText.Same(memory.Wrote(TableKeys.Title, null), now.Cells[at][now.TitleAt(at)].Text) ? 1 : 0;
            }

            int all = 0;
            int same = 0;
            for (int c = 0; c < where.Count; c++)
            {
                if (where[c] < 0 || where[c] >= memory.Texts[row].Count)
                {
                    continue;
                }

                (string? wrote, string text) = (memory.Texts[row][where[c]], now.Cells[at][c].Text);
                bool alike = TableText.Same(wrote, text);
                all += alike && string.IsNullOrWhiteSpace(text) ? 0 : 1;
                same += alike && !string.IsNullOrWhiteSpace(text) ? 1 : 0;
            }

            return all == 0 ? 0 : (double)same / all;
        }

        private static double LikeColumn(TableGrid now, TableMemory memory, int column, int at)
        {
            var texts = new HashSet<string>(now.Cells.Select(r => r[at].Text));
            List<string> wrote = memory.Texts.Select(t => column < t.Count ? t[column] ?? string.Empty : string.Empty).Where(t => t.Length > 0).ToList();
            return wrote.Count == 0 ? 0 : (double)wrote.Count(texts.Contains) / wrote.Count;
        }

        /// <summary>
        /// Ghép dãy khóa đã biết với <paramref name="count"/> hàng / cột đang có, giữ thứ tự, giống nhau nhiều nhất; không ghép được = của người dùng. Đủ số hàng và ghép
        /// thẳng hàng nào ra hàng nấy đã giống nhất thì giữ nguyên thứ tự (người dùng gõ lại cả hàng).
        /// </summary>
        private static List<string> Align(IReadOnlyList<string> known, int count, Func<int, int, double> like)
        {
            var score = new double[known.Count + 1, count + 1];
            var pair = new double[known.Count, count];
            for (int i = known.Count - 1; i >= 0; i--)
            {
                for (int j = count - 1; j >= 0; j--)
                {
                    pair[i, j] = TableKeys.IsOwn(known[i]) ? 0 : like(i, j);
                    double both = pair[i, j] >= Alike ? pair[i, j] + score[i + 1, j + 1] : 0;
                    score[i, j] = Math.Max(both, Math.Max(score[i + 1, j], score[i, j + 1]));
                }
            }

            if (known.Count == count && Enumerable.Range(0, count).Sum(i => pair[i, i]) >= score[0, 0] - 1e-9)
            {
                return known.ToList();
            }

            List<string> result = Enumerable.Repeat(TableKeys.Own, count).ToList();
            for (int i = 0, j = 0; i < known.Count && j < count;)
            {
                if (pair[i, j] >= Alike && Math.Abs(score[i, j] - (pair[i, j] + score[i + 1, j + 1])) < 1e-9)
                {
                    result[j++] = known[i++];
                }
                else if (score[i + 1, j] >= score[i, j + 1])
                {
                    i++;
                }
                else
                {
                    j++;
                }
            }

            return result;
        }
    }
}
