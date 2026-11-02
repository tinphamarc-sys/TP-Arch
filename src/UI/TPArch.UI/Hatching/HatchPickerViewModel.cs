using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Hatching;
using TPArch.UI.Mvvm;

namespace TPArch.UI.Hatching
{
    /// <summary>Một ô trong bảng chọn hatch. Ảnh hiện khi luồng nền vẽ xong (<see cref="HatchPreviewCache.WarmUpAsync"/>).</summary>
    public sealed class HatchPickerItem : ObservableObject
    {
        public HatchPickerItem(string name, string label, string tooltip)
        {
            Name = name;
            Label = label;
            Tooltip = tooltip;
        }

        /// <summary>Tên mẫu ghi vào cài đặt; rỗng = không hatch.</summary>
        public string Name { get; }

        public string Label { get; }

        public string Tooltip { get; }

        /// <summary>Null khi chưa vẽ xong (hoặc ô "(Không)") — không bao giờ tự vẽ trên luồng giao diện.</summary>
        public ImageSource? Preview =>
            Name.Length > 0 && HatchPreviewCache.IsReady(Name) ? HatchPreviewCache.Get(Name) : null;

        public bool IsNone => Name.Length == 0;

        public void RefreshPreview() => OnPropertyChanged(nameof(Preview));
    }

    /// <summary>Kết quả "Thêm thư viện": danh sách mẫu mới (đã đọc lại), số mẫu thêm, lỗi gặp (rỗng nếu không có).</summary>
    public sealed class HatchImportResult
    {
        public HatchImportResult(IReadOnlyList<HatchPattern> patterns, int added, string message)
        {
            Patterns = patterns;
            Added = added;
            Message = message ?? string.Empty;
        }

        public IReadOnlyList<HatchPattern> Patterns { get; }

        public int Added { get; }

        public string Message { get; }
    }

    /// <summary>
    /// Bảng "Chọn mẫu hatch": lưới ảnh xem trước + ô tìm theo tên. Mẫu = của AutoCAD + mẫu người dùng đã cài trên máy; nút Thêm thư viện (02/11) nạp file .pat
    /// của người dùng (module truyền <c>importer</c> — mở hộp chọn file, tách mẫu, đọc lại danh sách).
    /// </summary>
    public sealed class HatchPickerViewModel : ObservableObject
    {
        private readonly List<HatchPickerItem> _all = new List<HatchPickerItem>();
        private readonly Func<HatchImportResult?>? _importer;
        private string _filter = string.Empty;
        private string _status = string.Empty;
        private HatchPickerItem? _selected;

        public HatchPickerViewModel(IEnumerable<HatchPattern> patterns, string? current, Func<HatchImportResult?>? importer = null)
        {
            if (patterns is null)
            {
                throw new ArgumentNullException(nameof(patterns));
            }

            _importer = importer;
            ImportCommand = new RelayCommand(Import, () => _importer != null);
            Load(patterns);
            Selected = _all.FirstOrDefault(i => string.Equals(i.Name, current ?? string.Empty, StringComparison.OrdinalIgnoreCase));
            ShowPreviewsWhenReady();
        }

        public ICommand ImportCommand { get; }

        public bool CanImport => _importer != null;

        /// <summary>Chân bảng: số mẫu / kết quả thêm thư viện.</summary>
        public string Status
        {
            get => _status;
            private set => SetProperty(ref _status, value);
        }

        private void Load(IEnumerable<HatchPattern> patterns)
        {
            _all.Clear();
            _all.Add(new HatchPickerItem(string.Empty, "(Không)", "Không hatch"));
            _all.AddRange(patterns
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Select(p => new HatchPickerItem(p.Name, p.Name, string.IsNullOrEmpty(p.Description) ? p.Name : $"{p.Name} — {p.Description}")));
            Status = $"{_all.Count - 1} mẫu";
            ApplyFilter();
        }

        private void Import()
        {
            HatchImportResult? result = _importer?.Invoke();
            if (result is null)
            {
                return;
            }

            string keep = Selected?.Name ?? string.Empty;
            Load(result.Patterns);
            Selected = _all.FirstOrDefault(i => string.Equals(i.Name, keep, StringComparison.OrdinalIgnoreCase));
            Status = result.Added > 0 ? $"Đã thêm {result.Added} mẫu" : "Không thêm được mẫu nào";
            if (result.Message.Length > 0)
            {
                Status += " · " + result.Message;
            }

            ShowPreviewsWhenReady();
        }

        /// <summary>Bảng mở ngay; ảnh vẽ ở luồng nền rồi hiện dần (thường đã vẽ sẵn khi tab Cài đặt mở).</summary>
        private async void ShowPreviewsWhenReady()
        {
            try
            {
                await HatchPreviewCache.WarmUpAsync();
            }
            catch (Exception)
            {
                // Lỗi vẽ ảnh không được làm hỏng bảng chọn.
            }

            foreach (HatchPickerItem item in _all)
            {
                item.RefreshPreview();
            }
        }

        public ObservableCollection<HatchPickerItem> Items { get; } = new ObservableCollection<HatchPickerItem>();

        public HatchPickerItem? Selected
        {
            get => _selected;
            set => SetProperty(ref _selected, value);
        }

        /// <summary>Gõ để lọc theo tên mẫu (vd. "AR-", "ANSI").</summary>
        public string Filter
        {
            get => _filter;
            set
            {
                if (SetProperty(ref _filter, value ?? string.Empty))
                {
                    ApplyFilter();
                }
            }
        }

        private void ApplyFilter()
        {
            string text = _filter.Trim();
            Items.Clear();
            foreach (HatchPickerItem item in _all)
            {
                if (text.Length == 0 || item.Name.Length == 0 || item.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Items.Add(item);
                }
            }
        }
    }
}
