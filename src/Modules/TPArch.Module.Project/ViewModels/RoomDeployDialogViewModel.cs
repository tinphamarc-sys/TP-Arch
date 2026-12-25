using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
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

    /// <summary>Một dòng mặt cắt: bật / tên / cạnh nhìn + bật tắt riêng (dim, cửa, dầm, trần — TK7).</summary>
    public sealed class DeployElevationRow : ObservableObject
    {
        private readonly Action _changed;
        private bool _enabled;
        private string _name;
        private DeployChoice? _edge;
        private bool _showDims;
        private bool _showOpenings;
        private bool _showBeams;
        private bool _showCeiling;

        public DeployElevationRow(RoomDeployElevation source, IReadOnlyList<DeployChoice> edges, Action changed)
        {
            _changed = changed;
            _enabled = source.Enabled;
            _name = source.Name;
            _showDims = source.ShowDims;
            _showOpenings = source.ShowOpenings;
            _showBeams = source.ShowBeams;
            _showCeiling = source.ShowCeiling;
            Edges = edges;
            _edge = edges.FirstOrDefault(e => e.Id == source.EdgeIndex.ToString(CultureInfo.InvariantCulture)) ?? edges.FirstOrDefault();
        }

        public IReadOnlyList<DeployChoice> Edges { get; }

        public bool Enabled
        {
            get => _enabled;
            set => Set(ref _enabled, value);
        }

        public string Name
        {
            get => _name;
            set => Set(ref _name, (value ?? string.Empty).Trim());
        }

        public DeployChoice? Edge
        {
            get => _edge;
            set => Set(ref _edge, value);
        }

        public bool ShowDims
        {
            get => _showDims;
            set => Set(ref _showDims, value);
        }

        public bool ShowOpenings
        {
            get => _showOpenings;
            set => Set(ref _showOpenings, value);
        }

        public bool ShowBeams
        {
            get => _showBeams;
            set => Set(ref _showBeams, value);
        }

        public bool ShowCeiling
        {
            get => _showCeiling;
            set => Set(ref _showCeiling, value);
        }

        public int EdgeIndex => _edge is null ? -1 : int.Parse(_edge.Id, CultureInfo.InvariantCulture);

        public RoomDeployElevation ToElevation(double lookAngle) => new RoomDeployElevation
        {
            Name = Name,
            EdgeIndex = EdgeIndex,
            LookAngle = lookAngle,
            Enabled = Enabled && EdgeIndex >= 0,
            ShowDims = ShowDims,
            ShowOpenings = ShowOpenings,
            ShowBeams = ShowBeams,
            ShowCeiling = ShowCeiling,
        };

        private void Set<T>(ref T field, T value)
        {
            if (SetProperty(ref field, value))
            {
                _changed();
            }
        }
    }

    /// <summary>Một lớp cấu tạo sàn / trần (TK7): tên, vật liệu, dày.</summary>
    public sealed class DeployLayerRow : ObservableObject
    {
        private readonly Action _changed;
        private string _name;
        private DeployChoice? _material;
        private double _thickness;

        public DeployLayerRow(ConstructionLayer source, IReadOnlyList<DeployChoice> materials, Action changed)
        {
            _changed = changed;
            _name = source.Name;
            _thickness = source.Thickness;
            Materials = materials;
            _material = materials.FirstOrDefault(m => string.Equals(m.Id, source.MaterialId, StringComparison.OrdinalIgnoreCase));
        }

        public IReadOnlyList<DeployChoice> Materials { get; }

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

        public DeployChoice? Material
        {
            get => _material;
            set
            {
                if (SetProperty(ref _material, value))
                {
                    _changed();
                }
            }
        }

        public double Thickness
        {
            get => _thickness;
            set
            {
                if (value > 0 && SetProperty(ref _thickness, value))
                {
                    _changed();
                }
            }
        }

        public ConstructionLayer ToLayer() => new ConstructionLayer(Name.Length > 0 ? Name : (Material?.Text ?? "Lớp"), Material?.Id ?? string.Empty, Thickness);
    }

    /// <summary>Một hình được chọn có viền bao (TK11).</summary>
    public sealed class DeployFrameTargetRow : ObservableObject
    {
        private readonly Action _changed;
        private bool _checked;

        public DeployFrameTargetRow(string key, string name, bool isChecked, Action changed)
        {
            Key = key;
            Name = name;
            _checked = isChecked;
            _changed = changed;
        }

        public string Key { get; }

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
        private (double Width, double Height, double Sill) _applied;

        public DeployOpeningRow(RoomOpening source, Action changed)
        {
            Source = source;
            _width = source.Width;
            _height = source.Height;
            _sill = source.Sill;
            _applied = (_width, _height, _sill);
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

        /// <summary>Số vừa gõ chưa ghi vào mô hình (so với lần áp trước — cửa đã sửa một lần không bị ghi lại mỗi khi đổi ô khác).</summary>
        public bool IsChanged => Math.Abs(_width - _applied.Width) > 0.5 || Math.Abs(_height - _applied.Height) > 0.5 || Math.Abs(_sill - _applied.Sill) > 0.5;

        /// <summary>Mô hình đã nhận số đang hiện.</summary>
        public void MarkApplied() => _applied = (_width, _height, _sill);

        /// <summary>Mô hình không nhận được → ô về số lần áp trước (không báo đổi: không gửi lệnh áp lần nữa).</summary>
        public void Revert()
        {
            (_width, _height, _sill) = _applied;
            OnPropertyChanged(nameof(Width));
            OnPropertyChanged(nameof(Height));
            OnPropertyChanged(nameof(Sill));
        }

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

        /// <summary>⟳ vẽ lại cả nét người dùng đã sửa tay (TK6).</summary>
        public bool DiscardEdits { get; set; }

        public RoomDeployDrawing? Drawing { get; set; }
    }

    /// <summary>Hộp chọn file của bảng (mở thư mục lần trước — nguyên tắc 13); giả được trong test.</summary>
    public interface IRoomDeployFiles
    {
        string? PickImport();

        string? PickExport(string suggestedName);
    }

    /// <summary>
    /// Bảng Triển khai phòng (TK3–TK5, làm lại TK7–TK12 theo review 02/11; spec docs/specs/project/room-deploy.md): trái = các nhóm Mẫu · Phòng · Cấu tạo sàn / trần ·
    /// Mặt cắt A–D (mỗi mặt bật tắt riêng) · Mặt bằng thêm · Hiển thị · Khổ giấy · Viền bao · Cửa · Mô hình (tường / dầm / nội thất — chỉ xem) · Tường bao; giữa = xem trước
    /// dựng bằng Core <see cref="RoomDeployRules.Build"/> (đổi ô → vẽ lại ngay; bấm cấu kiện → tô sáng + dòng thông tin). Không gọi AutoCAD — lệnh TPA_ROOM_DEPLOY đọc mô hình
    /// trước khi mở bảng và ghi kết quả sau khi đóng. Mô hình thiếu cấu tạo → điền mặc định ⚙ Tiêu chuẩn, ghi vào phòng khi bấm Triển khai (người dùng chốt 02/11).
    /// </summary>
    public sealed class RoomDeployDialogViewModel : ObservableObject
    {
        private static readonly int[] LineWeightValues = { 9, 13, 18, 25, 35, 50, 70 };

        private readonly RoomDeployInput _input;
        private readonly RoomDeploy _deploy;
        private readonly Room _room;
        private readonly Room _original;
        private readonly double _paperText;
        private readonly IRoomDeployPresetStore? _store;
        private readonly IRoomDeployFiles? _files;
        private readonly List<(string Id, string Name)> _templates;
        private readonly RoomDeployPresetSet _presets;

        /// <summary>Ô viền theo DÒNG mặt cắt (không theo tên): đổi tên mặt cắt không mất dấu chọn.</summary>
        private readonly Dictionary<DeployElevationRow, DeployFrameTargetRow> _frameRows = new Dictionary<DeployElevationRow, DeployFrameTargetRow>();

        /// <summary>Tên các mặt cắt lần áp trước (cùng thứ tự) — mặt cắt tắt nhận lại tên cũ khi bị lấy tên.</summary>
        private List<string> _appliedNames = new List<string>();
        private bool _loading;
        private RoomDeployDrawing? _drawing;
        private string _error = string.Empty;
        private string _status = string.Empty;
        private DeployChoice _layout;
        private bool _withSheet;
        private bool _buildWalls;
        private bool _discardEdits;
        private DeployChoice? _wallType;
        private string? _selectedPreset;
        private string _presetName = string.Empty;
        private string _presetRoomName = string.Empty;
        private string? _selectedSource;

        public RoomDeployDialogViewModel(RoomDeployInput input, RoomDeploy deploy, Room room, double paperTextHeight, bool isNew, bool needsWalls,
            IEnumerable<(string Id, string Name)> templates, IEnumerable<WallType> wallTypes, string currentWallTypeId, bool withSheet,
            IRoomDeployPresetStore? store = null, IRoomDeployFiles? files = null, ConstructionSettings? construction = null, bool presetToRoom = true)
        {
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _deploy = (deploy ?? throw new ArgumentNullException(nameof(deploy))).Clone();
            _room = (room ?? throw new ArgumentNullException(nameof(room))).Clone();
            _original = room.Clone();
            ConstructionFilled = RoomRules.FillConstruction(_room, construction ?? input.Construction);
            _paperText = paperTextHeight > 0 ? paperTextHeight : 2.5;
            _store = store;
            _files = files;
            _templates = (templates ?? Enumerable.Empty<(string, string)>()).ToList();
            _presets = store?.Load() ?? new RoomDeployPresetSet();
            IsNew = isNew;
            NeedsWalls = needsWalls;
            _buildWalls = needsWalls;
            _withSheet = withSheet;

            Layouts = new[]
            {
                new DeployChoice(RoomDeployLayouts.Around, "Quanh mặt bằng"),
                new DeployChoice(RoomDeployLayouts.Row, "Hàng ngang"),
                new DeployChoice(RoomDeployLayouts.Grid, "Lưới 2 cột"),
            };
            _layout = Layouts.First(l => l.Id == RoomDeployLayouts.Normalize(_deploy.Layout));
            Papers = new[] { new DeployChoice(string.Empty, "Tự chọn") }.Concat(SheetPapers.All.Select(p => new DeployChoice(p, p))).ToList();
            Orientations = new[] { new DeployChoice("1", "Ngang"), new DeployChoice("0", "Dọc") };
            FrameStyles = new[]
            {
                new DeployChoice(DeployFrameStyles.None, "Không"),
                new DeployChoice(DeployFrameStyles.Rect, "Vuông góc"),
                new DeployChoice(DeployFrameStyles.Rounded, "Bo góc"),
            };
            FrameLinetypes = new[]
            {
                new DeployChoice("DASHED", "Nét đứt"),
                new DeployChoice("HIDDEN", "Nét khuất"),
                new DeployChoice("CENTER", "Chấm gạch"),
                new DeployChoice("CONTINUOUS", "Nét liền"),
            };
            LineWeights = LineWeightValues.Select(w => new DeployChoice(w.ToString(CultureInfo.InvariantCulture), (w / 100.0).ToString("0.00", CultureInfo.InvariantCulture))).ToList();
            WallTypes = (wallTypes ?? Enumerable.Empty<WallType>())
                .Select(t => new DeployChoice(t.Id, (string.IsNullOrWhiteSpace(t.Code) ? "Tường" : t.Code) + " · " + t.Thickness.ToString("0", CultureInfo.InvariantCulture)))
                .ToList();
            _wallType = WallTypes.FirstOrDefault(t => t.Id == currentWallTypeId) ?? WallTypes.FirstOrDefault();
            MaterialChoices = (_input.Materials ?? new List<MaterialDefinition>())
                .Select(m => new DeployChoice(m.Id, string.IsNullOrWhiteSpace(m.Name) ? m.Id : m.Name)).ToList();

            RoomAnalysis analysis = RoomGeometry.Analyze(_input.Room.Points);
            EdgeChoices = analysis.Edges.Select(e => new DeployChoice(e.Index.ToString(CultureInfo.InvariantCulture), RoomDeployRules.EdgeLabel(e))).ToList();
            Summary = $"{RoomRules.Area(_room):0.00} m² · chu vi {RoomRules.Perimeter(_room):0.00} m · {ShapeText(analysis.Shape)}";
            Elevations = new ObservableCollection<DeployElevationRow>(
                RoomDeployRules.ResolveElevations(analysis, _deploy.Elevations).Select(e => new DeployElevationRow(e, EdgeChoices, Refresh)));
            PlanTemplates = new ObservableCollection<DeployTemplateRow>(_templates.Select(t => new DeployTemplateRow(t.Id, t.Name, _deploy.PlanTemplateIds.Contains(t.Id), Refresh)));
            Openings = new ObservableCollection<DeployOpeningRow>(_input.Openings.Select(o => new DeployOpeningRow(o, Refresh)));
            FloorLayers = new ObservableCollection<DeployLayerRow>();
            CeilingLayers = new ObservableCollection<DeployLayerRow>();
            FrameTargets = new ObservableCollection<DeployFrameTargetRow>();
            LoadLayers();
            PresetNames = new ObservableCollection<string>(_presets.Presets.Select(p => p.Name));
            ModelSummary = DescribeModel();

            SavePresetCommand = new RelayCommand(SavePreset);
            DuplicatePresetCommand = new RelayCommand(DuplicatePreset, () => _selectedPreset != null);
            DeletePresetCommand = new RelayCommand(DeletePreset, () => _selectedPreset != null);
            DefaultPresetCommand = new RelayCommand(SetDefault, () => _selectedPreset != null);
            ImportPresetsCommand = new RelayCommand(ImportPresets, () => _store != null && _files != null);
            ExportPresetsCommand = new RelayCommand(ExportPresets, () => _store != null && _files != null && _presets.Presets.Count > 0);
            AddFloorLayerCommand = new RelayCommand(() => AddLayer(FloorLayers));
            AddCeilingLayerCommand = new RelayCommand(() => AddLayer(CeilingLayers));
            RemoveLayerCommand = new RelayCommand(p => RemoveLayer(p as DeployLayerRow));
            RedrawAllCommand = new RelayCommand(RedrawAll);
            _appliedNames = Elevations.Select(e => e.Name).ToList();

            // Bộ mới + có mẫu đang dùng → áp mẫu đó luôn (presetToRoom = false: chỉ thiết lập bộ, giữ thông số phòng có sẵn — triển khai không bảng, workflow v2).
            if (isNew && RoomDeployPresetRules.Find(_presets, _presets.DefaultName) is RoomDeployPreset preset)
            {
                ApplyPreset(preset, presetToRoom);
            }
            else
            {
                _selectedPreset = PresetNames.FirstOrDefault(n => string.Equals(n, _deploy.Preset, StringComparison.OrdinalIgnoreCase));
                _presetName = _selectedPreset ?? RoomDeployPresetRules.SuggestName(_presets);
                _presetRoomName = RoomDeployPresetRules.Find(_presets, _selectedPreset)?.RoomName ?? string.Empty;
            }

            Refresh();
        }

        public bool IsNew { get; }

        /// <summary>Đang cập nhật bộ có sẵn (hiện nút "Vẽ lại cả nét sửa tay").</summary>
        public bool IsUpdate => !IsNew;

        /// <summary>Phòng chưa có tường quanh (polyline mới) → hiện nhóm Tường bao.</summary>
        public bool NeedsWalls { get; }

        /// <summary>Đã điền cấu tạo mặc định ⚙ Tiêu chuẩn (phòng chưa có) — ghi vào phòng khi bấm Triển khai.</summary>
        public bool ConstructionFilled { get; }

        public string OkText => IsNew ? "Triển khai" : "Cập nhật";

        public string Summary { get; }

        /// <summary>Tường / dầm / đồ quanh phòng (chỉ xem — sửa ở tab của cấu kiện).</summary>
        public string ModelSummary { get; }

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

        // ---------- Cấu tạo (TK7) ----------

        public IReadOnlyList<DeployChoice> MaterialChoices { get; }

        public ObservableCollection<DeployLayerRow> FloorLayers { get; }

        public ObservableCollection<DeployLayerRow> CeilingLayers { get; }

        public double SlabThickness
        {
            get => _room.SlabThickness;
            set => SetRoom(() => _room.SlabThickness = Math.Max(0, value));
        }

        public double CorniceHeight
        {
            get => _room.CorniceHeight;
            set => SetRoom(() => _room.CorniceHeight = Math.Max(0, value));
        }

        public string FloorTotal => $"Tổng {FloorLayers.Sum(l => l.Thickness):0} mm";

        public string CeilingTotal => $"Tổng {CeilingLayers.Sum(l => l.Thickness):0} mm";

        public ICommand AddFloorLayerCommand { get; }

        public ICommand AddCeilingLayerCommand { get; }

        public ICommand RemoveLayerCommand { get; }

        // ---------- Mặt cắt / mặt bằng ----------

        public IReadOnlyList<DeployChoice> EdgeChoices { get; }

        public ObservableCollection<DeployElevationRow> Elevations { get; }

        public ObservableCollection<DeployTemplateRow> PlanTemplates { get; }

        public bool HasTemplates => PlanTemplates.Count > 0;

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

        // ---------- Khổ giấy (TK11) ----------

        public IReadOnlyList<DeployChoice> Papers { get; }

        public DeployChoice Paper
        {
            get => Papers.FirstOrDefault(p => p.Id == SheetPapers.Normalize(_deploy.Paper)) ?? Papers[0];
            set => SetDeploy(() => _deploy.Paper = SheetPapers.Normalize(value?.Id)); // Tự + khổ "Tự chọn" = khổ chuẩn A3 (B6a)
        }

        public IReadOnlyList<DeployChoice> Orientations { get; }

        public DeployChoice Orientation
        {
            get => _deploy.Landscape ? Orientations[0] : Orientations[1];
            set => SetDeploy(() => _deploy.Landscape = value is null || value.Id == "1");
        }

        /// <summary>Tự chọn tỷ lệ chung chi tiết nhất mà mọi hình vừa khổ chuẩn (khổ chọn; "Tự chọn" = A3) — B6a, người dùng chốt 16/11.</summary>
        public bool AutoScale
        {
            get => _deploy.AutoScale;
            set => SetDeploy(() => _deploy.AutoScale = value);
        }

        public bool HasPaper => _deploy.Paper.Length > 0;

        public bool ScaleEditable => !_deploy.AutoScale;

        public bool WithSheet
        {
            get => _withSheet;
            set => SetProperty(ref _withSheet, value);
        }

        /// <summary>Khổ / tỷ lệ dùng thật + vừa hay vượt (chữ mờ dưới nhóm Khổ giấy).</summary>
        public string SheetText
        {
            get
            {
                if (_drawing != null && _drawing.Sheets.Count > 0)
                {
                    IEnumerable<string> parts = _drawing.Sheets.Zip(_drawing.Views, (x, v) =>
                        $"{(v.Key == "plan" ? "MB" : v.Key)} {x.PlacePaper} 1:{v.Scale:0}{(x.Fits ? string.Empty : x.PlacePaper == x.Paper ? " (tràn khung)" : " (đổi khổ)")}");
                    return $"{_drawing.Sheets.Count} khung · " + string.Join(" · ", parts);
                }

                if (_drawing is null || _drawing.Sheet.Paper.Length == 0)
                {
                    return string.Empty;
                }

                DeploySheet sheet = _drawing.Sheet;
                return $"{sheet.Paper} {(sheet.Landscape ? "ngang" : "dọc")} · 1:{sheet.Scale:0} · nội dung {sheet.ContentWidth:0}×{sheet.ContentHeight:0} mm giấy · "
                    + (sheet.Fits ? "vừa khổ"
                        : sheet.SuggestedPaper.Length == 0 ? "VƯỢT KHỔ A0"
                        : sheet.KeepChosen ? $"KHÔNG ĐỦ — hình tràn khung, nên chọn {sheet.SuggestedPaper} {(sheet.SuggestedLandscape ? "ngang" : "dọc")}"
                        : $"KHÔNG ĐỦ — khung sẽ dùng {sheet.SuggestedPaper} {(sheet.SuggestedLandscape ? "ngang" : "dọc")}")
                    + (_drawing.Layout != RoomDeployLayouts.Normalize(_deploy.Layout) ? $" · bố trí {RoomDeployRules.LayoutName(_drawing.Layout)}" : string.Empty);
            }
        }

        // ---------- Viền bao (TK11) ----------

        public IReadOnlyList<DeployChoice> FrameStyles { get; }

        public DeployChoice FrameStyle
        {
            get => FrameStyles.FirstOrDefault(f => f.Id == DeployFrameStyles.Normalize(_deploy.Frame.Style)) ?? FrameStyles[0];
            set => SetDeploy(() => _deploy.Frame.Style = DeployFrameStyles.Normalize(value?.Id));
        }

        public bool HasFrame => _deploy.Frame.Enabled;

        public bool IsRoundedFrame => _deploy.Frame.Style == DeployFrameStyles.Rounded;

        public IReadOnlyList<DeployChoice> FrameLinetypes { get; }

        public DeployChoice? FrameLinetype
        {
            get => FrameLinetypes.FirstOrDefault(l => string.Equals(l.Id, _deploy.Frame.Linetype, StringComparison.OrdinalIgnoreCase)) ?? FrameLinetypes[0];
            set => SetDeploy(() => _deploy.Frame.Linetype = value?.Id ?? "DASHED");
        }

        /// <summary>Khoảng viền → hình (mm giấy, nhân tỷ lệ từng hình — TK13).</summary>
        public double FrameOffset
        {
            get => _deploy.Frame.OffsetPaper;
            set => SetDeploy(() => _deploy.Frame.OffsetPaper = Math.Max(0, value));
        }

        /// <summary>Bán kính bo góc (mm giấy).</summary>
        public double FrameRadius
        {
            get => _deploy.Frame.RadiusPaper;
            set => SetDeploy(() => _deploy.Frame.RadiusPaper = Math.Max(0, value));
        }

        /// <summary>Bề dày nét viền = global width (mm giấy).</summary>
        public double FrameWidth
        {
            get => _deploy.Frame.Width;
            set => SetDeploy(() => _deploy.Frame.Width = Math.Max(0, value));
        }

        /// <summary>Mỗi hình một khung giấy (TK13, mặc định bật).</summary>
        public bool SheetPerView
        {
            get => _deploy.SheetPerView;
            set => SetDeploy(() => _deploy.SheetPerView = value);
        }

        /// <summary>Bố trí chỉ có nghĩa khi gộp một khung.</summary>
        public bool LayoutEditable => !_deploy.SheetPerView;

        public string FrameLayer
        {
            get => _deploy.Frame.Layer;
            set => SetDeploy(() => _deploy.Frame.Layer = string.IsNullOrWhiteSpace(value) ? DeployFrameSettings.DefaultLayer : value.Trim());
        }

        public int FrameColor
        {
            get => _deploy.Frame.Color;
            set => SetDeploy(() => _deploy.Frame.Color = value >= 1 && value <= 255 ? value : _deploy.Frame.Color);
        }

        public IReadOnlyList<DeployChoice> LineWeights { get; }

        public DeployChoice? FrameLineWeight
        {
            get => LineWeights.FirstOrDefault(w => w.Id == _deploy.Frame.LineWeight.ToString(CultureInfo.InvariantCulture)) ?? LineWeights[2];
            set => SetDeploy(() => _deploy.Frame.LineWeight = value is null ? 18 : int.Parse(value.Id, CultureInfo.InvariantCulture));
        }

        public double FrameLinetypeScale
        {
            get => _deploy.Frame.LinetypeScale;
            set => SetDeploy(() => _deploy.Frame.LinetypeScale = Math.Max(0, value));
        }

        /// <summary>Hình có viền (mặt bằng + từng mặt cắt / mặt bằng thêm).</summary>
        public ObservableCollection<DeployFrameTargetRow> FrameTargets { get; }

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

        /// <summary>
        /// Nút "Vẽ lại cả nét sửa tay": áp ngay MỘT lần rồi thôi. Trước 24/12 là ô tick — tick không làm gì, tới lần đổi ô sau mới chạy và cứ thế xóa nét sửa tay ở mọi lần đổi tiếp theo.
        /// </summary>
        public ICommand RedrawAllCommand { get; }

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

        /// <summary>Tên phòng mới của mẫu (workflow v2: bấm vào chỗ chưa có phòng → phòng tên này; trống = "Phòng"). Lưu cùng mẫu.</summary>
        public string PresetRoomName
        {
            get => _presetRoomName;
            set => SetProperty(ref _presetRoomName, value ?? string.Empty);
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
            private set
            {
                if (SetProperty(ref _drawing, value))
                {
                    OnPropertyChanged(nameof(SheetText));
                    OnPropertyChanged(nameof(SelectedInfo));
                }
            }
        }

        /// <summary>Cấu kiện đang chọn trên xem trước (mã nguồn; "edge:&lt;n&gt;" = cạnh / mặt cắt) — xem trước tô sáng mọi hình của nó.</summary>
        public string? SelectedSource
        {
            get => _selectedSource;
            set
            {
                if (SetProperty(ref _selectedSource, value))
                {
                    OnPropertyChanged(nameof(SelectedInfo));
                }
            }
        }

        /// <summary>Dòng thông tin cấu kiện đang chọn (mã, rộng, cao, bậu…).</summary>
        public string SelectedInfo
        {
            get
            {
                if (string.IsNullOrEmpty(_selectedSource) || _drawing is null)
                {
                    return "Bấm một cấu kiện để xem thông tin · lăn chuột = phóng · kéo = dời · bấm đúp = vừa khung";
                }

                if (_drawing.Sources.TryGetValue(_selectedSource!, out string? text))
                {
                    return text;
                }

                RoomViewDrawing? view = _drawing.Views.FirstOrDefault(v => "edge:" + v.EdgeIndex.ToString(CultureInfo.InvariantCulture) == _selectedSource && v.Kind == RoomViewDrawing.ElevationKind);
                return view != null ? $"{view.Title} — nhìn vào cạnh {view.EdgeIndex + 1} trên mặt bằng" : string.Empty;
            }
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
        /// <summary>Bỏ chọn các mặt bằng kịch bản <paramref name="ids"/> (vẫn hiện trong bảng, người dùng tích lại được).</summary>
        public void UncheckTemplates(IEnumerable<string> ids)
        {
            var drop = new HashSet<string>(ids ?? Enumerable.Empty<string>());
            foreach (DeployTemplateRow row in PlanTemplates.Where(r => r.IsChecked && drop.Contains(r.Id)))
            {
                row.IsChecked = false;
            }
        }

        public RoomDeployDialogResult? TryBuild()
        {
            bool discardEdits = _discardEdits;
            _discardEdits = false; // một lần, kể cả khi lần này còn lỗi
            SwapTakenNames();
            Refresh();
            if (Error.Length > 0)
            {
                return null;
            }

            if (Elevations.Any(e => e.Enabled && e.Name.Length == 0))
            {
                Error = "Mặt cắt đang bật cần có tên.";
                return null;
            }

            if (Elevations.Where(e => e.Enabled).GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            {
                Error = "Hai mặt cắt trùng tên.";
                return null;
            }

            Room room = CurrentRoom();
            var result = new RoomDeployDialogResult
            {
                Deploy = CurrentDeploy(),
                Room = room,
                RoomChanged = JsonCodec.Serialize(room) != JsonCodec.Serialize(_original),
                BuildWalls = NeedsWalls && _buildWalls,
                WallTypeId = _wallType?.Id ?? string.Empty,
                WithSheet = _withSheet,
                DiscardEdits = !IsNew && discardEdits,
                Drawing = Drawing,
            };
            result.ChangedOpenings.AddRange(Openings.Where(o => o.IsChanged));
            return result;
        }

        /// <summary>Bộ đã nhận tên mặt cắt đang hiện (cửa: từng dòng tự ghi nhận — <see cref="DeployOpeningRow.MarkApplied"/>).</summary>
        public void MarkApplied() => _appliedNames = Elevations.Select(e => e.Name).ToList();

        private void RedrawAll()
        {
            _discardEdits = true;
            Refresh(); // dựng được → báo Edited → lệnh áp
            if (Error.Length > 0)
            {
                _discardEdits = false;
            }
        }

        /// <summary>Mặt cắt đang bật lấy tên của mặt cắt đang tắt → mặt cắt tắt nhận tên cũ (hai mặt cắt cùng tên thì bật lại là lẫn chỗ, lẫn khung).</summary>
        private void SwapTakenNames()
        {
            List<string> names = DeployPanelEdits.SwapTakenNames(_appliedNames, Elevations.Select(e => (e.Name, e.Enabled)).ToList());
            bool loading = _loading;
            _loading = true;
            try
            {
                for (int i = 0; i < names.Count; i++)
                {
                    Elevations[i].Name = names[i];
                }
            }
            finally
            {
                _loading = loading;
            }
        }

        /// <summary>Thiết lập hiện tại của bộ (mặt cắt, kịch bản, viền theo các ô).</summary>
        public RoomDeploy CurrentDeploy()
        {
            RoomDeploy deploy = _deploy.Clone();
            RoomAnalysis analysis = RoomGeometry.Analyze(_input.Room.Points);
            deploy.Elevations = Elevations.Select(r => r.ToElevation(LookOf(analysis, r.EdgeIndex))).ToList();
            deploy.PlanTemplateIds = PlanTemplates.Where(t => t.IsChecked).Select(t => t.Id).ToList();
            List<string> keys = FrameTargets.Where(t => t.IsChecked).Select(t => t.Key).ToList();
            deploy.Frame.Targets = keys.Count == FrameTargets.Count ? new List<string>() : keys; // tất cả = danh sách rỗng (hình thêm sau cũng có viền)
            return deploy;
        }

        /// <summary>Phòng theo các ô (cấu tạo từ các dòng lớp).</summary>
        public Room CurrentRoom()
        {
            Room room = _room.Clone();
            room.FloorLayers = FloorLayers.Select(l => l.ToLayer()).ToList();
            room.CeilingLayers = CeilingLayers.Select(l => l.ToLayer()).ToList();
            RoomRules.SyncLayers(room);
            return room;
        }

        private static double LookOf(RoomAnalysis analysis, int edgeIndex) =>
            edgeIndex >= 0 && edgeIndex < analysis.Edges.Count ? analysis.Edges[edgeIndex].Outward.Angle : 0;

        /// <summary>
        /// Panel "Thiết lập bộ" (V6-8): bật thì mỗi lần dựng lại thành công (đổi ô) báo <see cref="Edited"/> để host gửi lệnh áp lên bản vẽ. Tắt (mặc định) = dùng một lần trong lệnh.
        /// </summary>
        public bool Live { get; set; }

        /// <summary>Đã đổi một ô và dựng lại được (chỉ khi <see cref="Live"/>).</summary>
        public event EventHandler? Edited;

        /// <summary>Dựng lại xem trước theo các ô (phòng, cấu tạo, cửa, bộ).</summary>
        public void Refresh()
        {
            if (_loading)
            {
                return;
            }

            try
            {
                SyncFrameTargets();
                Room current = CurrentRoom();
                Room model = _input.Room.Clone();
                model.Number = current.Number;
                model.Name = current.Name;
                model.CeilingHeight = current.CeilingHeight;
                model.FloorOffset = current.FloorOffset;
                model.FloorLayers = current.FloorLayers;
                model.CeilingLayers = current.CeilingLayers;
                model.SlabThickness = current.SlabThickness;
                model.SkirtingHeight = current.SkirtingHeight;
                model.CorniceHeight = current.CorniceHeight;
                model.FloorFinishThickness = current.FloorFinishThickness;
                model.CeilingThickness = current.CeilingThickness;
                var input = new RoomDeployInput
                {
                    Room = model,
                    Solids = _input.Solids,
                    Openings = Openings.Select(o => o.Preview()).ToList(),
                    Walls = _input.Walls,
                    Furniture = _input.Furniture,
                    Materials = _input.Materials,
                    Construction = _input.Construction,
                    Lintel = _input.Lintel,
                    Grid = _input.Grid,
                    SymbolOf = _input.SymbolOf,
                    UpperLevelElevation = _input.UpperLevelElevation,
                    WallMargin = _input.WallMargin,
                    CutPoint = _input.CutPoint, // cắt qua chỗ ký hiệu hướng nhìn (27/11)
                    LevelName = _input.LevelName,
                };
                RoomDeploy deploy = CurrentDeploy();
                RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, _templates, _paperText);
                Drawing = drawing;
                Error = string.Empty;
                Status = drawing.Warnings.FirstOrDefault()
                    ?? (ConstructionFilled ? "Cấu tạo sàn / trần lấy mặc định ⚙ Tiêu chuẩn — sửa được, lưu vào phòng khi triển khai." : string.Empty);
                OnPropertyChanged(nameof(FloorTotal));
                OnPropertyChanged(nameof(CeilingTotal));
                if (_deploy.AutoScale && Math.Abs(drawing.Scale - _deploy.Scale) > 1e-6)
                {
                    _deploy.Scale = drawing.Scale;
                    OnPropertyChanged(nameof(Scale));
                }

                if (Live)
                {
                    Edited?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                Error = "Chưa dựng được hình: " + ex.Message;
            }
        }

        private void LoadLayers()
        {
            FloorLayers.Clear();
            foreach (ConstructionLayer layer in _room.FloorLayers)
            {
                FloorLayers.Add(new DeployLayerRow(layer, MaterialChoices, Refresh));
            }

            CeilingLayers.Clear();
            foreach (ConstructionLayer layer in _room.CeilingLayers)
            {
                CeilingLayers.Add(new DeployLayerRow(layer, MaterialChoices, Refresh));
            }
        }

        private void AddLayer(ObservableCollection<DeployLayerRow> rows)
        {
            rows.Add(new DeployLayerRow(new ConstructionLayer("Lớp mới", MaterialChoices.FirstOrDefault()?.Id ?? string.Empty, 10), MaterialChoices, Refresh));
            Refresh();
        }

        private void RemoveLayer(DeployLayerRow? row)
        {
            if (row != null && (FloorLayers.Remove(row) || CeilingLayers.Remove(row)))
            {
                Refresh();
            }
        }

        /// <summary>Danh sách hình chọn viền theo các hình đang có (giữ dấu chọn theo khóa).</summary>
        private void SyncFrameTargets()
        {
            // Mặt bằng (và mặt bằng kịch bản) không còn viền bao toàn hình: viền = nét đứt tại đường bao cắt, như mặt bằng gốc (24/11).
            List<DeployElevationRow> wanted = Elevations.Where(e => e.Enabled && e.Name.Length > 0).ToList();
            if (wanted.Select(w => w.Name).SequenceEqual(FrameTargets.Select(t => t.Key)))
            {
                return;
            }

            List<string> targets = _deploy.Frame.Targets;
            FrameTargets.Clear();
            foreach (DeployElevationRow row in wanted)
            {
                bool on = _frameRows.TryGetValue(row, out DeployFrameTargetRow? old) ? old.IsChecked : targets.Count == 0 || targets.Contains(row.Name, StringComparer.OrdinalIgnoreCase);
                var target = new DeployFrameTargetRow(row.Name, "Mặt cắt " + row.Name, on, Refresh);
                _frameRows[row] = target;
                FrameTargets.Add(target);
            }

            // Ghi lại ngay danh sách đang hiện (hình mới mặc định bật).
            List<string> keys = FrameTargets.Where(t => t.IsChecked).Select(t => t.Key).ToList();
            _deploy.Frame.Targets = keys.Count == FrameTargets.Count ? new List<string>() : keys;
        }

        private string DescribeModel()
        {
            var parts = new List<string>();
            List<string> walls = _input.Walls.Select(w => $"{(string.IsNullOrWhiteSpace(w.Name) ? "Tường" : w.Name)} {w.Thickness:0}").Distinct().ToList();
            if (walls.Count > 0)
            {
                parts.Add("Tường: " + string.Join(", ", walls.Take(6)) + (walls.Count > 6 ? "…" : string.Empty));
            }

            int beams = _input.Solids.Count(s => s.Kind == SolidKinds.Beam);
            int slabs = _input.Solids.Count(s => s.Kind == SolidKinds.Slab);
            int columns = _input.Solids.Count(s => s.Kind == SolidKinds.Column);
            parts.Add($"{beams} dầm · {slabs} sàn · {columns} cột");
            if (_input.Furniture.Count > 0)
            {
                List<string> names = _input.Furniture.Select(f => f.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
                parts.Add($"{_input.Furniture.Count} đồ nội thất" + (names.Count > 0 ? ": " + string.Join(", ", names.Take(5)) + (names.Count > 5 ? "…" : string.Empty) : string.Empty));
            }

            return string.Join("\n", parts) + "\nSửa cấu kiện ở tab của nó (bấm hình trên bản vẽ) — bộ tự vẽ lại.";
        }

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
            foreach (string name in new[]
            {
                nameof(Number), nameof(RoomName), nameof(CeilingHeight), nameof(FloorOffset), nameof(SlabThickness), nameof(CorniceHeight),
                nameof(ShowDims), nameof(ShowLevels), nameof(ShowTitles), nameof(ShowOpeningCodes), nameof(Scale), nameof(Gap),
                nameof(Paper), nameof(Orientation), nameof(AutoScale), nameof(HasPaper), nameof(ScaleEditable),
                nameof(FrameStyle), nameof(HasFrame), nameof(IsRoundedFrame), nameof(FrameLinetype), nameof(FrameOffset), nameof(FrameRadius), nameof(FrameLayer),
                nameof(FrameColor), nameof(FrameLineWeight), nameof(FrameLinetypeScale), nameof(FrameWidth), nameof(SheetPerView), nameof(LayoutEditable),
            })
            {
                OnPropertyChanged(name);
            }
        }

        // ---------- Mẫu ----------

        private void ApplyPreset(RoomDeployPreset preset, bool toRoom = true)
        {
            _loading = true;
            try
            {
                Room room = CurrentRoom();
                RoomDeployPresetRules.Apply(preset, _deploy, toRoom ? room : null, _templates);
                _room.CeilingHeight = room.CeilingHeight;
                _room.FloorLayers = room.FloorLayers;
                _room.CeilingLayers = room.CeilingLayers;
                _room.SkirtingHeight = room.SkirtingHeight;
                _room.FloorFinishThickness = room.FloorFinishThickness;
                _room.CeilingThickness = room.CeilingThickness;
                LoadLayers();
                FrameTargets.Clear();
                _frameRows.Clear();
                Layout = Layouts.First(l => l.Id == RoomDeployLayouts.Normalize(_deploy.Layout));
                foreach (DeployTemplateRow row in PlanTemplates)
                {
                    row.IsChecked = _deploy.PlanTemplateIds.Contains(row.Id);
                }

                WithSheet = preset.WithSheet;
                SetProperty(ref _selectedPreset, PresetNames.FirstOrDefault(n => string.Equals(n, preset.Name, StringComparison.OrdinalIgnoreCase)), nameof(SelectedPreset));
                PresetName = preset.Name;
                PresetRoomName = preset.RoomName;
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

            RoomDeployPresetRules.Save(_presets, RoomDeployPresetRules.FromDeploy(name, CurrentDeploy(), CurrentRoom(), _withSheet, _templates, _presetRoomName));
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
                PresetRoomName = RoomDeployPresetRules.Find(_presets, _selectedPreset)?.RoomName ?? string.Empty;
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
