using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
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
        private string _groupBlockPattern = GroupBlockNames.DefaultPattern;
        private MaterialRowViewModel? _selectedMaterial;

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
            RemoveMaterialCommand = new RelayCommand(RemoveMaterial, () => SelectedMaterial != null);
            SaveCommand = new RelayCommand(Save);
            ResetCommand = new RelayCommand(() => _commands.Send(SettingsCommandNames.Reset));
            UseLevelHeightCommand = new RelayCommand(() => ManualWallHeight = false);

            Materials.CollectionChanged += (sender, args) =>
            {
                OnPropertyChanged(nameof(MaterialsSummary));
                OnPropertyChanged(nameof(MissingPatternsText));
            };

            _service.Changed += (sender, args) => Reload();
            Reload();
        }

        public ObservableCollection<MaterialRowViewModel> Materials { get; } = new ObservableCollection<MaterialRowViewModel>();

        public ObservableCollection<LayerRowViewModel> Layers { get; } = new ObservableCollection<LayerRowViewModel>();

        public ObservableCollection<NamingRuleRowViewModel> NamingRules { get; } = new ObservableCollection<NamingRuleRowViewModel>();

        public double DrawingScale
        {
            get => _drawingScale;
            set
            {
                if (Change(ref _drawingScale, value))
                {
                    OnPropertyChanged(nameof(TextHeightText));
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
                return missing.Length == 0 ? string.Empty : "Máy chưa có mẫu: " + string.Join(", ", missing) + " — bấm ô hatch › Thêm thư viện";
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

        public ICommand SaveCommand { get; }

        public ICommand ResetCommand { get; }

        /// <summary>Bỏ cao tường cố định → cao theo tầng.</summary>
        public ICommand UseLevelHeightCommand { get; }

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
                GroupBlockPattern = _loaded.Naming.GroupBlock;

                Materials.Clear();
                foreach (MaterialDefinition m in _loaded.Materials)
                {
                    var row = new MaterialRowViewModel(m, MarkDirty, _hatchPicker, RefreshHatchAvailability);
                    Materials.Add(row);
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
            settings.Layers = Layers.Select(l => l.ToModel()).ToList();
            settings.Naming.Rules = NamingRules.Select(r => r.ToModel()).ToList();
            settings.Naming.GroupBlock = string.IsNullOrWhiteSpace(GroupBlockPattern) ? GroupBlockNames.DefaultPattern : GroupBlockPattern.Trim();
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
                _hatchPicker,
                RefreshHatchAvailability);
            Materials.Add(row);
            SelectedMaterial = row;
            MarkDirty();
        }

        private void RemoveMaterial()
        {
            if (SelectedMaterial != null && Materials.Remove(SelectedMaterial))
            {
                SelectedMaterial = null;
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
