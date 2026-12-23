using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Interior;
using TPArch.Core.Shortcuts;
using TPArch.Module.Interior.Services;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>
    /// Nội dung mini panel đồ nội thất (spec furniture-free-place, "Quy trình gọn"): phòng + chủ đề, 5 ô mẫu, rộng / sâu / cao, nút phạm vi,
    /// ▸ Nâng cao (ba mặt + số đo ít đổi), ▸ Thư viện (tìm, lưới, tích đặt lần lượt). Sửa gì cũng chỉ đổi món đang chọn; lan sang món khác
    /// chỉ khi bấm nút phạm vi.
    /// </summary>
    public sealed class FurnitureQuickViewModel : ObservableObject
    {
        private const string ToastGroup = "furniture-library";

        private List<FurnitureChoice> _choices = new List<FurnitureChoice>();
        private FurnitureChoice? _current;
        private List<FurnitureChoice> _quick = new List<FurnitureChoice>();
        private bool _loading;
        private bool _isEdit;
        private string _room;
        private string _editTopic = string.Empty;
        private string _editId = string.Empty;
        private string _query = string.Empty;
        private string _width = string.Empty;
        private string _depth = string.Empty;
        private string _height = string.Empty;
        private string _elevation = string.Empty;
        private string _clear = string.Empty;
        private string _middle = string.Empty;
        private string _activeField = string.Empty;
        private string _spreadLabel = string.Empty;
        private bool _libraryOpen;
        private bool _mirrored;
        private string _typing = string.Empty;

        public FurnitureQuickViewModel()
        {
            _room = InteriorRuntime.FurnitureRoom;
            RotateCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Rotate90 = true }));
            FlipCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { Delete = true }), () => _isEdit);
            CommitCommand = new RelayCommand(Commit);
            OpenFolderCommand = new RelayCommand(FurnitureDisk.OpenFolder);
            UseCommand = new RelayCommand(Use);
            TopicCommand = new RelayCommand(p =>
            {
                if (p is FurnitureTopicChip chip)
                {
                    PickTopic(chip.Topic);
                }
            });
            StarCommand = new RelayCommand(p =>
            {
                if (p is FurnitureTile tile && FurnitureDisk.Update(s => s.ToggleFavorite(tile.Choice.Id)))
                {
                    PickQuick();
                    Rebuild();
                }
            });
            TickCommand = new RelayCommand(Tick);
            StartQueueCommand = new RelayCommand(() =>
            {
                Raise(new FurnitureQuickPatch { Queue = Ticks() });
                Used?.Invoke(this, EventArgs.Empty);
            });
            StepCommand = new RelayCommand(p =>
            {
                if (p is FurnitureStepChip step)
                {
                    Raise(new FurnitureQuickPatch { QueueStep = step.Index });
                }
            });
            StopQueueCommand = new RelayCommand(() => Raise(new FurnitureQuickPatch { QueueStop = true }));
            SpreadCommand = new RelayCommand(() => SpreadRequested?.Invoke(this, EventArgs.Empty));
            SaveTemplateCommand = new RelayCommand(SaveTemplate);
            UseTemplateCommand = new RelayCommand(UseTemplate);
            ResetTemplateCommand = new RelayCommand(ResetTemplate);
        }

        public event EventHandler<FurnitureQuickPatch>? Changed;

        /// <summary>Bấm nút phạm vi "Áp cho N món … khác".</summary>
        public event EventHandler? SpreadRequested;

        /// <summary>Vừa bấm dùng một món / bắt đầu đặt lần lượt — khối Thư viện tự gập (trừ khi ghim).</summary>
        public event EventHandler? Used;

        public ObservableCollection<FurnitureRoomOption> Rooms { get; } = new ObservableCollection<FurnitureRoomOption>();

        public ObservableCollection<FurnitureTopicChip> Topics { get; } = new ObservableCollection<FurnitureTopicChip>();

        /// <summary>5 ô mẫu của chủ đề (thứ tự = phím 1–5).</summary>
        public ObservableCollection<FurnitureTile> Tiles { get; } = new ObservableCollection<FurnitureTile>();

        public ObservableCollection<FurnitureTile> LibraryTiles { get; } = new ObservableCollection<FurnitureTile>();

        public ObservableCollection<FurnitureStepChip> QueueSteps { get; } = new ObservableCollection<FurnitureStepChip>();

        public ICommand UseCommand { get; }

        public ICommand TopicCommand { get; }

        public ICommand StarCommand { get; }

        public ICommand TickCommand { get; }

        public ICommand StartQueueCommand { get; }

        public ICommand StepCommand { get; }

        public ICommand StopQueueCommand { get; }

        public ICommand SpreadCommand { get; }

        public ICommand SaveTemplateCommand { get; }

        public ICommand UseTemplateCommand { get; }

        public ICommand ResetTemplateCommand { get; }

        public ICommand OpenFolderCommand { get; }

        public ICommand RotateCommand { get; }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand CommitCommand { get; }

        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    OnPropertyChanged(nameof(IsPlace));
                    OnPropertyChanged(nameof(RotateTip));
                    OnPropertyChanged(nameof(FlipTip));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool IsPlace => !_isEdit;

        // ---- phòng + chủ đề

        public FurnitureRoomOption? SelectedRoom
        {
            get => Rooms.FirstOrDefault(r => r.Name == _room);
            set
            {
                if (!_loading && value != null && value.Name != _room)
                {
                    GoToRoom(value.Name);
                }
            }
        }

        internal string Room => _room;

        /// <summary>Đang gõ tìm → con trỏ qua phòng khác không đổi mục.</summary>
        internal bool Searching => _libraryOpen && _query.Length > 0;

        /// <summary>Chủ đề đang lọc: đang chọn một món → theo món đó (không ghi nhớ); lúc đặt → nhớ riêng từng phòng.</summary>
        private string Topic => _isEdit ? _editTopic : InteriorRuntime.FurnitureTopic(_room);

        /// <summary>Mở mục của một phòng (chọn ở ô phòng, hoặc con trỏ đứng yên trong phòng đó).</summary>
        internal void GoToRoom(string room)
        {
            if (Rooms.All(r => r.Name != room))
            {
                return;
            }

            _room = room;
            _editTopic = string.Empty;
            if (!_isEdit)
            {
                InteriorRuntime.FurnitureRoom = room;
            }

            PickQuick();
            Rebuild();
            OnPropertyChanged(nameof(SelectedRoom));
        }

        // ---- số đo

        /// <summary>Đổi được rộng × sâu (đồ dựng sẵn).</summary>
        public bool CanResize => _current?.IsBuiltin == true;

        public string WidthText { get => _width; set => SetNumber(ref _width, value, nameof(WidthText)); }

        public string DepthText { get => _depth; set => SetNumber(ref _depth, value, nameof(DepthText)); }

        public string HeightText { get => _height; set => SetNumber(ref _height, value, nameof(HeightText)); }

        public string ElevationText { get => _elevation; set => SetNumber(ref _elevation, value, nameof(ElevationText)); }

        public string ClearText { get => _clear; set => SetNumber(ref _clear, value, nameof(ClearText)); }

        public string MiddleText { get => _middle; set => SetNumber(ref _middle, value, nameof(MiddleText)); }

        public string SizeTip => CanResize ? "Enter để áp" : "Block giữ cỡ gốc";

        /// <summary>Hình ở Nâng cao; rỗng = block (vẽ khối hộp).</summary>
        public string Kind => _current?.IsBuiltin == true ? _current.Key : string.Empty;

        // Ba mặt ở Nâng cao chạy theo số ĐANG GÕ, chưa cần Enter.
        public double ViewWidth => Typed(_width, _current?.Width);

        public double ViewDepth => Typed(_depth, _current?.Depth);

        public double ViewHeight => Typed(_height, _current?.Height);

        public double ViewElevation => Typed(_elevation, _current?.Elevation);

        public double ViewClear => Typed(_clear, _current?.Clear);

        public double ViewMiddle => Typed(_middle, _current?.Middle);

        public bool Mirrored
        {
            get => _mirrored;
            internal set => SetProperty(ref _mirrored, value);
        }

        /// <summary>Ô số đang đứng (W, D, H, E, C, M) → số đó sáng cam trên ba mặt.</summary>
        public string ActiveField
        {
            get => _activeField;
            set => SetProperty(ref _activeField, value ?? string.Empty);
        }

        /// <summary>Đang chuyển sang ô số kế trong panel → áp xong không trả focus về bản vẽ.</summary>
        internal bool StaysInPanel { get; set; }

        /// <summary>Esc trong ô số: bỏ số đang gõ.</summary>
        internal void Revert()
        {
            _typing = string.Empty;
            if (_current != null)
            {
                ShowValues();
            }
        }

        // ---- mẫu trong thư viện

        public bool HasTemplate => Template() != null;

        /// <summary>Số đo món này khác mẫu trong thư viện.</summary>
        public bool DiffersFromTemplate => _current != null && Template() is FurnitureChoice t && !SameValues(t, _current);

        /// <summary>Mẫu này đang dùng số người dùng đã lưu → có nút về bản gốc.</summary>
        public bool CanResetTemplate => Template()?.IsCustom == true;

        // ---- lúc đặt

        public bool SnapToWall
        {
            get => InteriorRuntime.FurnitureSnap;
            set
            {
                if (InteriorRuntime.FurnitureSnap != value)
                {
                    InteriorRuntime.FurnitureSnap = value;
                    OnPropertyChanged();
                    Raise(new FurnitureQuickPatch { Options = true });
                }
            }
        }

        public IReadOnlyList<StepOption> Steps => StepOption.All;

        /// <summary>Khoảng tới góc / đồ bên cạnh làm tròn theo bước này (mm, 0 = tắt).</summary>
        public double Step
        {
            get => InteriorRuntime.FurnitureStep;
            set
            {
                if (!_loading && Math.Abs(InteriorRuntime.FurnitureStep - value) >= 1e-9)
                {
                    InteriorRuntime.FurnitureStep = value;
                    OnPropertyChanged();
                    Raise(new FurnitureQuickPatch { Options = true });
                }
            }
        }

        public string RotateTip => "Xoay 90°" + (_isEdit ? string.Empty : " · " + ToolShortcuts.KeyName(ToolActions.Rotate));

        public string FlipTip => "Lật gương" + (_isEdit ? string.Empty : " · " + ToolShortcuts.KeyName(ToolActions.Flip));

        // ---- phạm vi

        public string SpreadLabel
        {
            get => _spreadLabel;
            private set
            {
                if (SetProperty(ref _spreadLabel, value))
                {
                    OnPropertyChanged(nameof(HasSpread));
                }
            }
        }

        public bool HasSpread => _spreadLabel.Length > 0;

        // ---- thư viện

        /// <summary>Khối Thư viện đang mở → 5 ô mẫu và hàng số đo tạm ẩn (bảng không dài quá).</summary>
        public bool LibraryOpen
        {
            get => _libraryOpen;
            set
            {
                if (SetProperty(ref _libraryOpen, value))
                {
                    OnPropertyChanged(nameof(LibraryClosed));
                    Rebuild();
                }
            }
        }

        public bool LibraryClosed => !_libraryOpen;

        public bool Pinned
        {
            get => InteriorRuntime.FurnitureLibraryPinned;
            set
            {
                InteriorRuntime.FurnitureLibraryPinned = value;
                OnPropertyChanged();
            }
        }

        public string Query
        {
            get => _query;
            set
            {
                if (SetProperty(ref _query, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(QueryEmpty));
                    Rebuild();
                }
            }
        }

        public bool QueryEmpty => _query.Length == 0;

        public bool LibraryEmpty => _libraryOpen && LibraryTiles.Count == 0;

        public bool CanStartQueue => !_isEdit && Ticks().Count > 0;

        public string QueueLabel => "Đặt lần lượt " + Ticks().Count.ToString(CultureInfo.InvariantCulture) + " món";

        public bool HasQueue => QueueSteps.Count > 0;

        public string QueueTip => "Bỏ qua một món · " + ToolShortcuts.KeyName(ToolActions.Skip);

        /// <summary>Món ở ô thứ <paramref name="index"/> (phím 1–5).</summary>
        internal string? QuickId(int index) => index >= 0 && index < _quick.Count ? _quick[index].Id : null;

        /// <param name="current">Món đang rê / đang chọn với số đo THẬT của nó.</param>
        internal void Load(bool isEdit, List<FurnitureChoice> choices, FurnitureChoice current, bool mirrored)
        {
            _loading = true;
            try
            {
                bool switched = isEdit != _isEdit, listed = !ReferenceEquals(choices, _choices);
                IsEdit = isEdit;
                _choices = choices;
                _current = current;
                Mirrored = mirrored;
                if (switched || listed)
                {
                    LoadRooms();
                }

                if (switched)
                {
                    _room = InteriorRuntime.FurnitureRoom;
                }

                if (isEdit && (switched || _editId != current.Id))
                {
                    // Bấm một món đã đặt → panel tự sang đúng phòng + chủ đề của món đó.
                    FurnitureChoice own = choices.FirstOrDefault(c => c.Id == current.Id) ?? current;
                    _room = own.Rooms.Contains(_room) ? _room : own.Rooms.FirstOrDefault(r => Rooms.Any(x => x.Name == r)) ?? _room;
                    _editTopic = own.Topic;
                }

                _editId = isEdit ? current.Id : string.Empty;
                if (Rooms.All(r => r.Name != _room))
                {
                    _room = Rooms.FirstOrDefault()?.Name ?? FurnitureRooms.Bedroom;
                }

                if (switched || listed || isEdit || _quick.All(c => c.Id != current.Id))
                {
                    PickQuick(); // lúc đặt: ô đứng yên, chỉ xếp lại khi món đang rê nằm ngoài 5 ô
                }

                ShowValues();
                OnPropertyChanged(nameof(SelectedRoom));
                OnPropertyChanged(nameof(SnapToWall));
                OnPropertyChanged(nameof(Step));
                Rebuild();
            }
            finally
            {
                _loading = false;
            }
        }

        internal void LoadQueue(FurnitureQueue? queue)
        {
            QueueSteps.Clear();
            for (int i = 0; queue != null && i < queue.Ids.Count; i++)
            {
                string id = queue.Ids[i];
                QueueSteps.Add(new FurnitureStepChip(i, _choices.FirstOrDefault(c => c.Id == id)?.Label ?? "?", i == queue.Index, i < queue.Index));
            }

            OnPropertyChanged(nameof(HasQueue));
        }

        internal void LoadSpread(string label) => SpreadLabel = label ?? string.Empty;

        /// <summary>Lựa chọn với các số vừa đổi (bản riêng, không đụng danh sách).</summary>
        internal static FurnitureChoice Applied(FurnitureChoice choice, FurnitureQuickPatch patch)
        {
            FurnitureChoice result = choice.Clone();
            if (choice.IsBuiltin)
            {
                result.Width = patch.Width ?? result.Width;
                result.Depth = patch.Depth ?? result.Depth;
            }

            result.Height = patch.Height ?? result.Height;
            result.Elevation = patch.Elevation ?? result.Elevation;
            result.Clear = patch.Clear ?? result.Clear;
            result.Middle = patch.Middle ?? result.Middle;
            return result;
        }

        private void Use(object? parameter)
        {
            if (parameter is FurnitureTile tile)
            {
                if (!tile.IsSelected)
                {
                    Raise(new FurnitureQuickPatch { ChoiceId = tile.Choice.Id });
                }

                Used?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Tick(object? parameter)
        {
            if (parameter is FurnitureTile tile)
            {
                List<string> ticks = Ticks();
                if (!ticks.Remove(tile.Choice.Id))
                {
                    ticks.Add(tile.Choice.Id);
                }

                InteriorRuntime.SetFurnitureTicks(_room, ticks);
                Rebuild();
            }
        }

        private void PickTopic(string topic)
        {
            if (_isEdit)
            {
                _editTopic = topic;
            }
            else
            {
                InteriorRuntime.SetFurnitureTopic(_room, topic);
            }

            PickQuick();
            Rebuild();
            if (!_isEdit && topic.Length > 0 && !SameText(_current?.Topic, topic) && _quick.FirstOrDefault(c => SameText(c.Topic, topic)) is FurnitureChoice first)
            {
                Raise(new FurnitureQuickPatch { ChoiceId = first.Id }); // bấm chủ đề = món đứng đầu lên con trỏ ngay
            }
        }

        private void LoadRooms()
        {
            Rooms.Clear();
            foreach (string room in FurnitureLibraryRules.Rooms(_choices))
            {
                Rooms.Add(new FurnitureRoomOption(room, FurnitureLibraryRules.In(_choices, room, string.Empty).Count()));
            }
        }

        private void PickQuick() => _quick = FurnitureLibraryRules.Quick(_choices, _room, Topic, FurnitureDisk.State, InteriorRuntime.RecentFurniture, _current?.Id ?? string.Empty).ToList();

        private List<string> Ticks() => InteriorRuntime.FurnitureTicks(_room).Where(id => _choices.Any(c => c.Id == id)).ToList();

        /// <summary>Dựng lại chip chủ đề, 5 ô, lưới thư viện theo trạng thái hiện tại.</summary>
        private void Rebuild()
        {
            List<string> topics = FurnitureLibraryRules.Topics(_choices, _room).ToList();
            string topic = topics.FirstOrDefault(t => SameText(t, Topic)) ?? string.Empty;
            Topics.Clear();
            if (topics.Count > 1)
            {
                Topics.Add(new FurnitureTopicChip(string.Empty, topic.Length == 0));
                foreach (string name in topics)
                {
                    Topics.Add(new FurnitureTopicChip(name, name == topic));
                }
            }

            FurnitureLibraryState state = FurnitureDisk.State;
            Tiles.Clear();
            for (int i = 0; i < _quick.Count; i++)
            {
                FurnitureChoice choice = _choices.FirstOrDefault(c => c.Id == _quick[i].Id) ?? _quick[i];
                string key = _isEdit ? string.Empty : ToolShortcuts.KeyName(ToolActions.Codes[i]);
                Tiles.Add(new FurnitureTile(choice, key, choice.Id == _current?.Id, state.IsFavorite(choice.Id), false, 0));
            }

            LibraryTiles.Clear();
            if (_libraryOpen)
            {
                List<string> ticks = _isEdit ? new List<string>() : Ticks();
                IEnumerable<FurnitureChoice> shown = QueryEmpty
                    ? FurnitureLibraryRules.In(_choices, _room, topic).OrderBy(c => state.IsFavorite(c.Id) ? 0 : 1)
                    : FurnitureLibraryRules.Search(_choices, _query);
                foreach (FurnitureChoice choice in shown.Take(200))
                {
                    LibraryTiles.Add(new FurnitureTile(choice, string.Empty, choice.Id == _current?.Id, state.IsFavorite(choice.Id), !_isEdit, ticks.IndexOf(choice.Id) + 1));
                }
            }

            OnPropertyChanged(nameof(LibraryEmpty));
            OnPropertyChanged(nameof(CanStartQueue));
            OnPropertyChanged(nameof(QueueLabel));
        }

        private void ShowValues()
        {
            FurnitureChoice c = _current!;
            void Show(ref string field, string name, string value)
            {
                if (_typing != name) // ô đang gõ dở: lệnh sửa ô trước chạy xong không đè số đang gõ
                {
                    field = value;
                }
            }

            Show(ref _width, nameof(WidthText), c.Width > 0 ? N(c.Width) : string.Empty);
            Show(ref _depth, nameof(DepthText), c.Depth > 0 ? N(c.Depth) : string.Empty);
            Show(ref _height, nameof(HeightText), N(c.Height));
            Show(ref _elevation, nameof(ElevationText), N(c.Elevation));
            Show(ref _clear, nameof(ClearText), N(c.Clear));
            Show(ref _middle, nameof(MiddleText), N(c.Middle));
            Notify(nameof(WidthText), nameof(DepthText), nameof(HeightText), nameof(ElevationText), nameof(ClearText), nameof(MiddleText));
            Notify(nameof(CanResize), nameof(SizeTip), nameof(Kind));
            NotifyViews();
            NotifyTemplate();
        }

        private void NotifyViews() =>
            Notify(nameof(ViewWidth), nameof(ViewDepth), nameof(ViewHeight), nameof(ViewElevation), nameof(ViewClear), nameof(ViewMiddle));

        private void NotifyTemplate() => Notify(nameof(HasTemplate), nameof(DiffersFromTemplate), nameof(CanResetTemplate));

        private void Notify(params string[] names)
        {
            foreach (string name in names)
            {
                OnPropertyChanged(name);
            }
        }

        private void SetNumber(ref string field, string value, string name)
        {
            if (field != (value ?? string.Empty))
            {
                field = value ?? string.Empty;
                _typing = name;
                OnPropertyChanged(name);
                NotifyViews();
            }
        }

        /// <summary>Enter / rời ô: gửi đúng những số vừa đổi. Gõ sai → trả số cũ.</summary>
        private void Commit()
        {
            if (_current is null || _loading)
            {
                return;
            }

            FurnitureChoice c = _current;
            _typing = string.Empty;
            var patch = new FurnitureQuickPatch
            {
                Width = CanResize ? Changed1(_width, c.Width, FurnitureQuickPatch.MinSize) : null,
                Depth = CanResize ? Changed1(_depth, c.Depth, FurnitureQuickPatch.MinSize) : null,
                Height = Changed1(_height, c.Height, 0),
                Elevation = Changed1(_elevation, c.Elevation, 0),
                Clear = Changed1(_clear, c.Clear, 0),
                Middle = Changed1(_middle, c.Middle, 0),
            };
            if (patch.HasValues)
            {
                _current = Applied(c, patch); // rời ô ngay sau Enter không gửi lần hai
                ShowValues();
                Raise(patch);
            }
            else
            {
                ShowValues();
            }
        }

        private static double? Changed1(string text, double old, double min) =>
            TryParse(text, out double v) && v >= min && Math.Abs(v - old) >= 0.05 ? v : (double?)null;

        private FurnitureChoice? Template() => _current is null || _current.Source == FurnitureSource.Drawing ? null : _choices.FirstOrDefault(c => c.Id == _current.Id);

        private void SaveTemplate()
        {
            Commit();
            if (_current is FurnitureChoice c && HasTemplate && FurnitureDisk.Update(s => s.SaveTemplate(c)))
            {
                TemplateChanged(c.Id);
                Toasts.Success("Đã lưu vào mẫu " + c.Label, group: ToastGroup);
            }
        }

        private void UseTemplate()
        {
            if (_current is FurnitureChoice c && Template() is FurnitureChoice t)
            {
                Raise(new FurnitureQuickPatch
                {
                    Width = c.IsBuiltin ? t.Width : (double?)null,
                    Depth = c.IsBuiltin ? t.Depth : (double?)null,
                    Height = t.Height,
                    Elevation = t.Elevation,
                    Clear = t.Clear,
                    Middle = t.Middle,
                });
            }
        }

        private void ResetTemplate()
        {
            if (_current is FurnitureChoice c && FurnitureDisk.Update(s => s.ResetTemplate(c.Id)))
            {
                TemplateChanged(c.Id);
                Toasts.Success("Mẫu " + c.Label + " về bản gốc", group: ToastGroup);
            }
        }

        private void TemplateChanged(string id)
        {
            FurnitureDisk.Reload(_choices, id);
            Rebuild();
            NotifyTemplate();
        }

        private void Raise(FurnitureQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static bool SameValues(FurnitureChoice a, FurnitureChoice b)
        {
            bool Same(double x, double y) => Math.Abs(x - y) < 0.05;
            return (!b.IsBuiltin || (Same(a.Width, b.Width) && Same(a.Depth, b.Depth)))
                && Same(a.Height, b.Height) && Same(a.Elevation, b.Elevation) && Same(a.Clear, b.Clear) && Same(a.Middle, b.Middle);
        }

        private static bool SameText(string? a, string? b) => string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        private static double Typed(string text, double? fallback) => TryParse(text, out double value) && value >= 0 ? value : fallback ?? 0;

        private static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
