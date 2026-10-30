using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>
    /// Tab "Cài đặt" (spec docs/specs/settings/settings-tab.md). Sửa trên BẢN NHÁP; nút Lưu chỉ gửi lệnh TPA_SETTINGS_SAVE —
    /// lệnh mới ghi vào bản vẽ (có UNDO). ViewModel không gọi AutoCAD API (rule wpf-mvvm).
    /// </summary>
    public sealed class SettingsViewModel : ObservableObject
    {
        private readonly ISettingsService _service;
        private readonly ICommandSender _commands;
        private readonly IColorPicker _colorPicker;
        private readonly IHatchPicker _hatchPicker;
        private readonly Action<ProjectSettings> _stagePending;

        private ProjectSettings _loaded = new ProjectSettings();
        private bool _loading;
        private bool _isDirty;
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
        private MaterialRowViewModel? _selectedMaterial;
        private DoorTypeRowViewModel? _selectedDoorType;

        public SettingsViewModel(
            ISettingsService service,
            ICommandSender commands,
            IColorPicker colorPicker,
            IHatchPicker hatchPicker,
            Action<ProjectSettings> stagePending)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _colorPicker = colorPicker ?? throw new ArgumentNullException(nameof(colorPicker));
            _hatchPicker = hatchPicker ?? throw new ArgumentNullException(nameof(hatchPicker));
            _stagePending = stagePending ?? throw new ArgumentNullException(nameof(stagePending));

            AddMaterialCommand = new RelayCommand(AddMaterial);
            AddFinishCommand = new RelayCommand(AddFinish);
            RemoveFinishCommand = new RelayCommand(RemoveFinish, () => SelectedFinish != null);
            RemoveMaterialCommand = new RelayCommand(RemoveMaterial, () => SelectedMaterial != null);
            AddDoorTypeCommand = new RelayCommand(AddDoorType);
            RemoveDoorTypeCommand = new RelayCommand(RemoveDoorType, () => SelectedDoorType != null);
            SaveCommand = new RelayCommand(Save);
            ResetCommand = new RelayCommand(() => _commands.Send(SettingsCommandNames.Reset));
            ReloadCommand = new RelayCommand(Reload);
            ReapplyWallsCommand = new RelayCommand(() => _commands.Send(TpaCommandNames.WallRegen));
            TagSymbolsCommand = new RelayCommand(() => _commands.Send(SettingsCommandNames.TagSymbols));

            _service.Changed += (sender, args) => Reload();
            Reload();
        }

        public ObservableCollection<MaterialRowViewModel> Materials { get; } = new ObservableCollection<MaterialRowViewModel>();

        /// <summary>Vật liệu hoàn thiện / kết cấu cho 3D, mặt cắt, khai triển (chặng M6).</summary>
        public ObservableCollection<MaterialRowViewModel> FinishMaterials { get; } = new ObservableCollection<MaterialRowViewModel>();

        private MaterialRowViewModel? _selectedFinish;

        public MaterialRowViewModel? SelectedFinish
        {
            get => _selectedFinish;
            set => SetProperty(ref _selectedFinish, value);
        }

        public ICommand AddFinishCommand { get; }

        public ICommand RemoveFinishCommand { get; }

        public ObservableCollection<DoorTypeRowViewModel> DoorTypes { get; } = new ObservableCollection<DoorTypeRowViewModel>();

        public ObservableCollection<LayerRowViewModel> Layers { get; } = new ObservableCollection<LayerRowViewModel>();

        public ObservableCollection<NamingRuleRowViewModel> NamingRules { get; } = new ObservableCollection<NamingRuleRowViewModel>();

        /// <summary>Ký hiệu tag đang dùng (chỉ xem; sửa ở bảng TPA_TAG_SYMBOLS).</summary>
        public ObservableCollection<TagKindRow> TagSymbolRows { get; } = new ObservableCollection<TagKindRow>();

        public double DrawingScale
        {
            get => _drawingScale;
            set
            {
                if (Change(ref _drawingScale, value))
                {
                    OnPropertyChanged(nameof(TextHeightText));

                    // Tỉ lệ hatch của vật liệu đổi tỉ lệ thuận theo tỷ lệ bản vẽ (1:50 → 1:100: 200 → 400).
                    if (!_loading)
                    {
                        foreach (MaterialRowViewModel row in Materials)
                        {
                            row.ApplyDrawingScale(value);
                        }
                    }
                }
            }
        }

        public string TextHeightText => FormatNumber(_paperTextHeight * _drawingScale);

        public string PaperTextHeightNote =>
            $"(cao chữ giấy {FormatNumber(_paperTextHeight)}mm × tỷ lệ — dùng cho ghi chú tường, tên cửa, chữ dim)";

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

        /// <summary>"→ Chiều cao tường: 3200".</summary>
        public string ComputedWallHeightText => FormatNumber(SettingsRules.WallHeight(BuildSettings()));

        public MaterialRowViewModel? SelectedMaterial
        {
            get => _selectedMaterial;
            set => SetProperty(ref _selectedMaterial, value);
        }

        public DoorTypeRowViewModel? SelectedDoorType
        {
            get => _selectedDoorType;
            set => SetProperty(ref _selectedDoorType, value);
        }

        public bool IsDirty
        {
            get => _isDirty;
            private set
            {
                if (SetProperty(ref _isDirty, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                }
            }
        }

        public string StatusText =>
            IsDirty ? "Có thay đổi chưa lưu — bấm \"Lưu vào bản vẽ\"."
            : _drawingHasSettings ? "Đang dùng: cài đặt của bản vẽ."
            : "Đang dùng: mặc định (chưa lưu vào bản vẽ).";

        /// <summary>Thông báo lỗi kiểm tra hợp lệ (rỗng nếu không có).</summary>
        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public ICommand AddMaterialCommand { get; }

        public ICommand RemoveMaterialCommand { get; }

        public ICommand AddDoorTypeCommand { get; }

        public ICommand RemoveDoorTypeCommand { get; }

        public ICommand SaveCommand { get; }

        public ICommand ResetCommand { get; }

        public ICommand ReloadCommand { get; }

        public ICommand ReapplyWallsCommand { get; }

        public ICommand TagSymbolsCommand { get; }

        /// <summary>Nạp lại từ bản vẽ đang mở (bỏ bản nháp).</summary>
        public void Reload()
        {
            _loading = true;
            try
            {
                _loaded = _service.GetCurrent();
                _drawingHasSettings = _service.CurrentDrawingHasSettings;

                _paperTextHeight = _loaded.PaperTextHeightMm;
                DrawingScale = _loaded.DrawingScale;
                WallBaseElevation = _loaded.Levels.WallBaseElevation;
                UpperSlabElevation = _loaded.Levels.UpperSlabElevation;
                BeamDepth = _loaded.Levels.BeamDepth;
                ManualWallHeight = _loaded.WallHeight.Manual;
                ManualWallHeightValue = _loaded.WallHeight.ManualValue;
                TitleCompany = _loaded.TitleBlock.Company;
                TitleAuthor = _loaded.TitleBlock.Author;

                Materials.Clear();
                foreach (MaterialDefinition m in _loaded.Materials)
                {
                    var row = new MaterialRowViewModel(m, MarkDirty, _hatchPicker);
                    row.RememberDrawingScale(_loaded.DrawingScale);
                    Materials.Add(row);
                }

                FinishMaterials.Clear();
                foreach (MaterialDefinition m in TPArch.Core.Bim3d.MaterialLibrary.Finishes(_loaded))
                {
                    var row = new MaterialRowViewModel(m, MarkDirty, _hatchPicker);
                    row.RememberDrawingScale(_loaded.DrawingScale);
                    FinishMaterials.Add(row);
                }

                DoorTypes.Clear();
                foreach (DoorTypeDefinition d in _loaded.DoorTypes)
                {
                    DoorTypes.Add(new DoorTypeRowViewModel(d, MarkDirty));
                }

                Layers.Clear();
                foreach (LayerDefinition l in _loaded.Layers)
                {
                    Layers.Add(new LayerRowViewModel(l, _colorPicker, MarkDirty));
                }

                NamingRules.Clear();
                foreach (NamingRule r in _loaded.Naming.Rules)
                {
                    NamingRules.Add(new NamingRuleRowViewModel(r, MarkDirty));
                }

                TagSymbolRows.Clear();
                foreach (string kind in TagKinds.All)
                {
                    TagSymbolRows.Add(new TagKindRow(kind, _loaded.TagSymbols.For(kind)));
                }

                Message = string.Empty;
                OnPropertyChanged(nameof(PaperTextHeightNote));
                OnPropertyChanged(nameof(TextHeightText));
                OnPropertyChanged(nameof(ComputedWallHeightText));
            }
            finally
            {
                _loading = false;
            }

            IsDirty = false;
            OnPropertyChanged(nameof(StatusText));
        }

        /// <summary>Gom bản nháp thành <see cref="ProjectSettings"/> (giữ các phần tab chưa hiển thị từ bản đã nạp).</summary>
        public ProjectSettings BuildSettings()
        {
            ProjectSettings settings = SettingsStorage.Clone(_loaded);
            settings.DrawingScale = DrawingScale;
            settings.Levels.WallBaseElevation = WallBaseElevation;
            settings.Levels.UpperSlabElevation = UpperSlabElevation;
            settings.Levels.BeamDepth = BeamDepth;
            settings.WallHeight.Manual = ManualWallHeight;
            settings.WallHeight.ManualValue = ManualWallHeightValue;
            settings.Materials = Materials.Select(m => m.ToModel()).ToList();
            settings.FinishMaterials = FinishMaterials.Select(m => m.ToModel()).ToList();
            settings.DoorTypes = DoorTypes.Select(d => d.ToModel()).ToList();
            settings.Layers = Layers.Select(l => l.ToModel()).ToList();
            settings.Naming.Rules = NamingRules.Select(r => r.ToModel()).ToList();
            settings.TitleBlock.Company = TitleCompany.Trim();
            settings.TitleBlock.Author = TitleAuthor.Trim();
            return settings;
        }

        private void Save()
        {
            ProjectSettings settings = BuildSettings();
            IReadOnlyList<string> errors = SettingsValidator.Validate(settings);
            if (errors.Count > 0)
            {
                Message = "Chưa lưu được:\n• " + string.Join("\n• ", errors);
                return;
            }

            Message = string.Empty;
            _stagePending(settings);
            _commands.Send(SettingsCommandNames.Save);
        }

        private void AddMaterial()
        {
            var row = new MaterialRowViewModel(
                new MaterialDefinition(NewId("material"), "Vật liệu mới", string.Empty, string.Empty, 200),
                MarkDirty,
                _hatchPicker);
            row.RememberDrawingScale(DrawingScale);
            Materials.Add(row);
            SelectedMaterial = row;
            MarkDirty();
        }

        private void AddFinish()
        {
            var row = new MaterialRowViewModel(
                new MaterialDefinition(NewId("finish"), "Hoàn thiện mới", string.Empty, string.Empty, 1) { Color = "#E6E2DA" },
                MarkDirty,
                _hatchPicker);
            row.RememberDrawingScale(DrawingScale);
            FinishMaterials.Add(row);
            SelectedFinish = row;
            MarkDirty();
        }

        private void RemoveFinish()
        {
            if (SelectedFinish != null && FinishMaterials.Remove(SelectedFinish))
            {
                SelectedFinish = null;
                MarkDirty();
            }
        }

        private void RemoveMaterial()
        {
            if (SelectedMaterial != null && Materials.Remove(SelectedMaterial))
            {
                SelectedMaterial = null;
                MarkDirty();
            }
        }

        private void AddDoorType()
        {
            var row = new DoorTypeRowViewModel(new DoorTypeDefinition(NewId("door-type"), "Loại cửa mới", string.Empty), MarkDirty);
            DoorTypes.Add(row);
            SelectedDoorType = row;
            MarkDirty();
        }

        private void RemoveDoorType()
        {
            if (SelectedDoorType != null && DoorTypes.Remove(SelectedDoorType))
            {
                SelectedDoorType = null;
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

        private void MarkDirty()
        {
            if (!_loading)
            {
                IsDirty = true;
            }
        }

        private static string NewId(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);

        private static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
