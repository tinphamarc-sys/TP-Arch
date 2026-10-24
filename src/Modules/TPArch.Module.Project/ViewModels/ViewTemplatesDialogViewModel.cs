using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.Core.Sheets;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một hạng mục bật / tắt trong kịch bản.</summary>
    public sealed class CategoryToggleViewModel : ObservableObject
    {
        private bool _isChecked;

        internal CategoryToggleViewModel(string id, string name, bool isChecked)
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
            set => SetProperty(ref _isChecked, value);
        }
    }

    /// <summary>Lựa chọn lớp vẽ thêm.</summary>
    public sealed class OverlayOption
    {
        internal OverlayOption(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        public override string ToString() => Name;
    }

    /// <summary>Một kịch bản đang sửa (giữ Id — bản vẽ đã tạo theo kịch bản vẫn trỏ đúng).</summary>
    public sealed class ViewTemplateRowViewModel : ObservableObject
    {
        private string _name;
        private string _title;
        private string _group;
        private string _overlay;

        internal ViewTemplateRowViewModel(ViewTemplate template, int usage)
        {
            Id = template.Id;
            Usage = usage;
            _name = template.Name;
            _title = template.Title;
            _group = template.Group;
            _overlay = template.Overlay;
            foreach ((string id, string name) in ViewCategories.All)
            {
                Categories.Add(new CategoryToggleViewModel(id, name, template.Includes(id)));
            }
        }

        public string Id { get; }

        public int Usage { get; }

        public string UsageText => Usage == 0 ? "chưa dùng" : Usage.ToString(CultureInfo.InvariantCulture) + " bản vẽ";

        public ObservableCollection<CategoryToggleViewModel> Categories { get; } = new ObservableCollection<CategoryToggleViewModel>();

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        /// <summary>Tên bản vẽ (chữ hoa khi vẽ).</summary>
        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value ?? string.Empty);
        }

        public string Group
        {
            get => _group;
            set => SetProperty(ref _group, value ?? string.Empty);
        }

        public string Overlay
        {
            get => _overlay;
            set => SetProperty(ref _overlay, value ?? string.Empty);
        }

        public ViewTemplate ToTemplate() => new ViewTemplate
        {
            Id = Id,
            Name = _name.Trim(),
            Title = _title.Trim(),
            Group = _group.Trim(),
            Overlay = _overlay,
            Categories = Categories.Where(c => c.IsChecked).Select(c => c.Id).ToList(),
        };
    }

    /// <summary>
    /// Bảng "Kịch bản bản vẽ" (R5a): trái = danh sách kịch bản, phải = tên, tên bản vẽ, nhóm khung, hạng mục chép, lớp vẽ thêm.
    /// Kịch bản đang có bản vẽ dùng thì không xóa được. OK → <see cref="TryBuild"/> (lệnh TPA_VIEW_TEMPLATES ghi + vẽ lại bản vẽ).
    /// </summary>
    public sealed class ViewTemplatesDialogViewModel : ObservableObject
    {
        private ViewTemplateRowViewModel? _selected;
        private string _error = string.Empty;

        internal ViewTemplatesDialogViewModel(IEnumerable<ViewTemplate> templates, IReadOnlyDictionary<string, int> usage, string selectId)
        {
            foreach (ViewTemplate template in templates ?? Enumerable.Empty<ViewTemplate>())
            {
                Rows.Add(new ViewTemplateRowViewModel(template, usage != null && usage.TryGetValue(template.Id, out int n) ? n : 0));
            }

            AddCommand = new RelayCommand(Add);
            RemoveCommand = new RelayCommand(Remove, () => _selected != null && _selected.Usage == 0 && Rows.Count > 1);
            Selected = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
        }

        public ObservableCollection<ViewTemplateRowViewModel> Rows { get; } = new ObservableCollection<ViewTemplateRowViewModel>();

        public IReadOnlyList<string> Groups { get; } = SheetRules.Groups.Select(g => g.Name).ToList();

        public IReadOnlyList<OverlayOption> Overlays { get; } = ViewOverlays.All.Select(o => new OverlayOption(o.Id, o.Name)).ToList();

        public ViewTemplateRowViewModel? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelection => _selected != null;

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        /// <summary>Danh sách kịch bản hợp lệ; lỗi → null + <see cref="Error"/>.</summary>
        public List<ViewTemplate>? TryBuild()
        {
            List<ViewTemplate> templates = Rows.Select(r => r.ToTemplate()).ToList();
            IReadOnlyList<string> errors = ScenarioRules.Validate(templates);
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors);
                return null;
            }

            Error = string.Empty;
            return templates;
        }

        private void Add()
        {
            ViewTemplate source = _selected?.ToTemplate() ?? ScenarioRules.Defaults()[0];
            ViewTemplate copy = source.Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            string baseName = string.IsNullOrWhiteSpace(source.Name) ? "Kịch bản" : source.Name.Trim();
            string name = baseName + " (2)";
            for (int i = 3; Rows.Any(r => string.Equals(r.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)); i++)
            {
                name = baseName + " (" + i.ToString(CultureInfo.InvariantCulture) + ")";
            }

            copy.Name = name;
            var row = new ViewTemplateRowViewModel(copy, 0);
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
