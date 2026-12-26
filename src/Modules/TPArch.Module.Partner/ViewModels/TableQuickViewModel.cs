using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Sheets;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Partner.ViewModels
{
    /// <summary>
    /// Mini panel của bảng thống kê / danh mục (AGENTS mục 32, spec interop "Bảng: sửa tay"): hình thu nhỏ của bảng, mắt trên mỗi cột, mỗi hàng để ẩn / hiện, ô người
    /// dùng gõ tô cam, bấm vào là lấy lại chữ của tool. Mỗi lần bấm → <see cref="Changed"/>.
    /// </summary>
    public sealed class TableQuickViewModel : ObservableObject
    {
        private const double CapHeight = 7.35; // chữ 10,5 px của ô, đo theo chữ hoa
        private const double CellPad = 10; // lề 4 + 4, nét kẻ, làm tròn

        private IReadOnlyList<TableColumnItem> _columns = Array.Empty<TableColumnItem>();
        private IReadOnlyList<TableRowItem> _rows = Array.Empty<TableRowItem>();
        private int _typed;
        private int _hidden;
        private double _width = 216;

        public TableQuickViewModel()
        {
            ResetAllCommand = new RelayCommand(() => Raise(new TableChange { ResetAll = true }));
            ShowAllCommand = new RelayCommand(() => Raise(new TableChange { ShowAll = true }));
        }

        public event EventHandler<TableChange>? Changed;

        public ICommand ResetAllCommand { get; }

        public ICommand ShowAllCommand { get; }

        public IReadOnlyList<TableColumnItem> Columns
        {
            get => _columns;
            private set => SetProperty(ref _columns, value);
        }

        public IReadOnlyList<TableRowItem> Rows
        {
            get => _rows;
            private set => SetProperty(ref _rows, value);
        }

        /// <summary>Bề ngang của hình (px): bảng ít cột thì mini panel hẹp lại.</summary>
        public double Width
        {
            get => _width;
            private set => SetProperty(ref _width, value);
        }

        public bool HasTyped => _typed > 0;

        public string ResetAllTip => $"Lấy lại chữ của tool ({_typed} ô)";

        public bool HasHidden => _hidden > 0;

        public string ShowAllTip => $"Hiện lại hết ({_hidden})";

        public void Load(TableSketch sketch)
        {
            List<double> widths = sketch.Widths(216, 480, CapHeight, CellPad, 24);
            Width = widths.Sum();
            bool lastColumn = sketch.Columns.Count(c => !c.Hidden) == 1;
            int heads = sketch.Rows.ToList().FindIndex(r => r.Key == TableKeys.Heads);
            var columns = new List<TableColumnItem>();
            for (int c = 0; c < sketch.Columns.Count; c++)
            {
                TableSketchLine line = sketch.Columns[c];
                string head = heads >= 0 && sketch.Cells[heads][c].Text.Trim() is string text && text.Length > 0 ? text : "thứ " + (c + 1);
                columns.Add(new TableColumnItem(line, head, widths[c], canHide: !lastColumn, Toggle));
            }

            var rows = new List<TableRowItem>();
            for (int r = 0; r < sketch.Rows.Count; r++)
            {
                TableSketchLine line = sketch.Rows[r];
                bool title = line.Key == TableKeys.Title;
                IReadOnlyList<TableSketchCell> cells = sketch.Cells[r];
                rows.Add(new TableRowItem(line, Name(sketch, r),
                    cells.Select((cell, c) => new TableCellItem(cell, title ? Width : columns[c].Width, !title && columns[c].IsHidden,
                        !title && line.Key != TableKeys.Heads && sketch.Columns[c].Left, Back(line, cell, title ? TableKeys.Title : sketch.Columns[c].Key))).ToList(), Toggle));
            }

            Columns = columns;
            Rows = rows;
            _typed = sketch.Typed;
            _hidden = sketch.HiddenRows + sketch.HiddenColumns;
            foreach (string name in new[] { nameof(HasTyped), nameof(ResetAllTip), nameof(HasHidden), nameof(ShowAllTip) })
            {
                OnPropertyChanged(name);
            }
        }

        /// <summary>Gọi hàng bằng tên người dùng hiểu: hai chữ đầu của hàng ("T100 · Tường 100").</summary>
        private static string Name(TableSketch sketch, int row)
        {
            switch (sketch.Rows[row].Key)
            {
                case TableKeys.Title:
                    return "tiêu đề";
                case TableKeys.Heads:
                    return "đầu cột";
                case TableKeys.Totals:
                    return "dòng tổng";
                default:
                    return "dòng " + string.Join(" · ", sketch.Cells[row].Where((_, c) => sketch.Columns[c].Key != TableKeys.Number).Select(c => c.Text.Trim()).Where(t => t.Length > 0).Take(2));
            }
        }

        private ICommand? Back(TableSketchLine row, TableSketchCell cell, string column) =>
            cell.Typed ? new RelayCommand(() => Raise(new TableChange { Reset = { (row.Key, column) } })) : null;

        private void Toggle(TableSketchLine line)
        {
            var change = new TableChange();
            (line.Hidden ? change.Show : change.Hide).Add(line.Key);
            Raise(change);
        }

        private void Raise(TableChange change) => Changed?.Invoke(this, change);
    }

    /// <summary>Một cột của hình thu nhỏ.</summary>
    public sealed class TableColumnItem
    {
        public TableColumnItem(TableSketchLine line, string head, double width, bool canHide, Action<TableSketchLine> toggle)
        {
            Width = width;
            IsHidden = line.Hidden;
            HasEye = !line.Own && (line.Hidden || canHide);
            Tip = (line.Hidden ? "Hiện lại cột " : "Ẩn cột ") + head;
            ToggleCommand = new RelayCommand(() => toggle(line));
        }

        public double Width { get; }

        public bool IsHidden { get; }

        /// <summary>Cột người dùng thêm, cột cuối cùng còn lại: không có mắt.</summary>
        public bool HasEye { get; }

        public string Tip { get; }

        public ICommand ToggleCommand { get; }
    }

    /// <summary>Một hàng của hình thu nhỏ.</summary>
    public sealed class TableRowItem
    {
        public TableRowItem(TableSketchLine line, string name, IReadOnlyList<TableCellItem> cells, Action<TableSketchLine> toggle)
        {
            Cells = cells;
            IsHidden = line.Hidden;
            HasEye = !line.Own;
            IsStrong = !line.Own && !TableKeys.IsData(line.Key);
            Tip = (line.Hidden ? "Hiện lại " : "Ẩn ") + name;
            ToggleCommand = new RelayCommand(() => toggle(line));
        }

        public IReadOnlyList<TableCellItem> Cells { get; }

        public bool IsHidden { get; }

        public bool HasEye { get; }

        /// <summary>Tiêu đề, đầu cột, dòng tổng: chữ đậm.</summary>
        public bool IsStrong { get; }

        public string Tip { get; }

        public ICommand ToggleCommand { get; }
    }

    /// <summary>Một ô của hình thu nhỏ.</summary>
    public sealed class TableCellItem
    {
        public TableCellItem(TableSketchCell cell, double width, bool columnHidden, bool left, ICommand? reset)
        {
            Width = width;
            IsHidden = columnHidden;
            IsLeft = left;
            IsTyped = reset != null;
            Text = cell.Text;
            ResetCommand = reset;
            Tip = IsTyped ? $"Bạn gõ: {Quote(cell.Text)} · tool: {Quote(cell.Tool)} — bấm để lấy lại" : Text.Length > 0 ? Text : null;
        }

        public string Text { get; }

        public double Width { get; }

        /// <summary>Ô thuộc cột đang ẩn: mờ đi.</summary>
        public bool IsHidden { get; }

        public bool IsTyped { get; }

        public bool IsLeft { get; }

        public string? Tip { get; }

        public ICommand? ResetCommand { get; }

        private static string Quote(string? text) => string.IsNullOrWhiteSpace(text) ? "(trống)" : text!.Trim();
    }
}
