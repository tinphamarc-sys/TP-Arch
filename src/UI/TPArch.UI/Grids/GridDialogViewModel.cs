using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Grids;
using TPArch.UI.Mvvm;

namespace TPArch.UI.Grids
{
    /// <summary>
    /// Form "Vẽ lưới trục mặt bằng" (spec plan-walls.md mục 1): hai bảng trục dọc / ngang — tên + khoảng cách từng nhịp,
    /// nhập nhanh "3x3600 4500", tên tự gợi ý; ảnh xem trước vẽ lại khi đổi số.
    /// </summary>
    public sealed class GridDialogViewModel : ObservableObject
    {
        private readonly AxisGrid _source;
        private double _overhang;
        private bool _bubbleBothEnds;
        private string _error = string.Empty;
        private ImageSource? _preview;

        public GridDialogViewModel(AxisGrid initial, bool isEdit)
        {
            _source = (initial ?? throw new ArgumentNullException(nameof(initial))).Clone();
            IsEdit = isEdit;
            Vertical = new AxisListViewModel("dọc", numbers: true, _source.Vertical, Changed);
            Horizontal = new AxisListViewModel("ngang", numbers: false, _source.Horizontal, Changed);

            // Chọn / bấm vào một dòng ở bảng này → tô sáng nhịp đó trên ảnh xem trước, bỏ chọn ở bảng kia.
            Vertical.Selected += (sender, args) =>
            {
                Horizontal.ClearSelection();
                Changed();
            };
            Horizontal.Selected += (sender, args) =>
            {
                Vertical.ClearSelection();
                Changed();
            };
            _overhang = _source.Overhang;
            _bubbleBothEnds = _source.BubbleBothEnds;
        }

        public bool IsEdit { get; }

        public string Title => IsEdit ? "Sửa lưới trục mặt bằng" : "Vẽ lưới trục mặt bằng";

        public string OkText => IsEdit ? "Cập nhật lưới" : "OK — chọn điểm gốc";

        public AxisListViewModel Vertical { get; }

        public AxisListViewModel Horizontal { get; }

        public double Overhang
        {
            get => _overhang;
            set
            {
                if (SetProperty(ref _overhang, Math.Max(0, value)))
                {
                    Changed();
                }
            }
        }

        public bool BubbleBothEnds
        {
            get => _bubbleBothEnds;
            set
            {
                if (SetProperty(ref _bubbleBothEnds, value))
                {
                    Changed();
                }
            }
        }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public string Summary
        {
            get
            {
                AxisGrid grid = Build();
                double width = grid.Vertical.Skip(1).Sum(a => a.Spacing);
                double height = grid.Horizontal.Skip(1).Sum(a => a.Spacing);
                return $"{grid.Vertical.Count} trục dọc × {grid.Horizontal.Count} trục ngang · {width:0} × {height:0} mm";
            }
        }

        public ImageSource Preview => _preview ??= GridPreview.Render(Build(), Vertical.SelectedIndex, Horizontal.SelectedIndex);

        /// <summary>Kiểm tra + gom kết quả (giữ điểm gốc / góc của lưới đang sửa); null nếu sai — lý do ở <see cref="Error"/>.</summary>
        public AxisGrid? TryBuild()
        {
            AxisGrid grid = Build();
            IReadOnlyList<string> errors = grid.Validate();
            Error = string.Join(" ", errors);
            return errors.Count == 0 ? grid : null;
        }

        private AxisGrid Build()
        {
            AxisGrid grid = _source.Clone();
            grid.Vertical = Vertical.ToAxes();
            grid.Horizontal = Horizontal.ToAxes();
            grid.Overhang = Overhang;
            if (Math.Abs(Overhang - _source.Overhang) > 1e-9)
            {
                grid.ClearSideOverhangs(); // người dùng tự đặt đoạn thò → bỏ đoạn thò riêng từng phía do dim tự động chỉnh
            }

            grid.BubbleBothEnds = BubbleBothEnds;
            return grid;
        }

