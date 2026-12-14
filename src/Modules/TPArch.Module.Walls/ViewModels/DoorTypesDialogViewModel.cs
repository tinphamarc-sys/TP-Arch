using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Bảng "Mã cửa" (nâng cấp bảng Kiểu cửa R2c — người dùng 14/12, spec docs/specs/walls/door-codes.md): danh sách mã + số cửa theo nguồn, sửa mã / mô tả / R × C / bậu,
    /// nhân bản, xóa (mã đang có cửa → chuyển sang mã khác hoặc xóa cửa), dọn mã không dùng. Lưu mới áp (một bước UNDO).
    /// </summary>
    public sealed class DoorTypesDialogViewModel : ObservableObject
    {
        private readonly Dictionary<string, string> _removals = new Dictionary<string, string>(StringComparer.Ordinal);
        private DoorTypeRowViewModel? _selected;
        private DoorTypeRowViewModel? _moveTarget;
        private string _error = string.Empty;
        private string _hint = string.Empty;
        private string _filter = string.Empty;
        private bool _removing;

        internal DoorTypesDialogViewModel(IEnumerable<DoorType> types, DoorCodeTally tally, ProjectSettings settings, string selectId)
        {
            Settings = settings ?? new ProjectSettings();
            tally ??= new DoorCodeTally();
            foreach (DoorType type in types ?? Enumerable.Empty<DoorType>())
            {
                Rows.Add(Track(new DoorTypeRowViewModel(type, tally.Of(type.Id), Settings)));
            }

            foreach (XrefOnlyCode code in tally.XrefOnly)
            {
                Rows.Add(new DoorTypeRowViewModel(code, Settings));
            }

            View = CollectionViewSource.GetDefaultView(Rows);
            View.Filter = Matches;
            DuplicateCommand = new RelayCommand(Duplicate, () => _selected != null && _selected.IsEditable);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.IsEditable && EditableCount > 1 && !_removing);
            CleanCommand = new RelayCommand(Clean, () => !_removing && Rows.Any(r => r.IsEditable && r.IsUnused) && EditableCount > 1);
            MoveCommand = new RelayCommand(Move, () => _removing && _moveTarget != null);
            DeleteDoorsCommand = new RelayCommand(DeleteDoors, () => _removing);
            CancelRemoveCommand = new RelayCommand(() => Removing = false, () => _removing);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
            _hint = "Số bên phải = số cửa đang dùng.";
        }

        internal ProjectSettings Settings { get; }

        public ObservableCollection<DoorTypeRowViewModel> Rows { get; } = new ObservableCollection<DoorTypeRowViewModel>();

        /// <summary>Danh sách đã lọc theo ô tìm.</summary>
        public ICollectionView View { get; }

        public DoorTypeRowViewModel? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    Removing = false;
                    OnPropertyChanged(nameof(HasSelection));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelection => _selected != null;

        public string SelectedId => _selected?.Id ?? string.Empty;

        /// <summary>Lọc theo mã / mô tả.</summary>
        public string Filter
        {
            get => _filter;
            set
            {
                if (SetProperty(ref _filter, value ?? string.Empty))
                {
                    View.Refresh();
                    OnPropertyChanged(nameof(NoMatch));
                }
            }
        }

        /// <summary>Đang hỏi chuyển / xóa cửa của mã đang chọn (câu 3).</summary>
        public bool Removing
        {
            get => _removing;
            private set
            {
                if (SetProperty(ref _removing, value))
                {
                    MoveTarget = value ? MoveTargets.FirstOrDefault() : null;
                    OnPropertyChanged(nameof(MoveTargets));
                    OnPropertyChanged(nameof(RemovePrompt));
                    OnPropertyChanged(nameof(DeleteDoorsText));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Mã nhận cửa khi chuyển (mọi mã sửa được trừ mã đang xóa).</summary>
        public IReadOnlyList<DoorTypeRowViewModel> MoveTargets =>
            Rows.Where(r => r.IsEditable && !ReferenceEquals(r, _selected)).OrderBy(r => r.Code, StringComparer.OrdinalIgnoreCase).ToList();

        public DoorTypeRowViewModel? MoveTarget
        {
            get => _moveTarget;
            set
            {
                if (SetProperty(ref _moveTarget, value))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public string RemovePrompt => _selected is null ? string.Empty : $"{_selected.Code} đang có {Doors(_selected)} cửa trong file / block.";

        public string DeleteDoorsText => _selected is null ? "Xóa cửa" : $"Xóa {Doors(_selected)} cửa";

        /// <summary>Mã bị xóa → mã nhận cửa ("" = xóa cửa). Dùng sau khi Lưu.</summary>
        public IReadOnlyDictionary<string, string> Removals => _removals;

        /// <summary>Đã Dọn → Lưu xóa thêm block cửa không còn bản chèn.</summary>
        public bool PurgeBlocks { get; private set; }

        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(Footer));
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        /// <summary>Dòng nhắc chân bảng (lỗi thay chỗ).</summary>
        public string Footer => _error.Length > 0 ? _error : _hint;

        public bool HasError => _error.Length > 0;

        public ICommand DuplicateCommand { get; }

        public ICommand RemoveCommand { get; }

        public ICommand CleanCommand { get; }

        public ICommand MoveCommand { get; }

        public ICommand DeleteDoorsCommand { get; }

        public ICommand CancelRemoveCommand { get; }

        private int EditableCount => Rows.Count(r => r.IsEditable);

        /// <summary>Ô tìm không khớp mã nào.</summary>
        public bool NoMatch => _filter.Trim().Length > 0 && !View.Cast<object>().Any();

        public List<DoorType>? TryBuild()
        {
            ValidateCodes();
            DoorTypeRowViewModel? bad = Rows.FirstOrDefault(r => r.IsEditable && r.HasFieldError);
            if (bad != null)
            {
                Filter = string.Empty;
                Selected = bad;
                Error = $"{(bad.Code.Length > 0 ? bad.Code : "Mã trống")}: sửa ô báo đỏ trước khi Lưu.";
                return null;
            }

            List<DoorType> types = Rows.Where(r => r.IsEditable).Select(r => r.ToType()).ToList();
            IReadOnlyList<string> errors = DoorTypeRules.Validate(types);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors);
                return null;
            }

            Error = string.Empty;
            return types;
        }

        private DoorTypeRowViewModel Track(DoorTypeRowViewModel row)
        {
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(DoorTypeRowViewModel.Code))
                {
                    ValidateCodes();
                }
            };
            return row;
        }

        /// <summary>Lỗi ô Mã (FieldError): trống / trùng mã khác (không phân biệt hoa thường — như <see cref="DoorTypeRules.Validate"/>).</summary>
        private void ValidateCodes()
        {
            List<DoorTypeRowViewModel> editable = Rows.Where(r => r.IsEditable).ToList();
            foreach (DoorTypeRowViewModel row in editable)
            {
                row.CodeError = row.Code.Length == 0 ? "Nhập mã, vd. D1"
                    : editable.Any(o => !ReferenceEquals(o, row) && string.Equals(o.Code, row.Code, StringComparison.OrdinalIgnoreCase)) ? "Trùng mã khác"
                    : string.Empty;
            }
        }

        /// <summary>Số cửa của mã trong file / block, kể cả cửa vừa chuyển sang từ mã khác.</summary>
        private static int Doors(DoorTypeRowViewModel row) => row.Own + row.Incoming;

        private bool Matches(object item)
        {
            if (_filter.Trim().Length == 0 || !(item is DoorTypeRowViewModel row))
            {
                return true;
            }

            string text = _filter.Trim();
            return row.Code.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || row.Description.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Duplicate()
        {
            List<DoorType> types = Rows.Where(r => r.IsEditable).Select(r => r.ToType()).ToList();
            DoorType source = _selected != null && _selected.IsEditable ? _selected.ToType() : DoorTypeRules.Defaults(Settings)[0];
            DoorType copy = DoorTypeRules.Duplicate(types, source);
            var row = Track(new DoorTypeRowViewModel(copy, new DoorCodeUsage(), Settings));
            Rows.Insert(Rows.Count(r => r.IsEditable), row); // sau các mã của bản vẽ, trước mã chỉ có trong xref
            Filter = string.Empty;
            Selected = row;
            SetHint($"Đã thêm {copy.Code} (chép từ {source.Code}).");
        }

        private void Remove()
        {
            if (_selected is null || !_selected.IsEditable || EditableCount <= 1)
            {
                return;
            }

            if (Doors(_selected) > 0)
            {
                Removing = true; // câu 3: hỏi chuyển sang mã khác hay xóa cửa
                return;
            }

            // Không cửa trong file / block (cửa trong xref giữ mã của file xref).
            Drop(_selected, string.Empty, $"Đã bỏ {_selected.Code}.");
        }

        private void Move()
        {
            if (_selected is null || _moveTarget is null)
            {
                return;
            }

            DoorTypeRowViewModel target = _moveTarget;
            target.Incoming += Doors(_selected);
            Drop(_selected, target.Id, $"Bỏ {_selected.Code} — {Doors(_selected)} cửa chuyển sang {target.Code}.");
        }

        private void DeleteDoors()
        {
            if (_selected != null)
            {
                Drop(_selected, string.Empty, $"Bỏ {_selected.Code} — xóa {Doors(_selected)} cửa khi Lưu.");
            }
        }

        private void Clean()
        {
            List<DoorTypeRowViewModel> editable = Rows.Where(r => r.IsEditable).ToList();
            List<DoorType> types = editable.Select(r => r.ToType()).ToList();
            var unused = new HashSet<string>(DoorCodeRules.Unused(types, id => editable.First(r => r.Id == id).UsageNow), StringComparer.Ordinal);
            List<DoorTypeRowViewModel> drop = editable.Where(r => unused.Contains(r.Id)).ToList();
            foreach (DoorTypeRowViewModel row in drop)
            {
                _removals[row.Id] = string.Empty;
                Rows.Remove(row);
            }

            ValidateCodes();

            PurgeBlocks = true;
            if (_selected is null || !Rows.Contains(_selected))
            {
                Selected = Rows.FirstOrDefault();
            }

            SetHint(drop.Count == 0
                ? "Không còn mã thừa — Lưu để dọn block cửa thừa."
                : $"Bỏ {drop.Count} mã không dùng ({string.Join(", ", drop.Select(r => r.Code))}) — Lưu để áp.");
            RelayCommand.RaiseCanExecuteChanged();
        }

        private void Drop(DoorTypeRowViewModel row, string target, string hint)
        {
            _removals[row.Id] = target;
            int index = Rows.IndexOf(row);
            Removing = false;
            Rows.Remove(row);
            ValidateCodes();
            Selected = Rows.Count == 0 ? null : Rows[Math.Min(index, Rows.Count - 1)];
            SetHint(hint + " Lưu để áp.");
            RelayCommand.RaiseCanExecuteChanged();
        }

        private void SetHint(string hint)
        {
            _hint = hint;
            Error = string.Empty;
            OnPropertyChanged(nameof(Footer));
        }
    }
}
