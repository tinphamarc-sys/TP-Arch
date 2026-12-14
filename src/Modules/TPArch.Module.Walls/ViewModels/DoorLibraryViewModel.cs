using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Cửa sổ thư viện mở từ đâu: tab (đủ nút), bảng cửa (không có nút bấm trong bản vẽ), lệnh Thay cửa (nút "Dùng bộ cửa").</summary>
    public enum DoorLibraryMode
    {
        Manage,
        Embedded,
        Select,
    }

    /// <summary>Việc người dùng yêu cầu khi đóng cửa sổ (lệnh làm tiếp trong bản vẽ rồi mở lại cửa sổ).</summary>
    public enum DoorLibraryAction
    {
        None,

        /// <summary>Bấm một cửa trong bản vẽ → Bộ cửa mới (cả 3 mặt + thông số).</summary>
        PickFromDrawing,
        CreateFromBlock,

        /// <summary>Gắn block động có sẵn trong bản vẽ (của bạn / công ty) vào Bộ cửa — ADR-0011 I8a.</summary>
        AttachDynamic,
        SyncDrawing,
        Use,

        /// <summary>Bấm / quét nét trên bản vẽ → mẫu rời mới của phần đang xem (<see cref="DoorLibraryViewModel.RequestedSection"/>, nhóm <see cref="DoorLibraryViewModel.RequestedGroup"/>).</summary>
        AddPart,

        /// <summary>Bấm / quét nét trên bản vẽ → một mặt (<see cref="DoorLibraryViewModel.RequestedView"/>) của Bộ cửa đang chọn.</summary>
        ScanSetView,
    }

    /// <summary>
    /// Cửa sổ "Thư viện cửa" TP_Doors (spec walls/door-folder-library.md): 4 phần (Mặt bằng · Mặt đứng · Mặt cắt · Bộ cửa) → nhóm → danh sách mẫu (hình demo) → chi tiết
    /// (thông số, hình lớn, ghép Bộ cửa từ mẫu rời / quét). Mỗi mẫu một file .dwg trong thư mục người dùng chọn (đổi bằng icon thư mục — vd. Google Drive).
    /// </summary>
    public sealed class DoorLibraryViewModel : ObservableObject
    {
        private const string SectionKey = "walls.doorLibrary.section";

        private readonly ProjectSettings _settings;
        private readonly DoorLibraryStore _store;
        private DoorLibraryScan _scan = null!;
        private string _section;
        private DoorLibraryGroupRow? _group;
        private DoorLibraryRow? _selected;
        private string _filter = string.Empty;
        private string _groupName = string.Empty;
        private string _message = string.Empty;
        private string _error = string.Empty;
        private bool _reloading;

        internal DoorLibraryViewModel(ProjectSettings settings, DoorLibraryStore store, DoorLibraryMode mode, string? selectId, string? section = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Mode = mode;
            _section = mode == DoorLibraryMode.Select ? DoorLibrarySection.Set
                : DoorLibrarySection.All.Contains(section ?? string.Empty) ? section! : ToolState.GetString(SectionKey, DoorLibrarySection.Set);
            if (!DoorLibrarySection.All.Contains(_section))
            {
                _section = DoorLibrarySection.Set;
            }

            foreach (DoorTypeDefinition door in settings.DoorTypes)
            {
                string label = string.IsNullOrWhiteSpace(door.Code) ? door.Name : $"{door.Name} ({door.Code})";
                DoorTypes.Add(new OptionItem(door.Id, label));
            }

            SymbolOptions.Add(new OptionItem(string.Empty, "Theo loại cửa"));
            foreach (string symbol in DoorSymbol.All)
            {
                SymbolOptions.Add(new OptionItem(symbol, DoorSymbol.Label(symbol)));
            }

            AddCommand = new RelayCommand(Add, () => Mode != DoorLibraryMode.Select);
            PickDoorCommand = new RelayCommand(() => Request(DoorLibraryAction.PickFromDrawing, null), () => DrawingActionsVisible && IsSet);
            DuplicateCommand = new RelayCommand(Duplicate, () => Selected != null && Mode != DoorLibraryMode.Select);
            DeleteCommand = new RelayCommand(Delete, () => Selected != null && Mode != DoorLibraryMode.Select);
            SaveCommand = new RelayCommand(() => TrySave());
            AddGroupCommand = new RelayCommand(AddGroup, () => Mode != DoorLibraryMode.Select);
            RenameGroupCommand = new RelayCommand(RenameGroup, () => CanEditGroup);
            DeleteGroupCommand = new RelayCommand(DeleteGroup, () => CanEditGroup);
            OpenFolderCommand = new RelayCommand(OpenFolder);
            ScanViewCommand = new RelayCommand((object? view) => Request(DoorLibraryAction.ScanSetView, Selected?.Id, view as string), _ => DrawingActionsVisible && Selected?.IsSet == true);
            ClearViewCommand = new RelayCommand((object? view) => Selected?.SetSample(view as string ?? string.Empty, null), _ => Selected?.IsSet == true);
            RemoveBlockCommand = new RelayCommand(() => Selected?.RemoveBlock(), () => Selected?.HasBlock == true);
            AttachBlockCommand = new RelayCommand(() => Request(DoorLibraryAction.CreateFromBlock, Selected?.Id), () => DrawingActionsVisible && Selected?.IsSet == true);
            AttachDynamicCommand = new RelayCommand(() => Request(DoorLibraryAction.AttachDynamic, Selected?.Id), () => DrawingActionsVisible && Selected?.IsSet == true);
            SyncDrawingCommand = new RelayCommand(() => Request(DoorLibraryAction.SyncDrawing, Selected?.Id), () => DrawingActionsVisible && Selected?.IsSet == true);
            UseCommand = new RelayCommand(() => Request(DoorLibraryAction.Use, Selected?.Id), () => Selected?.IsSet == true && Selected.IsReady);

            Reload(selectId);
        }

        /// <summary>Cửa sổ đóng lại khi có yêu cầu (View lắng nghe).</summary>
        public event EventHandler? CloseRequested;

        public DoorLibraryMode Mode { get; }

        public string Title => Mode == DoorLibraryMode.Select ? "Chọn bộ cửa" : "Thư viện cửa";

        /// <summary>Nút cần bấm trong bản vẽ chỉ có khi mở từ tab.</summary>
        public bool DrawingActionsVisible => Mode == DoorLibraryMode.Manage;

        public bool UseVisible => Mode == DoorLibraryMode.Select;

        public bool SaveVisible => Mode != DoorLibraryMode.Select;

        public List<string> Warnings { get; } = new List<string>();

        public ObservableCollection<OptionItem> DoorTypes { get; } = new ObservableCollection<OptionItem>();

        public ObservableCollection<OptionItem> SymbolOptions { get; } = new ObservableCollection<OptionItem>();

        // ------------------------------------------------------------------ thư mục

        public string RootPath => _store.Root;

        public ICommand OpenFolderCommand { get; }

        /// <summary>Đổi thư mục thư viện (View hỏi thư mục rồi gọi).</summary>
        public void ChangeRoot(string folder)
        {
            if (!TrySave())
            {
                return;
            }

            try
            {
                _store.SetRoot(folder);
                Reload(null);
                OnPropertyChanged(nameof(RootPath));
                Message = "Thư viện: " + _store.Root;
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                Error = "Không dùng được thư mục này: " + ex.Message;
            }
        }

        // ------------------------------------------------------------------ 4 phần

        public string Section => _section;

        public bool IsPlan
        {
            get => _section == DoorLibrarySection.Plan;
            set => SetSection(value, DoorLibrarySection.Plan);
        }

        public bool IsElevation
        {
            get => _section == DoorLibrarySection.Elevation;
            set => SetSection(value, DoorLibrarySection.Elevation);
        }

        public bool IsCut
        {
            get => _section == DoorLibrarySection.Section;
            set => SetSection(value, DoorLibrarySection.Section);
        }

        public bool IsSet
        {
            get => _section == DoorLibrarySection.Set;
            set => SetSection(value, DoorLibrarySection.Set);
        }

        public bool IsPart => !IsSet;

        /// <summary>Chọn phần chỉ khi mở từ tab / bảng cửa (lệnh Thay cửa chỉ chọn Bộ cửa).</summary>
        public bool SectionsVisible => Mode != DoorLibraryMode.Select;

        public string PlanLabel => Label(DoorLibrarySection.Plan);

        public string ElevationLabel => Label(DoorLibrarySection.Elevation);

        public string CutLabel => Label(DoorLibrarySection.Section);

        public string SetLabel => Label(DoorLibrarySection.Set);

        public string AddTip => IsSet ? "Bộ cửa mới" : "Thêm mẫu (quét nét)";

        // ------------------------------------------------------------------ nhóm

        public ObservableCollection<DoorLibraryGroupRow> Groups { get; } = new ObservableCollection<DoorLibraryGroupRow>();

        public DoorLibraryGroupRow? SelectedGroup
        {
            get => _group;
            set
            {
                if (SetProperty(ref _group, value))
                {
                    GroupName = value is null || value.IsAll ? string.Empty : value.Name;
                    OnPropertyChanged(nameof(CanEditGroup));
                    RelayCommand.RaiseCanExecuteChanged();
                    if (!_reloading)
                    {
                        FillItems(Selected?.Path);
                    }
                }
            }
        }

        public bool CanEditGroup => _group != null && !_group.IsAll && Mode != DoorLibraryMode.Select;

        /// <summary>Ô tên nhóm đang chọn — Enter / Đổi tên = đổi tên thư mục nhóm.</summary>
        public string GroupName
        {
            get => _groupName;
            set => SetProperty(ref _groupName, value ?? string.Empty);
        }

        public ICommand AddGroupCommand { get; }

        public ICommand RenameGroupCommand { get; }

        public ICommand DeleteGroupCommand { get; }

        /// <summary>Số mẫu của nhóm đang chọn (View hỏi lại trước khi xóa nhóm có mẫu).</summary>
        public int SelectedGroupCount => _group?.Count ?? 0;

        /// <summary>Tên các nhóm của phần đang xem (ô Nhóm của mẫu đang chọn).</summary>
        public List<string> GroupNames => Groups.Where(g => !g.IsAll).Select(g => g.Name).ToList();

        // ------------------------------------------------------------------ danh sách

        public ObservableCollection<DoorLibraryRow> Items { get; } = new ObservableCollection<DoorLibraryRow>();

        public string Filter
        {
            get => _filter;
            set
            {
                if (SetProperty(ref _filter, value ?? string.Empty))
                {
                    FillItems(Selected?.Path);
                }
            }
        }

        public DoorLibraryRow? Selected
        {
            get => _selected;
            set
            {
                if (ReferenceEquals(_selected, value))
                {
                    return;
                }

                if (!_reloading && _selected?.IsDirty == true && !SaveRow(_selected))
                {
                    OnPropertyChanged(nameof(Selected)); // lưu lỗi: giữ mẫu đang sửa
                    return;
                }

                _selected = value;
                OnPropertyChanged(nameof(Selected));
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(HasNoSelection));
                FillParts();
                RelayCommand.RaiseCanExecuteChanged();
            }
        }

        public bool HasSelection => _selected != null;

        public bool HasNoSelection => _selected is null && Items.Count > 0;

        public bool IsEmpty => Items.Count == 0;

        public string EmptyText => _filter.Length > 0 ? "Không có mẫu khớp"
            : IsSet ? "Chưa có bộ cửa"
            : $"Chưa có mẫu {DoorLibrarySection.Label(_section).ToLowerInvariant()}";

        public string? SelectedId => _selected?.Id;

        public ICommand AddCommand { get; }

        public ICommand PickDoorCommand { get; }

        public ICommand DuplicateCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand SaveCommand { get; }

        public ICommand UseCommand { get; }

        // ------------------------------------------------------------------ Bộ cửa: ghép 3 mặt

        /// <summary>Mẫu rời có sẵn cho từng ô của Bộ cửa (câu 8: "chọn từ 3 phần rời").</summary>
        public ObservableCollection<DoorLibraryEntry> PlanParts { get; } = new ObservableCollection<DoorLibraryEntry>();

        public ObservableCollection<DoorLibraryEntry> ElevationParts { get; } = new ObservableCollection<DoorLibraryEntry>();

        public ObservableCollection<DoorLibraryEntry> CutParts { get; } = new ObservableCollection<DoorLibraryEntry>();

        public DoorLibraryEntry? PlanPart
        {
            get => null;
            set => UsePart(DoorViewKind.Plan, value);
        }

        public DoorLibraryEntry? ElevationPart
        {
            get => null;
            set => UsePart(DoorViewKind.Elevation, value);
        }

        public DoorLibraryEntry? CutPart
        {
            get => null;
            set => UsePart(DoorViewKind.Section, value);
        }

        public ICommand ScanViewCommand { get; }

        public ICommand ClearViewCommand { get; }

        public ICommand RemoveBlockCommand { get; }

        public ICommand AttachBlockCommand { get; }

        /// <summary>Đóng cửa sổ → bấm một block động đã chèn trong bản vẽ → gắn vào Bộ cửa đang chọn (tự dò tham số rộng / lật / góc).</summary>
        public ICommand AttachDynamicCommand { get; }

        public ICommand SyncDrawingCommand { get; }

        // ------------------------------------------------------------------ chân bảng

        public bool IsDirty => _selected?.IsDirty == true;

        public string Message
        {
            get => _message;
            private set
            {
                if (SetProperty(ref _message, value))
                {
                    OnPropertyChanged(nameof(Footer));
                }
            }
        }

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

        public bool HasError => _error.Length > 0;

        public string Footer => _error.Length > 0 ? _error : _message.Length > 0 ? _message : "Mỗi mẫu là một file .dwg trong thư mục thư viện";

        public DoorLibraryAction RequestedAction { get; private set; } = DoorLibraryAction.None;

        public string? RequestedModelId { get; private set; }

        public string RequestedSection { get; private set; } = DoorLibrarySection.Set;

        public string RequestedGroup { get; private set; } = string.Empty;

        public string RequestedView { get; private set; } = string.Empty;

        /// <summary>Đường dẫn mẫu đang chọn (mở lại cửa sổ chọn đúng mẫu).</summary>
        public string? SelectedPath => _selected?.Path;

        /// <summary>Lưu mẫu đang sửa. False nếu dữ liệu sai / không ghi được — lý do ở <see cref="Error"/>.</summary>
        public bool TrySave()
        {
            if (_selected is null || !_selected.IsDirty)
            {
                Error = string.Empty;
                return true;
            }

            return SaveRow(_selected);
        }

        /// <summary>Đọc lại thư mục (sau khi lệnh thêm / quét xong); chọn mẫu theo id hoặc đường dẫn.</summary>
        public void Reload(string? select)
        {
            _reloading = true;
            try
            {
                _scan = _store.Scan(Warnings, force: true);
                string? keepGroup = _group?.IsAll == false ? _group.Name : null;
                Groups.Clear();
                List<DoorLibraryItem> section = _scan.Items.Where(i => i.Section == _section).ToList();
                Groups.Add(new DoorLibraryGroupRow(DoorLibraryPickerAll, section.Count, isAll: true));
                foreach (string group in _scan.Groups.TryGetValue(_section, out List<string>? list) ? list : new List<string>())
                {
                    Groups.Add(new DoorLibraryGroupRow(group, section.Count(i => string.Equals(i.Group, group, StringComparison.OrdinalIgnoreCase)), isAll: false));
                }

                DoorLibraryItem? target = select is null ? null
                    : section.FirstOrDefault(i => string.Equals(i.Path, select, StringComparison.OrdinalIgnoreCase) || i.Entry?.Id == select);
                string? groupName = target != null ? target.Group : keepGroup;
                _group = Groups.FirstOrDefault(g => !g.IsAll && string.Equals(g.Name, groupName, StringComparison.OrdinalIgnoreCase)) ?? Groups[0];
                if (target != null && !Groups.Contains(_group!))
                {
                    _group = Groups[0];
                }

                GroupName = _group!.IsAll ? string.Empty : _group.Name;
                OnPropertyChanged(nameof(SelectedGroup));
                OnPropertyChanged(nameof(CanEditGroup));
                OnPropertyChanged(nameof(GroupNames));
                _selected = null;
                FillItems(target?.Path);
            }
            finally
            {
                _reloading = false;
            }

            RaiseSectionLabels();
            RelayCommand.RaiseCanExecuteChanged();
        }

        // ------------------------------------------------------------------ nội bộ

        private const string DoorLibraryPickerAll = TPArch.UI.QuickPanel.DoorLibraryPickerModel.AllGroups;

        private string Label(string section)
        {
            int count = _scan?.Items.Count(i => i.Section == section) ?? 0;
            return count > 0 ? $"{DoorLibrarySection.Label(section)} ({count})" : DoorLibrarySection.Label(section);
        }

        private void RaiseSectionLabels()
        {
            OnPropertyChanged(nameof(PlanLabel));
            OnPropertyChanged(nameof(ElevationLabel));
            OnPropertyChanged(nameof(CutLabel));
            OnPropertyChanged(nameof(SetLabel));
        }

        private void SetSection(bool on, string section)
        {
            if (!on || _section == section || !TrySave())
            {
                return;
            }

            _section = section;
            ToolState.SetString(SectionKey, section);
            _group = null;
            Reload(null);
            OnPropertyChanged(nameof(IsPlan));
            OnPropertyChanged(nameof(IsElevation));
            OnPropertyChanged(nameof(IsCut));
            OnPropertyChanged(nameof(IsSet));
            OnPropertyChanged(nameof(IsPart));
            OnPropertyChanged(nameof(AddTip));
            OnPropertyChanged(nameof(EmptyText));
        }

        private void FillItems(string? selectPath)
        {
            bool was = _reloading;
            _reloading = true;
            try
            {
                Items.Clear();
                IEnumerable<DoorLibraryItem> items = _scan.Items.Where(i => i.Section == _section);
                if (_group != null && !_group.IsAll)
                {
                    items = items.Where(i => string.Equals(i.Group, _group.Name, StringComparison.OrdinalIgnoreCase));
                }

                if (_filter.Trim().Length > 0)
                {
                    string f = _filter.Trim();
                    items = items.Where(i => i.Name.IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0
                        || (i.Entry?.Note ?? string.Empty).IndexOf(f, StringComparison.CurrentCultureIgnoreCase) >= 0);
                }

                foreach (DoorLibraryItem item in items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    Items.Add(NewRow(item));
                }

                _selected = Items.FirstOrDefault(r => string.Equals(r.Path, selectPath, StringComparison.OrdinalIgnoreCase)) ?? Items.FirstOrDefault();
                OnPropertyChanged(nameof(Selected));
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(HasNoSelection));
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(EmptyText));
                FillParts();
            }
            finally
            {
                _reloading = was;
            }

            RelayCommand.RaiseCanExecuteChanged();
        }

        private void FillParts()
        {
            PlanParts.Clear();
            ElevationParts.Clear();
            CutParts.Clear();
            if (_selected?.IsSet != true)
            {
                return;
            }

            foreach (DoorLibraryItem item in _scan.Items.Where(i => DoorLibrarySection.IsView(i.Section) && i.Entry?.Sample != null)
                .OrderBy(i => i.Group, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                DoorLibraryEntry entry = DoorLibraryService.ToEntry(item);
                (item.Section == DoorViewKind.Plan ? PlanParts : item.Section == DoorViewKind.Section ? CutParts : ElevationParts).Add(entry);
            }
        }

        private void UsePart(string view, DoorLibraryEntry? part)
        {
            if (part is null || _selected?.IsSet != true)
            {
                return;
            }

            DoorLibraryItem? item = _scan.Items.FirstOrDefault(i => string.Equals(i.Path, part.Path, StringComparison.OrdinalIgnoreCase));
            if (item?.Entry?.Sample is DoorSample sample)
            {
                _selected.SetSample(view, sample, view == DoorViewKind.Plan ? item.Entry.Placement : null); // chép vào bộ (câu 2: sửa mẫu rời sau không đổi bộ)
                Message = $"Đã ghép mẫu {DoorLibrarySection.Label(view).ToLowerInvariant()} \"{part.Name}\" — bấm Lưu để ghi.";
                OnPropertyChanged(view == DoorViewKind.Plan ? nameof(PlanPart) : view == DoorViewKind.Section ? nameof(CutPart) : nameof(ElevationPart)); // ô chọn về trống, chọn lại được
            }
        }

        private DoorLibraryRow NewRow(DoorLibraryItem item)
        {
            var row = new DoorLibraryRow(item, id => _settings.FindDoorType(id)?.Symbol ?? DoorSymbol.Guess(id));
            row.Changed += (sender, args) =>
            {
                Message = "Có thay đổi chưa lưu.";
                Error = string.Empty;
            };
            return row;
        }

        private bool SaveRow(DoorLibraryRow row)
        {
            DoorLibraryRecord record = row.ToRecord();
            IReadOnlyList<string> errors = record.Validate();
            if (row.NameError.Length > 0)
            {
                errors = new[] { row.NameError + "." };
            }

            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Take(2));
                return false;
            }

            try
            {
                DoorLibraryItem item = row.Item;
                if (!string.Equals(DoorFolderLibrary.SafeName(row.Name), item.Name, StringComparison.Ordinal))
                {
                    item = _store.Rename(item, row.Name);
                }

                if (!string.Equals(row.Group, item.Group, StringComparison.OrdinalIgnoreCase))
                {
                    item = _store.Move(item, row.Group);
                }

                if (row.RecordChanged)
                {
                    item = _store.Update(item, record);
                }

                Error = string.Empty;
                Message = "Đã lưu " + item.Name;
                string path = item.Path;
                if (!_reloading)
                {
                    Reload(path);
                }

                return true;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Error = "Không ghi được: " + ex.Message;
                return false;
            }
        }

        private void Request(DoorLibraryAction action, string? modelId, string? view = null)
        {
            if (!TrySave())
            {
                return;
            }

            RequestedAction = action;
            RequestedModelId = modelId;
            RequestedSection = _section;
            RequestedGroup = _group is null || _group.IsAll ? string.Empty : _group.Name;
            RequestedView = view ?? string.Empty;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        private void Add()
        {
            if (!IsSet)
            {
                if (DrawingActionsVisible)
                {
                    Request(DoorLibraryAction.AddPart, null);
                }
                else
                {
                    Error = "Thêm mẫu rời: mở Thư viện cửa từ tab Vẽ (cần bấm / quét nét trên bản vẽ).";
                }

                return;
            }

            if (!TrySave())
            {
                return;
            }

            DoorTypeDefinition? first = _settings.DoorTypes.FirstOrDefault();
            OpeningTemplate defaults = OpeningTemplate.DefaultFor(first?.Id ?? string.Empty, first?.Symbol ?? DoorSymbol.Door1);
            defaults.Name = first?.Code ?? string.Empty;
            DoorModel model = DoorModel.FromTemplate(defaults, "Bộ cửa mới");
            string group = _group is null || _group.IsAll ? DoorFolderLibrary.DefaultGroup(model.Symbol) : _group.Name;
            Save(() => _store.Add(DoorLibrarySection.Set, group, model.Name, DoorLibraryRecord.ForSet(model)), "Đã tạo bộ cửa — ghép 3 mặt ở bên phải.");
        }

        private void Duplicate()
        {
            if (Selected is null || !TrySave())
            {
                return;
            }

            DoorLibraryItem item = Selected.Item;
            Save(() => _store.Duplicate(item), "Đã nhân bản.");
        }

        private void Delete()
        {
            if (Selected is null)
            {
                return;
            }

            DoorLibraryItem item = Selected.Item;
            int index = Items.IndexOf(Selected);
            try
            {
                _selected = null; // bỏ thay đổi chưa lưu của mẫu đang xóa
                _store.Delete(item);
                Reload(null);
                if (Items.Count > 0)
                {
                    Selected = Items[Math.Min(index, Items.Count - 1)];
                }

                Message = $"Đã xóa {item.Name}. Cửa đã đặt trong bản vẽ giữ nguyên hình.";
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Error = "Không xóa được: " + ex.Message;
            }
        }

        private void AddGroup()
        {
            if (!TrySave())
            {
                return;
            }

            try
            {
                string name = _store.AddGroup(_section, "Nhóm mới");
                Reload(null);
                SelectedGroup = Groups.FirstOrDefault(g => !g.IsAll && g.Name == name) ?? SelectedGroup;
                Message = "Đã thêm nhóm — gõ tên mới rồi Enter.";
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Error = "Không tạo được nhóm: " + ex.Message;
            }
        }

        private void RenameGroup()
        {
            if (!CanEditGroup || GroupName.Trim().Length == 0 || GroupName.Trim() == _group!.Name || !TrySave())
            {
                return;
            }

            try
            {
                string name = _store.RenameGroup(_section, _group.Name, GroupName.Trim());
                Reload(null);
                SelectedGroup = Groups.FirstOrDefault(g => !g.IsAll && g.Name == name) ?? SelectedGroup;
                Message = "Đã đổi tên nhóm.";
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Error = "Không đổi tên được nhóm (file đang mở?): " + ex.Message;
            }
        }

        private void DeleteGroup()
        {
            if (!CanEditGroup)
            {
                return;
            }

            try
            {
                _selected = null;
                _store.DeleteGroup(_section, _group!.Name);
                _group = null;
                Reload(null);
                Message = "Đã xóa nhóm.";
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Error = "Không xóa được nhóm (file đang mở?): " + ex.Message;
            }
        }

        private void Save(Func<DoorLibraryItem> action, string message)
        {
            try
            {
                DoorLibraryItem item = action();
                Reload(item.Path);
                Error = string.Empty;
                Message = message;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Error = "Không ghi được: " + ex.Message;
            }
        }

        private void OpenFolder()
        {
            try
            {
                System.IO.Directory.CreateDirectory(_store.Root);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + _store.Root + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không mở được thư mục: " + ex.Message;
            }
        }

        private static bool IsFileError(Exception ex) =>
            ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException;
    }

    /// <summary>Một nhóm (thư mục con) trong danh sách bên trái.</summary>
    public sealed class DoorLibraryGroupRow
    {
        public DoorLibraryGroupRow(string name, int count, bool isAll)
        {
            Name = name;
            Count = count;
            IsAll = isAll;
        }

        public string Name { get; }

        public int Count { get; }

        public bool IsAll { get; }

        public string CountText => Count > 0 ? Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
    }
}
