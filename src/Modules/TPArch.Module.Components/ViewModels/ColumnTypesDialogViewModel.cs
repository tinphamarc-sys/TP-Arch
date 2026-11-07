using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Components;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>
    /// Bảng "Kiểu cột" (R3a): trái = danh sách kiểu, phải = mã / mô tả / tiết diện / bê tông / vật liệu (hatch) + hình xem trước.
    /// Kiểu đang có cột dùng thì không xóa được. OK → <see cref="TryBuild"/> (lệnh TPA_COLUMN_TYPES ghi + vẽ lại cột).
    /// </summary>
    public sealed class ColumnTypesDialogViewModel : ObservableObject
    {
        private ColumnTypeRowViewModel? _selected;
        private string _error = string.Empty;

        internal ColumnTypesDialogViewModel(IEnumerable<ColumnType> types, IReadOnlyDictionary<string, int> usage, IEnumerable<OptionItem> materials,
            string selectId)
        {
            foreach (ColumnType type in types ?? Enumerable.Empty<ColumnType>())
            {
                Rows.Add(new ColumnTypeRowViewModel(type, usage != null && usage.TryGetValue(type.Id, out int n) ? n : 0));
            }

            Materials = (materials ?? Enumerable.Empty<OptionItem>()).ToList();
            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.Usage == 0 && Rows.Count > 1);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
        }

        public ObservableCollection<ColumnTypeRowViewModel> Rows { get; } = new ObservableCollection<ColumnTypeRowViewModel>();

        public ColumnTypeRowViewModel? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                    OnPropertyChanged(nameof(RemoveHint));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelection => _selected != null;

        public string SelectedId => _selected?.Id ?? string.Empty;

        public string RemoveHint => _selected is null || _selected.Usage == 0
            ? string.Empty
            : $"Kiểu này đang dùng cho {_selected.Usage} cột — đổi các cột sang kiểu khác trước khi xóa.";

        public IReadOnlyList<OptionItem> Shapes { get; } = new[]
        {
            new OptionItem(ColumnShape.Rectangle, "Chữ nhật B × H"),
            new OptionItem(ColumnShape.Round, "Tròn D"),
        };

        public IReadOnlyList<double> SizeOptions { get; } = new[] { 200.0, 250, 300, 350, 400, 450, 500, 600 };

        public IReadOnlyList<string> Concretes { get; } = new[] { "B15", "B20", "B22.5", "B25", "B30" };

        /// <summary>Vật liệu của bản vẽ (⚙ Tiêu chuẩn) — hatch cột theo vật liệu.</summary>
        public IReadOnlyList<OptionItem> Materials { get; }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        /// <summary>Kiểm tra rồi trả về bộ kiểu; null nếu sai (xem <see cref="Error"/>).</summary>
        public List<ColumnType>? TryBuild()
        {
            List<ColumnType> types = Rows.Select(r => r.ToType()).ToList();
            IReadOnlyList<string> errors = ColumnRules.Validate(types);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors);
                return null;
            }

            Error = string.Empty;
            return types;
        }

        /// <summary>Kiểu mới = chép kiểu đang chọn, mã chưa trùng (vd. C220-2) — sửa tiếp bên phải.</summary>
        private void Add()
        {
            List<ColumnType> types = Rows.Select(r => r.ToType()).ToList();
            ColumnType source = _selected?.ToType() ?? ColumnRules.Defaults()[0];
            ColumnType copy = ColumnRules.Duplicate(types, source);
            copy.Description = string.Empty;
            var row = new ColumnTypeRowViewModel(copy, 0);
            Rows.Add(row);
            Selected = row;
        }

        private void Remove()
        {
            if (_selected is null || _selected.Usage > 0 || Rows.Count <= 1)
            {
                return;
            }

            int index = Rows.IndexOf(_selected);
            Rows.Remove(_selected);
            Selected = Rows[Math.Min(index, Rows.Count - 1)];
        }
    }
}
