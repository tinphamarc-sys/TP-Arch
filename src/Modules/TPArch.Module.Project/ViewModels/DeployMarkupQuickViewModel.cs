using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Feedback;
using TPArch.UI.Mvvm;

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

        public bool? BoxHidden { get; set; }

        /// <summary>Ô "Chỉ nét này": true = đặt riêng cho bộ đang chọn; false = về kiểu chung.</summary>
        public bool? OnlyThis { get; set; }

        /// <summary>Đang ở chế độ chỉ nét này (thay đổi cách / bo / ẩn chỉ áp bộ đang chọn).</summary>
        public bool Local { get; set; }

        /// <summary>Số chi tiết (rỗng = tự động); null = không đổi.</summary>
        public string? Detail { get; set; }

        /// <summary>Số bản vẽ (rỗng = tự động); null = không đổi.</summary>
        public string? Sheet { get; set; }

        /// <summary>Mẫu ký hiệu (tên block thư viện, rỗng = mẫu của tool); null = không đổi.</summary>
        public string? Symbol { get; set; }

        /// <summary>Chọn block trong bản vẽ làm mẫu mới.</summary>
        public bool PickSymbol { get; set; }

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

        public string Detail { get; set; } = string.Empty;

        public bool DetailAuto { get; set; } = true;

        public string Sheet { get; set; } = string.Empty;

        public bool SheetAuto { get; set; } = true;

        /// <summary>Mẫu đang dùng (tên block; rỗng = mẫu của tool) + các mẫu cùng loại trong thư viện.</summary>
        public string Symbol { get; set; } = string.Empty;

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
    /// <item>Nét đứt: cách tường + bo góc (mm giấy, mỗi bản vẽ nhân tỷ lệ của nó), ẩn; mặc định áp MỌI bộ — tick "Chỉ nét này" thì chỉ áp nét đang chọn.</item>
    /// <item>Trích đoạn: số chi tiết / số bản vẽ (↺ về tự động), mẫu ký hiệu, đánh số lại tất cả.</item>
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
        private DeploySymbolChoice? _symbol;

        public DeployMarkupQuickViewModel()
        {
            // Tham số "enter" = áp bằng Enter (trả focus về bản vẽ); không tham số = rời ô (người dùng đang bấm ô khác).
            CommitOffsetCommand = new RelayCommand(p => CommitOffset(IsEnter(p)));
            CommitRadiusCommand = new RelayCommand(p => CommitRadius(IsEnter(p)));
            CommitDetailCommand = new RelayCommand(p => CommitDetail(IsEnter(p)));
            CommitSheetCommand = new RelayCommand(p => CommitSheet(IsEnter(p)));
            for (int i = 0; i < 4; i++)
            {
                Slots.Add(new DeploySlotItem(i, DeployMarkupRules.SlotNames[i], OnSlotChanged));
            }
            AutoDetailCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { Detail = string.Empty }), () => !_detailAuto);
            AutoSheetCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { Sheet = string.Empty }), () => !_sheetAuto);
            RenumberCommand = new RelayCommand(() => Raise(new DeployMarkupPatch { Renumber = true }));
        }

        public event EventHandler<DeployMarkupPatch>? Changed;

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

        public bool BoxHidden
        {
            get => _boxHidden;
            set
            {
                if (SetProperty(ref _boxHidden, value) && !_loading)
                {
                    Raise(new DeployMarkupPatch { BoxHidden = value });
                }
            }
        }

        /// <summary>Tick = thay đổi chỉ áp nét đứt đang chọn; bỏ tick = nét đó về kiểu chung.</summary>
        public bool OnlyThis
        {
            get => _onlyThis;
            set
            {
                if (!SetProperty(ref _onlyThis, value))
                {
                    return;
                }

                OnPropertyChanged(nameof(ScopeText));
                if (!_loading)
                {
                    Raise(new DeployMarkupPatch { OnlyThis = value });
                }
            }
        }

        public string ScopeText => _onlyThis ? "Chỉ nét đang chọn." : "Áp mọi bộ triển khai.";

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

        // ---------- Mẫu ký hiệu ----------

        public ObservableCollection<DeploySymbolChoice> Symbols { get; } = new ObservableCollection<DeploySymbolChoice>();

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

        public ICommand RenumberCommand { get; }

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
                BoxHidden = info.BoxHidden;
                OnlyThis = info.OnlyThis;
                OnPropertyChanged(nameof(ScopeText));
                Detail = _detailCommitted = info.Detail;
                Sheet = _sheetCommitted = info.Sheet;
                _detailAuto = info.DetailAuto;
                _sheetAuto = info.SheetAuto;
                Symbols.Clear();
                Symbols.Add(new DeploySymbolChoice(string.Empty, IsElevation ? "Mẫu của tool (hình thoi)" : "Mẫu của tool (vòng tròn)"));
                foreach (string block in info.Library)
                {
                    Symbols.Add(new DeploySymbolChoice(block, block));
                }

                Symbols.Add(new DeploySymbolChoice(DeploySymbolChoice.PickKey, "Chọn block trong bản vẽ…"));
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

        private void Raise(DeployMarkupPatch patch)
        {
            patch.Kind = _kind;
            patch.Local = _onlyThis;
            Changed?.Invoke(this, patch);
        }

        private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
