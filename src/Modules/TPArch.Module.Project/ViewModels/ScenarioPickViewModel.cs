using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một nội dung trên mini panel Mặt bằng (V6-6; 24/12 thẻ hình): sáng = tạo bản chép theo nội dung này.</summary>
    public sealed class ScenarioPickItem : ObservableObject
    {
        private bool _isChecked;

        public ScenarioPickItem(string id, string name, string label, string picture, bool isChecked)
        {
            Id = id;
            Name = name;
            Label = label;
            Picture = picture;
            _isChecked = isChecked;
            ToggleCommand = new RelayCommand(() => IsChecked = !IsChecked);
        }

        public string Id { get; }

        public string Name { get; }

        /// <summary>Tên ngắn dưới hình.</summary>
        public string Label { get; }

        /// <summary>Mã hình (Core ToolPictures).</summary>
        public string Picture { get; }

        public ICommand ToggleCommand { get; }

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (SetProperty(ref _isChecked, value))
                {
                    Toggled?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        internal event EventHandler? Toggled;
    }

    /// <summary>
    /// Mini panel Mặt bằng (V6-6, spec free-drawing "Thiết kế V6"): bấm thẻ nội dung trong lúc hỏi điểm đặt; ⚙ = bảng Kịch bản. Thẻ đang bật nhớ trên máy (host ghi — AGENTS mục 22).
    /// </summary>
    public sealed class ScenarioPickViewModel : ObservableObject
    {
        private string _summary = string.Empty;

        public ScenarioPickViewModel()
        {
            TemplatesCommand = new RelayCommand(() => TemplatesRequested?.Invoke(this, EventArgs.Empty));
        }

        public ObservableCollection<ScenarioPickItem> Items { get; } = new ObservableCollection<ScenarioPickItem>();

        /// <summary>Dòng tóm tắt mờ: "3 × 2 mặt bằng = 6 bản vẽ".</summary>
        public string Summary
        {
            get => _summary;
            private set => SetProperty(ref _summary, value);
        }

        public ICommand TemplatesCommand { get; }

        /// <summary>Số mặt bằng đã chọn (cho dòng tóm tắt).</summary>
        public int PlanCount { get; set; }

        public event EventHandler? Changed;

        public event EventHandler? TemplatesRequested;

        public IReadOnlyList<string> CheckedIds => Items.Where(i => i.IsChecked).Select(i => i.Id).ToList();

        /// <summary>Bản vẽ chưa có kịch bản nào (trạng thái trống).</summary>
        public bool IsEmpty => Items.Count == 0;

        public void Load(IEnumerable<ViewTemplate> templates, ICollection<string> ticked)
        {
            foreach (ScenarioPickItem old in Items)
            {
                old.Toggled -= OnToggled;
            }

            Items.Clear();
            foreach (ViewTemplate template in templates)
            {
                var item = new ScenarioPickItem(template.Id, template.Name, ScenarioRules.ShortName(template.Name), ScenarioRules.Picture(template), ticked.Contains(template.Id));
                item.Toggled += OnToggled;
                Items.Add(item);
            }

            UpdateSummary();
            OnPropertyChanged(nameof(IsEmpty));
        }

        private void OnToggled(object? sender, EventArgs e)
        {
            UpdateSummary();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateSummary()
        {
            int count = Items.Count(i => i.IsChecked);
            Summary = Items.Count == 0 ? string.Empty : count == 0 ? "Bấm nội dung cần vẽ" : $"{count} × {PlanCount} mặt bằng = {count * PlanCount} bản vẽ";
        }
    }
}
