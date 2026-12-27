using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Sheets;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Sửa từng phần một Table của tool theo <see cref="TablePlan"/>: chỉ động vào hàng, cột, ô thật sự đổi. Cỡ cột, cao hàng, kiểu chữ, màu, nét, ô gộp người dùng
    /// đặt để nguyên; hàng, cột mới lấy dáng của hàng, cột bên cạnh (AGENTS mục 29, 33, 37).
    /// </summary>
    internal sealed class ToolTableEditor
    {
        private const LineWeight Thin = LineWeight.LineWeight018;

        private const LineWeight Thick = LineWeight.LineWeight050;

        /// <summary>Chữ nhỏ hơn chừng này lần chữ của bảng là ô chưa có cỡ chữ, không phải người dùng đặt.</summary>
        private const double Tiny = 0.1;

        /// <summary>Cỡ chữ AutoCAD để lại ở ô vừa tách khỏi ô gộp (đo 26/12).</summary>
        private const double Unmerged = 5;

        private readonly Table _table;
        private readonly TableSpec _spec;

        /// <summary>Khóa từng hàng, cột đang có trên bảng, đi theo từng bước.</summary>
        private readonly List<string> _rows;

        private readonly List<string> _columns;

        /// <summary>Cỡ chữ các dòng trên bảng này (đã SCALE, người dùng đã đổi cỡ thì khác cỡ của tool).</summary>
        private readonly double _size;

        /// <summary><see cref="_size"/> to gấp mấy chữ của tool.</summary>
        private readonly double _factor;

        private readonly double[] _fallback;

        /// <summary>Cao một dòng thường (dòng một hàng chữ) trên bảng này.</summary>
        private readonly double _rowHeight;

        private ToolTableEditor(Transaction tr, Table table, TableGrid now, TableSpec spec, TablePlan plan)
        {
            _table = table;
            _fallback = Fallback(tr, table);
            _spec = spec;
            _rows = plan.Was.ToList();
            _columns = plan.WasColumns.ToList();
            _size = Size(table, now) is double size && size > 0 ? size : spec.TextHeight;
            _factor = _size / spec.TextHeight;
            double usual = spec.RowHeight * _factor;
            _rowHeight = Enumerable.Range(0, _rows.Count).Where(r => TableKeys.IsData(_rows[r])).Select(r => IsStretched(table.Rows[r], usual) ? usual : table.Rows[r].Height)
                .DefaultIfEmpty(usual).Min();
        }

        /// <param name="table">Mở để ghi.</param>
        /// <param name="straighten">Kẻ lại mọi nét, đặt lại lề chữ theo chuẩn (bảng bản cũ kẻ nhầm, xem <see cref="IsAllThick"/>).</param>
        public static void Apply(Transaction tr, Database db, Table table, TableGrid now, TablePlan plan, TableSpec spec, bool straighten)
        {
            var editor = new ToolTableEditor(tr, table, now, spec, plan);
            table.SuppressRegenerateTable(true);
            try
            {
                DrawLost(table);
                editor.Straighten(plan.RowLines, plan.ColumnLines);
                editor.Unmerge(plan.Steps);
                foreach (TableStep step in plan.Steps)
                {
                    editor.Do(tr, db, step);
                }

                editor.Merge(plan.Merges);
                DrawLost(table); // hàng, cột vừa thêm bớt có thể đụng ô gộp
                foreach (TableWrite write in plan.Writes)
                {
                    editor.Write(tr, db, write);
                }

                editor.DressBare(tr, db, plan);
                if (straighten)
                {
                    DrawLines(table, plan.Rows);
                    for (int c = 0; c < plan.Columns.Count; c++)
                    {
                        editor.SetMargins(c);
                    }
                }

                ToolTableGrid.SetMarks(table, plan.Rows, plan.Columns);
            }
            finally
            {
                table.SuppressRegenerateTable(false);
            }

            table.GenerateLayout();
            table.RecomputeTableBlock(true); // không gọi thì chữ ở chỗ mới mà nét kẻ còn của bảng cũ (đo 26/12)
        }

        private void Do(Transaction tr, Database db, TableStep step)
        {
            switch (step.Kind)
            {
                case TableStepKind.InsertRow:
                    InsertRow(step.At, step.From, step.Key, moved: false);
                    if (step.From < 0)
                    {
                        Dress(tr, db, step.At, step.Key);
                    }

                    break;
                case TableStepKind.MoveRow:
                    int to = step.At < step.From ? step.At : step.At + 1;
                    InsertRow(to, step.From, _rows[step.From], moved: true);
                    DeleteRow(step.At < step.From ? step.From + 1 : step.From);
                    break;
                case TableStepKind.DeleteRow:
                    DeleteRow(step.At);
                    break;
                case TableStepKind.InsertColumn:
                    InsertColumn(step.At, Math.Max(0, step.From), step.Key);
                    break;
                case TableStepKind.DeleteColumn:
                    DeleteColumn(_table, step.At, _rows.IndexOf(TableKeys.Title));
                    _columns.RemoveAt(step.At);
                    break;
            }
        }

        // ---- ô gộp

        /// <summary>
        /// Trước khi thêm bớt, đổi chỗ hàng (cột): mở các ô gộp qua nhiều hàng (cột). Để nguyên mà làm thì AutoCAD tự nới, tự tách, hàng chen vào giữa bị che chữ (đo 26/12).
        /// </summary>
        private void Unmerge(IReadOnlyList<TableStep> steps)
        {
            bool rows = steps.Any(s => s.Kind == TableStepKind.InsertRow || s.Kind == TableStepKind.MoveRow || s.Kind == TableStepKind.DeleteRow);
            bool columns = steps.Any(s => s.Kind == TableStepKind.InsertColumn || s.Kind == TableStepKind.DeleteColumn);
            foreach (TableMerge merge in UserMerges.Where(m => (rows && m.Top < m.Bottom) || (columns && m.Left < m.Right)).ToList())
            {
                _table.UnmergeCells(ToolTableGrid.Range(_table, merge));
                Spread(merge);
            }
        }

        /// <summary>Ô nào của vùng vừa mở cũng mang dáng ô gộp: hàng, cột đổi chỗ xong, ô khác thành ô đầu thì nhìn vẫn như cũ.</summary>
        private void Spread(TableMerge merge)
        {
            Cell first = _table.Cells[merge.Top, merge.Left];
            double margin = ToolTableGrid.MarginOf(_table, merge.Top, merge.Left);
            for (int r = merge.Top; r <= merge.Bottom; r++)
            {
                for (int c = merge.Left; c <= merge.Right; c++)
                {
                    if (merge.Hides(r, c))
                    {
                        Cell cell = _table.Cells[r, c];
                        ToolTableGrid.SetText(cell, string.Empty, ToolTableGrid.LookOf(first));
                        ToolTableGrid.SetMargin(_table, r, c, margin);
                        if (first.ContentColor is Color ink)
                        {
                            cell.ContentColor = ink;
                        }

                        if (first.IsBackgroundColorNone == false && first.BackgroundColor is Color fill)
                        {
                            cell.BackgroundColor = fill;
                        }
                    }
                }
            }
        }

        private IEnumerable<TableMerge> UserMerges => ToolTableGrid.Merges(_table).Where(m => _rows[m.Top] != TableKeys.Title);

        /// <summary>Đưa ô gộp về đúng <paramref name="wanted"/>: gộp lại ô đã mở, tách ô mà hàng mới lây từ hàng bên cạnh. Hàng tiêu đề để nguyên.</summary>
        private void Merge(IReadOnlyCollection<TableMerge> wanted)
        {
            List<TableMerge> now = UserMerges.ToList();
            foreach (TableMerge merge in now.Except(wanted))
            {
                _table.UnmergeCells(ToolTableGrid.Range(_table, merge));
            }

            foreach (TableMerge merge in wanted.Except(now))
            {
                _table.MergeCells(ToolTableGrid.Range(_table, merge));
            }
        }

        // ---- hàng

        private void InsertRow(int at, int from, string key, bool moved)
        {
            string? above = Key(at - 1);
            string? below = Key(at);
            Look[] old = RowLine(at);
            LineWeight? was = Weight(above, below);
            Look[] Between(string? up, string? down) => Weight(up, down) == was ? old : RowLike(Weight(up, down), old.Length);
            Look[] top = Between(above, key);
            Look[] bottom = Between(key, below);
            if (from < 0)
            {
                _table.InsertRows(at, _spec.RowHeight * _factor, 1);
            }
            else
            {
                _table.InsertRowsAndInherit(at, from, 1);
                int source = from >= at ? from + 1 : from;
                if (moved)
                {
                    Look[] sides = SideLine(source);
                    _table.CopyFrom(_table, TableCopyOptions.None, Whole(source), Whole(at));
                    for (int c = 0; c < sides.Length; c++)
                    {
                        sides[c].Draw(Side(_table, at, c)); // hàng nguồn là hàng từng chèn thêm thì chép xong mất nét đứng (đo 26/12)
                    }
                }

                _table.Rows[at].Height = moved ? _table.Rows[source].Height : _rowHeight;
            }

            _rows.Insert(at, key);
            SetRowLine(at, top);
            SetRowLine(at + 1, bottom);
        }

        private void DeleteRow(int at)
        {
            string? above = Key(at - 1);
            string? below = Key(at + 1);
            LineWeight? next = Weight(above, below);
            Look[] keep = RowLine(Weight(above, _rows[at]) != next && Weight(_rows[at], below) == next ? at + 1 : at);
            _table.DeleteRows(at, 1);
            _rows.RemoveAt(at);
            SetRowLine(at, keep);
        }

        private CellRange Whole(int row) => CellRange.Create(_table, row, 0, row, _table.Columns.Count - 1);

        /// <summary>Hàng tiêu đề, đầu cột, dòng tổng vừa chèn lại (không có hàng cùng loại để lấy dáng): dáng của tool, theo cỡ chữ của bảng.</summary>
        private void Dress(Transaction tr, Database db, int row, string key)
        {
            for (int c = 0; c < _table.Columns.Count; c++)
            {
                Dress(tr, db, _table.Cells[row, c], key, c);
            }

            if (key == TableKeys.Title)
            {
                if (_table.Columns.Count > 1)
                {
                    _table.MergeCells(Whole(row));
                }

                SetSides(row, Look.Hidden, Look.Hidden);
                return;
            }

            int like = _rows.FindIndex(k => k != key && k != TableKeys.Title);
            for (int c = 0; c <= _table.Columns.Count; c++)
            {
                Look look = like < 0 ? Look.Of(c == 0 || c == _table.Columns.Count ? Thick : Thin) : Look.Of(Side(_table, like, c));
                look.Draw(Side(_table, row, c));
            }
        }

        private void Dress(Transaction tr, Database db, Cell cell, string key, int column)
        {
            cell.TextStyleId = SymbolTables.ReadableTextStyle(tr, db);
            cell.TextHeight = Usual(_size, key);
            cell.Alignment = UsualSide(key, column);
            if (cell.Alignment == CellAlignment.MiddleLeft)
            {
                ToolTableGrid.SetMargin(_table, cell.Row, column, Margin(column));
            }
        }

        /// <summary>Lề trái của các dòng khác trong cột (<paramref name="column"/> căn trái); chưa có dòng nào thì lề của tool.</summary>
        private double Margin(int column)
        {
            List<double> margins = Bodies.Where(r => _table.Cells[r, column].Alignment == CellAlignment.MiddleLeft).Select(r => ToolTableGrid.MarginOf(_table, r, column)).ToList();
            return margins.Count > 0 ? margins.Max() : OwnMargin(column);
        }

        private double OwnMargin(int column)
        {
            int own = SpecColumn(_columns[column]);
            IEnumerable<string> coming = own < 0 ? Array.Empty<string>() : _spec.Grid().Skip(1).Select(r => r[own]);
            return TableSpec.LeftMargin(_spec.Margin * _factor, _table.Columns[column].Width, _size, Bodies.Select(r => ToolTableGrid.Text(_table, r, column)).Concat(coming));
        }

        /// <summary>Các dòng + dòng tổng: nơi chữ dài căn trái.</summary>
        private IEnumerable<int> Bodies => Enumerable.Range(0, _rows.Count).Where(r => TableKeys.IsData(_rows[r]) || _rows[r] == TableKeys.Totals);

        /// <summary>Đặt lề của tool cho cả một cột chữ dài; ô người dùng đã đổi căn lề thì thôi.</summary>
        private void SetMargins(int column)
        {
            if (!_spec.LeftColumns.Contains(SpecColumn(_columns[column])))
            {
                return;
            }

            double margin = OwnMargin(column);
            foreach (int r in Bodies.Where(r => _table.Cells[r, column].Alignment == CellAlignment.MiddleLeft))
            {
                ToolTableGrid.SetMargin(_table, r, column, margin);
            }
        }

        /// <summary>Lề của tool cho ô này: chữ dài căn trái, còn lại căn giữa.</summary>
        private CellAlignment UsualSide(string row, int column) =>
            row != TableKeys.Title && row != TableKeys.Heads && _spec.LeftColumns.Contains(SpecColumn(_columns[column])) ? CellAlignment.MiddleLeft : CellAlignment.MiddleCenter;

        /// <summary>Cột thứ mấy trong nội dung của tool; -1 = cột người dùng thêm.</summary>
        private int SpecColumn(string key) => _spec.ColumnKeys.ToList().IndexOf(key);

        // ---- cột

        private void InsertColumn(int at, int from, string key)
        {
            int count = _table.Columns.Count;
            Look[] old = ColumnLine(_table, at);
            Look[] left = ColumnLine(_table, 0);
            Look[] right = ColumnLine(_table, count);
            Look[] inner = Usual(Enumerable.Range(1, count - 1).Select(c => ColumnLine(_table, c))) ?? Looks(Look.Of(Thin), _rows.Count);
            _table.InsertColumnsAndInherit(at, from, 1);
            _columns.Insert(at, key);
            _table.Columns[at].Width = _spec.ColumnWidth(SpecColumn(key)) * _factor;
            foreach (int r in Bodies)
            {
                _table.Cells[r, at].Alignment = UsualSide(_rows[r], at);
                ToolTableGrid.SetMargin(_table, r, at, ToolTableGrid.UsualMargin(_table)); // cột vừa chép dáng có thể là cột chữ dài, lề rộng
            }

            SetMargins(at);

            SetColumnLine(_table, at, at == 0 ? left : inner);
            SetColumnLine(_table, at + 1, at == count ? right : at == 0 ? inner : old);
            int title = _rows.IndexOf(TableKeys.Title);
            if (title >= 0)
            {
                SetSides(title, left[title], right[title]);
            }
        }

        /// <summary>
        /// Xóa một cột mà khung ngoài vẫn liền; cột đầu thì giữ chữ của ô tiêu đề gộp (AutoCAD xóa theo cột đầu — đo 26/12).
        /// </summary>
        /// <param name="title">Hàng tiêu đề; -1 = không có.</param>
        public static void DeleteColumn(Table table, int at, int title)
        {
            int last = table.Columns.Count - 1;
            Look[] keep = ColumnLine(table, at == last ? at + 1 : at);
            bool carry = at == 0 && last > 0 && title >= 0 && ToolTableGrid.IsCovered(table, title, 1);
            string heading = carry ? table.Cells[title, 0].TextString : string.Empty;
            (ObjectId?, double?, CellAlignment?) look = carry ? ToolTableGrid.LookOf(table.Cells[title, 0]) : default;
            table.DeleteColumns(at, 1);
            SetColumnLine(table, at, keep);
            if (carry)
            {
                ToolTableGrid.SetText(table.Cells[title, 0], heading, look);
            }
        }

        // ---- chữ

        private void Write(Transaction tr, Database db, TableWrite write)
        {
            int row = write.Row;
            int column = write.Column == TableWrite.TitleCell ? ToolTableGrid.Read(_table).TitleAt(row) : write.Column;
            Cell cell = _table.Cells[row, column];
            string raw = cell.TextString ?? string.Empty;
            if (!(cell.TextHeight > _size * Tiny) || (string.IsNullOrWhiteSpace(raw) && IsBare(cell, Usual(_size, _rows[row]), _fallback)))
            {
                Dress(tr, db, cell, _rows[row], column); // ô từng khuất dưới ô gộp, ô trống của bảng bản cũ: chưa có cỡ chữ
            }

            ToolTableGrid.SetText(cell, TableText.Rewrite(raw, TableText.Read(raw), write.Text), ToolTableGrid.LookOf(cell));
            double normal = TableKeys.IsData(_rows[row]) ? _rowHeight : _spec.RowHeight * _factor;
            if (IsStretched(_table.Rows[row], normal))
            {
                _table.Rows[row].Height = normal; // chữ mới còn dài thì AutoCAD tự nâng lại
            }
        }

        /// <summary>Hàng cao lên vì chữ xuống dòng, không phải người dùng kéo.</summary>
        private static bool IsStretched(Row row, double normal) => row.Height > normal * 1.001 && row.Height <= row.MinimumHeight * 1.001;

        /// <summary>Cỡ chữ hay gặp nhất ở các dòng; 0 = bảng chưa có chữ nào.</summary>
        private static double Size(Table table, TableGrid now)
        {
            List<double> heights = Enumerable.Range(0, now.Rows.Count).Where(r => now.Rows[r] != TableKeys.Title).SelectMany(r => Enumerable.Range(0, now.Columns.Count)
                .Where(c => now.Cells[r][c].Text.Length > 0).Select(c => table.Cells[r, c].TextHeight ?? 0)).Where(h => h > 0).OrderBy(h => h).ToList();
            return heights.Count == 0 ? 0 : heights[heights.Count / 2];
        }

        private static double Usual(double size, string? row) => row == TableKeys.Title ? size * TableSpec.TitleToText : size;

        /// <summary>Bảng có chỗ AutoCAD làm mất kiểu, tool phải trả lại dù chữ không đổi: ô trống mất cỡ chữ, nét quanh ô gộp.</summary>
        public static bool NeedsCare(Transaction tr, Table table, TableGrid now) => HasBare(tr, table, now) || LostLines(table).Any();

        /// <summary>
        /// Có ô trống đã mất cỡ chữ (người dùng xóa chữ trong ô, chương trình khác chèn hàng): AutoCAD lấy cỡ của kiểu bảng, gõ vào ra chữ li ti (đo 26/12). Trả cỡ chữ lại
        /// cho ô trống thì không ai thấy hình đổi.
        /// </summary>
        private static bool HasBare(Transaction tr, Table table, TableGrid now)
        {
            double size = Size(table, now);
            double[] fallback = Fallback(tr, table);
            return Enumerable.Range(0, now.Rows.Count).Any(r => Enumerable.Range(0, now.Columns.Count).Any(c =>
                now.Cells[r][c].Text.Length == 0 && !now.Cells[r][c].Locked && IsBare(table.Cells[r, c], Usual(size, now.Rows[r]), fallback)));
        }

        private void DressBare(Transaction tr, Database db, TablePlan plan)
        {
            for (int r = 0; r < _rows.Count; r++)
            {
                for (int c = 0; c < _columns.Count; c++)
                {
                    if (plan.Texts[r][c].Length == 0 && !ToolTableGrid.IsCovered(_table, r, c) && IsBare(_table.Cells[r, c], Usual(_size, _rows[r]), _fallback))
                    {
                        Dress(tr, db, _table.Cells[r, c], _rows[r], c);
                    }
                }
            }
        }

        /// <summary>Những cỡ chữ AutoCAD tự đặt cho ô không có cỡ riêng: của kiểu bảng, của ô vừa tách khỏi ô gộp.</summary>
        private static double[] Fallback(Transaction tr, Table table) =>
            !table.TableStyle.IsNull && tr.GetObject(table.TableStyle, OpenMode.ForRead) is TableStyle style
                ? new[] { style.TextHeight(RowType.TitleRow), style.TextHeight(RowType.HeaderRow), style.TextHeight(RowType.DataRow), Unmerged }
                : new[] { Unmerged };

        private static bool IsBare(Cell cell, double usual, double[] fallback) =>
            !(cell.TextHeight is double height) || height < usual * Tiny || (Math.Abs(height - usual) > 1e-6 && fallback.Any(f => Math.Abs(height - f) < 1e-9));

        // ---- nét

        /// <summary>Kiểu của một nét: chép nguyên kiểu người dùng đặt (màu, đậm, kiểu nét, ẩn).</summary>
        private readonly struct Look : IEquatable<Look>
        {
            private readonly (bool? Visible, LineWeight? Weight, Color? Color, GridLineStyle? Style, ObjectId? Linetype, double? Spacing) _is;

            private Look((bool? Visible, LineWeight? Weight, Color? Color, GridLineStyle? Style, ObjectId? Linetype, double? Spacing) all) => _is = all;

            public static Look Hidden { get; } = new Look((false, null, null, null, null, null));

            public static Look Of(LineWeight weight) => new Look((true, weight, null, null, null, null));

            public static Look Of(CellBorder border) => new Look((border.IsVisible, border.LineWeight, border.Color, border.LineStyle, border.Linetype, border.DoubleLineSpacing));

            public bool Has(LineWeight weight) => _is.Visible == true && _is.Weight == weight;

            public void Draw(CellBorder border)
            {
                if (_is.Weight is LineWeight weight)
                {
                    border.LineWeight = weight;
                }

                if (_is.Color != null)
                {
                    border.Color = _is.Color;
                }

                if (_is.Linetype is ObjectId linetype && !linetype.IsNull)
                {
                    border.Linetype = linetype;
                }

                if (_is.Style is GridLineStyle style)
                {
                    border.LineStyle = style;
                    if (style == GridLineStyle.Double && _is.Spacing is double spacing)
                    {
                        border.DoubleLineSpacing = spacing;
                    }
                }

                border.IsVisible = _is.Visible ?? true;
            }

            public bool Equals(Look other) => _is.Equals(other._is);

            public override bool Equals(object? obj) => obj is Look other && Equals(other);

            public override int GetHashCode() => _is.GetHashCode();
        }

        /// <summary>Nét giữa hai hàng kề nhau (null = mép bảng): mảnh giữa các dòng; đậm ở khung ngoài, quanh đầu cột, trên dòng tổng; không kẻ trên tiêu đề (null).</summary>
        private static LineWeight? Weight(string? above, string? below) =>
            below == TableKeys.Title ? (LineWeight?)null
            : above is null || below is null || above == TableKeys.Title || above == TableKeys.Heads || above == TableKeys.Totals || below == TableKeys.Heads || below == TableKeys.Totals
                ? Thick
                : Thin;

        private string? Key(int row) => row >= 0 && row < _rows.Count ? _rows[row] : null;

        /// <summary>
        /// Kẻ lại những nét người dùng vừa làm lệch loại khi chèn, xóa hàng / cột (<see cref="TablePlan.RowLines"/>), như các nét cùng loại trên bảng. Mỗi chỗ đúng một lần,
        /// lúc vừa chèn, xóa; nét khác hai độ đậm của tool là người dùng đặt: để nguyên.
        /// </summary>
        private void Straighten(ICollection<int> across, ICollection<int> down)
        {
            foreach (int at in across)
            {
                if (Weight(Key(at - 1), Key(at)) is LineWeight right && Right(RowLine(at), right, () => RowLike(right, _columns.Count, across)) is Look[] better)
                {
                    SetRowLine(at, better);
                }
            }

            int title = _rows.IndexOf(TableKeys.Title);
            foreach (int at in down)
            {
                bool Edge(int c) => c == 0 || c == _columns.Count;
                LineWeight right = Edge(at) ? Thick : Thin;
                Look[] line = ColumnLine(_table, at);
                Look[]? body = Right(line.Where((_, r) => r != title).ToArray(), right, () =>
                    Usual(Enumerable.Range(0, _columns.Count + 1).Where(c => !down.Contains(c) && Edge(c) == Edge(at)).Select(c => ColumnLine(_table, c)))?.Where((_, r) => r != title).ToArray()
                        ?? Looks(Look.Of(right), _rows.Count));
                if (body != null)
                {
                    SetColumnLine(_table, at, line.Select((old, r) => r == title ? old : body[title >= 0 && r > title ? r - 1 : r]).ToArray());
                }
            }
        }

        /// <summary>
        /// Nét cả hàng (cột) mang độ đậm của loại nét kia → nét <paramref name="like"/>; đoạn AutoCAD không ghi độ đậm thì lúc nào cũng thay. null = nét đang đúng, hoặc do
        /// người dùng đặt.
        /// </summary>
        private static Look[]? Right(Look[] line, LineWeight right, Func<Look[]> like)
        {
            bool other = line.Length > 0 && line.All(l => l.Has(right == Thin ? Thick : Thin) || l.Has(LineWeight.ByBlock));
            if (!other && !line.Any(l => l.Has(LineWeight.ByBlock)))
            {
                return null;
            }

            Look[] looks = like();
            return line.Select((l, i) => other || l.Has(LineWeight.ByBlock) ? looks[i] : l).ToArray();
        }

        /// <summary>Kẻ cả bảng theo nét chuẩn. Từng ô một: gán <c>CellRange.Borders.Top</c>… cho cả vùng thì AutoCAD kẻ mọi ô trong vùng (đo 26/12).</summary>
        public static void DrawLines(Table table, IReadOnlyList<string> rows)
        {
            int columns = table.Columns.Count;
            for (int r = 0; r <= rows.Count; r++)
            {
                LineWeight? weight = Weight(r > 0 ? rows[r - 1] : null, r < rows.Count ? rows[r] : null);
                SetRowLine(table, r, Looks(weight is LineWeight w ? Look.Of(w) : Look.Hidden, columns));
            }

            for (int c = 0; c <= columns; c++)
            {
                SetColumnLine(table, c, rows.Select(key => key == TableKeys.Title ? Look.Hidden : Look.Of(c == 0 || c == columns ? Thick : Thin)).ToArray());
            }
        }

        /// <summary>Bảng bản cũ vẽ kẻ nhầm mọi nét đậm 0,50, chưa ai đổi nét nào (nét AutoCAD tự quên quanh ô gộp — <see cref="LostLines"/> — không phải ai đổi).</summary>
        public static bool IsAllThick(Table table, IReadOnlyList<string> rows)
        {
            bool Untouched(CellBorder line) => line.LineWeight == LineWeight.ByBlock || Look.Of(line).Has(Thick);
            return Enumerable.Range(0, rows.Count).Where(r => rows[r] != TableKeys.Title).SelectMany(r => Enumerable.Range(0, table.Columns.Count).Select(c => table.Cells[r, c].Borders))
                .All(b => Untouched(b.Top) && Untouched(b.Left) && Untouched(b.Bottom) && Untouched(b.Right));
        }

        /// <summary>
        /// Nét quanh ô gộp (tiêu đề, ô người dùng gộp) mà AutoCAD đã quên: gộp xong hay lưu rồi mở lại thì nét dưới chỉ còn kiểu ở cột đầu, nét phải chỉ còn ở hàng đầu của
        /// vùng gộp; bảng vẽ lại là các đoạn kia ra nét khác (đo 26/12). Trả kiểu còn giữ cho từng đoạn đã quên.
        /// </summary>
        private static IEnumerable<(CellBorder Line, Look Look)> LostLines(Table table)
        {
            for (int r = 0; r < table.Rows.Count; r++)
            {
                for (int c = 0; c < table.Columns.Count; c++)
                {
                    if (!(table.Cells[r, c].GetMergeRange() is CellRange range))
                    {
                        continue;
                    }

                    CellBorders borders = table.Cells[r, c].Borders;
                    if (r == range.BottomRow && c > range.LeftColumn && IsLost(borders.Bottom, table.Cells[r, range.LeftColumn].Borders.Bottom))
                    {
                        yield return (borders.Bottom, Look.Of(table.Cells[r, range.LeftColumn].Borders.Bottom));
                    }

                    if (c == range.RightColumn && r > range.TopRow && IsLost(borders.Right, table.Cells[range.TopRow, c].Borders.Right))
                    {
                        yield return (borders.Right, Look.Of(table.Cells[range.TopRow, c].Borders.Right));
                    }
                }
            }
        }

        private static bool IsLost(CellBorder line, CellBorder kept) => line.LineWeight == LineWeight.ByBlock && kept.LineWeight != LineWeight.ByBlock;

        private static void DrawLost(Table table)
        {
            foreach ((CellBorder line, Look look) in LostLines(table).ToList())
            {
                look.Draw(line);
            }
        }

        private static Look[] Looks(Look look, int count) => Enumerable.Repeat(look, count).ToArray();

        /// <summary>Nét cùng loại đang dùng nhiều nhất trên bảng (không kể các nét <paramref name="but"/>); chưa có thì nét chuẩn.</summary>
        private Look[] RowLike(LineWeight? weight, int columns, ICollection<int>? but = null) =>
            Usual(Enumerable.Range(0, _rows.Count + 1).Where(r => but?.Contains(r) != true && Weight(Key(r - 1), Key(r)) == weight).Select(RowLine))
                ?? Looks(weight is LineWeight w ? Look.Of(w) : Look.Hidden, columns);

        /// <summary>Kiểu nét gặp nhiều nhất; lấy ở hàng (cột) đều nét nhất: ô người dùng kẻ riêng không lây sang chỗ mới.</summary>
        private static Look[]? Usual(IEnumerable<Look[]> lines) =>
            lines.Where(l => l.Length > 0).GroupBy(l => l[l.Length - 1]).OrderByDescending(g => g.Count()).FirstOrDefault()?.OrderByDescending(l => l.Count(look => look.Equals(l[l.Length - 1]))).First();

        private Look[] RowLine(int at) =>
            Enumerable.Range(0, _table.Columns.Count).Select(c => Look.Of(at < _rows.Count ? _table.Cells[at, c].Borders.Top : _table.Cells[at - 1, c].Borders.Bottom)).ToArray();

        private void SetRowLine(int at, Look[] looks) => SetRowLine(_table, at, looks);

        /// <summary>Hai hàng kề nhau chung một nét: ghi một bên là đủ.</summary>
        private static void SetRowLine(Table table, int at, Look[] looks)
        {
            for (int c = 0; c < looks.Length; c++)
            {
                looks[c].Draw(at < table.Rows.Count ? table.Cells[at, c].Borders.Top : table.Cells[at - 1, c].Borders.Bottom);
            }
        }

        /// <summary>Các nét đứng của một hàng, từ mép trái tới mép phải.</summary>
        private Look[] SideLine(int row) => Enumerable.Range(0, _table.Columns.Count + 1).Select(c => Look.Of(Side(_table, row, c))).ToArray();

        private static Look[] ColumnLine(Table table, int at) => Enumerable.Range(0, table.Rows.Count).Select(r => Look.Of(Side(table, r, at))).ToArray();

        /// <summary>Nét đứng bên trái cột <paramref name="column"/> (bằng số cột = mép phải của bảng) ở một hàng.</summary>
        private static CellBorder Side(Table table, int row, int column) =>
            column < table.Columns.Count ? table.Cells[row, column].Borders.Left : table.Cells[row, column - 1].Borders.Right;

        private static void SetColumnLine(Table table, int at, Look[] looks)
        {
            for (int r = 0; r < looks.Length; r++)
            {
                looks[r].Draw(Side(table, r, at));
            }
        }

        private void SetSides(int row, Look left, Look right)
        {
            left.Draw(Side(_table, row, 0));
            right.Draw(Side(_table, row, _table.Columns.Count));
        }
    }
}
