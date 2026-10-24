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
    /// <summary>Một kiểu dầm đang sửa trong bảng kiểu dầm (giữ Id).</summary>
    public sealed class BeamTypeRowViewModel : ObservableObject
    {
        private string _code;
        private string _description;
        private double _width;
        private double _depth;
        private string _concrete;

        internal BeamTypeRowViewModel(BeamType type, int usage)
        {
            Id = type.Id;
            Usage = usage;
            _code = type.Code;
            _description = type.Description;
            _width = type.Width;
            _depth = type.Depth;
            _concrete = type.Concrete;
        }

        public string Id { get; }

        public int Usage { get; }

        public string UsageText => Usage == 0 ? "chưa dùng" : Usage.ToString(CultureInfo.InvariantCulture) + " dầm";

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

        public double Width
        {
            get => _width;
            set
            {
                if (SetProperty(ref _width, value))
                {
                    OnPropertyChanged(nameof(SizeText));
                }
            }
        }

        public double Depth
        {
            get => _depth;
            set
            {
                if (SetProperty(ref _depth, value))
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

        public string SizeText => BeamRules.SizeText(_width, _depth);

        public BeamType ToType() => new BeamType
        {
            Id = Id,
            Code = Code,
            Description = Description,
            Width = _width,
            Depth = _depth,
            Concrete = _concrete,
        };
    }

    /// <summary>
    /// Bảng "Kiểu dầm" (R3b): trái = danh sách kiểu, phải = mã / mô tả / b × h / bê tông + hình tiết diện. Kiểu đang có dầm dùng thì không
    /// xóa được. OK → <see cref="TryBuild"/> (lệnh TPA_BEAM_TYPES ghi + vẽ lại dầm).
    /// </summary>
    public sealed class BeamTypesDialogViewModel : ObservableObject
    {
        private BeamTypeRowViewModel? _selected;
        private string _error = string.Empty;

        internal BeamTypesDialogViewModel(IEnumerable<BeamType> types, IReadOnlyDictionary<string, int> usage, string selectId)
        {
            foreach (BeamType type in types ?? Enumerable.Empty<BeamType>())
            {
                Rows.Add(new BeamTypeRowViewModel(type, usage != null && usage.TryGetValue(type.Id, out int n) ? n : 0));
            }

            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.Usage == 0 && Rows.Count > 1);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
        }

        public ObservableCollection<BeamTypeRowViewModel> Rows { get; } = new ObservableCollection<BeamTypeRowViewModel>();

        public BeamTypeRowViewModel? Selected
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
            : $"Kiểu này đang dùng cho {_selected.Usage} dầm — đổi các dầm sang kiểu khác trước khi xóa.";

        public IReadOnlyList<double> WidthOptions { get; } = new[] { 200.0, 220, 250, 300, 350, 400 };

        public IReadOnlyList<double> DepthOptions { get; } = new[] { 300.0, 350, 400, 450, 500, 600, 700 };

        public IReadOnlyList<string> Concretes { get; } = new[] { "B15", "B20", "B22.5", "B25", "B30" };

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        public List<BeamType>? TryBuild()
        {
            List<BeamType> types = Rows.Select(r => r.ToType()).ToList();
            IReadOnlyList<string> errors = BeamRules.Validate(types);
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
            List<BeamType> types = Rows.Select(r => r.ToType()).ToList();
            BeamType source = _selected?.ToType() ?? BeamRules.Defaults()[1];
            BeamType copy = BeamRules.Duplicate(types, source);
            copy.Description = string.Empty;
            var row = new BeamTypeRowViewModel(copy, 0);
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
