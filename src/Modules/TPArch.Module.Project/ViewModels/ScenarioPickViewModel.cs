using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một kịch bản trên mini panel Mặt bằng (V6-6): tick = tạo bản chép theo kịch bản này.</summary>
    public sealed class ScenarioPickItem : ObservableObject
    {
        private bool _isChecked;

        public ScenarioPickItem(string id, string name, bool isChecked)
        {
            Id = id;
            Name = name;
            _isChecked = isChecked;
        }

        public string Id { get; }

        public string Name { get; }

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
    /// Mini panel Mặt bằng (V6-6, spec free-drawing "Thiết kế V6"): tick kịch bản trong lúc hỏi điểm đặt; ⚙ = bảng Kịch bản. Tick nhớ trên máy (host ghi — AGENTS mục 22).
    /// </summary>
    public sealed class ScenarioPickViewModel : ObservableObject
    {
        private string _summary = string.Empty;

        public ScenarioPickViewModel()
        {
            TemplatesCommand = new RelayCommand(() => TemplatesRequested?.Invoke(this, EventArgs.Empty));
        }

        public ObservableCollection<ScenarioPickItem> Items { get; } = new ObservableCollection<ScenarioPickItem>();

        /// <summary>Dòng tóm tắt mờ: "3 kịch bản × 2 mặt bằng = 6 bản vẽ".</summary>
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

        public void Load(IEnumerable<(string Id, string Name)> templates, ICollection<string> ticked)
        {
            foreach (ScenarioPickItem old in Items)
            {
                old.Toggled -= OnToggled;
            }

            Items.Clear();
            foreach ((string id, string name) in templates)
            {
                var item = new ScenarioPickItem(id, name, ticked.Contains(id));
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
            Summary = Items.Count == 0 ? string.Empty : count == 0 ? "Chưa chọn kịch bản" : $"{count} kịch bản × {PlanCount} mặt bằng = {count * PlanCount} bản vẽ";
        }
    }
}
