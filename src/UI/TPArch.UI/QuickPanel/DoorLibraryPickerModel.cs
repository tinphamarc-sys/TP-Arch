using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Ô chọn nhanh thư viện cửa cạnh mini panel (spec walls/door-folder-library.md câu 4, 9): nhóm ▾ + lưới hình demo của MỘT phần (mặt bằng / mặt đứng / mặt cắt / Bộ cửa),
    /// bấm hình = chọn luôn; nút mở Thư viện đầy đủ. Chế độ Lưu: tên + nhóm cho Bộ cửa mới. Nhóm đang xem nhớ trên máy theo phần.
    /// </summary>
    public sealed class DoorLibraryPickerModel : ObservableObject
    {
        public const string AllGroups = "Tất cả";

        private readonly List<DoorLibraryEntry> _all;
        private string _group;
        private string _saveName = string.Empty;
        private string _saveGroup = string.Empty;

        public DoorLibraryPickerModel(string section, IEnumerable<DoorLibraryEntry> items, IEnumerable<string> groups)
        {
            Section = section ?? DoorLibrarySection.Set;
            _all = (items ?? Enumerable.Empty<DoorLibraryEntry>()).ToList();
            Groups.Add(AllGroups);
            foreach (string group in groups ?? Enumerable.Empty<string>())
            {
                Groups.Add(group);
            }

            string remembered = ToolState.GetString(GroupKey, AllGroups);
            _group = Groups.Contains(remembered) ? remembered : AllGroups;
            ChooseCommand = new RelayCommand((object? arg) =>
            {
                if (arg is DoorLibraryEntry entry)
                {
                    Chosen?.Invoke(entry);
                }
            });
            OpenLibraryCommand = new RelayCommand(() => OpenLibrary?.Invoke());
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
            SaveCommand = new RelayCommand(() => Saved?.Invoke(SaveName.Trim(), SaveGroup), () => SaveName.Trim().Length > 0);
            Filter();
        }

        /// <summary>Bấm một hình.</summary>
        public Action<DoorLibraryEntry>? Chosen { get; set; }

        /// <summary>Nút Thư viện (mở cửa sổ đầy đủ).</summary>
        public Action? OpenLibrary { get; set; }

        /// <summary>Chế độ Lưu: bấm Lưu (tên, nhóm).</summary>
        public Action<string, string>? Saved { get; set; }

        public event EventHandler? CloseRequested;

        public string Section { get; }

        public string Title => IsSave ? "Lưu bộ cửa" : DoorLibrarySection.Label(Section);

        /// <summary>Dòng nhắc dưới lưới: mẫu rời → chọn trên bản vẽ cũng được (dòng lệnh chạy cùng lúc).</summary>
        public string Hint => HintText ?? (IsSave ? "Bộ cửa lưu cả 3 mặt của cửa này" : DoorLibrarySection.IsView(Section) ? "Hoặc bấm / quét nét mẫu trên bản vẽ" : "Áp 3 mặt cho mã cửa này");

        /// <summary>Dòng nhắc riêng (vd. bảng Mã cửa: không có dòng lệnh chọn nét).</summary>
        public string? HintText { get; set; }

        public ObservableCollection<string> Groups { get; } = new ObservableCollection<string>();

        public ObservableCollection<DoorLibraryEntry> Items { get; } = new ObservableCollection<DoorLibraryEntry>();

        public string SelectedGroup
        {
            get => _group;
            set
            {
                if (SetProperty(ref _group, value ?? AllGroups))
                {
                    ToolState.SetString(GroupKey, _group);
                    Filter();
                }
            }
        }

        public bool HasItems => Items.Count > 0;

        public bool IsEmpty => !IsSave && Items.Count == 0;

        public string EmptyText => _all.Count == 0
            ? $"Chưa có mẫu {DoorLibrarySection.Label(Section).ToLowerInvariant()}"
            : "Nhóm này chưa có mẫu";

        // ------------------------------------------------------------------ chế độ Lưu

        public bool IsSave { get; private set; }

        public bool IsBrowse => !IsSave;

        public IEnumerable<string> SaveGroups => Groups.Where(g => g != AllGroups);

        public string SaveName
        {
            get => _saveName;
            set
            {
                if (SetProperty(ref _saveName, value ?? string.Empty))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public string SaveGroup
        {
            get => _saveGroup;
            set => SetProperty(ref _saveGroup, value ?? string.Empty);
        }

        public ICommand ChooseCommand { get; }

        public ICommand OpenLibraryCommand { get; }

        public ICommand CloseCommand { get; }

        public ICommand SaveCommand { get; }

        /// <summary>Chuyển sang chế độ Lưu (tên gợi ý + nhóm gợi ý; nhóm chưa có trong danh sách → nhóm đầu).</summary>
        public DoorLibraryPickerModel ForSave(string name, string group)
        {
            IsSave = true;
            _saveName = name ?? string.Empty;
            _saveGroup = SaveGroups.FirstOrDefault(g => string.Equals(g, group, StringComparison.OrdinalIgnoreCase)) ?? SaveGroups.FirstOrDefault() ?? group ?? string.Empty;
            OnPropertyChanged(string.Empty);
            return this;
        }

        private string GroupKey => "walls.doorLibrary.pickGroup." + Section;

        private void Filter()
        {
            Items.Clear();
            foreach (DoorLibraryEntry entry in _all.Where(e => _group == AllGroups || string.Equals(e.Group, _group, StringComparison.OrdinalIgnoreCase)))
            {
                Items.Add(entry);
            }

            OnPropertyChanged(nameof(HasItems));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(EmptyText));
        }
    }
}
