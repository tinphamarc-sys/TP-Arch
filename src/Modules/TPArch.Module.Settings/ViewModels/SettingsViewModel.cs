using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Standards;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>
    /// Tab "Tiêu chuẩn" (spec docs/specs/settings/settings-tab.md, tp-arch-folder.md). Sửa trên BẢN NHÁP. Đầu tab hai nút (người dùng chốt 17/12): Áp chuẩn (lệnh
    /// TPA_SETTINGS_APPLY — bộ đã lưu → bản vẽ; còn bản nháp thì hỏi trước) và Bộ chuẩn (<see cref="StandardsSetsViewModel"/>: Lưu / Gốc / các bộ / Lưu mới — chỉ ghi file,
    /// không đụng bản vẽ). ViewModel không gọi AutoCAD API (rule wpf-mvvm).
    /// </summary>
    public sealed class SettingsViewModel : ObservableObject
    {
        private readonly ISettingsService _service;
        private readonly ICommandSender _commands;
        private readonly IColorPicker _colorPicker;
        private readonly IHatchPicker _hatchPicker;
        private readonly Action<ProjectSettings> _stagePending;
        private readonly IStandardsSets _sets;

        private ProjectSettings _loaded = new ProjectSettings();

        /// <summary>Dấu nội dung bộ đã lưu (lúc nạp) — <see cref="MarkDirty"/> so bản nháp với dấu này (19/12: đổi rồi trả lại như cũ = không có thay đổi).</summary>
        private string _savedSnapshot = string.Empty;
        private bool _loading;
        private bool _isDirty;
        private bool _askApply;
        private bool _drawingHasSettings;
        private string _message = string.Empty;

        private double _drawingScale;
        private double _paperTextHeight;
        private double _wallBaseElevation;
        private double _upperSlabElevation;
        private double _beamDepth;
        private bool _manualWallHeight;
        private double _manualWallHeightValue;
        private string _titleCompany = string.Empty;
        private string _titleAuthor = string.Empty;
        private string _groupBlockPattern = GroupBlockNames.DefaultPattern;
        private MaterialRowViewModel? _selectedMaterial;
        private string _dimLayerId = LayerIds.Dim;
        private string _hatchLayerId = LayerIds.WallHatch;
        private bool _rebuildingTiles;
        private double _dimTextHeight;
        private bool _unitsFollow;
        private int _unitsPrecision;
        private bool _customScale;
        private string _filter = string.Empty;

        public SettingsViewModel(
            ISettingsService service,
            ICommandSender commands,
            IColorPicker colorPicker,
            IHatchPicker hatchPicker,
            Action<ProjectSettings> stagePending,
            IStandardsSets sets)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _colorPicker = colorPicker ?? throw new ArgumentNullException(nameof(colorPicker));
            _hatchPicker = hatchPicker ?? throw new ArgumentNullException(nameof(hatchPicker));
            _stagePending = stagePending ?? throw new ArgumentNullException(nameof(stagePending));

            AddMaterialCommand = new RelayCommand(AddMaterial);
            RemoveMaterialCommand = new RelayCommand(p => RemoveMaterial(p as MaterialRowViewModel)); // menu chuột phải: tham số gắn sau — không chặn CanExecute
            EditMaterialCommand = new RelayCommand(p => EditMaterial(p as MaterialRowViewModel));
            DuplicateMaterialCommand = new RelayCommand(p => DuplicateMaterial(p as MaterialRowViewModel));
            ApplyCommand = new RelayCommand(Apply);
            SaveAndApplyCommand = new RelayCommand(SaveAndApply);
            ApplySavedCommand = new RelayCommand(() =>
            {
                AskApply = false;
                _commands.Send(SettingsCommandNames.Apply); // bản nháp giữ nguyên trên tab
            });
            CancelApplyCommand = new RelayCommand(() => AskApply = false);
            _sets = sets ?? throw new ArgumentNullException(nameof(sets));
            Sets = new StandardsSetsViewModel(sets, commands, StageDraft, () => IsDirty, Reload, LoadDefaults);
            UseLevelHeightCommand = new RelayCommand(() => ManualWallHeight = false);
            AssignLayerCommand = new RelayCommand(p => AssignLayer(p as LayerTileViewModel), p => p is LayerTileViewModel);
            PickLayerCommand = new RelayCommand(() => _commands.Send(SettingsCommandNames.LayerPick));
            AddLayerCommand = new RelayCommand(AddLayer);
            MakeDimLayerCommand = new RelayCommand(p => MakeRoute(LayerRouteKind.Dim, p)); // menu chuột phải: tham số gắn sau lệnh — không chặn CanExecute theo tham số
            MakeHatchLayerCommand = new RelayCommand(p => MakeRoute(LayerRouteKind.Hatch, p));
            StandardsPick.CurrentLayerChanged += UpdateCurrentLayer;
            StandardsPick.LayerFactor = LayerFactor; // lệnh gán layer + CELTSCALE theo đúng số đang hiện trên ô (18/12)
            AssignMaterialCommand = new RelayCommand(p => AssignMaterial(p as MaterialRowViewModel), p => p is MaterialRowViewModel);
            PickMaterialCommand = new RelayCommand(() => _commands.Send(SettingsCommandNames.MaterialPick));
            InsertTokenCommand = new RelayCommand(p => GroupBlockPattern = (GroupBlockPattern ?? string.Empty) + (p as string ?? string.Empty));
            StandardsPick.LayerPicked += OnLayerPicked;
            StandardsPick.MaterialPicked += OnMaterialPicked;
            NormalLayersView = CollectionViewSource.GetDefaultView(NormalLayers);
            NormalLayersView.Filter = o => o is LayerTileViewModel t && t.Matches(_filter.Trim());
            SystemLayersView = CollectionViewSource.GetDefaultView(SystemLayers);
            SystemLayersView.Filter = o => o is LayerTileViewModel t && t.Matches(_filter.Trim());
            MaterialsView = CollectionViewSource.GetDefaultView(Materials);
            MaterialsView.Filter = o => o is MaterialRowViewModel m && Matches(m.Name, m.Code, m.Hatch);
            NormalLayers.CollectionChanged += (sender, args) => OnPropertyChanged(nameof(LayerCount));
            SystemLayers.CollectionChanged += (sender, args) => OnPropertyChanged(nameof(SystemLayerCount));

            Materials.CollectionChanged += (sender, args) =>
            {
                OnPropertyChanged(nameof(MaterialsSummary));
                OnPropertyChanged(nameof(MissingPatternsText));
            };

            _service.Changed += (sender, args) =>
            {
                if (IsDirty && _sets.DocumentSwitch)
                {
                    return; // bộ tiêu chuẩn là bộ CHUNG: chuyển bản vẽ không bỏ bản nháp đang sửa (ADR-0031)
                }

                Reload();
            };
            Reload();
        }

        public ObservableCollection<MaterialRowViewModel> Materials { get; } = new ObservableCollection<MaterialRowViewModel>();

        public ObservableCollection<LayerRowViewModel> Layers { get; } = new ObservableCollection<LayerRowViewModel>();

        public ObservableCollection<NamingRuleRowViewModel> NamingRules { get; } = new ObservableCollection<NamingRuleRowViewModel>();

        // ---------- Kiểu C (15/12, ADR-0028): tỷ lệ dạng chip, 3 cỡ chữ, lọc, ô layer / vật liệu bấm = gán, hút ----------

        /// <summary>Tỷ lệ phổ thông dạng chip; "Khác" (0) = gõ số.</summary>
        public IReadOnlyList<ScaleChoice> ScaleChoices { get; } = new[] { 20d, 25, 50, 100, 200, 500 }
            .Select(s => new ScaleChoice(s, "1/" + s.ToString(CultureInfo.InvariantCulture)))
            .Concat(new[] { new ScaleChoice(0, "Khác") })
            .ToList();

        public ScaleChoice? SelectedScaleChoice
        {
            get => IsCustomScale ? ScaleChoices[ScaleChoices.Count - 1] : ScaleChoices.First(c => c.Value > 0 && Math.Abs(c.Value - _drawingScale) < 1e-6);
            set
            {
                if (value is null)
                {
                    return;
                }

                _customScale = value.Value <= 0;
                if (!_customScale)
                {
                    DrawingScale = value.Value;
                }

                OnPropertyChanged(nameof(SelectedScaleChoice));
                OnPropertyChanged(nameof(IsCustomScale));
            }
        }

        /// <summary>Đang chọn "Khác" hoặc tỷ lệ không nằm trong chip → hiện ô gõ số.</summary>
        public bool IsCustomScale => _customScale || ScaleChoices.All(c => c.Value <= 0 || Math.Abs(c.Value - _drawingScale) > 1e-6);

        /// <summary>"1/100" — viên nhỏ ở đầu nhóm Layer / Vật liệu.</summary>
        public string ScaleText => "1/" + FormatNumber(_drawingScale);

        /// <summary>Chữ thường (mm khi in).</summary>
        public double PaperTextHeight
        {
            get => _paperTextHeight;
            set
            {
                if (Change(ref _paperTextHeight, value))
                {
                    OnPropertyChanged(nameof(TextHeightText));
                    OnPropertyChanged(nameof(PaperTextHeightNote));
                    OnPropertyChanged(nameof(TitleTextHeight));
                    OnPropertyChanged(nameof(TitleHeightText));
                    OnPropertyChanged(nameof(TextModelText));
                }
            }
        }

        /// <summary>Tiêu đề hình = 2 × chữ thường (luật tên hình triển khai) — chỉ xem.</summary>
        public double TitleTextHeight => _paperTextHeight * 2;

        /// <summary>Chữ dim (mm khi in) — kiểu dim mẫu M-Dim_1.&lt;tỷ lệ&gt;.</summary>
        public double DimTextHeight
        {
            get => _dimTextHeight;
            set
            {
                if (Change(ref _dimTextHeight, value))
                {
                    OnPropertyChanged(nameof(DimHeightText));
                }
            }
        }

        public string TextModelText => "→ " + FormatNumber(_paperTextHeight * _drawingScale) + " trên bản vẽ";

        public string TitleHeightText => "→ " + FormatNumber(TitleTextHeight * _drawingScale) + " trên bản vẽ";

        public string DimHeightText => "→ " + FormatNumber(_dimTextHeight * _drawingScale) + " trên bản vẽ";

        /// <summary>Số lẻ đơn vị dài chọn được (như ô Precision của bảng UNITS): 0, 0.0 … 0.0000.</summary>
        public IReadOnlyList<UnitPrecisionChoice> PrecisionChoices { get; } =
            Enumerable.Range(0, 5).Select(n => new UnitPrecisionChoice(n, UnitRules.Label(n))).ToList();

        /// <summary>Nút gạt "theo tool" (19/12, spec settings/drawing-units.md): bật = bản vẽ theo số lẻ dưới; tắt = bản vẽ giữ số riêng, tool vẫn nhớ số đã chọn.</summary>
        public bool UnitsFollow
        {
            get => _unitsFollow;
            set
            {
                if (Change(ref _unitsFollow, value))
                {
                    OnPropertyChanged(nameof(UnitsSample));
                    OnPropertyChanged(nameof(UnitsTip));
                }
            }
        }

        /// <summary>Số lẻ đơn vị dài (LUPREC).</summary>
        public int UnitsPrecision
        {
            get => _unitsPrecision;
            set
            {
                if (Change(ref _unitsPrecision, UnitRules.Normalize(value)))
                {
                    OnPropertyChanged(nameof(UnitsSample));
                    OnPropertyChanged(nameof(UnitsTip));
                }
            }
        }

        /// <summary>Chữ mờ cạnh ô: số mẫu theo số lẻ; tắt → "Không theo tool".</summary>
        public string UnitsSample => _unitsFollow ? "VD " + UnitRules.Format(1250, _unitsPrecision) : "Không theo tool";

        /// <summary>Chú thích rê chuột dòng Số lẻ.</summary>
        public string UnitsTip => _unitsFollow
            ? "Bản vẽ mở / tạo mới tự theo số lẻ " + UnitRules.Label(_unitsPrecision) + " (UNITS › Precision)"
            : "Bản vẽ giữ số lẻ riêng — tool vẫn nhớ " + UnitRules.Label(_unitsPrecision);

        /// <summary>Lọc layer / vật liệu theo tên.</summary>
        public string Filter
        {
            get => _filter;
            set
            {
                if (SetProperty(ref _filter, value ?? string.Empty))
                {
                    NormalLayersView.Refresh();
                    SystemLayersView.Refresh();
                    MaterialsView.Refresh();
                }
            }
        }

        /// <summary>Ô layer thường (layer trùng tên gom một ô — người dùng chốt 17/12).</summary>
        public ObservableCollection<LayerTileViewModel> NormalLayers { get; } = new ObservableCollection<LayerTileViewModel>();

        /// <summary>Ô layer hệ thống (Core <c>LayerIds.SystemIds</c>) — nhóm riêng dưới layer thường.</summary>
        public ObservableCollection<LayerTileViewModel> SystemLayers { get; } = new ObservableCollection<LayerTileViewModel>();

        public ICollectionView NormalLayersView { get; }

        public ICollectionView SystemLayersView { get; }

        public ICollectionView MaterialsView { get; }

        public int LayerCount => NormalLayers.Count;

        public int SystemLayerCount => SystemLayers.Count;

        private const string LayerColumnsKey = "settings.layers.columns";
        private const string MaterialColumnsKey = "settings.materials.columns";

        /// <summary>Số ô layer một hàng (2–5, mặc định 3) — chọn ở bảng nhỏ khi bấm số lượng layer, nhớ trên máy (người dùng chốt 18/12). Dùng cho cả layer hệ thống.</summary>
        public int LayerColumns
        {
            get => TileColumns.Normalize(ToolState.GetNumber(LayerColumnsKey, TileColumns.LayerDefault), TileColumns.LayerDefault);
            set
            {
                ToolState.SetNumber(LayerColumnsKey, TileColumns.Normalize(value, TileColumns.LayerDefault));
                OnPropertyChanged();
            }
        }

        /// <summary>Số ô vật liệu một hàng (2–5, mặc định 2); 4 = hình trên tên dưới, 5 = chỉ hình (view đổi kiểu ô theo số này).</summary>
        public int MaterialColumns
        {
            get => TileColumns.Normalize(ToolState.GetNumber(MaterialColumnsKey, TileColumns.MaterialDefault), TileColumns.MaterialDefault);
            set
            {
                ToolState.SetNumber(MaterialColumnsKey, TileColumns.Normalize(value, TileColumns.MaterialDefault));
                OnPropertyChanged();
            }
        }

        /// <summary>Bảng nhỏ chọn số ô một hàng cho khối <paramref name="materials"/> = vật liệu, còn lại = layer.</summary>
        public TileColumnsChoice ColumnsChoice(bool materials) => materials
            ? new TileColumnsChoice(MaterialColumns, n => MaterialColumns = n)
            : new TileColumnsChoice(LayerColumns, n => LayerColumns = n);

        /// <summary>Ô cuối nhóm layer thường: layer dim (DIMLAYER).</summary>
        public LayerRouteViewModel DimRoute { get; } = new LayerRouteViewModel("Dim");

        /// <summary>Ô cuối nhóm layer thường: layer hatch (HPLAYER).</summary>
        public LayerRouteViewModel HatchRoute { get; } = new LayerRouteViewModel("Hatch");

        /// <summary>Bấm ô layer: đang chọn đối tượng → gán; chưa chọn gì → layer hiện hành. Sửa tên / màu = chuột phải (người dùng chốt 17/12: bỏ khung sửa dưới nhóm).</summary>
        public ICommand AssignLayerCommand { get; }

        /// <summary>Chuột phải ô layer thường › Làm layer dim.</summary>
        public ICommand MakeDimLayerCommand { get; }

        /// <summary>Chuột phải ô layer thường › Làm layer hatch.</summary>
        public ICommand MakeHatchLayerCommand { get; }

        public ICommand PickLayerCommand { get; }

        public ICommand AddLayerCommand { get; }

        /// <summary>Bấm ô vật liệu: chọn dòng + đổi hatch đang chọn sang vật liệu đó.</summary>
        public ICommand AssignMaterialCommand { get; }

        public ICommand PickMaterialCommand { get; }

        /// <summary>Bấm chip {DA} / {VITRI} / {NHOM} → thêm vào cuối mẫu tên block nhóm.</summary>
        public ICommand InsertTokenCommand { get; }

        /// <summary>Chip mẫu tên block nhóm.</summary>
        public IReadOnlyList<string> NamingTokens { get; } = new[] { "{DA}", "{VITRI}", "{NHOM}" };

        public double DrawingScale
        {
            get => _drawingScale;
            set
            {
                if (Change(ref _drawingScale, value))
                {
                    OnPropertyChanged(nameof(TextHeightText));
                    OnPropertyChanged(nameof(SelectedScaleChoice));
                    OnPropertyChanged(nameof(IsCustomScale));
                    OnPropertyChanged(nameof(ScaleText));
                    OnPropertyChanged(nameof(TextModelText));
                    OnPropertyChanged(nameof(TitleHeightText));
                    OnPropertyChanged(nameof(DimHeightText));
                }
            }
        }

        /// <summary>"Cao chữ 125" (chữ mờ — số tính ra).</summary>
        public string TextHeightText => "Cao chữ " + FormatNumber(_paperTextHeight * _drawingScale);

        public string PaperTextHeightNote => $"{FormatNumber(_paperTextHeight)} mm giấy × tỷ lệ — tag, tên cửa, số dim";

        public string MaterialsSummary => Materials.Count + " vật liệu";

        /// <summary>"Máy chưa có mẫu: BT-01, WOOD7" — rỗng = đủ mẫu (dòng ẩn). Vật liệu dùng mẫu thiếu sẽ vẽ không hatch.</summary>
        public string MissingPatternsText
        {
            get
            {
                string[] missing = Materials.Where(m => m.HatchMissing).Select(m => m.Hatch).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                return missing.Length == 0 ? string.Empty : "Máy chưa có mẫu: " + string.Join(", ", missing) + " — hút hatch đó trên bản vẽ rồi Lưu, hoặc Thêm thư viện";
            }
        }

        /// <summary>Sau khi mở bảng chọn mẫu (có thể vừa Thêm thư viện): đọc lại mẫu thiếu của mọi dòng.</summary>
        private void RefreshHatchAvailability()
        {
            foreach (MaterialRowViewModel row in Materials)
            {
                row.RefreshAvailability();
            }

            OnPropertyChanged(nameof(MissingPatternsText));
        }

        /// <summary>Bản vẽ cũ đặt cao tường cố định ở tab này (nay sửa ở mini panel tường).</summary>
        public string ManualHeightNote => $"Cao tường đang cố định {FormatNumber(_manualWallHeightValue)}";

        public double WallBaseElevation
        {
            get => _wallBaseElevation;
            set
            {
                if (Change(ref _wallBaseElevation, value))
                {
                    OnPropertyChanged(nameof(ComputedWallHeightText));
                }
            }
        }

        public double UpperSlabElevation
        {
            get => _upperSlabElevation;
            set
            {
                if (Change(ref _upperSlabElevation, value))
                {
                    OnPropertyChanged(nameof(ComputedWallHeightText));
                }
            }
        }

        public double BeamDepth
        {
            get => _beamDepth;
            set
            {
                if (Change(ref _beamDepth, value))
                {
                    OnPropertyChanged(nameof(ComputedWallHeightText));
                }
            }
        }

        public bool ManualWallHeight
        {
            get => _manualWallHeight;
            set
            {
                if (Change(ref _manualWallHeight, value))
                {
                    OnPropertyChanged(nameof(ComputedWallHeightText));
                    OnPropertyChanged(nameof(ManualHeightNote));
                }
            }
        }

        public double ManualWallHeightValue
        {
            get => _manualWallHeightValue;
            set
            {
                if (Change(ref _manualWallHeightValue, value))
                {
                    OnPropertyChanged(nameof(ComputedWallHeightText));
                    OnPropertyChanged(nameof(ManualHeightNote));
                }
            }
        }

        /// <summary>Khung tên: đơn vị thiết kế (hồ sơ công ty — chuyển từ tab Dự án 27/10).</summary>
        public string TitleCompany
        {
            get => _titleCompany;
            set => Change(ref _titleCompany, value ?? string.Empty);
        }

        /// <summary>Khung tên: người vẽ / chủ trì.</summary>
        public string TitleAuthor
        {
            get => _titleAuthor;
            set => Change(ref _titleAuthor, value ?? string.Empty);
        }

        /// <summary>Mẫu tên block nhóm (ADR-0022): {DA} {VITRI} {NHOM}; trống = mặc định.</summary>
        public string GroupBlockPattern
        {
            get => _groupBlockPattern;
            set
            {
                if (Change(ref _groupBlockPattern, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(GroupBlockSample));
                    OnPropertyChanged(nameof(GroupBlockPatternError));
                }
            }
        }

        /// <summary>Ví dụ tên theo mẫu đang gõ (chữ mờ).</summary>
        public string GroupBlockSample => "Vd. " + GroupBlockNames.Compose(_groupBlockPattern, "KIMTON", GroupBlockNames.LevelLocation("Tầng 1"), GroupBlockGroups.Walls);

        /// <summary>Lỗi theo ô mẫu tên block nhóm (thiếu {NHOM} / {VITRI}); trống = không lỗi.</summary>
        public string GroupBlockPatternError => GroupBlockNames.PatternProblem(_groupBlockPattern) ?? string.Empty;

        /// <summary>"→ Chiều cao tường: 3200".</summary>
        public string ComputedWallHeightText => FormatNumber(SettingsRules.WallHeight(BuildSettings()));

        public MaterialRowViewModel? SelectedMaterial
        {
            get => _selectedMaterial;
            set => SetProperty(ref _selectedMaterial, value);
        }

        public bool IsDirty
        {
            get => _isDirty;
            private set
            {
                if (SetProperty(ref _isDirty, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                    RelayCommand.RaiseCanExecuteChanged(); // Bộ chuẩn › Lưu chỉ bấm được khi có thay đổi
                }
            }
        }

        /// <summary>Một dòng mờ đầu tab; rỗng (ẩn) khi bản vẽ đã có tiêu chuẩn riêng và không có gì chưa lưu.</summary>
        public string StatusText =>
            IsDirty ? "Có thay đổi chưa lưu"
            : _drawingHasSettings ? string.Empty
            : "Đang dùng tiêu chuẩn gốc của tool";

        /// <summary>Thông báo lỗi kiểm tra hợp lệ (rỗng nếu không có).</summary>
        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public ICommand AddMaterialCommand { get; }

        public ICommand RemoveMaterialCommand { get; }

        /// <summary>Chuột phải ô vật liệu › Sửa vật liệu… (mở khung sửa dưới bảng).</summary>
        public ICommand EditMaterialCommand { get; }

        /// <summary>Chuột phải ô vật liệu › Nhân bản.</summary>
        public ICommand DuplicateMaterialCommand { get; }

        /// <summary>Nút Áp chuẩn (đầu tab): bộ chuẩn đã lưu → bản vẽ đang mở.</summary>
        public ICommand ApplyCommand { get; }

        /// <summary>Hộp hỏi khi Áp chuẩn lúc còn thay đổi chưa lưu: Lưu rồi áp.</summary>
        public ICommand SaveAndApplyCommand { get; }

        /// <summary>Hộp hỏi: áp bộ đã lưu, giữ bản nháp trên tab.</summary>
        public ICommand ApplySavedCommand { get; }

        public ICommand CancelApplyCommand { get; }

        /// <summary>Đang hiện hộp hỏi của nút Áp chuẩn (thẻ đầu tab).</summary>
        public bool AskApply
        {
            get => _askApply;
            private set => SetProperty(ref _askApply, value);
        }

        /// <summary>Bỏ cao tường cố định → cao theo tầng.</summary>
        public ICommand UseLevelHeightCommand { get; }

        /// <summary>Nút Bộ chuẩn: Lưu · Gốc · danh sách bộ chuẩn trong thư mục TP Arch · Lưu mới.</summary>
        public StandardsSetsViewModel Sets { get; }

        /// <summary>Nạp lại bộ tiêu chuẩn đang dùng (bỏ bản nháp).</summary>
        public void Reload()
        {
            Load(_service.GetCurrent());
            _savedSnapshot = SettingsStorage.Snapshot(BuildSettings());
            IsDirty = false;
            AskApply = false;
            OnPropertyChanged(nameof(StatusText));
            if (Sets.IsOpen)
            {
                Sets.Reload();
            }
        }

        /// <summary>Bộ chuẩn › Gốc: tiêu chuẩn gốc của tool vào bản nháp (icon Bộ chuẩn sáng) — chưa ghi gì; Bộ chuẩn › Lưu mới ghi đè bộ đang dùng (spec tp-arch-folder.md).</summary>
        private void LoadDefaults()
        {
            Load(_service.GetDefaults());
            IsDirty = HasChanges();
            OnPropertyChanged(nameof(StatusText));
            Toasts.Info("Đã nạp tiêu chuẩn gốc — Bộ chuẩn › Lưu để ghi");
        }

        private void Load(ProjectSettings source)
        {
            _loading = true;
            try
            {
                _loaded = source;
                _drawingHasSettings = _service.CurrentDrawingHasSettings;

                _paperTextHeight = _loaded.PaperTextHeightMm;
                _dimTextHeight = _loaded.Dim.Style.TextHeight;
                _unitsFollow = _loaded.Units?.Follow ?? false;
                _unitsPrecision = UnitRules.Normalize(_loaded.Units?.Precision ?? 0);
                _customScale = false;
                DrawingScale = _loaded.DrawingScale;
                WallBaseElevation = _loaded.Levels.WallBaseElevation;
                UpperSlabElevation = _loaded.Levels.UpperSlabElevation;
                BeamDepth = _loaded.Levels.BeamDepth;
                ManualWallHeight = _loaded.WallHeight.Manual;
                ManualWallHeightValue = _loaded.WallHeight.ManualValue;
                TitleCompany = _loaded.TitleBlock.Company;
                TitleAuthor = _loaded.TitleBlock.Author;
                GroupBlockPattern = _loaded.Naming.GroupBlock;

                Materials.Clear();
                foreach (MaterialDefinition m in _loaded.Materials)
                {
                    var row = new MaterialRowViewModel(m, MarkDirty, _hatchPicker, RefreshHatchAvailability, _colorPicker);
                    Materials.Add(row);
                }

                Layers.Clear();
                foreach (LayerDefinition l in _loaded.Layers)
                {
                    Layers.Add(new LayerRowViewModel(l, _colorPicker, MarkDirty));
                }

                _dimLayerId = _loaded.DimLayer;
                _hatchLayerId = _loaded.HatchLayer;
                RebuildTiles();

                NamingRules.Clear();
                foreach (NamingRule r in _loaded.Naming.Rules)
                {
                    NamingRules.Add(new NamingRuleRowViewModel(r, MarkDirty));
                }

                Message = _sets.ReadError;
                OnPropertyChanged(nameof(PaperTextHeightNote));
                OnPropertyChanged(nameof(PaperTextHeight));
                OnPropertyChanged(nameof(DimTextHeight));
                OnPropertyChanged(nameof(UnitsFollow));
                OnPropertyChanged(nameof(UnitsPrecision));
                OnPropertyChanged(nameof(UnitsSample));
                OnPropertyChanged(nameof(UnitsTip));
                OnPropertyChanged(nameof(TitleTextHeight));
                OnPropertyChanged(nameof(TextModelText));
                OnPropertyChanged(nameof(TitleHeightText));
                OnPropertyChanged(nameof(DimHeightText));
                OnPropertyChanged(nameof(TextHeightText));
                OnPropertyChanged(nameof(ComputedWallHeightText));
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Gom bản nháp thành <see cref="ProjectSettings"/> (giữ các phần tab chưa hiển thị từ bản đã nạp).</summary>
        public ProjectSettings BuildSettings()
        {
            ProjectSettings settings = SettingsStorage.Clone(_loaded);
            settings.DrawingScale = DrawingScale;
            settings.PaperTextHeightMm = PaperTextHeight;
            settings.Dim.Style.TextHeight = DimTextHeight;
            settings.Units = UnitRules.ToSettings(_unitsFollow, _unitsPrecision);
            settings.Levels.WallBaseElevation = WallBaseElevation;
            settings.Levels.UpperSlabElevation = UpperSlabElevation;
            settings.Levels.BeamDepth = BeamDepth;
            settings.WallHeight.Manual = ManualWallHeight;
            settings.WallHeight.ManualValue = ManualWallHeightValue;
            settings.Materials = Materials.Select(m => m.ToModel()).ToList();
            settings.Layers = Layers.Select(l => l.ToModel()).ToList();
            settings.DimLayer = _dimLayerId;
            settings.HatchLayer = _hatchLayerId;
            settings.Naming.Rules = NamingRules.Select(r => r.ToModel()).ToList();
            settings.Naming.GroupBlock = string.IsNullOrWhiteSpace(GroupBlockPattern) ? GroupBlockNames.DefaultPattern : GroupBlockPattern.Trim();
            settings.TitleBlock.Company = TitleCompany.Trim();
            settings.TitleBlock.Author = TitleAuthor.Trim();
            return settings;
        }

        /// <summary>Áp chuẩn: không có gì chưa lưu → áp bộ đã lưu ngay; còn bản nháp → hỏi Lưu và áp / Áp bản đã lưu / Hủy (người dùng chốt 17/12).</summary>
        private void Apply()
        {
            if (!IsDirty)
            {
                AskApply = false;
                _commands.Send(SettingsCommandNames.Apply);
                return;
            }

            Sets.IsOpen = false;
            AskApply = true;
        }

        private void SaveAndApply()
        {
            AskApply = false;
            if (StageDraft())
            {
                _sets.PendingSaveAs = null;
                _sets.ApplyAfterSave = true;
                _commands.Send(SettingsCommandNames.Save);
            }
        }

        /// <summary>Kiểm hợp lệ + đặt bản nháp chờ lệnh Lưu (Lưu / Lưu thành bộ mới). Lỗi → dòng đỏ đầu tab, false.</summary>
        private bool StageDraft()
        {
            ProjectSettings settings = BuildSettings();
            IReadOnlyList<string> errors = SettingsValidator.Validate(settings);
            if (errors.Count > 0)
            {
                Message = "Chưa lưu được:\n• " + string.Join("\n• ", errors);
                return false;
            }

            Message = string.Empty;
            _stagePending(settings);
            return true;
        }

        private bool Matches(params string[] values) =>
            _filter.Trim().Length == 0 || values.Any(v => (v ?? string.Empty).IndexOf(_filter.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);

        /// <summary>
        /// Bấm ô layer (người dùng chốt 17/12): đang chọn đối tượng → đưa vào layer (TPA_LAYER_ASSIGN); chưa chọn gì → layer hiện hành (TPA_LAYER_CURRENT).
        /// </summary>
        private void AssignLayer(LayerTileViewModel? tile)
        {
            if (tile is null)
            {
                return;
            }

            StandardsPick.PendingLayer = tile.First.ToModel();
            _commands.Send(StandardsPick.HasSelection() ? SettingsCommandNames.LayerAssign : SettingsCommandNames.LayerCurrent);
        }

        private void MakeRoute(LayerRouteKind kind, object? parameter)
        {
            if (parameter is LayerTileViewModel { IsSystem: false } tile)
            {
                SetRoute(kind, (kind == LayerRouteKind.Dim ? tile.IsDimLayer : tile.IsHatchLayer) ? null : tile); // bấm lại mục đang ✓ = bỏ (theo layer hiện hành)
            }
        }

        /// <summary>Làm layer dim / hatch (<paramref name="tile"/> null = theo layer hiện hành): ghi vào bản nháp bộ chuẩn + đặt ngay biến của bản vẽ đang mở.</summary>
        private void SetRoute(LayerRouteKind kind, LayerTileViewModel? tile)
        {
            if (tile is { IsSystem: true })
            {
                return;
            }

            string id = tile?.Id ?? string.Empty;
            if (kind == LayerRouteKind.Dim)
            {
                _dimLayerId = id;
            }
            else
            {
                _hatchLayerId = id;
            }

            MarkDirty();
            UpdateRoutes();
            StandardsPick.PendingRoute = kind;
            StandardsPick.PendingRouteLayer = tile?.First.ToModel();
            _commands.Send(SettingsCommandNames.LayerRoute);
        }

        /// <summary>Gom dòng layer thành ô (Core <c>LayerGroups</c>): trùng tên một ô, hệ thống nhóm riêng; giữ ô đang chọn.</summary>
        private void RebuildTiles()
        {
            _rebuildingTiles = true;
            try
            {
                foreach (LayerTileViewModel old in NormalLayers.Concat(SystemLayers))
                {
                    old.PropertyChanged -= OnTileChanged;
                    old.FactorEdited -= OnFactorEdited;
                    old.Detach();
                }

                NormalLayers.Clear();
                SystemLayers.Clear();
                foreach (LayerGroup<LayerRowViewModel> group in LayerGroups.SortByName(LayerGroups.Group(Layers, r => r.Id, r => r.Layer)))
                {
                    var tile = new LayerTileViewModel(group.Members, group.IsSystem, _colorPicker);
                    tile.PropertyChanged += OnTileChanged;
                    tile.FactorEdited += OnFactorEdited;
                    (group.IsSystem ? SystemLayers : NormalLayers).Add(tile);
                }
            }
            finally
            {
                _rebuildingTiles = false;
            }

            UpdateRoutes();
            UpdateCurrentLayer();
        }

        private IEnumerable<LayerTileViewModel> AllTiles() => NormalLayers.Concat(SystemLayers);

        /// <summary>Hệ số độ giãn nét đang hiện trên ô của layer <paramref name="layer"/> (không có ô → 1) — <see cref="StandardsPick.LayerFactor"/>.</summary>
        private double LayerFactor(string layer)
        {
            LayerTileViewModel? tile = AllTiles().FirstOrDefault(t => string.Equals(t.Layer, layer, StringComparison.OrdinalIgnoreCase));
            return tile?.LinetypeFactor ?? 1;
        }

        /// <summary>
        /// Người dùng vừa gõ độ giãn nét mới trên ô layer HIỆN HÀNH → nét vẽ tiếp theo số mới ngay (người dùng 18/12: "đồng bộ thông số trên nút đúng với thực tế") — lệnh
        /// TPA_LAYER_CURRENT đặt lại CELTSCALE. Ô không hiện hành: số mới dùng khi bấm ô.
        /// </summary>
        private void OnFactorEdited(LayerTileViewModel tile)
        {
            if (tile.IsCurrent)
            {
                StandardsPick.PendingLayer = tile.First.ToModel();
                _commands.Send(SettingsCommandNames.LayerCurrent);
            }
        }

        /// <summary>Đổi tên layer ở khung sửa → tên trùng ô khác thì gộp, tách thì tách (xếp lại khi cách gom đổi thật).</summary>
        private void OnTileChanged(object? sender, PropertyChangedEventArgs e)
        {
            // Đổi màu layer → hình hatch trên ô vật liệu ByLayer đổi màu theo (người dùng 18/12: "mặc định theo by layer").
            if (!_rebuildingTiles && e.PropertyName == nameof(LayerTileViewModel.Color))
            {
                RefreshMaterialLayers();
                return;
            }

            if (_rebuildingTiles || e.PropertyName != nameof(LayerTileViewModel.Layer))
            {
                return;
            }

            IReadOnlyList<LayerGroup<LayerRowViewModel>> groups = LayerGroups.SortByName(LayerGroups.Group(Layers, r => r.Id, r => r.Layer));
            bool same = groups.Count == NormalLayers.Count + SystemLayers.Count
                && groups.Where(g => !g.IsSystem).Concat(groups.Where(g => g.IsSystem)).Zip(AllTiles(), (g, t) => g.Members.SequenceEqual(t.Members)).All(x => x);
            if (same)
            {
                DimRoute.Refresh();
                HatchRoute.Refresh();
                UpdateCurrentLayer();
                RefreshMaterialLayers();
                return;
            }

            RebuildTiles();
        }

        private void UpdateRoutes()
        {
            LayerTileViewModel? dim = RouteTile(_dimLayerId);
            LayerTileViewModel? hatch = RouteTile(_hatchLayerId);
            foreach (LayerTileViewModel tile in AllTiles())
            {
                tile.IsDimLayer = tile == dim;
                tile.IsHatchLayer = tile == hatch;
            }

            DimRoute.Tile = dim;
            HatchRoute.Tile = hatch;
            DimRoute.Refresh();
            HatchRoute.Refresh();
            RefreshMaterialLayers();
        }

        /// <summary>
        /// Layer của từng ô vật liệu (spec material-tiles): chữ "layer …" + menu con chuột phải › Layer ("Theo layer hatch (A_Hatch)" + các ô layer thường, ✓ ở lựa chọn đang
        /// dùng). Gọi khi bảng layer / layer hatch / lựa chọn của vật liệu đổi.
        /// </summary>
        private void RefreshMaterialLayers()
        {
            foreach (MaterialRowViewModel row in Materials)
            {
                RefreshMaterialLayer(row);
            }
        }

        private void RefreshMaterialLayer(MaterialRowViewModel row)
        {
            LayerTileViewModel? own = RouteTile(row.LayerId);
            string fallback = "theo layer hatch (" + (HatchRoute.Tile?.Layer ?? "layer hiện hành") + ")";
            var choices = new List<MaterialLayerChoice>
            {
                new MaterialLayerChoice("Theo layer hatch (" + (HatchRoute.Tile?.Layer ?? "layer hiện hành") + ")", own is null,
                    new RelayCommand(() => SetMaterialLayer(row, string.Empty))),
            };
            foreach (LayerTileViewModel tile in NormalLayers.Where(t => !string.IsNullOrWhiteSpace(t.Layer)))
            {
                string id = tile.Id;
                choices.Add(new MaterialLayerChoice(tile.Layer, tile == own, new RelayCommand(() => SetMaterialLayer(row, id))));
            }

            row.SetLayerInfo(own?.Layer ?? fallback, choices, (own ?? HatchRoute.Tile)?.Color ?? 0);
        }

        private void SetMaterialLayer(MaterialRowViewModel row, string layerId)
        {
            if (string.Equals(RouteTile(row.LayerId)?.Id ?? string.Empty, layerId, StringComparison.Ordinal))
            {
                return;
            }

            row.LayerId = layerId; // ghi bản nháp (Set → MarkDirty): Lưu bộ chuẩn để giữ
            RefreshMaterialLayer(row);
        }

        private LayerTileViewModel? RouteTile(string id) =>
            string.IsNullOrEmpty(id) ? null : NormalLayers.FirstOrDefault(t => t.Members.Any(m => m.Id == id && !string.IsNullOrWhiteSpace(m.Layer)));

        private void UpdateCurrentLayer()
        {
            string current = StandardsPick.CurrentLayer;
            foreach (LayerTileViewModel tile in AllTiles())
            {
                tile.IsCurrent = current.Length > 0 && string.Equals(tile.Layer, current, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>
        /// Bấm ô vật liệu (người dùng chốt 17/12, spec material-tiles): đang chọn đối tượng → đổi hatch đã chọn sang vật liệu (<c>TPA_MATERIAL_ASSIGN</c>); chưa chọn gì →
        /// lệnh HATCH của AutoCAD đặt sẵn mẫu / tỉ lệ / góc / layer (<c>TPA_MATERIAL_HATCH</c>). Bấm KHÔNG mở khung sửa (chuột phải › Sửa vật liệu…).
        /// </summary>
        private void AssignMaterial(MaterialRowViewModel? row)
        {
            if (row is null)
            {
                return;
            }

            if (string.IsNullOrEmpty(row.Hatch))
            {
                TPArch.UI.Feedback.Toasts.Warning("Vật liệu chưa có mẫu hatch — chuột phải › Mẫu hatch…");
                return;
            }

            StandardsPick.PendingMaterial = row.ToModel();
            StandardsPick.PendingMaterialLayer = LayerGroups.Find(Layers.Select(l => l.ToModel()), row.LayerId);
            StandardsPick.PendingScale = _drawingScale;
            _commands.Send(StandardsPick.HasSelection() ? SettingsCommandNames.MaterialAssign : SettingsCommandNames.MaterialHatch);
        }

        private void EditMaterial(MaterialRowViewModel? row)
        {
            if (row != null)
            {
                Filter = string.Empty;
                SelectedMaterial = row;
            }
        }

        /// <summary>Chuột phải › Nhân bản: bản sao "Tên (2)" ngay sau ô gốc, mở khung sửa.</summary>
        private void DuplicateMaterial(MaterialRowViewModel? row)
        {
            if (row is null)
            {
                return;
            }

            MaterialDefinition copy = MaterialRules.Copy(row.ToModel(), NewId("material"), MaterialRules.CopyName(row.Name, Materials.Select(m => m.Name)));
            var added = new MaterialRowViewModel(copy, MarkDirty, _hatchPicker, RefreshHatchAvailability, _colorPicker);
            int index = Materials.IndexOf(row);
            Materials.Insert(index < 0 ? Materials.Count : index + 1, added);
            RefreshMaterialLayer(added);
            SelectedMaterial = added;
            MarkDirty();
        }

        /// <summary>
        /// Hút layer (19/12, spec settings/harvest.md): layer chưa có ô → thêm ô mang kiểu của layer trong bản vẽ (bản nháp — bấm Lưu để giữ); đã có → chỉ báo.
        /// </summary>
        private void OnLayerPicked(PickedLayer picked)
        {
            LayerDefinition? added = StandardsHarvest.NewLayer(
                NewId("layer"), picked.Name, picked.Color, picked.TrueColor, picked.Linetype, picked.LineWeight, picked.Transparency, Layers.Select(l => l.ToModel()));
            if (added is null)
            {
                TPArch.UI.Feedback.Toasts.Info("Layer " + picked.Name + " đã có", "harvest");
                return;
            }

            Layers.Add(new LayerRowViewModel(added, _colorPicker, MarkDirty));
            RebuildTiles();
            Filter = string.Empty;
            MarkDirty();
            TPArch.UI.Feedback.Toasts.Success("Đã thêm layer " + added.Layer + " — bấm Lưu để giữ", "harvest");
        }

        /// <summary>
        /// Hút vật liệu (19/12): mẫu chưa có vật liệu → thêm ô (mẫu / góc / mật độ theo tỷ lệ đang chọn / màu / layer riêng nếu layer hatch có ô thường); đã có → báo.
        /// </summary>
        private void OnMaterialPicked(PickedHatch picked)
        {
            string layerId = Layers.FirstOrDefault(l => string.Equals(l.Layer, picked.Layer, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(l.Id, _hatchLayerId, StringComparison.Ordinal))?.Id ?? string.Empty;
            MaterialDefinition? added = StandardsHarvest.NewMaterial(
                NewId("material"), picked.Pattern, picked.Scale, picked.AngleDegrees, picked.Color, layerId, picked.NativeSpacing, DrawingScale,
                Materials.Select(m => m.ToModel()));
            if (added is null)
            {
                if (picked.PatternPending)
                {
                    RefreshHatchAvailability();
                    MarkDirty();
                    TPArch.UI.Feedback.Toasts.Success("Mẫu " + picked.Pattern + " sẽ chép vào thư viện TP Arch — bấm Lưu", "harvest");
                    return;
                }

                TPArch.UI.Feedback.Toasts.Info("Mẫu " + picked.Pattern + " đã có vật liệu", "harvest");
                return;
            }

            var row = new MaterialRowViewModel(added, MarkDirty, _hatchPicker, RefreshHatchAvailability, _colorPicker);
            Materials.Add(row);
            RefreshMaterialLayer(row);
            RefreshHatchAvailability();
            Filter = string.Empty;
            MarkDirty();
            TPArch.UI.Feedback.Toasts.Success("Đã thêm vật liệu " + added.Name + " — bấm Lưu để giữ" + (picked.PatternPending ? " (chép cả mẫu vào thư viện TP Arch)" : string.Empty), "harvest");
        }

        private void AddLayer()
        {
            var row = new LayerRowViewModel(new LayerDefinition(NewId("layer"), "Layer mới", "A_New", 7), _colorPicker, MarkDirty);
            Layers.Add(row);
            RebuildTiles();
            Filter = string.Empty;
            NormalLayers.FirstOrDefault(t => t.Members.Contains(row))?.StartRename(); // gõ tên ngay trên ô mới
            MarkDirty();
        }

        private void AddMaterial()
        {
            var row = new MaterialRowViewModel(
                new MaterialDefinition(NewId("material"), "Vật liệu mới", string.Empty, string.Empty, 200),
                MarkDirty,
                _hatchPicker,
                RefreshHatchAvailability,
                _colorPicker);
            Materials.Add(row);
            RefreshMaterialLayer(row);
            Filter = string.Empty;
            SelectedMaterial = row;
            MarkDirty();
        }

        /// <summary>Xóa vật liệu (thùng rác khung sửa = vật liệu đang sửa; chuột phải › Xóa = ô được bấm). Chỉ xóa khỏi bản nháp — Lưu bộ chuẩn để giữ.</summary>
        private void RemoveMaterial(MaterialRowViewModel? row)
        {
            row ??= SelectedMaterial;
            if (row != null && Materials.Remove(row))
            {
                if (SelectedMaterial == row)
                {
                    SelectedMaterial = null;
                }

                MarkDirty();
            }
        }

        private bool Change<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (!SetProperty(ref field, value, name))
            {
                return false;
            }

            MarkDirty();
            return true;
        }

        /// <summary>
        /// Một ô vừa đổi → icon Lưu sáng CHỈ KHI bản nháp khác bộ đã lưu (người dùng 19/12: tạo ô vật liệu rồi xóa đi thì không còn thay đổi — icon không được sáng).
        /// </summary>
        private void MarkDirty()
        {
            if (!_loading)
            {
                IsDirty = HasChanges();
            }
        }

        /// <summary>Bản nháp khác bộ đã lưu, hoặc còn mẫu hatch hút được chờ chép vào thư viện TP Arch (Lưu sẽ chép — 19/12).</summary>
        private bool HasChanges() =>
            _savedSnapshot.Length == 0 || StandardsPick.HasPendingPatterns || SettingsStorage.Snapshot(BuildSettings()) != _savedSnapshot;

        private static string NewId(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        private static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
