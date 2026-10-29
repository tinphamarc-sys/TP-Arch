using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Nội dung mini panel tường (R2b, mẫu QuickPanel trong canvas thiết kế): kiểu tường, thân tường so với đường vẽ (Trái / Tim /
    /// Phải), lệch tim, cao (theo tầng / tay); khi SỬA thêm Không trim, Lật, Xóa. Mỗi lần người dùng đổi một ô →
    /// <see cref="Changed"/> mang MỘT <see cref="WallQuickPatch"/> (host quyết định: khi vẽ thì đổi thông số vẽ, khi sửa thì gửi lệnh).
    /// </summary>
    public sealed class WallQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _isEdit;
        private WallTypeItem? _selectedType;
        private string _justification = WallJustification.Left;
        private string _axisOffset = "0";
        private bool _heightByLevel = true;
        private string _heightValue = "3200";
        private string _levelHeightText = string.Empty;
        private bool _noJoin;
        private bool _showEndCoat;
        private string _lowEndLabel = "Trái";
        private string _highEndLabel = "Phải";
        private bool _lowEndCoat = true;
        private bool _highEndCoat = true;
        private string _offsetCommitted = "0";
        private string _heightCommitted = "3200";
        private IReadOnlyDictionary<string, string> _tips = new Dictionary<string, string>();
        private bool _showFill;
        private bool _fillHollow;
        private string _fillShell = string.Empty;
        private string _cycleKey = "F";
        private string _shellCommitted = string.Empty;

        public WallQuickViewModel()
        {
            FlipCommand = new RelayCommand(() => Raise(new WallQuickPatch { Flip = true }));
            DeleteCommand = new RelayCommand(() => Raise(new WallQuickPatch { Delete = true }), () => _isEdit);
            SplitCommand = new RelayCommand(() => SplitRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            MergeCommand = new RelayCommand(() => MergeRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            FilletCommand = new RelayCommand(() => FilletRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            CopyCommand = new RelayCommand(() => CommandRequested?.Invoke(this, WallCommandNames.Copy), () => _isEdit);
            ArrayCommand = new RelayCommand(() => CommandRequested?.Invoke(this, WallCommandNames.Array), () => _isEdit);
            ExplodeCommand = new RelayCommand(() => CommandRequested?.Invoke(this, WallCommandNames.Explode), () => _isEdit);
            CommitOffsetCommand = new RelayCommand(CommitOffset);
            CommitHeightCommand = new RelayCommand(CommitHeight);
            CommitShellCommand = new RelayCommand(CommitShell);
            TypesCommand = new RelayCommand(() => TypesRequested?.Invoke(this, EventArgs.Empty), () => _isEdit);
            WallsRuntime.SnapStepChanged += (sender, args) => OnPropertyChanged(nameof(Step));
        }

        /// <summary>Một thay đổi của người dùng (không phát khi nạp giá trị).</summary>
        public event EventHandler<WallQuickPatch>? Changed;

        /// <summary>Người dùng bấm "⚙" cạnh kiểu tường (mở bảng kiểu).</summary>
        public event EventHandler? TypesRequested;

        /// <summary>Người dùng bấm "✂ Tách đoạn" (lệnh tách tường đang sửa — đoạn tách ra đổi kiểu riêng).</summary>
        public event EventHandler? SplitRequested;

        /// <summary>Người dùng bấm "⧉ Gộp" (gộp tường đang sửa với tường nối đầu nó).</summary>
        public event EventHandler? MergeRequested;

        /// <summary>Người dùng bấm "◠ Bo / vát góc".</summary>
        public event EventHandler? FilletRequested;

        /// <summary>Người dùng bấm nút lệnh theo nhịp AutoCAD (Chép, Mảng — áp cho tường đang sửa): tên lệnh TPA_….</summary>
        public event EventHandler<string>? CommandRequested;

        public ICommand CopyCommand { get; }

        public ICommand ArrayCommand { get; }

        public ICommand ExplodeCommand { get; }

        /// <summary>Chú thích rê chuột "Tên · gõ tắt" (host gán mỗi lần hiện bảng; XAML bind <c>Tips[TPA_…]</c>).</summary>
        public IReadOnlyDictionary<string, string> Tips
        {
            get => _tips;
            set => SetProperty(ref _tips, value ?? new Dictionary<string, string>());
        }

        public ObservableCollection<WallTypeItem> Types { get; } = new ObservableCollection<WallTypeItem>();

        // ---------- Bước nhảy (R2f) ----------

        /// <summary>Ô Bước chỉ khi sửa tường (khi vẽ dùng gõ chiều dài của AutoCAD).</summary>
        public bool ShowStep => _isEdit;

        /// <summary>Đang vẽ (hiện phím đổi đường vẽ cạnh nhãn Đường vẽ).</summary>
        public bool IsDraw => !_isEdit;

        /// <summary>Phím đổi đường vẽ theo bảng Phím tắt (host gán khi mở bảng vẽ) — trước đây viết cứng "Tab" nên vẫn hiện Tab sau khi đổi sang F (góp ý 29/10).</summary>
        public string CycleKey
        {
            get => _cycleKey;
            set => SetProperty(ref _cycleKey, value ?? string.Empty);
        }

        public IReadOnlyList<StepOption> Steps => StepOption.All;

        /// <summary>Bước nhảy khi kéo grip (dùng chung tường + cửa).</summary>
        public double Step
        {
            get => WallsRuntime.SnapStep;
            set => WallsRuntime.SnapStep = value;
        }

        /// <summary>Sửa tường đã vẽ (true) hay đang vẽ (false).</summary>
        public bool IsEdit
        {
            get => _isEdit;
            private set
            {
                if (SetProperty(ref _isEdit, value))
                {
                    OnPropertyChanged(nameof(ShowStep));
                    OnPropertyChanged(nameof(IsDraw));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public WallTypeItem? SelectedType
        {
            get => _selectedType;
            set
            {
                if (SetProperty(ref _selectedType, value) && !_loading && value != null)
                {
                    Raise(new WallQuickPatch { TypeId = value.Id });
                }
            }
        }

        public bool IsLeft
        {
            get => _justification == WallJustification.Left;
            set => SetJustification(value, WallJustification.Left);
        }

        public bool IsCenter
        {
            get => _justification == WallJustification.Center;
            set => SetJustification(value, WallJustification.Center);
        }

        public bool IsRight
        {
            get => _justification == WallJustification.Right;
            set => SetJustification(value, WallJustification.Right);
        }

        /// <summary>Lệch tim (mm, dương = trái). Áp khi Enter / rời ô.</summary>
        public string AxisOffset
        {
            get => _axisOffset;
            set => SetProperty(ref _axisOffset, value ?? string.Empty);
        }

        /// <summary>Cao theo tầng (bỏ chọn = nhập tay).</summary>
        public bool HeightByLevel
        {
            get => _heightByLevel;
            set
            {
                if (!SetProperty(ref _heightByLevel, value) || _loading)
                {
                    return;
                }

                OnPropertyChanged(nameof(IsHeightManual));
                Raise(new WallQuickPatch { ManualHeight = !value, HeightValue = ParseHeight() });
            }
        }

        public bool IsHeightManual => !_heightByLevel;

        public string HeightValue
        {
            get => _heightValue;
            set => SetProperty(ref _heightValue, value ?? string.Empty);
        }

        /// <summary>"3200 theo Tầng 2" — hiện bên cạnh ô Theo tầng.</summary>
        public string LevelHeightText
        {
            get => _levelHeightText;
            private set => SetProperty(ref _levelHeightText, value);
        }

        public bool NoJoin
        {
            get => _noJoin;
            set
            {
                if (SetProperty(ref _noJoin, value) && !_loading)
                {
                    Raise(new WallQuickPatch { NoJoin = value });
                }
            }
        }

        /// <summary>Hàng "Vữa đầu" (bật / tắt lớp vữa bọc từng đầu tường — 28/10): chỉ khi sửa tường hở có trát.</summary>
        public bool ShowEndCoat
        {
            get => _showEndCoat;
            private set => SetProperty(ref _showEndCoat, value);
        }

        /// <summary>Tên đầu thấp / cao theo hướng tường trên màn hình: "Trái" / "Phải" hoặc "Dưới" / "Trên".</summary>
        public string LowEndLabel
        {
            get => _lowEndLabel;
            private set => SetProperty(ref _lowEndLabel, value);
        }

        public string HighEndLabel
        {
            get => _highEndLabel;
            private set => SetProperty(ref _highEndLabel, value);
        }

        public bool LowEndCoat
        {
            get => _lowEndCoat;
            set
            {
                if (SetProperty(ref _lowEndCoat, value) && !_loading)
                {
                    Raise(new WallQuickPatch { EndCoatLow = value });
                }
            }
        }

        public bool HighEndCoat
        {
            get => _highEndCoat;
            set
            {
                if (SetProperty(ref _highEndCoat, value) && !_loading)
                {
                    Raise(new WallQuickPatch { EndCoatHigh = value });
                }
            }
        }

        /// <summary>Hàng "Bo đặc" (28/10): chỉ khi tường đang sửa có bo / vát đặc ở góc (tường thân phụ chữ T / L).</summary>
        public bool ShowFill
        {
            get => _showFill;
            private set => SetProperty(ref _showFill, value);
        }

        /// <summary>Xây rỗng: chỉ vỏ theo mép bo là đặc, phần trong để trống (ảnh người dùng 28/10).</summary>
        public bool FillHollow
        {
            get => _fillHollow;
            set
            {
                if (SetProperty(ref _fillHollow, value) && !_loading)
                {
                    Raise(new WallQuickPatch { FillHollow = value });
                }
            }
        }

        /// <summary>Bề dày vỏ khi xây rỗng (mm) — Enter / rời ô để áp.</summary>
        public string FillShell
        {
            get => _fillShell;
            set => SetProperty(ref _fillShell, value ?? string.Empty);
        }

        public ICommand CommitShellCommand { get; }

        public ICommand FlipCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand SplitCommand { get; }

        public ICommand MergeCommand { get; }

        public ICommand FilletCommand { get; }

        public ICommand CommitOffsetCommand { get; }

        public ICommand CommitHeightCommand { get; }

        public ICommand TypesCommand { get; }

        /// <summary>Nạp giá trị (không phát <see cref="Changed"/>).</summary>
        internal void Load(bool isEdit, IEnumerable<WallType> types, IReadOnlyList<MaterialDefinition> materials, string typeId, string justification, double axisOffset,
            bool manualHeight, double height, string levelHeightText, bool noJoin)
        {
            _loading = true;
            try
            {
                IsEdit = isEdit;
                string keep = typeId ?? string.Empty;
                List<WallTypeItem> items = types.Select(t => new WallTypeItem(t, materials)).ToList();
                if (!Types.Select(t => t.Signature).SequenceEqual(items.Select(t => t.Signature)))
                {
                    Types.Clear();
                    foreach (WallTypeItem item in items)
                    {
                        Types.Add(item);
                    }
                }

                SelectedType = Types.FirstOrDefault(t => t.Id == keep);
                _justification = justification ?? WallJustification.Left;
                OnPropertyChanged(nameof(IsLeft));
                OnPropertyChanged(nameof(IsCenter));
                OnPropertyChanged(nameof(IsRight));
                AxisOffset = N(axisOffset);
                _offsetCommitted = AxisOffset;
                HeightByLevel = !manualHeight;
                OnPropertyChanged(nameof(IsHeightManual));
                HeightValue = N(height);
                _heightCommitted = HeightValue;
                LevelHeightText = levelHeightText ?? string.Empty;
                NoJoin = noJoin;
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Nạp hàng "Vữa đầu" theo tường đầu tiên đang sửa (không phát <see cref="Changed"/>); <paramref name="show"/> false = ẩn hàng.</summary>
        internal void LoadEndCoat(bool show, string lowLabel, string highLabel, bool lowOn, bool highOn)
        {
            _loading = true;
            try
            {
                ShowEndCoat = show;
                LowEndLabel = lowLabel;
                HighEndLabel = highLabel;
                LowEndCoat = lowOn;
                HighEndCoat = highOn;
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Nạp hàng "Bo đặc" (không phát <see cref="Changed"/>); <paramref name="show"/> false = ẩn hàng.</summary>
        internal void LoadFill(bool show, bool hollow, double shell)
        {
            _loading = true;
            try
            {
                ShowFill = show;
                FillHollow = hollow;
                FillShell = N(shell);
                _shellCommitted = FillShell;
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitShell()
        {
            if (_fillShell == _shellCommitted)
            {
                return;
            }

            _shellCommitted = _fillShell;
            if (TryParse(_fillShell, out double value) && value > 0)
            {
                Raise(new WallQuickPatch { FillShell = value, FillHollow = true });
            }
        }

        private void SetJustification(bool value, string justification)
        {
            if (!value || _justification == justification)
            {
                return;
            }

            _justification = justification;
            OnPropertyChanged(nameof(IsLeft));
            OnPropertyChanged(nameof(IsCenter));
            OnPropertyChanged(nameof(IsRight));
            if (!_loading)
            {
                Raise(new WallQuickPatch { Justification = justification });
            }
        }

        private void CommitOffset()
        {
            if (_axisOffset == _offsetCommitted)
            {
                return;
            }

            _offsetCommitted = _axisOffset;
            if (TryParse(_axisOffset, out double value))
            {
                Raise(new WallQuickPatch { AxisOffset = value });
            }
        }

        private void CommitHeight()
        {
            if (_heightValue == _heightCommitted && !_heightByLevel)
            {
                return;
            }

            _heightCommitted = _heightValue;
            double? value = ParseHeight();
            if (value.HasValue)
            {
                _heightByLevel = false;
                OnPropertyChanged(nameof(HeightByLevel));
                OnPropertyChanged(nameof(IsHeightManual));
                Raise(new WallQuickPatch { ManualHeight = true, HeightValue = value });
            }
        }

        private double? ParseHeight() => TryParse(_heightValue, out double value) && value > 0 ? value : (double?)null;

        private void Raise(WallQuickPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
