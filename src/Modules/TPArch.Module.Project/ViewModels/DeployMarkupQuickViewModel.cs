using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một thay đổi trên mini panel ký hiệu mặt bằng gốc → lệnh <c>TPA_ROOM_DEPLOY_MARKUP</c> (workflow v2 V4).</summary>
    public sealed class DeployMarkupPatch
    {
        /// <summary><see cref="DeployMarkupRules.BoxId"/> / <see cref="DeployMarkupRules.ElevId"/> / <see cref="DeployMarkupRules.CalloutId"/>.</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>Ô hướng nhìn bật / tắt (0 trên, 1 phải, 2 dưới, 3 trái) — bật / tắt cả MẶT CẮT đó (người dùng chốt 08/11).</summary>
        public int? Slot { get; set; }

        public bool SlotOn { get; set; }

        /// <summary>Cách mặt ngoài tường (mm giấy).</summary>
        public double? OffsetPaper { get; set; }

        /// <summary>Bo góc (mm giấy).</summary>
        public double? RadiusPaper { get; set; }

        /// <summary>Ẩn / hiện nét đứt của phòng đang chọn (icon con mắt ở panel trích đoạn — V4b, luôn chỉ áp phòng đang chọn).</summary>
        public bool? BoxHidden { get; set; }

        /// <summary>Nút gạt phạm vi: true = "Phòng này" (đặt riêng); false = "Mọi phòng" (về kiểu chung).</summary>
        public bool? OnlyThis { get; set; }

        /// <summary>Đang ở phạm vi "Phòng này" (thay đổi cách / bo / nét chỉ áp phòng đang chọn).</summary>
        public bool Local { get; set; }

        /// <summary>Nét (⚙): độ dày mm giấy; null = không đổi.</summary>
        public double? WidthPaper { get; set; }

        /// <summary>Kiểu nét (rỗng = theo layer); null = không đổi.</summary>
        public string? Linetype { get; set; }

        /// <summary>Tỷ lệ nét (0 = tự theo tỷ lệ bản vẽ); null = không đổi.</summary>
        public double? LinetypeScale { get; set; }

        /// <summary>Layer (rỗng = layer viền của tool); null = không đổi.</summary>
        public string? Layer { get; set; }

        /// <summary>Màu ACI (256 = theo layer); null = không đổi.</summary>
        public short? Color { get; set; }

        /// <summary>Có đổi nét đứt (cách, bo góc, nét) — áp theo phạm vi.</summary>
        public bool ChangesBox => OffsetPaper.HasValue || RadiusPaper.HasValue || WidthPaper.HasValue || Linetype != null || LinetypeScale.HasValue || Layer != null || Color.HasValue;

        /// <summary>Số chi tiết (rỗng = tự động); null = không đổi.</summary>
        public string? Detail { get; set; }

        /// <summary>Số bản vẽ (rỗng = tự động); null = không đổi.</summary>
        public string? Sheet { get; set; }

        /// <summary>Tên chi tiết trên vai leader (rỗng = theo tên phòng); null = không đổi.</summary>
        public string? CalloutName { get; set; }

        /// <summary>Mẫu ký hiệu (tên block thư viện, rỗng = mẫu của tool); null = không đổi.</summary>
        public string? Symbol { get; set; }

        /// <summary>Chọn block trong bản vẽ làm mẫu mới.</summary>
        public bool PickSymbol { get; set; }

        /// <summary>Panel đang mở từ ký hiệu trên mặt bằng TRÍCH ĐOẠN (không phải mặt bằng gốc).</summary>
        public bool InDrawing { get; set; }

        /// <summary>Ô "Chỉ bản vẽ này": true = mẫu riêng cho trích đoạn; false = về đồng bộ; null = không đổi.</summary>
        public bool? DrawingOnly { get; set; }

        /// <summary>Đánh số lại mọi trích đoạn.</summary>
        public bool Renumber { get; set; }

        /// <summary>Áp khi rời ô đang gõ (không kéo focus về bản vẽ — người dùng đang bấm sang ô khác).</summary>
        public bool Typed { get; set; }

        /// <summary>Handle neo các bộ đang chọn lúc đổi ô (bảng nhỏ ghi vào).</summary>
        public List<long> Anchors { get; set; } = new List<long>();
    }

    /// <summary>Dữ liệu nạp mini panel (đọc từ bản vẽ — bộ theo dõi chọn).</summary>
    public sealed class DeployMarkupInfo
    {
        public string Kind { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        /// <summary>Ô hướng nhìn: tên mặt cắt (rỗng = ô không có mặt cắt) + đang bật.</summary>
        public List<(string Name, bool On)> Slots { get; } = new List<(string Name, bool On)>();

        public double OffsetPaper { get; set; }

        public double RadiusPaper { get; set; }

        public bool BoxHidden { get; set; }

        public bool OnlyThis { get; set; }

        /// <summary>Nét của nét đứt (⚙).</summary>
        public DeployLineStyle Line { get; set; } = new DeployLineStyle();

        /// <summary>Layer viền mặc định của tool (dòng "Mặc định" của ô Layer).</summary>
        public string DefaultLayer { get; set; } = string.Empty;

        /// <summary>Tỷ lệ bản vẽ (ghi ở "Tự (1:50)").</summary>
        public double Scale { get; set; } = 50;

        public List<string> Layers { get; } = new List<string>();

        public List<string> Linetypes { get; } = new List<string>();

        public string Detail { get; set; } = string.Empty;

        public bool DetailAuto { get; set; } = true;

        public string Sheet { get; set; } = string.Empty;

        public bool SheetAuto { get; set; } = true;

        /// <summary>Tên chi tiết trên vai leader (trích đoạn).</summary>
        public string CalloutName { get; set; } = string.Empty;

        public bool CalloutNameAuto { get; set; } = true;

        /// <summary>Mẫu đang dùng (tên block; rỗng = mẫu của tool) + các mẫu cùng loại trong thư viện.</summary>
        public string Symbol { get; set; } = string.Empty;

        /// <summary>Mở từ ký hiệu hướng nhìn trên trích đoạn → hiện ô "Chỉ bản vẽ này".</summary>
        public bool InDrawing { get; set; }

        /// <summary>Trích đoạn đang đặt mẫu riêng.</summary>
        public bool DrawingOwn { get; set; }

        public List<string> Library { get; } = new List<string>();
    }

    /// <summary>Một ô bật / tắt hướng nhìn.</summary>
    public sealed class DeploySlotItem : ObservableObject
    {
        private readonly Action<DeploySlotItem> _changed;
        private bool _isOn;
        private bool _loading;
        private string _name = string.Empty;

        public DeploySlotItem(int index, string side, Action<DeploySlotItem> changed)
        {
            Index = index;
            Side = side;
            _changed = changed;
        }

        public int Index { get; }

        public string Side { get; }

        /// <summary>Tên mặt cắt; rỗng = ô không có mặt cắt (không bật được).</summary>
        public string Name => _name;

        /// <summary>Nạp tại chỗ (giữ nguyên đối tượng — ô bind theo chỉ số không bị đứt khi đổi vùng chọn).</summary>
        internal void Set(string name, bool on)
        {
            _name = name ?? string.Empty;
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(HasSection));
            OnPropertyChanged(nameof(Label));
            OnPropertyChanged(nameof(Tip));
            Reset(on);
        }

        public bool HasSection => Name.Length > 0;

        public string Label => HasSection ? Name : "—";

        public string Tip => HasSection ? $"Mặt cắt {Name} · hướng {Side.ToLowerInvariant()}" : $"Hướng {Side.ToLowerInvariant()}: phòng không có cạnh ở phía này";

        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (SetProperty(ref _isOn, value) && !_loading)
                {
                    _changed(this);
                }
            }
        }

        internal void Reset(bool on)
        {
            _loading = true;
            IsOn = on;
            _loading = false;
        }
    }

    /// <summary>Một lựa chọn trong ô chọn của phần "Nét" (kiểu nét, layer, màu): giá trị ghi vào dữ liệu + chữ hiện.</summary>
    public sealed class DeployOption
    {
        public DeployOption(string value, string label)
        {
            Value = value;
            Label = label;
        }

        public string Value { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>Một lựa chọn mẫu ký hiệu trong ô Mẫu.</summary>
    public sealed class DeploySymbolChoice
    {
        public const string PickKey = "\u0001pick";

        public DeploySymbolChoice(string block, string label)
        {
            Block = block;
            Label = label;
        }

        public string Block { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Mini panel ký hiệu mặt bằng gốc (workflow v2 V4, người dùng chốt 08/11) — một panel, nội dung theo ký hiệu đang chọn:
    /// <list type="bullet">
    /// <item>Hướng nhìn: 4 ô bật / tắt (tắt = bỏ cả mặt cắt, ô để trống) + mẫu ký hiệu (mẫu của tool / block tự vẽ trong thư viện / chọn block…).</item>
    /// <item>Nét đứt (V4b): nút gạt phạm vi [Mọi phòng | Phòng này], cách tường + bo góc (mm giấy × tỷ lệ), ⚙ phần "Nét" (độ dày, kiểu nét, tỉ lệ nét, layer, màu).</item>
    /// <item>Trích đoạn: số chi tiết / số bản vẽ (↺ về tự động), mẫu ký hiệu, đánh số lại tất cả, icon con mắt hiện / ẩn nét đứt của phòng.</item>
    /// </list>
    /// Mỗi thay đổi → <see cref="Changed"/> (bảng nhỏ không lấy focus: ô số áp khi Enter / rời ô).
    /// </summary>
    public sealed class DeployMarkupQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _kind = string.Empty;
        private string _offset = string.Empty;
        private string _offsetCommitted = string.Empty;
        private string _radius = string.Empty;
        private string _radiusCommitted = string.Empty;
        private bool _boxHidden;
        private bool _onlyThis;
        private string _detail = string.Empty;
        private string _detailCommitted = string.Empty;
        private string _sheet = string.Empty;
        private string _sheetCommitted = string.Empty;
        private bool _detailAuto;
        private bool _sheetAuto;
        private string _calloutName = string.Empty;
        private string _calloutNameCommitted = string.Empty;
        private bool _calloutNameAuto;
        private DeploySymbolChoice? _symbol;
        private bool _lineOpen;
        private string _width = string.Empty;
        private string _widthCommitted = string.Empty;
        private string _ltScale = string.Empty;
        private string _ltScaleCommitted = string.Empty;
        private double _scale = 50;
        private DeployOption? _linetype;
        private DeployOption? _layer;
        private DeployOption? _color;

        /// <summary>ToolState: phần "Nét" của panel nét đứt đang mở.</summary>
        public const string LineOpenKey = "deploy.markup.lineOpen";

        /// <summary>Chữ của ô Tỷ lệ nét khi tự theo tỷ lệ bản vẽ.</summary>
        public const string AutoText = "Tự";

        public DeployMarkupQuickViewModel()
        {
            // Tham số "enter" = áp bằng Enter (trả focus về bản vẽ); không tham số = rời ô (người dùng đang bấm ô khác).
            CommitOffsetCommand = new RelayCommand(p => CommitOffset(IsEnter(p)));
            CommitRadiusCommand = new RelayCommand(p => CommitRadius(IsEnter(p)));
            CommitDetailCommand = new RelayCommand(p => CommitDetail(IsEnter(p)));
            CommitSheetCommand = new RelayCommand(p => CommitSheet(IsEnter(p)));
            CommitCalloutNameCommand = new RelayCommand(p => CommitCalloutName(IsEnter(p)));
            for (int i = 0; i < 4; i++)
            {
                Slots.Add(new DeploySlotItem(i, DeployMarkupRules.SlotNames[i], OnSlotChanged));
            }
            AutoDetailCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { Detail = string.Empty }), () => !_detailAuto);
            AutoSheetCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { Sheet = string.Empty }), () => !_sheetAuto);
            AutoCalloutNameCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { CalloutName = string.Empty }), () => !_calloutNameAuto);
            RenumberCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { Renumber = true }));
            GotoSheetCommand = new RelayCommand(() => GotoSheetRequested?.Invoke(this, EventArgs.Empty));
            SettingsCommand = new RelayCommand(() => SettingsRequested?.Invoke(this, EventArgs.Empty));
            AddOpeningCommand = new RelayCommand(() => AddOpeningRequested?.Invoke(this, EventArgs.Empty));
            CommitWidthCommand = new RelayCommand(p => CommitWidth(IsEnter(p)));
            CommitLinetypeScaleCommand = new RelayCommand(p => CommitLinetypeScale(IsEnter(p)));
            ToggleBoxCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { BoxHidden = !_boxHidden }));
            ToggleLineCommand = new RelayCommand(() => LineOpen = !LineOpen);
            _lineOpen = ToolState.GetFlag(LineOpenKey, false);
            Colors.Add(new DeployOption("256", "Theo layer"));
            foreach ((short aci, string name) in new[] { ((short)1, "Đỏ"), ((short)2, "Vàng"), ((short)3, "Lục"), ((short)4, "Lam lơ"), ((short)5, "Lam"), ((short)6, "Tím"), ((short)7, "Trắng"), ((short)8, "Xám"), ((short)9, "Xám nhạt") })
            {
                Colors.Add(new DeployOption(aci.ToString(CultureInfo.InvariantCulture), aci.ToString(CultureInfo.InvariantCulture) + " · " + name));
            }
        }

        public event EventHandler<DeployMarkupPatch>? Changed;

        /// <summary>Nút "Đến bản vẽ" (trích đoạn): chỉ đổi khung nhìn — không phải thay đổi bản vẽ, host gửi lệnh riêng.</summary>
        public event EventHandler? GotoSheetRequested;

        /// <summary>Nút "Thiết lập bộ" (V6-8 — thay bảng Triển khai phòng): host gửi lệnh mở panel thiết lập của bộ.</summary>
        public event EventHandler? SettingsRequested;

        /// <summary>Nút "Thêm cửa" (nền đối tác: ô cửa không có block — V6-8).</summary>
        public event EventHandler? AddOpeningRequested;

        private string _gotoTip = "Đến bản vẽ";

        /// <summary>Chú thích nút "Đến bản vẽ": "Tên lệnh · gõ tắt" theo bảng Phím tắt (host gán).</summary>
        public string GotoTip
        {
            get => _gotoTip;
            set => SetProperty(ref _gotoTip, value ?? string.Empty);
        }

        public string Kind
        {
            get => _kind;
            private set
            {
                if (SetProperty(ref _kind, value))
                {
                    OnPropertyChanged(nameof(IsBox));
                    OnPropertyChanged(nameof(IsElevation));
                    OnPropertyChanged(nameof(IsCallout));
                    OnPropertyChanged(nameof(HasSymbol));
                }
            }
        }

        public bool IsBox => _kind == DeployMarkupRules.BoxId;

        public bool IsElevation => _kind == DeployMarkupRules.ElevId;

        public bool IsCallout => _kind == DeployMarkupRules.CalloutId;

        public bool HasSymbol => IsElevation || IsCallout;

        // ---------- Hướng nhìn ----------

        public ObservableCollection<DeploySlotItem> Slots { get; } = new ObservableCollection<DeploySlotItem>();

        // ---------- Nét đứt ----------

        public string Offset
        {
            get => _offset;
            set => SetProperty(ref _offset, value ?? string.Empty);
        }

        public string Radius
        {
            get => _radius;
            set => SetProperty(ref _radius, value ?? string.Empty);
        }

        /// <summary>Nét đứt của phòng đang chọn đang hiện (icon con mắt ở panel trích đoạn — V4b).</summary>
        public bool BoxVisible => !_boxHidden;

        public string BoxVisibleTip => _boxHidden ? "Hiện nét đứt" : "Ẩn nét đứt";

        /// <summary>Phạm vi "Mọi phòng" (kiểu chung) — nút gạt trên đầu panel nét đứt.</summary>
        public bool IsAllRooms
        {
            get => !_onlyThis;
            set
            {
                if (value)
                {
                    SetScope(false);
                }
            }
        }

        /// <summary>Phạm vi "Phòng này" (đặt riêng phòng đang chọn).</summary>
        public bool IsThisRoom
        {
            get => _onlyThis;
            set
            {
                if (value)
                {
                    SetScope(true);
                }
            }
        }

        // ---------- Nét (⚙) ----------

        /// <summary>Phần "Nét" đang mở (nhớ trên máy).</summary>
        public bool LineOpen
        {
            get => _lineOpen;
            set
            {
                if (SetProperty(ref _lineOpen, value))
                {
                    ToolState.SetFlag(LineOpenKey, value);
                }
            }
        }

        public string Width
        {
            get => _width;
            set => SetProperty(ref _width, value ?? string.Empty);
        }

        /// <summary>Tỷ lệ nét — "Tự" (hoặc trống) = theo tỷ lệ bản vẽ.</summary>
        public string LinetypeScale
        {
            get => _ltScale;
            set => SetProperty(ref _ltScale, value ?? string.Empty);
        }

        public string LinetypeScaleTip => $"Tự = theo tỷ lệ bản vẽ (1:{_scale:0} → {Math.Max(1, _scale * 0.5):0.##})";

        public ObservableCollection<DeployOption> Linetypes { get; } = new ObservableCollection<DeployOption>();

        public DeployOption? Linetype
        {
            get => _linetype;
            set
            {
                if (SetProperty(ref _linetype, value) && !_loading && value != null)
                {
                    Raise(new DeployMarkupPatch { Linetype = value.Value });
                }
            }
        }

        public ObservableCollection<DeployOption> Layers { get; } = new ObservableCollection<DeployOption>();

        public DeployOption? Layer
        {
            get => _layer;
            set
            {
                if (SetProperty(ref _layer, value) && !_loading && value != null)
                {
                    Raise(new DeployMarkupPatch { Layer = value.Value });
                }
            }
        }

        public ObservableCollection<DeployOption> Colors { get; } = new ObservableCollection<DeployOption>();

        public DeployOption? Color
        {
            get => _color;
            set
            {
                if (SetProperty(ref _color, value) && !_loading && value != null
                    && short.TryParse(value.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out short aci))
                {
                    Raise(new DeployMarkupPatch { Color = aci });
                }
            }
        }

        // ---------- Trích đoạn ----------

        public string Detail
        {
            get => _detail;
            set => SetProperty(ref _detail, value ?? string.Empty);
        }

        public string Sheet
        {
            get => _sheet;
            set => SetProperty(ref _sheet, value ?? string.Empty);
        }

        public string CalloutName
        {
            get => _calloutName;
            set => SetProperty(ref _calloutName, value ?? string.Empty);
        }

        // ---------- Mẫu ký hiệu ----------

        public ObservableCollection<DeploySymbolChoice> Symbols { get; } = new ObservableCollection<DeploySymbolChoice>();

        private bool _inDrawing;
        private bool _drawingOnly;

        /// <summary>Panel mở từ ký hiệu hướng nhìn trên mặt bằng trích đoạn → hiện ô "Chỉ bản vẽ này".</summary>
        public bool IsInDrawing => _inDrawing && IsElevation;

        /// <summary>Nút gạt "Riêng" (người dùng chốt 24/11): mặc định đồng bộ mọi bản vẽ; Riêng = mẫu riêng cho hình (mặt bằng phòng) này.</summary>
        public bool DrawingOnly
        {
            get => _drawingOnly;
            set
            {
                if (_drawingOnly == value)
                {
                    return;
                }

                _drawingOnly = value;
                OnPropertyChanged(nameof(DrawingOnly));
                OnPropertyChanged(nameof(IsShared));
                OnPropertyChanged(nameof(SymbolTip));
                if (!_loading)
                {
                    Raise(new DeployMarkupPatch { DrawingOnly = value });
                }
            }
        }

        /// <summary>Nút gạt "Đồng bộ" (cùng mẫu với mặt bằng gốc).</summary>
        public bool IsShared
        {
            get => !_drawingOnly;
            set
            {
                if (value)
                {
                    DrawingOnly = false;
                }
            }
        }

        /// <summary>Chú thích ô Mẫu: mẫu chung (cả mặt bằng gốc) hoặc mẫu riêng của hình này.</summary>
        public string SymbolTip => _inDrawing && _drawingOnly
            ? "Mẫu riêng cho hình này"
            : "Mẫu chung cho mọi bộ, kể cả mặt bằng gốc — chọn block trong bản vẽ để thêm mẫu tự vẽ";

        public DeploySymbolChoice? Symbol
        {
            get => _symbol;
            set
            {
                DeploySymbolChoice? previous = _symbol;
                if (!SetProperty(ref _symbol, value) || _loading || value is null)
                {
                    return;
                }

                if (value.Block != DeploySymbolChoice.PickKey)
                {
                    Raise(new DeployMarkupPatch { Symbol = value.Block });
                    return;
                }

                Raise(new DeployMarkupPatch { PickSymbol = true });

                // Ô Mẫu trả về mẫu cũ (chọn block xong panel nạp lại mẫu mới; Esc thì vẫn đúng mẫu cũ, chọn lại dòng này được).
                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() =>
                {
                    _symbol = previous;
                    OnPropertyChanged(nameof(Symbol));
                }));
            }
        }

        public ICommand CommitOffsetCommand { get; }

        public ICommand CommitRadiusCommand { get; }

        public ICommand CommitDetailCommand { get; }

        public ICommand CommitSheetCommand { get; }

        public ICommand AutoDetailCommand { get; }

        public ICommand AutoSheetCommand { get; }

        public ICommand CommitCalloutNameCommand { get; }

        public ICommand AutoCalloutNameCommand { get; }

        public ICommand RenumberCommand { get; }

        public ICommand GotoSheetCommand { get; }

        public ICommand SettingsCommand { get; }

        public ICommand AddOpeningCommand { get; }

        public ICommand CommitWidthCommand { get; }

        public ICommand CommitLinetypeScaleCommand { get; }

        /// <summary>Icon con mắt: hiện / ẩn nét đứt của phòng đang chọn.</summary>
        public ICommand ToggleBoxCommand { get; }

        /// <summary>⚙: mở / đóng phần "Nét".</summary>
        public ICommand ToggleLineCommand { get; }

        /// <summary>Nạp từ bản vẽ (không bắn <see cref="Changed"/>).</summary>
        public void Load(DeployMarkupInfo info)
        {
            _loading = true;
            try
            {
                Kind = info.Kind;
                for (int i = 0; i < 4; i++)
                {
                    (string name, bool on) = i < info.Slots.Count ? info.Slots[i] : (string.Empty, false);
                    Slots[i].Set(name, on);
                }

                Offset = _offsetCommitted = Format(info.OffsetPaper);
                Radius = _radiusCommitted = Format(info.RadiusPaper);
                _boxHidden = info.BoxHidden;
                _onlyThis = info.OnlyThis;
                OnPropertyChanged(nameof(BoxVisible));
                OnPropertyChanged(nameof(BoxVisibleTip));
                OnPropertyChanged(nameof(IsAllRooms));
                OnPropertyChanged(nameof(IsThisRoom));
                _scale = info.Scale > 0 ? info.Scale : 50;
                Width = _widthCommitted = Format(info.Line.WidthPaper);
                LinetypeScale = _ltScaleCommitted = info.Line.LinetypeScale > 0 ? Format(info.Line.LinetypeScale) : AutoText;
                OnPropertyChanged(nameof(LinetypeScaleTip));
                Linetypes.Clear();
                Linetypes.Add(new DeployOption(string.Empty, "Theo layer"));
                foreach (string name in info.Linetypes.Concat(new[] { info.Line.Linetype }).Where(n => n.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                {
                    Linetypes.Add(new DeployOption(name, name));
                }

                Linetype = Linetypes.FirstOrDefault(o => string.Equals(o.Value, info.Line.Linetype, StringComparison.OrdinalIgnoreCase)) ?? Linetypes[0];
                Layers.Clear();
                Layers.Add(new DeployOption(string.Empty, info.DefaultLayer.Length > 0 ? $"Mặc định ({info.DefaultLayer})" : "Mặc định"));
                foreach (string name in info.Layers.Concat(new[] { info.Line.Layer }).Where(n => n.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                {
                    Layers.Add(new DeployOption(name, name));
                }

                Layer = Layers.FirstOrDefault(o => string.Equals(o.Value, info.Line.Layer, StringComparison.OrdinalIgnoreCase)) ?? Layers[0];
                string color = info.Line.Color.ToString(CultureInfo.InvariantCulture);
                if (Colors.All(o => o.Value != color))
                {
                    Colors.Add(new DeployOption(color, color)); // màu khác 1–9 (đặt bằng Properties) vẫn hiện đúng
                }

                Color = Colors.First(o => o.Value == color);
                Detail = _detailCommitted = info.Detail;
                Sheet = _sheetCommitted = info.Sheet;
                _detailAuto = info.DetailAuto;
                _sheetAuto = info.SheetAuto;
                CalloutName = _calloutNameCommitted = info.CalloutName;
                _calloutNameAuto = info.CalloutNameAuto;
                Symbols.Clear();
                Symbols.Add(new DeploySymbolChoice(string.Empty, IsElevation ? "Mẫu của tool (hình thoi)" : "Mẫu của tool (vòng tròn)"));
                foreach (string block in info.Library)
                {
                    Symbols.Add(new DeploySymbolChoice(block, block));
                }

                Symbols.Add(new DeploySymbolChoice(DeploySymbolChoice.PickKey, "Chọn block trong bản vẽ…"));
                _inDrawing = info.InDrawing;
                _drawingOnly = info.DrawingOwn;
                OnPropertyChanged(nameof(IsInDrawing));
                OnPropertyChanged(nameof(DrawingOnly));
                OnPropertyChanged(nameof(IsShared));
                OnPropertyChanged(nameof(SymbolTip));
                Symbol = Symbols.FirstOrDefault(s => string.Equals(s.Block, info.Symbol, StringComparison.OrdinalIgnoreCase)) ?? Symbols[0];
                RelayCommand.RaiseCanExecuteChanged();
            }
            finally
            {
                _loading = false;
            }
        }

        private void OnSlotChanged(DeploySlotItem slot)
        {
            if (!slot.HasSection)
            {
                slot.Reset(false);
                return;
            }

            if (!slot.IsOn && Slots.Count(s => s.IsOn) == 0)
            {
                slot.Reset(true); // còn ít nhất một mặt cắt
                Toasts.Info("Cần ít nhất một mặt cắt");
                return;
            }

            Raise(new DeployMarkupPatch { Slot = slot.Index, SlotOn = slot.IsOn });
        }

        private static bool IsEnter(object? parameter) => parameter is string s && s == "enter";

        /// <summary>Nút gạt phạm vi: "Phòng này" = đặt riêng; "Mọi phòng" = phòng đang chọn về kiểu chung.</summary>
        private void SetScope(bool onlyThis)
        {
            if (_onlyThis == onlyThis)
            {
                return;
            }

            _onlyThis = onlyThis;
            OnPropertyChanged(nameof(IsAllRooms));
            OnPropertyChanged(nameof(IsThisRoom));
            if (!_loading)
            {
                Raise(new DeployMarkupPatch { OnlyThis = onlyThis });
            }
        }

        private void CommitWidth(bool enter)
        {
            string text = Width.Trim();
            if (text == _widthCommitted)
            {
                return;
            }

            if (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value < 0 || value > 10)
            {
                Width = _widthCommitted;
                Toasts.Warning("Độ dày nhập số từ 0 đến 10 (mm giấy)");
                return;
            }

            _widthCommitted = text;
            Raise(new DeployMarkupPatch { WidthPaper = value, Typed = !enter });
        }

        private void CommitLinetypeScale(bool enter)
        {
            string text = LinetypeScale.Trim();
            if (text == _ltScaleCommitted)
            {
                return;
            }

            double value = 0;
            if (text.Length > 0 && !string.Equals(text, "Tự", StringComparison.OrdinalIgnoreCase)
                && (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value <= 0 || value > 100000))
            {
                LinetypeScale = _ltScaleCommitted;
                Toasts.Warning("Tỷ lệ nét nhập số lớn hơn 0, hoặc Tự");
                return;
            }

            _ltScaleCommitted = value > 0 ? text : AutoText;
            LinetypeScale = _ltScaleCommitted;
            Raise(new DeployMarkupPatch { LinetypeScale = value, Typed = !enter });
        }

        private void CommitOffset(bool enter) => CommitNumber(ref _offset, ref _offsetCommitted, v => new DeployMarkupPatch { OffsetPaper = v, Typed = !enter }, nameof(Offset));

        private void CommitRadius(bool enter) => CommitNumber(ref _radius, ref _radiusCommitted, v => new DeployMarkupPatch { RadiusPaper = v, Typed = !enter }, nameof(Radius));

        private void CommitNumber(ref string field, ref string committed, Func<double, DeployMarkupPatch> make, string property)
        {
            string text = field.Trim();
            if (text == committed)
            {
                return;
            }

            if (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value < 0 || value > 1000)
            {
                field = committed; // số sai → trả số cũ + báo
                OnPropertyChanged(property);
                Toasts.Warning("Nhập số từ 0 đến 1000 (mm giấy)");
                return;
            }

            committed = text;
            Raise(make(value));
        }

        private void CommitDetail(bool enter)
        {
            string text = Detail.Trim();
            if (text == _detailCommitted)
            {
                return;
            }

            _detailCommitted = text;
            Raise(new DeployMarkupPatch { Detail = text, Typed = !enter });
        }

        private void CommitSheet(bool enter)
        {
            string text = Sheet.Trim();
            if (text == _sheetCommitted)
            {
                return;
            }

            _sheetCommitted = text;
            Raise(new DeployMarkupPatch { Sheet = text, Typed = !enter });
        }

        private void CommitCalloutName(bool enter)
        {
            string text = CalloutName.Trim();
            if (text == _calloutNameCommitted)
            {
                return;
            }

            _calloutNameCommitted = text;
            Raise(new DeployMarkupPatch { CalloutName = text, Typed = !enter });
        }

        private void Raise(DeployMarkupPatch patch)
        {
            patch.Kind = _kind;
            patch.Local = _onlyThis;
            patch.InDrawing = _inDrawing;
            Changed?.Invoke(this, patch);
        }

        private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
