using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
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

    /// <summary>Bảng "Chọn mẫu hatch": lưới ảnh xem trước + ô tìm theo tên.</summary>
    public sealed class HatchPickerViewModel : ObservableObject
    {
        private readonly List<HatchPickerItem> _all;
        private string _filter = string.Empty;
        private HatchPickerItem? _selected;

        public HatchPickerViewModel(IEnumerable<HatchPattern> patterns, string? current)
        {
            if (patterns is null)
            {
                throw new ArgumentNullException(nameof(patterns));
            }

            _all = new List<HatchPickerItem> { new HatchPickerItem(string.Empty, "(Không)", "Không hatch") };
            _all.AddRange(patterns
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Select(p => new HatchPickerItem(p.Name, p.Name, string.IsNullOrEmpty(p.Description) ? p.Name : $"{p.Name} — {p.Description}")));

            ApplyFilter();
            Selected = _all.FirstOrDefault(i => string.Equals(i.Name, current ?? string.Empty, StringComparison.OrdinalIgnoreCase));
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
