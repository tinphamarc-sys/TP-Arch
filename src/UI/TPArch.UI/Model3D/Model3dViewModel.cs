using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Bim3d;
using TPArch.UI.Mvvm;

namespace TPArch.UI.Model3D
{
    /// <summary>
    /// Dịch vụ cửa sổ 3D gọi về CAD (chặng M2 → M5, ADR-0014) — chỉ GỬI yêu cầu; lớp module chuyển thành lệnh <c>TPA_*</c>. ViewModel không gọi
    /// AutoCAD (quy tắc 7).
    /// </summary>
    public interface IModel3dService
    {
        /// <summary>Chọn block trong CAD (+ zoom nếu <paramref name="zoom"/>).</summary>
        void Select(long handle, bool zoom);

        /// <summary>Áp một thay đổi (sửa thông số / dời) — một bước UNDO trong CAD.</summary>
        void Apply(BimEdit edit);

        /// <summary>Lưu bộ góc nhìn vào bản vẽ.</summary>
        void SaveViews(Bim3dViewSet views);

        /// <summary>Dựng lại mô hình từ bản vẽ.</summary>
        void Refresh();
    }

    /// <summary>Một dòng bật / tắt trong bảng lọc (hạng mục, tầng, kiểu).</summary>
    public sealed class FilterRow : ObservableObject
    {
        private bool _isChecked;
        private readonly Action _changed;

        public FilterRow(string key, string label, bool isChecked, int count, Action changed)
        {
            Key = key;
            Label = label;
            _isChecked = isChecked;
            Count = count;
            _changed = changed;
        }

        public string Key { get; }

        public string Label { get; }

        public int Count { get; }

