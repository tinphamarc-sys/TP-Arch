using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Ký hiệu cửa đang chọn (đọc ra) → nạp mini panel.</summary>
    public sealed class DoorTagInfo
    {
        /// <summary>Handle các ký hiệu đang chọn.</summary>
        public List<long> Handles { get; set; } = new List<long>();

        /// <summary>Mã cửa hiện trên ký hiệu đầu (đầu panel).</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Cách hiện của ký hiệu đầu (Riêng → của nó; Đồng bộ → chung).</summary>
        public DoorTagLook Look { get; set; } = new DoorTagLook();

        /// <summary>Mẫu số tỷ lệ đang dùng.</summary>
        public double Scale { get; set; } = 100;

        /// <summary>true = Riêng.</summary>
        public bool Own { get; set; }
    }

    /// <summary>Một thay đổi trên mini panel Ký hiệu cửa → lệnh <c>TPA_DOOR_TAG_EDIT</c>.</summary>
    public sealed class DoorTagPatch
    {
        /// <summary>Bên host điền: ký hiệu đang chọn.</summary>
        public List<long> Handles { get; set; } = new List<long>();

        public double? Scale { get; set; }

        public string? Symbol { get; set; }

        public bool? ShowSize { get; set; }

        public bool? ShowLevel { get; set; }

        /// <summary>true = Riêng; false = Đồng bộ; null = không đổi.</summary>
        public bool? Own { get; set; }

        public bool Delete { get; set; }
    }

    /// <summary>Một tỷ lệ bấm sẵn (1/10 … 1/200 — người dùng 09/12); sáng khi đúng tỷ lệ đang dùng.</summary>
    public sealed class DoorTagScaleItem : ObservableObject
    {
        private readonly Action<double> _pick;
        private bool _isChecked;

        public DoorTagScaleItem(double value, Action<double> pick)
        {
            Value = value;
            _pick = pick;
        }

        public double Value { get; }

        /// <summary>Chữ trên nút: mẫu số (10, 20 … 200) — đủ hẹp cho một hàng.</summary>
        public string Text => Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        public string Tip => DoorTagRules.ScaleText(Value);

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (SetProperty(ref _isChecked, value) && value)
                {
                    _pick(Value);
                }
            }
        }

        /// <summary>Đặt trạng thái theo tỷ lệ đang dùng (không gửi lệnh).</summary>
        internal void Sync(bool on)
        {
            if (_isChecked != on)
            {
                _isChecked = on;
                OnPropertyChanged(nameof(IsChecked));
            }
        }
    }

    /// <summary>Một mẫu ký hiệu trong ô chọn.</summary>
    public sealed class DoorTagSymbolItem
    {
        public DoorTagSymbolItem(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// Mini panel Ký hiệu cửa (V8b, người dùng chốt 09/12 câu 4): Tỷ lệ gõ tự do · hiện dòng Kích thước / Cao độ · Đồng bộ | Riêng · xóa; "▸ Nâng cao": mẫu ký hiệu. Không gọi
    /// AutoCAD — đổi ô = sự kiện <see cref="Changed"/> (host gửi lệnh).
    /// </summary>
    public sealed class DoorTagQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _scale = string.Empty;
        private string _goodScale = string.Empty;
        private bool _showSize = true;
        private bool _showLevel = true;
        private bool _own;
        private DoorTagSymbolItem? _symbol;

        public DoorTagQuickViewModel()
        {
            Symbols = DoorTagRules.Symbols.Select(id => new DoorTagSymbolItem(id, DoorTagRules.SymbolName(id))).ToList();
            _symbol = Symbols[0];
            ScalePresets = DoorTagRules.ScalePresets.Select(v => new DoorTagScaleItem(v, PickScale)).ToList();
            DeleteCommand = new RelayCommand(() => Raise(new DoorTagPatch { Delete = true }));
        }

        public event EventHandler<DoorTagPatch>? Changed;

        public ICommand DeleteCommand { get; }

        public IReadOnlyList<DoorTagSymbolItem> Symbols { get; }

        /// <summary>Tỷ lệ bấm sẵn dưới ô Tỷ lệ.</summary>
        public IReadOnlyList<DoorTagScaleItem> ScalePresets { get; }

        /// <summary>Tỷ lệ gõ tự do: "100", "1/75", "1:50".</summary>
        public string Scale
        {
            get => _scale;
            set
            {
                if (!SetProperty(ref _scale, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (DoorTagRules.ParseScale(_scale) is double scale)
                {
                    _scale = DoorTagRules.ScaleText(scale);
                    _goodScale = _scale;
                    OnPropertyChanged(nameof(Scale));
                    SyncPresets(scale);
                    Raise(new DoorTagPatch { Scale = scale });
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Tỷ lệ dạng 1/100 hoặc 100", "door.tag");
                _scale = _goodScale;
                OnPropertyChanged(nameof(Scale));
            }
        }

        public bool ShowSize
        {
            get => _showSize;
            set
            {
                if (SetProperty(ref _showSize, value) && !_loading)
                {
                    Raise(new DoorTagPatch { ShowSize = value });
                }
            }
        }

        public bool ShowLevel
        {
            get => _showLevel;
            set
            {
                if (SetProperty(ref _showLevel, value) && !_loading)
                {
                    Raise(new DoorTagPatch { ShowLevel = value });
                }
            }
        }

        public DoorTagSymbolItem? Symbol
        {
            get => _symbol;
            set
            {
                if (value != null && SetProperty(ref _symbol, value) && !_loading)
                {
                    Raise(new DoorTagPatch { Symbol = value.Id });
                }
            }
        }

        public bool IsShared
        {
            get => !_own;
            set
            {
                if (value)
                {
                    SetOwn(false);
                }
            }
        }

        public bool IsOwn
        {
            get => _own;
            set
            {
                if (value)
                {
                    SetOwn(true);
                }
            }
        }

        internal void Load(DoorTagInfo info)
        {
            _loading = true;
            try
            {
                _scale = DoorTagRules.ScaleText(info.Scale);
                _goodScale = _scale;
                SyncPresets(info.Scale);
                _showSize = info.Look.ShowSize;
                _showLevel = info.Look.ShowLevel;
                _own = info.Own;
                _symbol = Symbols.FirstOrDefault(s => s.Id == DoorTagRules.NormalizeSymbol(info.Look.Symbol)) ?? Symbols[0];
                foreach (string property in new[] { nameof(Scale), nameof(ShowSize), nameof(ShowLevel), nameof(Symbol), nameof(IsShared), nameof(IsOwn) })
                {
                    OnPropertyChanged(property);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Bấm một tỷ lệ sẵn = gõ tỷ lệ đó vào ô.</summary>
        private void PickScale(double value)
        {
            if (!_loading)
            {
                Scale = DoorTagRules.ScaleText(value);
            }
        }

        private void SyncPresets(double scale)
        {
            foreach (DoorTagScaleItem item in ScalePresets)
            {
                item.Sync(Math.Abs(item.Value - scale) < 1e-6);
            }
        }

        private void SetOwn(bool own)
        {
            if (_own == own)
            {
                return;
            }

            _own = own;
            OnPropertyChanged(nameof(IsShared));
            OnPropertyChanged(nameof(IsOwn));
            if (!_loading)
            {
                Raise(new DoorTagPatch { Own = own });
            }
        }

        private void Raise(DoorTagPatch patch) => Changed?.Invoke(this, patch);
    }
}
