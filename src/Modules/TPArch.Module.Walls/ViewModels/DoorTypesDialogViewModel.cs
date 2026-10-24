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
    /// <summary>Bảng "Kiểu cửa" (R2c): danh sách kiểu + mã / mô tả + tóm tắt thông số; "Thông số cửa…" mở bảng Thông tin cửa.</summary>
    public sealed class DoorTypesDialogViewModel : ObservableObject
    {
        private DoorTypeRowViewModel? _selected;
        private string _error = string.Empty;

        internal DoorTypesDialogViewModel(IEnumerable<DoorType> types, IReadOnlyDictionary<string, int> usage, ProjectSettings settings, string selectId)
        {
            Settings = settings ?? new ProjectSettings();
            foreach (DoorType type in types ?? Enumerable.Empty<DoorType>())
            {
                Rows.Add(new DoorTypeRowViewModel(type, usage != null && usage.TryGetValue(type.Id, out int n) ? n : 0, Settings));
            }

            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.Usage == 0 && Rows.Count > 1);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
        }

        internal ProjectSettings Settings { get; }

        public ObservableCollection<DoorTypeRowViewModel> Rows { get; } = new ObservableCollection<DoorTypeRowViewModel>();

        public DoorTypeRowViewModel? Selected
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
            : $"Kiểu này đang dùng cho {_selected.Usage} cửa — đổi các cửa sang kiểu khác trước khi xóa.";

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        public List<DoorType>? TryBuild()
        {
            List<DoorType> types = Rows.Select(r => r.ToType()).ToList();
            IReadOnlyList<string> errors = DoorTypeRules.Validate(types);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors);
                return null;
            }

            Error = string.Empty;
            return types;
        }

        private void Add()
        {
            List<DoorType> types = Rows.Select(r => r.ToType()).ToList();
            DoorType source = _selected?.ToType() ?? DoorTypeRules.Defaults(Settings)[0];
            DoorType copy = DoorTypeRules.Duplicate(types, source);
            var row = new DoorTypeRowViewModel(copy, 0, Settings);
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
