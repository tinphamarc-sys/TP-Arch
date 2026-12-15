using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Bảng "Kiểu tường" (R2a): trái = danh sách kiểu, phải = mã / mô tả / vật liệu / bề dày / hatch / trát 4 mặt + hình xem trước.
    /// Kiểu đang có tường dùng thì không xóa được. OK → <see cref="TryBuild"/> (lệnh TPA_WALLTYPES ghi + vẽ lại tường).
    /// </summary>
    public sealed class WallTypesDialogViewModel : ObservableObject
    {
        private readonly double _wallHeight;
        private WallTypeRowViewModel? _selected;
        private string _error = string.Empty;

        internal WallTypesDialogViewModel(IEnumerable<WallType> types, IReadOnlyDictionary<string, int> usage, ProjectSettings settings, string selectId)
        {
            ProjectSettings current = settings ?? new ProjectSettings();
            _wallHeight = SettingsRules.WallHeight(current);
            foreach (MaterialDefinition material in current.Materials)
            {
                string label = string.IsNullOrWhiteSpace(material.Code) ? material.Name : $"{material.Name} ({material.Code})";
                Materials.Add(new OptionItem(material.Id, label));
            }

            foreach (WallType type in types ?? Enumerable.Empty<WallType>())
            {
                if (type.MaterialId.Length > 0 && Materials.All(m => m.Value != type.MaterialId))
                {
                    Materials.Add(new OptionItem(type.MaterialId, $"(không còn trong Tiêu chuẩn: {type.MaterialId})"));
                }

                Rows.Add(new WallTypeRowViewModel(type, usage != null && usage.TryGetValue(type.Id, out int n) ? n : 0, _wallHeight));
            }

            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.Usage == 0 && Rows.Count > 1);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
        }

        public ObservableCollection<WallTypeRowViewModel> Rows { get; } = new ObservableCollection<WallTypeRowViewModel>();

        public WallTypeRowViewModel? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                    OnPropertyChanged(nameof(RemoveHint));
                    OnPropertyChanged(nameof(SaveHint));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelection => _selected != null;

        public string SelectedId => _selected?.Id ?? string.Empty;

        public string RemoveHint => _selected is null || _selected.Usage == 0
            ? string.Empty
            : $"Kiểu này đang dùng cho {_selected.Usage} tường — đổi các tường sang kiểu khác trước khi xóa.";

        /// <summary>Dòng nhắc chân bảng (kiểu C): lỗi thay chỗ khi có.</summary>
        public string SaveHint => _error.Length > 0 || _selected is null ? string.Empty : $"Lưu → mọi tường {_selected.Code} vẽ lại theo kiểu mới.";

        public ObservableCollection<OptionItem> Materials { get; } = new ObservableCollection<OptionItem>();

        public IReadOnlyList<OptionItem> FinishTypes { get; } = new[]
        {
            new OptionItem(FinishType.Inner, "Trát trong"),
            new OptionItem(FinishType.Outer, "Trát ngoài"),
            new OptionItem(FinishType.None, "Không trát"),
        };

        public IReadOnlyList<double> ThicknessOptions { get; } = new[] { 80.0, 100, 150, 200, 250, 300 };

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(SaveHint));
                }
            }
        }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        /// <summary>Kiểm tra rồi trả về bộ kiểu; null nếu sai (xem <see cref="Error"/>).</summary>
        public List<WallType>? TryBuild()
        {
            List<WallType> types = Rows.Select(r => r.ToType()).ToList();
            IReadOnlyList<string> errors = WallTypeRules.Validate(types);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors);
                return null;
            }

            Error = string.Empty;
            return types;
        }

        /// <summary>Kiểu mới = chép kiểu đang chọn, mã chưa trùng (vd. T110-2) — sửa tiếp bên phải.</summary>
        private void Add()
        {
            List<WallType> types = Rows.Select(r => r.ToType()).ToList();
            WallType source = _selected?.ToType() ?? WallTypeRules.Defaults(null)[1];
            WallType copy = WallTypeRules.Duplicate(types, source);
            copy.Description = string.Empty;
            var row = new WallTypeRowViewModel(copy, 0, _wallHeight);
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