        public string Text => Count > 0 ? Label + " (" + Count + ")" : Label;

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (SetProperty(ref _isChecked, value))
                {
                    _changed();
                }
            }
        }

        /// <summary>Đặt không báo đổi (nạp góc nhìn).</summary>
        public void Set(bool value)
        {
            _isChecked = value;
            OnPropertyChanged(nameof(IsChecked));
        }
    }

    /// <summary>Một dòng bảng thông số (kiểu Revit): chỉ xem, ô số / chữ, hoặc ô chọn.</summary>
    public sealed class PropertyRow : ObservableObject
    {
        private string _value;
        private BimChoice? _choice;
        private readonly Action<PropertyRow> _apply;

        public PropertyRow(BimProperty property, Action<PropertyRow> apply)
        {
            Property = property;
            _apply = apply;
            _value = property.Value;
            Choices = property.Choices.ToList();
            if (property.Kind == BimProperty.ChoiceKind)
            {
                _choice = Choices.FirstOrDefault(c => c.Id == property.Value);
                if (_choice is null && property.Value.Length > 0)
                {
                    _choice = new BimChoice(property.Value, property.Value);
                    Choices.Insert(0, _choice);
                }
            }

            ApplyCommand = new RelayCommand(() => _apply(this), () => IsDirty);
        }

        public BimProperty Property { get; }

        public string Group => Property.Group;

        public string Label => Property.Label;

        public bool IsReadOnly => !Property.Editable;

        public bool IsText => Property.Editable && Property.Kind != BimProperty.ChoiceKind;

        public bool IsChoice => Property.Editable && Property.Kind == BimProperty.ChoiceKind;

        public List<BimChoice> Choices { get; }

        public string Value
        {
            get => _value;
            set
            {
                if (SetProperty(ref _value, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(IsDirty));
                }
            }
        }

        public BimChoice? Choice
        {
            get => _choice;
            set
            {
                if (SetProperty(ref _choice, value) && value != null && value.Id != Property.Value)
                {
                    _value = value.Id;
                    _apply(this); // chọn xong là áp (như Revit)
                }
            }
        }

        public string DisplayValue => Property.Kind == BimProperty.ChoiceKind ? _choice?.Label ?? Property.Value : Property.Value;

        public bool IsDirty => !string.Equals(_value.Trim(), Property.Value, StringComparison.Ordinal);

        public ICommand ApplyCommand { get; }
    }

    /// <summary>
    /// Trạng thái cửa sổ 3D: mô hình, bộ lọc (hạng mục / tầng / phòng / kiểu), hộp cắt, góc nhìn có tên, đối tượng đang chọn + bảng thông số. Cửa sổ
    /// (<see cref="Model3dWindow"/>) vẽ lại khi <see cref="VisualsChanged"/>.
    /// </summary>
    public sealed class Model3dViewModel : ObservableObject
    {
        private readonly IModel3dService _service;
        private BimScene _scene = new BimScene();
        private SceneFilter _filter = SceneFilter.Default();
        private SectionBox _box = new SectionBox();
        private long _selected;
        private string _status = string.Empty;
        private BimRoom? _selectedRoom;
        private BimRegion? _selectedRegion;
        private Bim3dView? _selectedView;
        private string _viewName = string.Empty;
        private bool _loading;
        private Bim3dViewSet _views = new Bim3dViewSet();

        public Model3dViewModel(IModel3dService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            RefreshCommand = new RelayCommand(() => _service.Refresh());
            ShowAllCommand = new RelayCommand(ShowAll);
            HideSelectedCommand = new RelayCommand(() => ChangeFilter(f => f.Hidden.Add(_selected)), () => _selected != 0);
            IsolateSelectedCommand = new RelayCommand(() => ChangeFilter(f =>
            {
                f.Isolated.Clear();
                f.Isolated.Add(_selected);
            }), () => _selected != 0);
            SelectInCadCommand = new RelayCommand(() => _service.Select(_selected, zoom: true), () => _selected != 0);
            BoxOffCommand = new RelayCommand(() => SetBox(new SectionBox()));
            BoxLevelCommand = new RelayCommand(BoxFromLevel, () => _filter.Levels.Count > 0 || _scene.Levels.Count > 0);
            BoxRoomCommand = new RelayCommand(() => SetBox(SectionBox.ForRoom(_selectedRoom!)), () => _selectedRoom != null);
            BoxRegionCommand = new RelayCommand(() => SetBox(SectionBox.ForRegion(_selectedRegion!, _scene)), () => _selectedRegion != null);
            BoxSelectedCommand = new RelayCommand(BoxFromSelection, () => _selected != 0);
            SaveViewCommand = new RelayCommand(SaveView, () => ViewName.Trim().Length > 0);
            DeleteViewCommand = new RelayCommand(DeleteView, () => _selectedView != null);
        }

        /// <summary>Bộ lọc / hộp cắt / mô hình đổi → cửa sổ dựng lại hình.</summary>
        public event EventHandler? VisualsChanged;

        /// <summary>Đối tượng chọn đổi → cửa sổ tô sáng / đặt tay nắm.</summary>
        public event EventHandler? SelectionChanged;

        /// <summary>Chọn góc nhìn có tên → cửa sổ đặt camera.</summary>
        public event EventHandler<Bim3dCamera>? CameraRequested;

        /// <summary>Cửa sổ cung cấp camera hiện tại khi lưu góc nhìn.</summary>
        public Func<Bim3dCamera>? CurrentCamera { get; set; }

        public BimScene Scene => _scene;

        public SceneFilter Filter => _filter;

        public SectionBox Box => _box;

        public long SelectedHandle => _selected;

        public BimElement? Selected => _selected == 0 ? null : _scene.ByHandle(_selected).FirstOrDefault(e => e.Properties.Count > 0);

        public ObservableCollection<FilterRow> Categories { get; } = new ObservableCollection<FilterRow>();

        public ObservableCollection<FilterRow> Levels { get; } = new ObservableCollection<FilterRow>();

        public ObservableCollection<FilterRow> Types { get; } = new ObservableCollection<FilterRow>();

        public ObservableCollection<BimRoom> Rooms { get; } = new ObservableCollection<BimRoom>();

        public ObservableCollection<BimRegion> Regions { get; } = new ObservableCollection<BimRegion>();

        public ObservableCollection<Bim3dView> Views { get; } = new ObservableCollection<Bim3dView>();

        public ObservableCollection<PropertyRow> Properties { get; } = new ObservableCollection<PropertyRow>();

        public string SelectedTitle => Selected?.Label ?? "Bấm một đối tượng trong 3D để xem / sửa thông số";

        public string SelectedSubtitle => Selected is null
            ? "Chuột giữa / trái kéo = xoay · Shift + kéo / chuột phải = lia · lăn = zoom · bấm đúp = zoom tới"
            : BimCategories.Label(Selected.Category) + (Selected.LevelName.Length > 0 ? " · " + Selected.LevelName : string.Empty)
                + " · " + BimCategories.Discipline(Selected.Category);

        public string Status
        {
            get => _status;
            set => SetProperty(ref _status, value ?? string.Empty);
        }

        public BimRoom? SelectedRoom
        {
            get => _selectedRoom;
            set
            {
                if (SetProperty(ref _selectedRoom, value) && !_loading)
                {
                    ChangeFilter(f => f.RoomId = value?.Id ?? string.Empty);
                }
            }
        }

        public BimRegion? SelectedRegion
        {
            get => _selectedRegion;
            set => SetProperty(ref _selectedRegion, value);
        }

        public Bim3dView? SelectedView
        {
            get => _selectedView;
            set
            {
                if (SetProperty(ref _selectedView, value) && value != null && !_loading)
                {
                    ApplyView(value);
                }
            }
        }

        public string ViewName
        {
            get => _viewName;
            set => SetProperty(ref _viewName, value ?? string.Empty);
        }

        public string BoxText => _box.Enabled ? "Hộp cắt: đang bật" : "Hộp cắt: tắt";

        public ICommand RefreshCommand { get; }

        public ICommand ShowAllCommand { get; }

        public ICommand HideSelectedCommand { get; }

        public ICommand IsolateSelectedCommand { get; }

        public ICommand SelectInCadCommand { get; }

        public ICommand BoxOffCommand { get; }

        public ICommand BoxLevelCommand { get; }

        public ICommand BoxRoomCommand { get; }

        public ICommand BoxRegionCommand { get; }

        public ICommand BoxSelectedCommand { get; }

        public ICommand SaveViewCommand { get; }

        public ICommand DeleteViewCommand { get; }

        /// <summary>Mô hình mới từ bản vẽ (sau mỗi lệnh vẽ / sửa): giữ bộ lọc, hộp cắt, đối tượng chọn (theo handle).</summary>
        public void SetScene(BimScene scene, Bim3dViewSet? views = null)
        {
            _scene = scene ?? new BimScene();
            _loading = true;
            try
            {
                RebuildRows();
                if (views != null)
                {
                    _views = views;
                    Views.Clear();
                    foreach (Bim3dView view in views.Views)
                    {
                        Views.Add(view);
                    }
                }
            }
            finally
            {
                _loading = false;
            }

            if (_selected != 0 && !_scene.ByHandle(_selected).Any())
            {
                _selected = 0;
            }

            Status = $"{_scene.Elements.Count} đối tượng · {_scene.Levels.Count} tầng · {_scene.Rooms.Count} phòng"
                + (_scene.Warnings.Count > 0 ? " · " + string.Join(" ", _scene.Warnings) : string.Empty);
            RefreshProperties();
            VisualsChanged?.Invoke(this, EventArgs.Empty);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Chọn từ 3D (bấm) — <paramref name="toCad"/>: chọn luôn trong CAD.</summary>
        public void Select(long handle, bool toCad)
        {
            if (_selected == handle)
            {
                return;
            }

            _selected = handle;
            RefreshProperties();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
            if (toCad && handle != 0)
            {
                _service.Select(handle, zoom: false);
            }
        }

        /// <summary>Chọn trong CAD đổi → tô sáng trong 3D (không gửi lại về CAD).</summary>
        public void SelectFromCad(IReadOnlyCollection<long> handles)
        {
            long first = handles?.FirstOrDefault(h => _scene.ByHandle(h).Any()) ?? 0;
            if (first != 0)
            {
                Select(first, toCad: false);
            }
        }

        /// <summary>Kéo xong trong 3D → áp vào CAD.</summary>
        public void ApplyDrag(BimEdit? edit)
        {
            if (edit is null)
            {
                return;
            }

            Status = "Đang áp: " + edit + " …";
            _service.Apply(edit);
        }

        private void RefreshProperties()
        {
            Properties.Clear();
            BimElement? element = Selected;
            if (element != null)
            {
                foreach (BimProperty property in element.Properties)
                {
                    Properties.Add(new PropertyRow(property, ApplyProperty));
                }
            }

            OnPropertyChanged(nameof(Selected));
            OnPropertyChanged(nameof(SelectedTitle));
            OnPropertyChanged(nameof(SelectedSubtitle));
        }

        private void ApplyProperty(PropertyRow row)
        {
            BimElement? element = Selected;
            if (element is null || !row.Property.Editable)
            {
                return;
            }

            var edit = new BimEdit { Handle = element.Handle, Kind = element.Kind, Key = row.Property.Key, Value = row.Value.Trim() };
            Status = "Đang áp: " + row.Label + " = " + row.Value + " …";
            _service.Apply(edit);
        }

        private void RebuildRows()
        {
            Categories.Clear();
            foreach (string category in BimCategories.All)
            {
                int count = _scene.Elements.Count(e => e.Category == category);
                if (count == 0)
                {
                    continue;
                }

                string key = category;
                Categories.Add(new FilterRow(key, BimCategories.Label(category), !_filter.HiddenCategories.Contains(key), count, () => OnCategory(key)));
            }

            Levels.Clear();
            foreach (BimLevel level in _scene.Levels.OrderByDescending(l => l.Elevation))
            {
                int count = _scene.Elements.Count(e => e.LevelId == level.Id);
                string key = level.Id;
                Levels.Add(new FilterRow(key, level.Name, _filter.Levels.Count == 0 || _filter.Levels.Contains(key), count, OnLevels));
            }

            Types.Clear();
            foreach (IGrouping<string, BimElement> group in _scene.Elements.Where(e => e.TypeCode.Length > 0)
                .GroupBy(SceneFilter.TypeKey).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                BimElement first = group.First();
                string key = group.Key;
                Types.Add(new FilterRow(key, BimCategories.Label(first.Category) + " " + first.TypeCode, !_filter.HiddenTypes.Contains(key),
                    group.Select(e => e.Handle).Distinct().Count(), () => OnType(key)));
            }

            Rooms.Clear();
            foreach (BimRoom room in _scene.Rooms.OrderBy(r => r.Name, StringComparer.Ordinal))
            {
                Rooms.Add(room);
            }

            _selectedRoom = Rooms.FirstOrDefault(r => r.Id == _filter.RoomId);
            OnPropertyChanged(nameof(SelectedRoom));
            Regions.Clear();
            foreach (BimRegion region in _scene.Regions)
            {
                Regions.Add(region);
            }
        }

        private void OnCategory(string key)
        {
            FilterRow? row = Categories.FirstOrDefault(r => r.Key == key);
            ChangeFilter(f =>
            {
                f.HiddenCategories.Remove(key);
                if (row != null && !row.IsChecked)
                {
                    f.HiddenCategories.Add(key);
                }
            });
        }

        private void OnLevels() => ChangeFilter(f =>
        {
            f.Levels.Clear();
            if (Levels.Any(r => !r.IsChecked))
            {
                f.Levels.AddRange(Levels.Where(r => r.IsChecked).Select(r => r.Key));
                if (f.Levels.Count == 0)
                {
                    f.Levels.Add("—"); // không tầng nào
                }
            }
        });

        private void OnType(string key)
        {
            FilterRow? row = Types.FirstOrDefault(r => r.Key == key);
            ChangeFilter(f =>
            {
                f.HiddenTypes.Remove(key);
                if (row != null && !row.IsChecked)
                {
                    f.HiddenTypes.Add(key);
                }
            });
        }

        private void ChangeFilter(Action<SceneFilter> change)
        {
            if (_loading)
            {
                return;
            }

            change(_filter);
            VisualsChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ShowAll()
        {
            _filter = SceneFilter.Default();
            _loading = true;
            try
            {
                RebuildRows();
            }
            finally
            {
                _loading = false;
            }

            SetBox(new SectionBox());
        }

        private void SetBox(SectionBox box)
        {
            _box = box ?? new SectionBox();
            OnPropertyChanged(nameof(BoxText));
            VisualsChanged?.Invoke(this, EventArgs.Empty);
        }

        private void BoxFromLevel()
        {
            string? level = _filter.Levels.FirstOrDefault(l => _scene.Levels.Any(x => x.Id == l)) ?? _scene.Levels.OrderBy(l => l.Elevation).FirstOrDefault()?.Id;
            if (level != null)
            {
                SetBox(SectionBox.ForLevel(_scene, level));
            }
        }

        private void BoxFromSelection()
        {
            Box3 box = Box3.Empty;
            foreach (BimElement element in _scene.ByHandle(_selected))
            {
                box = box.Union(element.Bounds);
            }

            if (!box.IsEmpty)
            {
                SetBox(SectionBox.FromBox(box.Grow(1500)));
            }
        }

        private void SaveView()
        {
            string name = ViewName.Trim();
            var view = new Bim3dView
            {
                Name = name,
                Camera = CurrentCamera?.Invoke()?.Clone() ?? new Bim3dCamera(),
                Filter = _filter.Clone(),
                Box = _box.Clone(),
            };
            _views.Views.RemoveAll(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));
            _views.Views.Add(view);
            Views.Clear();
            foreach (Bim3dView v in _views.Views)
            {
                Views.Add(v);
            }

            _service.SaveViews(_views);
            Status = "Đã lưu góc nhìn \"" + name + "\" vào bản vẽ.";
        }

        private void DeleteView()
        {
            if (_selectedView is null)
            {
                return;
            }

            _views.Views.Remove(_selectedView);
            Views.Remove(_selectedView);
            _selectedView = null;
            OnPropertyChanged(nameof(SelectedView));
            _service.SaveViews(_views);
        }

        private void ApplyView(Bim3dView view)
        {
            _filter = view.Filter.Clone();
            _box = view.Box.Clone();
            ViewName = view.Name;
            _loading = true;
            try
            {
                RebuildRows();
            }
            finally
            {
                _loading = false;
            }

            OnPropertyChanged(nameof(BoxText));
            VisualsChanged?.Invoke(this, EventArgs.Empty);
            CameraRequested?.Invoke(this, view.Camera.Clone());
        }
    }
}
