using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Components;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Một kiểu sàn đang sửa trong bảng kiểu sàn (giữ Id).</summary>
    public sealed class SlabTypeRowViewModel : ObservableObject
    {
        private string _code;
        private string _description;
        private double _thickness;
        private string _concrete;

        internal SlabTypeRowViewModel(SlabType type, int usage)
        {
            Id = type.Id;
            Usage = usage;
            _code = type.Code;
            _description = type.Description;
            _thickness = type.Thickness;
            _concrete = type.Concrete;
        }

        public string Id { get; }

        public int Usage { get; }

        public string UsageText => Usage == 0 ? "chưa dùng" : Usage.ToString(CultureInfo.InvariantCulture) + " sàn";

        public string Code
        {
            get => _code;
            set => SetProperty(ref _code, (value ?? string.Empty).Trim());
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value ?? string.Empty);
        }

        public double Thickness
        {
            get => _thickness;
            set
            {
                if (SetProperty(ref _thickness, value))
                {
                    OnPropertyChanged(nameof(SizeText));
                }
            }
        }

        public string Concrete
        {
            get => _concrete;
            set => SetProperty(ref _concrete, (value ?? string.Empty).Trim());
        }

        public string SizeText => "dày " + _thickness.ToString("0.#", CultureInfo.InvariantCulture);

        public SlabType ToType() => new SlabType
        {
            Id = Id,
            Code = Code,
            Description = Description,
            Thickness = _thickness,
            Concrete = _concrete,
        };
    }

    /// <summary>
    /// Bảng "Kiểu sàn" (R3c): trái = danh sách kiểu, phải = mã / mô tả / bề dày / bê tông + hình tiết diện. Kiểu đang có sàn dùng thì không
    /// xóa được. OK → <see cref="TryBuild"/> (lệnh TPA_SLAB_TYPES ghi + vẽ lại sàn).
    /// </summary>
    public sealed class SlabTypesDialogViewModel : ObservableObject
    {
        private SlabTypeRowViewModel? _selected;
        private string _error = string.Empty;

        internal SlabTypesDialogViewModel(IEnumerable<SlabType> types, IReadOnlyDictionary<string, int> usage, string selectId)
        {
            foreach (SlabType type in types ?? Enumerable.Empty<SlabType>())
            {
                Rows.Add(new SlabTypeRowViewModel(type, usage != null && usage.TryGetValue(type.Id, out int n) ? n : 0));
            }

            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.Usage == 0 && Rows.Count > 1);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
        }

        public ObservableCollection<SlabTypeRowViewModel> Rows { get; } = new ObservableCollection<SlabTypeRowViewModel>();

        public SlabTypeRowViewModel? Selected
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
            : $"Kiểu này đang dùng cho {_selected.Usage} sàn — đổi các sàn sang kiểu khác trước khi xóa.";

        public IReadOnlyList<double> ThicknessOptions { get; } = new[] { 80.0, 100, 120, 150, 180, 200, 250 };

        public IReadOnlyList<string> Concretes { get; } = new[] { "B15", "B20", "B22.5", "B25", "B30" };

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        public List<SlabType>? TryBuild()
        {
            List<SlabType> types = Rows.Select(r => r.ToType()).ToList();
            IReadOnlyList<string> errors = SlabRules.Validate(types);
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
            List<SlabType> types = Rows.Select(r => r.ToType()).ToList();
            SlabType source = _selected?.ToType() ?? SlabRules.Defaults()[1];
            SlabType copy = SlabRules.Duplicate(types, source);
            copy.Description = string.Empty;
            var row = new SlabTypeRowViewModel(copy, 0);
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
