using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Hai lựa chọn hộp chọn: mã + chữ.</summary>
    public sealed class DeployChoice
    {
        public DeployChoice(string id, string text)
        {
            Id = id;
            Text = text;
        }

        public string Id { get; }

        public string Text { get; }

        public override string ToString() => Text;
    }

    /// <summary>Một dòng mặt đứng: bật / tên / cạnh nhìn.</summary>
    public sealed class DeployElevationRow : ObservableObject
    {
        private readonly Action _changed;
        private bool _enabled;
        private string _name;
        private DeployChoice? _edge;

        public DeployElevationRow(RoomDeployElevation source, IReadOnlyList<DeployChoice> edges, Action changed)
        {
            _changed = changed;
            _enabled = source.Enabled;
            _name = source.Name;
            Edges = edges;
            _edge = edges.FirstOrDefault(e => e.Id == source.EdgeIndex.ToString(CultureInfo.InvariantCulture)) ?? edges.FirstOrDefault();
        }

        public IReadOnlyList<DeployChoice> Edges { get; }

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (SetProperty(ref _enabled, value))
                {
                    _changed();
                }
            }
        }

        public string Name
        {
            get => _name;
            set
            {
                if (SetProperty(ref _name, (value ?? string.Empty).Trim()))
                {
                    _changed();
                }
            }
        }

        public DeployChoice? Edge
        {
            get => _edge;
            set
            {
                if (SetProperty(ref _edge, value))
                {
                    _changed();
                }
            }
        }

        public int EdgeIndex => _edge is null ? -1 : int.Parse(_edge.Id, CultureInfo.InvariantCulture);
    }

    /// <summary>Một kịch bản mặt bằng (TK4): chọn / không.</summary>
    public sealed class DeployTemplateRow : ObservableObject
    {
        private readonly Action _changed;
        private bool _checked;

        public DeployTemplateRow(string id, string name, bool isChecked, Action changed)
        {
            Id = id;
            Name = name;
            _checked = isChecked;
            _changed = changed;
        }

        public string Id { get; }

        public string Name { get; }

        public bool IsChecked
        {
            get => _checked;
            set
            {
                if (SetProperty(ref _checked, value))
                {
                    _changed();
                }
            }
        }
    }

    /// <summary>Một cửa trên tường quanh phòng: rộng / cao / bậu sửa được.</summary>
    public sealed class DeployOpeningRow : ObservableObject
    {
        private readonly Action _changed;
        private double _width;
        private double _height;
        private double _sill;

        public DeployOpeningRow(RoomOpening source, Action changed)
        {
            Source = source;
            _width = source.Width;
            _height = source.Height;
            _sill = source.Sill;
            _changed = changed;
        }

        public RoomOpening Source { get; }

        public string Code => Source.Code.Length > 0 ? Source.Code : "—";

        public double Width
        {
            get => _width;
            set
            {
                if (value > 0 && SetProperty(ref _width, value))
                {
                    _changed();
                }
            }
        }

        public double Height
        {
            get => _height;
            set
            {
                if (value > 0 && SetProperty(ref _height, value))
                {
                    _changed();
                }
            }
        }

        public double Sill
        {
            get => _sill;
            set
            {
                if (value >= 0 && SetProperty(ref _sill, value))
                {
                    _changed();
                }
            }
        }

        public bool IsChanged => Math.Abs(_width - Source.Width) > 0.5 || Math.Abs(_height - Source.Height) > 0.5 || Math.Abs(_sill - Source.Sill) > 0.5;

        /// <summary>Cửa theo số đang gõ (xem trước): giữ tâm, đáy = cos chân tường + bậu.</summary>
        public RoomOpening Preview()
        {
            RoomOpening copy = Source.Map(p => p);
            Vector2 dir = (Source.B - Source.A).Normalized();
            Vector2 c = Source.Center;
            double wallBase = Source.Bottom - Source.Sill;
            copy.A = c - (dir * (_width / 2));
            copy.B = c + (dir * (_width / 2));
            copy.Width = _width;
            copy.Height = _height;
            copy.Sill = _sill;
            copy.Bottom = wallBase + _sill;
            copy.Top = copy.Bottom + _height;
            return copy;
        }
    }

    /// <summary>Kết quả bảng: bộ triển khai + phòng đã sửa + cửa đổi + tường bao.</summary>
    public sealed class RoomDeployDialogResult
    {
        public RoomDeploy Deploy { get; set; } = null!;

        public Room Room { get; set; } = null!;

        public bool RoomChanged { get; set; }

        public List<DeployOpeningRow> ChangedOpenings { get; } = new List<DeployOpeningRow>();

        public bool BuildWalls { get; set; }

        public string WallTypeId { get; set; } = string.Empty;

        public bool WithSheet { get; set; }

        public RoomDeployDrawing? Drawing { get; set; }
    }

    /// <summary>Hộp chọn file của bảng (mở thư mục lần trước — nguyên tắc 13); giả được trong test.</summary>
    public interface IRoomDeployFiles
    {
        string? PickImport();

        string? PickExport(string suggestedName);
    }

    /// <summary>
    /// Bảng Triển khai phòng (TK3–TK5, spec docs/specs/project/room-deploy.md): trái = Mẫu · Phòng · Mặt đứng · Mặt bằng (kịch bản) · Hiển thị · Bố trí · Cửa ·
    /// Tường bao; giữa = xem trước dựng bằng Core <see cref="RoomDeployRules.Build"/> (đổi ô → vẽ lại ngay). Không gọi AutoCAD — lệnh TPA_ROOM_DEPLOY đọc mô hình
    /// trước khi mở bảng và ghi kết quả sau khi đóng. Thiết lập nhớ trên máy (<c>ToolState</c> — lệnh ghi khi bấm Triển khai).
    /// </summary>
    public sealed class RoomDeployDialogViewModel : ObservableObject
    {
        private readonly RoomDeployInput _input;
        private readonly RoomDeploy _deploy;
        private readonly Room _room;
        private readonly Room _original;
        private readonly double _paperText;
        private readonly IRoomDeployPresetStore? _store;
        private readonly IRoomDeployFiles? _files;
        private readonly List<(string Id, string Name)> _templates;
        private readonly RoomDeployPresetSet _presets;
        private bool _loading;
        private RoomDeployDrawing? _drawing;
        private string _error = string.Empty;
        private string _status = string.Empty;
        private DeployChoice _layout;
        private bool _withSheet;
        private bool _buildWalls;
        private DeployChoice? _wallType;
        private string? _selectedPreset;
        private string _presetName = string.Empty;

        public RoomDeployDialogViewModel(RoomDeployInput input, RoomDeploy deploy, Room room, double paperTextHeight, bool isNew, bool needsWalls,
            IEnumerable<(string Id, string Name)> templates, IEnumerable<WallType> wallTypes, string currentWallTypeId, bool withSheet,
            IRoomDeployPresetStore? store = null, IRoomDeployFiles? files = null)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _deploy = (deploy ?? throw new ArgumentNullException(nameof(deploy))).Clone();
            _room = (room ?? throw new ArgumentNullException(nameof(room))).Clone();
            _original = room.Clone();
            _paperText = paperTextHeight > 0 ? paperTextHeight : 2.5;
            _store = store;
            _files = files;
            _templates = (templates ?? Enumerable.Empty<(string, string)>()).ToList();
            _presets = store?.Load() ?? new RoomDeployPresetSet();
            IsNew = isNew;
            NeedsWalls = needsWalls;
            _buildWalls = needsWalls;
            _withSheet = withSheet;

            Layouts = new[] { new DeployChoice(RoomDeployLayouts.Around, "Quanh mặt bằng"), new DeployChoice(RoomDeployLayouts.Row, "Hàng ngang") };
            _layout = Layouts.First(l => l.Id == _deploy.Layout);
            WallTypes = (wallTypes ?? Enumerable.Empty<WallType>())
                .Select(t => new DeployChoice(t.Id, (string.IsNullOrWhiteSpace(t.Code) ? "Tường" : t.Code) + " · " + t.Thickness.ToString("0", CultureInfo.InvariantCulture)))
                .ToList();
            _wallType = WallTypes.FirstOrDefault(t => t.Id == currentWallTypeId) ?? WallTypes.FirstOrDefault();

            RoomAnalysis analysis = RoomGeometry.Analyze(_input.Room.Points);
            EdgeChoices = analysis.Edges.Select(e => new DeployChoice(e.Index.ToString(CultureInfo.InvariantCulture), RoomDeployRules.EdgeLabel(e))).ToList();
            Summary = $"{RoomRules.Area(_room):0.00} m² · chu vi {RoomRules.Perimeter(_room):0.00} m · {ShapeText(analysis.Shape)}";
            Elevations = new ObservableCollection<DeployElevationRow>(
                RoomDeployRules.ResolveElevations(analysis, _deploy.Elevations).Select(e => new DeployElevationRow(e, EdgeChoices, Refresh)));
            PlanTemplates = new ObservableCollection<DeployTemplateRow>(_templates.Select(t => new DeployTemplateRow(t.Id, t.Name, _deploy.PlanTemplateIds.Contains(t.Id), Refresh)));
            Openings = new ObservableCollection<DeployOpeningRow>(_input.Openings.Select(o => new DeployOpeningRow(o, Refresh)));
            PresetNames = new ObservableCollection<string>(_presets.Presets.Select(p => p.Name));

            SavePresetCommand = new RelayCommand(SavePreset);
            DuplicatePresetCommand = new RelayCommand(DuplicatePreset, () => _selectedPreset != null);
            DeletePresetCommand = new RelayCommand(DeletePreset, () => _selectedPreset != null);
            DefaultPresetCommand = new RelayCommand(SetDefault, () => _selectedPreset != null);
            ImportPresetsCommand = new RelayCommand(ImportPresets, () => _store != null && _files != null);
            ExportPresetsCommand = new RelayCommand(ExportPresets, () => _store != null && _files != null && _presets.Presets.Count > 0);

            // Phòng mới + có mẫu mặc định → áp mẫu đó luôn.
            if (isNew && RoomDeployPresetRules.Find(_presets, _presets.DefaultName) is RoomDeployPreset preset)
            {
                ApplyPreset(preset);
            }
            else
            {
                _selectedPreset = PresetNames.FirstOrDefault(n => string.Equals(n, _deploy.Preset, StringComparison.OrdinalIgnoreCase));
                _presetName = _selectedPreset ?? RoomDeployPresetRules.SuggestName(_presets);
            }

            Refresh();
        }

        public bool IsNew { get; }

        /// <summary>Phòng chưa có tường quanh (polyline mới) → hiện nhóm Tường bao.</summary>
        public bool NeedsWalls { get; }

        public string OkText => IsNew ? "Triển khai" : "Cập nhật";

        public string Summary { get; }

        // ---------- Phòng ----------

        public string Number
        {
            get => _room.Number;
            set => SetRoom(() => _room.Number = (value ?? string.Empty).Trim());
        }

        public string RoomName
        {
            get => _room.Name;
            set => SetRoom(() => _room.Name = (value ?? string.Empty).Trim());
        }

        public double CeilingHeight
        {
            get => _room.CeilingHeight;
            set => SetRoom(() => _room.CeilingHeight = value > 0 ? value : _room.CeilingHeight);
        }

        public double FloorOffset
        {
            get => _room.FloorOffset;
            set => SetRoom(() => _room.FloorOffset = value);
        }

        public double FloorFinishThickness
        {
            get => _room.FloorFinishThickness;
            set => SetRoom(() => _room.FloorFinishThickness = Math.Max(0, value));
        }

        public double CeilingThickness
        {
            get => _room.CeilingThickness;
            set => SetRoom(() => _room.CeilingThickness = Math.Max(0, value));
        }

        // ---------- Mặt đứng / mặt bằng ----------

        public IReadOnlyList<DeployChoice> EdgeChoices { get; }

        public ObservableCollection<DeployElevationRow> Elevations { get; }

        public ObservableCollection<DeployTemplateRow> PlanTemplates { get; }

        public bool HasTemplates => PlanTemplates.Count > 0;

        public bool WithSheet
        {
            get => _withSheet;
            set => SetProperty(ref _withSheet, value);
        }

        // ---------- Hiển thị / bố trí ----------

        public bool ShowDims
        {
            get => _deploy.ShowDims;
            set => SetDeploy(() => _deploy.ShowDims = value);
        }

        public bool ShowLevels
        {
            get => _deploy.ShowLevels;
            set => SetDeploy(() => _deploy.ShowLevels = value);
        }

        public bool ShowTitles
        {
            get => _deploy.ShowTitles;
            set => SetDeploy(() => _deploy.ShowTitles = value);
        }

        public bool ShowOpeningCodes
        {
            get => _deploy.ShowOpeningCodes;
            set => SetDeploy(() => _deploy.ShowOpeningCodes = value);
        }

        public IReadOnlyList<DeployChoice> Layouts { get; }

        public DeployChoice Layout
        {
            get => _layout;
            set
            {
                if (value != null && SetProperty(ref _layout, value))
                {
                    _deploy.Layout = value.Id;
                    Refresh();
                }
            }
        }

        public double Scale
        {
            get => _deploy.Scale;
            set => SetDeploy(() => _deploy.Scale = value > 0 ? value : _deploy.Scale);
        }

        public double Gap
        {
            get => _deploy.Gap;
            set => SetDeploy(() => _deploy.Gap = Math.Max(0, value));
        }

        // ---------- Cửa / tường ----------

        public ObservableCollection<DeployOpeningRow> Openings { get; }

        public bool HasOpenings => Openings.Count > 0;

        public bool BuildWalls
        {
            get => _buildWalls;
            set => SetProperty(ref _buildWalls, value);
        }

        public IReadOnlyList<DeployChoice> WallTypes { get; }

        public DeployChoice? WallType
        {
            get => _wallType;
            set => SetProperty(ref _wallType, value);
        }

        // ---------- Mẫu (TK5) ----------

        public ObservableCollection<string> PresetNames { get; }

        public string? SelectedPreset
        {
            get => _selectedPreset;
            set
            {
                if (SetProperty(ref _selectedPreset, value) && !_loading && RoomDeployPresetRules.Find(_presets, value) is RoomDeployPreset preset)
                {
                    ApplyPreset(preset);
                }
            }
        }

        public string PresetName
        {
            get => _presetName;
            set => SetProperty(ref _presetName, value ?? string.Empty);
        }

        public bool IsDefaultPreset => _selectedPreset != null && string.Equals(_selectedPreset, _presets.DefaultName, StringComparison.OrdinalIgnoreCase);

        public ICommand SavePresetCommand { get; }

        public ICommand DuplicatePresetCommand { get; }

        public ICommand DeletePresetCommand { get; }

        public ICommand DefaultPresetCommand { get; }

        public ICommand ImportPresetsCommand { get; }

        public ICommand ExportPresetsCommand { get; }

        // ---------- Xem trước / chân bảng ----------

        public RoomDeployDrawing? Drawing
        {
            get => _drawing;
            private set => SetProperty(ref _drawing, value);
        }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        /// <summary>Dòng nhắc chân bảng (cảnh báo dựng hình / kết quả lưu mẫu).</summary>
        public string Status
        {
            get => _status;
            private set => SetProperty(ref _status, value);
        }

        /// <summary>Kết quả khi bấm Triển khai (null = còn lỗi).</summary>
        public RoomDeployDialogResult? TryBuild()
        {
            Refresh();
            if (Error.Length > 0)
            {
                return null;
            }

            if (Elevations.Any(e => e.Enabled && e.Name.Length == 0))
            {
                Error = "Mặt đứng đang bật cần có tên.";
                return null;
            }

            var result = new RoomDeployDialogResult
            {
                Deploy = CurrentDeploy(),
                Room = _room.Clone(),
                RoomChanged = RoomDiffers(),
                BuildWalls = NeedsWalls && _buildWalls,
                WallTypeId = _wallType?.Id ?? string.Empty,
                WithSheet = _withSheet,
                Drawing = Drawing,
            };
            result.ChangedOpenings.AddRange(Openings.Where(o => o.IsChanged));
            return result;
        }

        /// <summary>Thiết lập hiện tại của bộ (mặt đứng, kịch bản theo các ô).</summary>
        public RoomDeploy CurrentDeploy()
        {
            RoomDeploy deploy = _deploy.Clone();
            deploy.Elevations = Elevations.Select(r => new RoomDeployElevation
            {
                Name = r.Name,
                EdgeIndex = r.EdgeIndex,
                LookAngle = LookOf(r.EdgeIndex),
                Enabled = r.Enabled && r.EdgeIndex >= 0,
            }).ToList();
            deploy.PlanTemplateIds = PlanTemplates.Where(t => t.IsChecked).Select(t => t.Id).ToList();
            return deploy;
        }

        private double LookOf(int edgeIndex)
        {
            RoomAnalysis analysis = RoomGeometry.Analyze(_input.Room.Points);
            return edgeIndex >= 0 && edgeIndex < analysis.Edges.Count ? analysis.Edges[edgeIndex].Outward.Angle : 0;
        }

        /// <summary>Dựng lại xem trước theo các ô (phòng, cửa, bộ).</summary>
        public void Refresh()
        {
            if (_loading)
            {
                return;
            }

            try
            {
                Room model = _input.Room.Clone();
                model.Number = _room.Number;
                model.Name = _room.Name;
                model.CeilingHeight = _room.CeilingHeight;
                model.FloorOffset = _room.FloorOffset;
                model.FloorFinishThickness = _room.FloorFinishThickness;
                model.CeilingThickness = _room.CeilingThickness;
                var input = new RoomDeployInput
                {
                    Room = model,
                    Solids = _input.Solids,
                    Openings = Openings.Select(o => o.Preview()).ToList(),
                    UpperLevelElevation = _input.UpperLevelElevation,
                    WallMargin = _input.WallMargin,
                    LevelName = _input.LevelName,
                };
                RoomDeploy deploy = CurrentDeploy();
                RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, _paperText * deploy.Scale, _templates);
                Drawing = drawing;
                Error = string.Empty;
                Status = drawing.Warnings.FirstOrDefault() ?? string.Empty;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                Error = "Chưa dựng được hình: " + ex.Message;
            }
        }

        private bool RoomDiffers() =>
            _room.Number != _original.Number || _room.Name != _original.Name
            || Math.Abs(_room.CeilingHeight - _original.CeilingHeight) > 0.5 || Math.Abs(_room.FloorOffset - _original.FloorOffset) > 0.5
            || Math.Abs(_room.FloorFinishThickness - _original.FloorFinishThickness) > 0.5 || Math.Abs(_room.CeilingThickness - _original.CeilingThickness) > 0.5;

        private void SetRoom(Action change)
        {
            change();
            RaiseAll();
            Refresh();
        }

        private void SetDeploy(Action change)
        {
            change();
            RaiseAll();
            Refresh();
        }

        private void RaiseAll()
        {
            OnPropertyChanged(nameof(Number));
            OnPropertyChanged(nameof(RoomName));
            OnPropertyChanged(nameof(CeilingHeight));
            OnPropertyChanged(nameof(FloorOffset));
            OnPropertyChanged(nameof(FloorFinishThickness));
            OnPropertyChanged(nameof(CeilingThickness));
            OnPropertyChanged(nameof(ShowDims));
            OnPropertyChanged(nameof(ShowLevels));
            OnPropertyChanged(nameof(ShowTitles));
            OnPropertyChanged(nameof(ShowOpeningCodes));
            OnPropertyChanged(nameof(Scale));
            OnPropertyChanged(nameof(Gap));
        }

        // ---------- Mẫu ----------

        private void ApplyPreset(RoomDeployPreset preset)
        {
            _loading = true;
            try
            {
                RoomDeployPresetRules.Apply(preset, _deploy, _room, _templates);
                Layout = Layouts.First(l => l.Id == _deploy.Layout);
                foreach (DeployTemplateRow row in PlanTemplates)
                {
                    row.IsChecked = _deploy.PlanTemplateIds.Contains(row.Id);
                }

                WithSheet = preset.WithSheet;
                SetProperty(ref _selectedPreset, PresetNames.FirstOrDefault(n => string.Equals(n, preset.Name, StringComparison.OrdinalIgnoreCase)), nameof(SelectedPreset));
                PresetName = preset.Name;
            }
            finally
            {
                _loading = false;
            }

            RaiseAll();
            OnPropertyChanged(nameof(IsDefaultPreset));
            Refresh();
        }

        private void SavePreset()
        {
            string name = string.IsNullOrWhiteSpace(_presetName) ? RoomDeployPresetRules.SuggestName(_presets) : _presetName.Trim();
            bool renamed = _selectedPreset != null && !string.Equals(_selectedPreset, name, StringComparison.OrdinalIgnoreCase)
                && RoomDeployPresetRules.Find(_presets, name) is null;
            if (renamed)
            {
                RoomDeployPresetRules.Rename(_presets, _selectedPreset!, name); // sửa ô Tên rồi Lưu = đổi tên mẫu đang chọn
            }

            RoomDeployPresetRules.Save(_presets, RoomDeployPresetRules.FromDeploy(name, CurrentDeploy(), _room, _withSheet, _templates));
            Persist($"Đã lưu mẫu \"{name}\".", name);
        }

        private void DuplicatePreset()
        {
            if (_selectedPreset is null || RoomDeployPresetRules.Duplicate(_presets, _selectedPreset) is not RoomDeployPreset copy)
            {
                return;
            }

            Persist($"Đã nhân bản thành \"{copy.Name}\".", copy.Name);
        }

        private void DeletePreset()
        {
            if (_selectedPreset is null)
            {
                return;
            }

            string name = _selectedPreset;
            RoomDeployPresetRules.Delete(_presets, name);
            Persist($"Đã xóa mẫu \"{name}\".", null);
        }

        private void SetDefault()
        {
            if (_selectedPreset is null)
            {
                return;
            }

            _presets.DefaultName = IsDefaultPreset ? string.Empty : _selectedPreset;
            Persist(_presets.DefaultName.Length > 0 ? $"Phòng mới tự dùng mẫu \"{_presets.DefaultName}\"." : "Bỏ mẫu mặc định.", _selectedPreset);
        }

        private void ImportPresets()
        {
            string? path = _files?.PickImport();
            if (path is null || _store is null)
            {
                return;
            }

            try
            {
                int added = _store.Import(_presets, path);
                Persist($"Đã nhập {added} mẫu.", _selectedPreset, save: false);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không đọc được file mẫu: " + ex.Message;
            }
        }

        private void ExportPresets()
        {
            string? path = _files?.PickExport("mau-trien-khai-phong.json");
            if (path is null || _store is null)
            {
                return;
            }

            try
            {
                _store.Export(_presets, path);
                Status = $"Đã xuất {_presets.Presets.Count} mẫu.";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không ghi được file mẫu: " + ex.Message;
            }
        }

        private void Persist(string message, string? select, bool save = true)
        {
            try
            {
                if (save)
                {
                    _store?.Save(_presets);
                }
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không lưu được mẫu: " + ex.Message;
                return;
            }

            _loading = true;
            try
            {
                PresetNames.Clear();
                foreach (RoomDeployPreset preset in _presets.Presets)
                {
                    PresetNames.Add(preset.Name);
                }

                SetProperty(ref _selectedPreset, PresetNames.FirstOrDefault(n => string.Equals(n, select, StringComparison.OrdinalIgnoreCase)), nameof(SelectedPreset));
                PresetName = _selectedPreset ?? RoomDeployPresetRules.SuggestName(_presets);
            }
            finally
            {
                _loading = false;
            }

            OnPropertyChanged(nameof(IsDefaultPreset));
            Status = message;
            RelayCommand.RaiseCanExecuteChanged();
        }

        private static string ShapeText(RoomShape shape) => shape switch
        {
            RoomShape.Rectangle => "chữ nhật",
            RoomShape.Orthogonal => "nhiều cạnh vuông góc",
            RoomShape.Curved => "có cạnh cong",
            _ => "đa giác",
        };
    }
}
