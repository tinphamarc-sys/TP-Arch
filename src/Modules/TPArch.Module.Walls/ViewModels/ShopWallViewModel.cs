using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Tab "Shop Tường" (ảnh docs/reference/sxcad-ui/01-shop-tuong.png; specs wall-draw, wall-finish, wall-edit).
    /// Nút chỉ GỬI LỆNH TPA_WALL_*. Từ R2b thông số vẽ = kiểu đang chọn + mini panel (<see cref="WallsRuntime.CurrentTemplate"/>);
    /// sửa tường bằng mini panel khi bấm chọn tường — tab chỉ còn danh sách kiểu + nút dựng tường.
    /// Không gọi AutoCAD API (rule wpf-mvvm).
    /// </summary>
    public sealed class ShopWallViewModel : ObservableObject
    {
        private IReadOnlyList<KeyHintItem> _drawKeys = Array.Empty<KeyHintItem>();
        private IReadOnlyDictionary<string, string> _tips = new Dictionary<string, string>();
        private IReadOnlyList<KeyHintItem> _doorKeys = Array.Empty<KeyHintItem>();

        private readonly ISettingsService _settings;
        private readonly ICommandSender _commands;
        private readonly WallEditSession _session;

        private ProjectSettings _current = new ProjectSettings();
        private string _name = "T";
        private string _materialId = string.Empty;
        private double _thickness;
        private string _justification = WallJustification.Left;
        private double _axisOffset;
        private double _offsetAmount = 50;
        private bool _hatch;
        private bool _manualHeight;
        private double _manualHeightValue;

        private string _doorTypeId = string.Empty;
        private double _openingWidth = 900;
        private double _openingHeight = 2200;
        private double _openingSill;
        private string _placement = TPArch.UI.State.ToolState.GetString("doors.placement", OpeningPlacement.Center);
        private bool _loadingOpening;

        private readonly WallTypeStore? _types;
        private string _typeId = string.Empty;
        private WallTypeItem? _selectedType;
        private bool _loadingType;

        private readonly DoorTypeStore? _doorTypes;
        private DoorTypeItem? _selectedDoorType;
        private bool _loadingDoorType;

        internal ShopWallViewModel(ISettingsService settings, ICommandSender commands, WallEditSession session, WallTypeStore? types,
            DoorTypeStore? doorTypes = null)
        {
            _doorTypes = doorTypes;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _types = types;

            var defaults = new WallTemplate();
            Finishes = new ObservableCollection<FinishRowViewModel>
            {
                new FinishRowViewModel("Trái", true, defaults.Finishes.Left),
                new FinishRowViewModel("Phải", true, defaults.Finishes.Right),
                new FinishRowViewModel("Trên", false, defaults.Finishes.Top),
                new FinishRowViewModel("Dưới", false, defaults.Finishes.Bottom),
            };

            FromCurveCommand = Send(WallCommandNames.FromCurve);
            DrawCommand = Send(WallCommandNames.Draw);
            EditCommand = Send(WallCommandNames.Edit);
            DeleteCommand = Send(WallCommandNames.Delete);
            UpdateCommand = new RelayCommand(() => _commands.Send(WallCommandNames.Update), () => _session.IsEditing);
            CancelEditCommand = new RelayCommand(() => _session.EndEdit(), () => _session.IsEditing);

            AddOpeningCommand = Send(WallCommandNames.OpeningAdd);
            EditOpeningCommand = Send(WallCommandNames.OpeningEdit);
            DeleteOpeningCommand = Send(WallCommandNames.OpeningDelete);
            FlipOpeningCommand = Send(WallCommandNames.OpeningFlip);
            DoorLibraryCommand = Send(WallCommandNames.DoorLibrary);
            ReplaceOpeningCommand = Send(WallCommandNames.OpeningReplace);
            TrimCommand = Send(WallCommandNames.Trim);
            SplitCommand = Send(WallCommandNames.Split);
            MergeCommand = Send(WallCommandNames.Merge);
            FilletCommand = Send(WallCommandNames.Fillet);
            ChamferCommand = Send(WallCommandNames.Chamfer);
            TrimCadCommand = Send(WallCommandNames.TrimCad);
            ExtendCommand = Send(WallCommandNames.Extend);
            OffsetCommand = Send(WallCommandNames.Offset);
            CopyCommand = Send(WallCommandNames.Copy);
            ArrayCommand = Send(WallCommandNames.Array);
            ExplodeCommand = Send(WallCommandNames.Explode);
            GridFormCommand = Send(WallCommandNames.GridForm);
            AssignCommand = Send(WallCommandNames.AssignToPlan);

            // Lệch tim (spec wall-edit.md): đặt thân tường giữa tim, lệch trái / phải một khoảng; đang sửa tường → bấm Cập nhật.
            OffsetLeftCommand = new RelayCommand(() => SetPlacement(OffsetAmount));
            OffsetCenterCommand = new RelayCommand(() => SetPlacement(0));
            OffsetRightCommand = new RelayCommand(() => SetPlacement(-OffsetAmount));
            UpdateOpeningCommand = new RelayCommand(() => _commands.Send(WallCommandNames.OpeningUpdate), () => _session.IsEditingOpening);
            CancelOpeningEditCommand = new RelayCommand(() => _session.EndOpeningEdit(), () => _session.IsEditingOpening);

            TypesCommand = Send(WallCommandNames.Types);

            // Bấm một kiểu trong danh sách = chọn kiểu đó + vẽ / đặt LUÔN (người dùng chốt 11/11 — không phải bấm thêm nút Vẽ tường / Đặt cửa); nhấp đúp = sửa kiểu.
            // Lệnh vẽ chờ qua khoảng nhấp đúp của Windows: nhấp đúp hủy lệnh chờ (không để tên lệnh sửa kiểu bị gõ vào lời nhắc lệnh vẽ).
            _clickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(DoubleClickMilliseconds()) };
            _clickTimer.Tick += (sender, args) =>
            {
                _clickTimer.Stop();
                string? command = _pendingClick;
                _pendingClick = null;
                if (command != null)
                {
                    _commands.Send(command);
                }
            };
            DrawTypeCommand = new RelayCommand(p =>
            {
                if (p is WallTypeItem item)
                {
                    SelectedType = item;
                }

                QueueAfterDoubleClick(WallCommandNames.Draw);
            });
            PlaceDoorTypeCommand = new RelayCommand(p =>
            {
                if (p is DoorTypeItem item)
                {
                    SelectedDoorType = item;
                }

                QueueAfterDoubleClick(WallCommandNames.OpeningAdd);
            });
            EditTypeCommand = new RelayCommand(p =>
            {
                CancelQueuedClick(); // nhấp đúp: không vẽ
                if (_types != null && p is WallTypeItem item)
                {
                    _types.PendingSelect = item.Id;
                }

                _commands.Send(WallCommandNames.Types);
            });

            ScheduleCommand = Send(WallCommandNames.Schedule);
            ScheduleUpdateCommand = Send(WallCommandNames.ScheduleUpdate);
            DoorScheduleCommand = Send(WallCommandNames.DoorSchedule);
            DoorTypesCommand = Send(WallCommandNames.DoorTypes);
            DoorCategoriesCommand = Send(TpaCommandNames.DoorCategories);
            EditDoorTypeCommand = new RelayCommand(p =>
            {
                CancelQueuedClick(); // nhấp đúp: không đặt cửa
                if (_doorTypes != null && p is DoorTypeItem item)
                {
                    _doorTypes.PendingSelect = item.Id;
                }

                _commands.Send(WallCommandNames.DoorTypes);
            });
            if (_doorTypes != null)
            {
                DoorTypeStore doorStore = _doorTypes;
                doorStore.Changed += (sender, args) => ReloadDoorTypes();
                doorStore.CurrentChanged += (sender, args) =>
                {
                    if (_selectedDoorType?.Id != doorStore.CurrentId)
                    {
                        _loadingDoorType = true;
                        SelectedDoorType = DoorTypeItems.FirstOrDefault(t => t.Id == doorStore.CurrentId);
                        _loadingDoorType = false;
                    }
                };
            }

            ReloadSettings();
            LoadTemplate(WallTemplate.FromSettings(_current));
            ReloadTypes();
            ReloadDoorTypes();
            if (_types != null)
            {
                WallTypeStore store = _types;
                store.Changed += (sender, args) => ReloadTypes();
                store.CurrentChanged += (sender, args) =>
                {
                    if (_selectedType?.Id != store.CurrentId)
                    {
                        _typeId = store.CurrentId;
                        SelectTypeSilently(_typeId);
                    }
                };
            }

            _settings.Changed += (sender, args) => ReloadSettings();
            _session.OpeningEditStarted += (sender, args) =>
            {
                if (_session.LoadedOpening != null)
                {
                    LoadOpening(_session.LoadedOpening);
                }
            };
            _session.OpeningTemplatePublished += (sender, args) =>
            {
                if (_session.LastOpening != null)
                {
                    LoadOpening(_session.LastOpening);
                }
            };
            _session.StateChanged += (sender, args) =>
            {
                OnPropertyChanged(nameof(IsEditing));
                OnPropertyChanged(nameof(EditingText));
                OnPropertyChanged(nameof(IsEditingOpening));
                OnPropertyChanged(nameof(OpeningEditingText));
                RelayCommand.RaiseCanExecuteChanged();
            };
            _session.OpeningTemplateProvider = BuildOpeningTemplate;
            _session.PlacementProvider = () => Placement;
        }

        public ObservableCollection<OptionItem> Materials { get; } = new ObservableCollection<OptionItem>();

        public IReadOnlyList<OptionItem> Justifications { get; } = new[]
        {
            new OptionItem(WallJustification.Left, "Mép trái"),
            new OptionItem(WallJustification.Center, "Tim"),
            new OptionItem(WallJustification.Right, "Mép phải"),
        };

        public IReadOnlyList<OptionItem> FinishTypes { get; } = new[]
        {
            new OptionItem(FinishType.Inner, "Trát trong"),
            new OptionItem(FinishType.Outer, "Trát ngoài"),
            new OptionItem(FinishType.None, "Không trát"),
        };

        /// <summary>Loại cửa từ Cài đặt: "Cửa đi (D)".</summary>
        public ObservableCollection<OptionItem> DoorTypes { get; } = new ObservableCollection<OptionItem>();

        public IReadOnlyList<OptionItem> Placements { get; } = new[]
        {
            new OptionItem(OpeningPlacement.Center, "Giữa"),
            new OptionItem(OpeningPlacement.Start, "Mép trái"),
            new OptionItem(OpeningPlacement.End, "Mép phải"),
        };

        /// <summary>Trái, Phải, Trên, Dưới.</summary>
        public ObservableCollection<FinishRowViewModel> Finishes { get; }

        // ---------- Kiểu tường (R2a) ----------

        /// <summary>Kiểu tường của bản vẽ đang mở.</summary>
        public ObservableCollection<WallTypeItem> WallTypes { get; } = new ObservableCollection<WallTypeItem>();

        /// <summary>
        /// Kiểu đang chọn: vẽ tường mới theo kiểu này. Đang sửa tường (bấm chọn tường) → chọn kiểu khác rồi ✔ Cập nhật = đổi kiểu
        /// cho các tường đó.
        /// </summary>
        public WallTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (!SetProperty(ref _selectedType, value) || _loadingType || value is null)
                {
                    return;
                }

                ApplyType(value.Id);
                if (_types != null)
                {
                    _types.CurrentId = value.Id;
                }
            }
        }

        /// <summary>Phím trong lúc vẽ tường (theo bảng Phím tắt — module gán, đổi khi người dùng lưu phím mới).</summary>
        public IReadOnlyList<KeyHintItem> DrawKeys
        {
            get => _drawKeys;
            set => SetProperty(ref _drawKeys, value ?? Array.Empty<KeyHintItem>());
        }

        /// <summary>Chú thích rê chuột của nút lệnh: "Tên · gõ tắt" (module gán theo bảng Phím tắt; XAML bind <c>Tips[TPA_…]</c>).</summary>
        public IReadOnlyDictionary<string, string> Tips
        {
            get => _tips;
            set => SetProperty(ref _tips, value ?? new Dictionary<string, string>());
        }

        /// <summary>Phím trong lúc đặt cửa.</summary>
        public IReadOnlyList<KeyHintItem> DoorKeys
        {
            get => _doorKeys;
            set => SetProperty(ref _doorKeys, value ?? Array.Empty<KeyHintItem>());
        }

        /// <summary>Gợi ý dưới danh sách kiểu.</summary>
        public string TypeHint => "Bấm kiểu để vẽ tường theo kiểu đó ngay. Nhấp đúp để sửa kiểu (mọi tường cùng kiểu đổi theo). "
            + "Bấm chọn tường trên bản vẽ → bảng nhỏ để đổi kiểu / sửa.";

        public ICommand TypesCommand { get; } = null!;

        // ---------- Kiểu cửa (R2c) ----------

        public ObservableCollection<DoorTypeItem> DoorTypeItems { get; } = new ObservableCollection<DoorTypeItem>();

        /// <summary>Kiểu cửa để đặt (Chèn cửa). Nhấp đúp = sửa kiểu.</summary>
        public DoorTypeItem? SelectedDoorType
        {
            get => _selectedDoorType;
            set
            {
                if (SetProperty(ref _selectedDoorType, value) && !_loadingDoorType && value != null && _doorTypes != null)
                {
                    _doorTypes.CurrentId = value.Id;
                }
            }
        }

        public ICommand DoorTypesCommand { get; } = null!;

        /// <summary>Bảng Loại cửa (mã tiền tố D / W…, cách vẽ) — chuyển từ tab Tiêu chuẩn 02/11.</summary>
        public ICommand DoorCategoriesCommand { get; } = null!;

        /// <summary>Tab Thống kê (R2d): đặt bảng thống kê tường theo kiểu.</summary>
        public ICommand ScheduleCommand { get; } = null!;

        public ICommand ScheduleUpdateCommand { get; } = null!;

        public ICommand DoorScheduleCommand { get; } = null!;

        public ICommand EditDoorTypeCommand { get; } = null!;

        public ICommand EditTypeCommand { get; } = null!;

        /// <summary>Bấm một kiểu tường = chọn kiểu + vẽ tường luôn.</summary>
        public ICommand DrawTypeCommand { get; } = null!;

        /// <summary>Bấm một kiểu cửa = chọn kiểu + đặt cửa luôn.</summary>
        public ICommand PlaceDoorTypeCommand { get; } = null!;

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }

        public string MaterialId
        {
            get => _materialId;
            set => SetProperty(ref _materialId, value ?? string.Empty);
        }

        public double Thickness
        {
            get => _thickness;
            set => SetProperty(ref _thickness, value);
        }

        public string Justification
        {
            get => _justification;
            set
            {
                if (SetProperty(ref _justification, value ?? WallJustification.Left))
                {
                    OnPropertyChanged(nameof(OffsetText));
                }
            }
        }

        /// <summary>Bề dày chọn nhanh (ô Bề dày vẫn gõ được số khác).</summary>
        public IReadOnlyList<double> ThicknessOptions { get; } = new[] { 80.0, 100, 150, 200, 250, 300 };

        /// <summary>Lệch tim hiện tại (mm, dương = trái) — đặt bằng nút Lệch trái / Tim / Lệch phải.</summary>
        public double AxisOffset
        {
            get => _axisOffset;
            set
            {
                if (SetProperty(ref _axisOffset, value))
                {
                    OnPropertyChanged(nameof(OffsetText));
                }
            }
        }

        /// <summary>Khoảng lệch gõ trên tab (mm) cho nút Lệch trái / Lệch phải.</summary>
        public double OffsetAmount
        {
            get => _offsetAmount;
            set => SetProperty(ref _offsetAmount, Math.Abs(value));
        }

        public string OffsetText
        {
            get
            {
                string from = Justification == WallJustification.Center ? "tim" : Justification == WallJustification.Right ? "mép phải" : "mép trái";
                if (Math.Abs(AxisOffset) < 0.01)
                {
                    return $"Thân tường: {from} trên đường vẽ (tim trục).";
                }

                return $"Thân tường: {from} lệch {(AxisOffset > 0 ? "trái" : "phải")} {Math.Abs(AxisOffset):0.#} mm so với tim trục.";
            }
        }

        public ICommand OffsetLeftCommand { get; private set; } = null!;

        public ICommand OffsetCenterCommand { get; private set; } = null!;

        public ICommand OffsetRightCommand { get; private set; } = null!;

        public ICommand GridFormCommand { get; private set; } = null!;

        public ICommand AssignCommand { get; private set; } = null!;

        public bool Hatch
        {
            get => _hatch;
            set => SetProperty(ref _hatch, value);
        }

        public bool ManualHeight
        {
            get => _manualHeight;
            set
            {
                if (SetProperty(ref _manualHeight, value))
                {
                    HeightChanged();
                }
            }
        }

        public double ManualHeightValue
        {
            get => _manualHeightValue;
            set
            {
                if (SetProperty(ref _manualHeightValue, value))
                {
                    HeightChanged();
                }
            }
        }

        /// <summary>Chiều cao tường sẽ dùng khi vẽ: nhập tay, hoặc tự tính theo Cài đặt.</summary>
        public double EffectiveHeight => ManualHeight ? ManualHeightValue : SettingsRules.WallHeight(_current);

        public string AutoHeightText =>
            $"(không chọn → cao {SettingsRules.WallHeight(_current).ToString("0.##", CultureInfo.InvariantCulture)} theo "
            + (_settings is LevelAwareSettings levels && levels.CurrentLevelName.Length > 0
                ? $"tầng đang vẽ \"{levels.CurrentLevelName}\" — tab Công trình)"
                : "Cài đặt)");

        /// <summary>Đổi loại cửa (người dùng chọn) → điền sẵn kích thước mặc định theo kiểu ký hiệu.</summary>
        public string DoorTypeId
        {
            get => _doorTypeId;
            set
            {
                if (SetProperty(ref _doorTypeId, value ?? string.Empty) && !_loadingOpening && _doorTypeId.Length > 0)
                {
                    string symbol = _current.FindDoorType(_doorTypeId)?.Symbol ?? DoorSymbol.Guess(_doorTypeId);
                    OpeningTemplate defaults = OpeningTemplate.DefaultFor(_doorTypeId, symbol);
                    OpeningWidth = defaults.Width;
                    OpeningHeight = defaults.Height;
                    OpeningSill = defaults.SillHeight;
                }
            }
        }

        public double OpeningWidth
        {
            get => _openingWidth;
            set => SetProperty(ref _openingWidth, value);
        }

        public double OpeningHeight
        {
            get => _openingHeight;
            set => SetProperty(ref _openingHeight, value);
        }

        /// <summary>Cao độ đáy ô cửa so với chân tường.</summary>
        public double OpeningSill
        {
            get => _openingSill;
            set => SetProperty(ref _openingSill, value);
        }

        public string Placement
        {
            get => _placement;
            set
            {
                if (SetProperty(ref _placement, value ?? OpeningPlacement.Center))
                {
                    TPArch.UI.State.ToolState.SetString("doors.placement", _placement);
                }
            }
        }

        public bool IsEditingOpening => _session.IsEditingOpening;

        public string OpeningEditingText => _session.IsEditingOpening ? "Đang sửa: " + _session.OpeningCaption : string.Empty;

        public ICommand AddOpeningCommand { get; }

        public ICommand EditOpeningCommand { get; }

        public ICommand UpdateOpeningCommand { get; }

        public ICommand DeleteOpeningCommand { get; }

        public ICommand FlipOpeningCommand { get; }

        public ICommand DoorLibraryCommand { get; }

        public ICommand ReplaceOpeningCommand { get; }

        public ICommand TrimCommand { get; }

        /// <summary>Tách tường (2 điểm / 1 điểm / cạnh) → đoạn riêng, đổi kiểu đoạn đó.</summary>
        public ICommand SplitCommand { get; }

        /// <summary>Gộp hai tường nối đầu nhau.</summary>
        public ICommand MergeCommand { get; }

        /// <summary>Bo tường như FILLET (F1).</summary>
        public ICommand FilletCommand { get; }

        /// <summary>Lệnh theo nhịp AutoCAD (AGENTS.md mục 21): CHAMFER, TRIM, EXTEND, OFFSET, COPY, ARRAY.</summary>
        public ICommand ChamferCommand { get; }

        public ICommand TrimCadCommand { get; }

        public ICommand ExtendCommand { get; }

        public ICommand OffsetCommand { get; }

        public ICommand CopyCommand { get; }

        public ICommand ArrayCommand { get; }

        /// <summary>Tách rời tường gấp khúc thành từng đoạn như EXPLODE (X1).</summary>
        public ICommand ExplodeCommand { get; }

        /// <summary>Tự trim giao khi vẽ / sửa / xóa tường.</summary>
        public bool AutoJoin
        {
            get => WallsRuntime.AutoJoin;
            set
            {
                if (WallsRuntime.AutoJoin != value)
                {
                    WallsRuntime.AutoJoin = value;
                    OnPropertyChanged();
                }
            }
        }

        public ICommand CancelOpeningEditCommand { get; }

        public bool IsEditing => _session.IsEditing;

        public string EditingText => !_session.IsEditing
            ? string.Empty
            : $"Đang sửa {_session.EditingCount} tường" + (_session.FromSelection ? " đang chọn (ESC = thôi)" : string.Empty);

        public ICommand FromCurveCommand { get; }

        public ICommand DrawCommand { get; }

        public ICommand EditCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand UpdateCommand { get; }

        public ICommand CancelEditCommand { get; }

        /// <summary>Bộ thông số đang hiện trên tab (bản mới mỗi lần gọi).</summary>
        private void SetPlacement(double offset)
        {
            Justification = WallJustification.Center;
            AxisOffset = offset;
        }

        public WallTemplate BuildTemplate() => new WallTemplate
        {
            Name = Name,
            TypeId = _typeId,
            MaterialId = MaterialId,
            Thickness = Thickness,
            Justification = Justification,
            AxisOffset = AxisOffset,
            Hatch = Hatch,
            ManualHeight = ManualHeight,
            ManualHeightValue = ManualHeightValue,
            Finishes = new WallFinishes
            {
                Left = Finishes[0].ToFinish(),
                Right = Finishes[1].ToFinish(),
                Top = Finishes[2].ToFinish(),
                Bottom = Finishes[3].ToFinish(),
            },
        };

        public OpeningTemplate BuildOpeningTemplate() => new OpeningTemplate
        {
            DoorTypeId = DoorTypeId,
            Width = OpeningWidth,
            Height = OpeningHeight,
            SillHeight = OpeningSill,
        };

        /// <summary>Nạp thông số cửa đang sửa (không điền lại kích thước mặc định).</summary>
        public void LoadOpening(OpeningTemplate opening)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            _loadingOpening = true;
            try
            {
                if (opening.DoorTypeId.Length > 0 && DoorTypes.All(d => d.Value != opening.DoorTypeId))
                {
                    DoorTypes.Add(new OptionItem(opening.DoorTypeId, $"(không còn trong Cài đặt: {opening.DoorTypeId})"));
                }

                DoorTypeId = opening.DoorTypeId;
                OpeningWidth = opening.Width;
                OpeningHeight = opening.Height;
                OpeningSill = opening.SillHeight;
            }
            finally
            {
                _loadingOpening = false;
            }
        }

        public void LoadTemplate(WallTemplate template)
        {
            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            Name = template.Name;
            _typeId = template.TypeId ?? string.Empty;
            SelectTypeSilently(_typeId);
            EnsureMaterialListed(template.MaterialId);
            MaterialId = template.MaterialId;
            Thickness = template.Thickness;
            Justification = template.Justification;
            AxisOffset = template.AxisOffset;
            Hatch = template.Hatch;
            ManualHeight = template.ManualHeight;
            ManualHeightValue = template.ManualHeightValue;
            Finishes[0].Load(template.Finishes.Left);
            Finishes[1].Load(template.Finishes.Right);
            Finishes[2].Load(template.Finishes.Top);
            Finishes[3].Load(template.Finishes.Bottom);
            HeightChanged();
        }

        private ICommand Send(string commandName) => new RelayCommand(() => _commands.Send(commandName));

        private readonly DispatcherTimer _clickTimer;
        private string? _pendingClick;

        private void QueueAfterDoubleClick(string command)
        {
            _pendingClick = command;
            _clickTimer.Stop();
            _clickTimer.Start();
        }

        private void CancelQueuedClick()
        {
            _clickTimer.Stop();
            _pendingClick = null;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

        private static double DoubleClickMilliseconds()
        {
            try
            {
                return Math.Max(GetDoubleClickTime(), 200);
            }
            catch (Exception)
            {
                return 500;
            }
        }

        private void ReloadDoorTypes()
        {
            if (_doorTypes is null)
            {
                return;
            }

            _loadingDoorType = true;
            try
            {
                // Mã / kích thước có thể đổi → dựng lại các mục.
                DoorTypeItems.Clear();
                foreach (DoorType type in _doorTypes.Types)
                {
                    DoorTypeItems.Add(new DoorTypeItem(type, _current));
                }

                string id = _doorTypes.Current?.Id ?? string.Empty;
                _selectedDoorType = null;
                SelectedDoorType = DoorTypeItems.FirstOrDefault(t => t.Id == id);
            }
            finally
            {
                _loadingDoorType = false;
            }
        }

        /// <summary>Đọc lại danh sách kiểu (đổi bản vẽ, vừa lưu bảng kiểu, UNDO). Không đang sửa → nạp lại thông số kiểu đang chọn.</summary>
        private void ReloadTypes()
        {
            if (_types is null)
            {
                return;
            }

            _loadingType = true;
            try
            {
                WallTypes.Clear();
                foreach (WallType type in _types.Types)
                {
                    WallTypes.Add(new WallTypeItem(type, _current.Materials));
                }
            }
            finally
            {
                _loadingType = false;
            }

            string id = WallTypes.Any(t => t.Id == _typeId) ? _typeId : _types.Current?.Id ?? string.Empty;
            _selectedType = null;
            SelectedType = WallTypes.FirstOrDefault(t => t.Id == id);
        }

        /// <summary>Đưa vật liệu / bề dày / hatch / trát của kiểu vào bộ thông số (giữ Vẽ từ, lệch tim, cao).</summary>
        private void ApplyType(string id)
        {
            WallType? type = _types is null ? null : WallTypeRules.Find(_types.Types, id);
            if (type is null)
            {
                return;
            }

            _typeId = type.Id;
            EnsureMaterialListed(type.MaterialId);
            MaterialId = type.MaterialId;
            Thickness = type.Thickness;
            Hatch = type.Hatch;
            Finishes[0].Load(type.Finishes.Left);
            Finishes[1].Load(type.Finishes.Right);
            Finishes[2].Load(type.Finishes.Top);
            Finishes[3].Load(type.Finishes.Bottom);
            HeightChanged();
        }

        private void SelectTypeSilently(string id)
        {
            _loadingType = true;
            try
            {
                SelectedType = WallTypes.FirstOrDefault(t => t.Id == id);
            }
            finally
            {
                _loadingType = false;
            }

            OnPropertyChanged(nameof(TypeHint));
        }

        /// <summary>Nạp lại danh sách vật liệu + chiều cao tự tính khi cài đặt đổi / chuyển bản vẽ.</summary>
        private void ReloadSettings()
        {
            _current = _settings.GetCurrent();
            string keep = _materialId;

            Materials.Clear();
            foreach (MaterialDefinition material in _current.Materials)
            {
                string label = string.IsNullOrWhiteSpace(material.Code) ? material.Name : $"{material.Name} ({material.Code})";
                Materials.Add(new OptionItem(material.Id, label));
            }

            // Loại cửa: giữ lựa chọn nếu còn; không thì loại đầu tiên (điền kích thước mặc định của nó).
            string keepDoor = _doorTypeId;
            _loadingOpening = true;
            DoorTypes.Clear();
            foreach (DoorTypeDefinition door in _current.DoorTypes)
            {
                string label = string.IsNullOrWhiteSpace(door.Code) ? door.Name : $"{door.Name} ({door.Code})";
                DoorTypes.Add(new OptionItem(door.Id, label));
            }

            _loadingOpening = false;
            if (DoorTypes.Any(d => d.Value == keepDoor))
            {
                _loadingOpening = true;
                DoorTypeId = keepDoor;
                _loadingOpening = false;
                OnPropertyChanged(nameof(DoorTypeId));
            }
            else
            {
                _doorTypeId = string.Empty;
                DoorTypeId = DoorTypes.FirstOrDefault()?.Value ?? string.Empty;
            }

            // Vật liệu đang chọn không còn → chọn vật liệu đầu tiên.
            MaterialId = Materials.Any(m => m.Value == keep) ? keep : Materials.FirstOrDefault()?.Value ?? string.Empty;
            OnPropertyChanged(nameof(MaterialId));
            OnPropertyChanged(nameof(AutoHeightText));
            HeightChanged();
            ReloadTypes(); // hình mẫu kiểu tường vẽ theo mẫu hatch của vật liệu
        }

        /// <summary>Tường đang sửa có vật liệu đã bị xóa khỏi Cài đặt → vẫn hiện để người dùng thấy và đổi.</summary>
        private void EnsureMaterialListed(string materialId)
        {
            if (!string.IsNullOrEmpty(materialId) && Materials.All(m => m.Value != materialId))
            {
                Materials.Add(new OptionItem(materialId, $"(không còn trong Cài đặt: {materialId})"));
            }
        }

        private void HeightChanged()
        {
            OnPropertyChanged(nameof(EffectiveHeight));
            foreach (FinishRowViewModel row in Finishes)
            {
                row.WallHeight = EffectiveHeight;
            }
        }
    }
}