        private void Changed()
        {
            _preview = null;
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(Summary));
        }
    }

    /// <summary>Một bảng trục (dọc hoặc ngang).</summary>
    public sealed class AxisListViewModel : ObservableObject
    {
        private readonly bool _numbers;
        private readonly Action _changed;
        private string _quick;
        private string _quickError = string.Empty;
        private GridAxisRow? _selectedRow;

        public AxisListViewModel(string label, bool numbers, IEnumerable<GridAxis> axes, Action changed)
        {
            Label = label;
            _numbers = numbers;
            _changed = changed ?? throw new ArgumentNullException(nameof(changed));
            foreach (GridAxis axis in axes)
            {
                Add(new GridAxisRow(axis.Name, axis.Spacing));
            }

            Rows.CollectionChanged += (sender, args) => Renumber();
            Renumber();
            _quick = GridSpacing.Format(Rows.Skip(1).Select(r => r.Spacing));

            ApplyQuickCommand = new RelayCommand(ApplyQuick);
            AutoNameCommand = new RelayCommand(AutoName);
            AddCommand = new RelayCommand(AddRow);
            RemoveCommand = new RelayCommand(RemoveRow, () => Rows.Count > 0);
        }

        public string Label { get; }

        /// <summary>Người dùng chọn dòng khác (bấm vào ô tên / khoảng cách).</summary>
        public event EventHandler? Selected;

        /// <summary>Dòng đang chọn trong bảng (DataGrid.SelectedItem).</summary>
        public GridAxisRow? SelectedRow
        {
            get => _selectedRow;
            set
            {
                if (SetProperty(ref _selectedRow, value) && value != null)
                {
                    Selected?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>Chỉ số dòng đang chọn (−1 = không): 0 = trục đầu; k ≥ 1 = nhịp giữa trục k−1 và k.</summary>
        public int SelectedIndex => _selectedRow is null ? -1 : Rows.IndexOf(_selectedRow);

        public void ClearSelection()
        {
            _selectedRow = null;
            OnPropertyChanged(nameof(SelectedRow));
        }

        public string Header => $"Trục {Label} ({(_numbers ? "1, 2, 3…" : "A, B, C…")})";

        public ObservableCollection<GridAxisRow> Rows { get; } = new ObservableCollection<GridAxisRow>();

        /// <summary>Nhập nhanh khoảng cách nhịp, vd. "3x3600 4500" → Áp (Enter).</summary>
        public string Quick
        {
            get => _quick;
            set => SetProperty(ref _quick, value ?? string.Empty);
        }

        public string QuickError
        {
            get => _quickError;
            private set => SetProperty(ref _quickError, value);
        }

        public ICommand ApplyQuickCommand { get; }

        public ICommand AutoNameCommand { get; }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        public List<GridAxis> ToAxes() => Rows.Select((r, i) => new GridAxis(r.Name.Trim(), i == 0 ? 0 : r.Spacing)).ToList();

        private void ApplyQuick()
        {
            if (!GridSpacing.TryParse(Quick, out List<double> spans, out string error))
            {
                QuickError = error;
                return;
            }

            QuickError = string.Empty;
            List<string> names = Rows.Select(r => r.Name).ToList();
            List<string> suggested = Suggest(spans.Count + 1);
            Rows.Clear();
            for (int i = 0; i <= spans.Count; i++)
            {
                string name = i < names.Count && names[i].Trim().Length > 0 ? names[i] : suggested[i];
                Add(new GridAxisRow(name, i == 0 ? 0 : spans[i - 1]));
            }

            Changed();
        }

        private void AutoName()
        {
            List<string> names = Suggest(Rows.Count);
            for (int i = 0; i < Rows.Count; i++)
            {
                Rows[i].Name = names[i];
            }
        }

        private void AddRow()
        {
            double last = Rows.Count > 1 ? Rows[Rows.Count - 1].Spacing : 3600;
            Add(new GridAxisRow(Suggest(Rows.Count + 1).Last(), Rows.Count == 0 ? 0 : last));
            Changed();
        }

        private void RemoveRow()
        {
            if (Rows.Count > 0)
            {
                Rows.RemoveAt(Rows.Count - 1);
                Changed();
            }
        }

        private List<string> Suggest(int count) => _numbers ? GridNames.Numbers(count) : GridNames.Letters(count);

        private void Add(GridAxisRow row)
        {
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GridAxisRow.Spacing))
            {
                _quick = GridSpacing.Format(Rows.Skip(1).Select(r => r.Spacing));
                OnPropertyChanged(nameof(Quick));
            }

            _changed();
        }

        private void Renumber()
        {
            for (int i = 0; i < Rows.Count; i++)
            {
                Rows[i].IsFirst = i == 0;
            }
        }

        private void Changed()
        {
            Renumber();
            _quick = GridSpacing.Format(Rows.Skip(1).Select(r => r.Spacing));
            OnPropertyChanged(nameof(Quick));
            _changed();
        }
    }

    /// <summary>Một dòng trong bảng trục: tên + khoảng cách tới trục trước (trục đầu không có khoảng cách).</summary>
    public sealed class GridAxisRow : ObservableObject
    {
        private string _name;
        private double _spacing;
        private bool _isFirst;

        public GridAxisRow(string name, double spacing)
        {
            _name = name ?? string.Empty;
            _spacing = spacing;
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public double Spacing
        {
            get => _spacing;
            set => SetProperty(ref _spacing, value);
        }

        /// <summary>Trục đầu: ô khoảng cách khóa (luôn 0).</summary>
        public bool IsFirst
        {
            get => _isFirst;
            set
            {
                if (SetProperty(ref _isFirst, value))
                {
                    OnPropertyChanged(nameof(SpacingEditable));
                }
            }
        }

        public bool SpacingEditable => !_isFirst;
    }
}
