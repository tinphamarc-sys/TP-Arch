using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Grids;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một thay đổi trên mini panel trục → lệnh <c>TPA_GRID_AXIS_EDIT</c> (G3).</summary>
    public sealed class GridAxisPatch
    {
        /// <summary>Tên mới (null = không đổi).</summary>
        public string? Name { get; set; }

        /// <summary>Đổi tên kèm đánh lại các trục sau trong nhóm.</summary>
        public bool Renumber { get; set; }

        /// <summary>Ô khoảng (mm / độ, xem <see cref="GridAxisInfo.Gap"/>).</summary>
        public double? Gap { get; set; }

        /// <summary>Bóng tên (null = không đổi; rỗng = theo lưới).</summary>
        public string? Bubble { get; set; }

        public bool AutoEnds { get; set; }

        /// <summary>Đầu đầu / đầu cuối bỏ khóa gióng (true = kéo riêng) — null = không đổi (26/11, như khóa gióng của Revit).</summary>
        public bool? StartFree { get; set; }

        public bool? EndFree { get; set; }

        public bool AddSub { get; set; }

        public bool Delete { get; set; }
    }

    /// <summary>Lựa chọn trong ô (giá trị + nhãn).</summary>
    public sealed class GridChoice
    {
        public GridChoice(string value, string label)
        {
            Value = value;
            Label = label;
        }

        public string Value { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Nội dung mini panel trục (spec grid-v2 mục Giao diện 4, G3): tên (+ đánh lại các trục sau), khoảng tới trục trước / bước góc / bán kính,
    /// bóng tên, độ dài tự động, thêm trục phụ, xóa. Mỗi thay đổi → <see cref="Changed"/>.
    /// </summary>
    public sealed class GridAxisQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _name = string.Empty;
        private string _nameCommitted = string.Empty;
        private bool _renumber;
        private string _gap = string.Empty;
        private string _gapCommitted = string.Empty;
        private string _gapLabel = string.Empty;
        private bool _hasGap;
        private GridChoice? _bubble;
        private bool _manualEnds;
        private bool _alignStart = true;
        private bool _alignEnd = true;
        private string _info = string.Empty;

        public GridAxisQuickViewModel()
        {
            CommitNameCommand = new RelayCommand(CommitName);
            CommitGapCommand = new RelayCommand(CommitGap);
            AutoEndsCommand = new RelayCommand(() => Raise(new GridAxisPatch { AutoEnds = true }), () => _manualEnds);
            AddSubCommand = new RelayCommand(() => Raise(new GridAxisPatch { AddSub = true }));
            DeleteCommand = new RelayCommand(() => Raise(new GridAxisPatch { Delete = true }));
        }

        public event EventHandler<GridAxisPatch>? Changed;

        public IReadOnlyList<GridChoice> Bubbles { get; } = new[]
        {
            new GridChoice(string.Empty, "Theo lưới"),
            new GridChoice(GridAxisDef.BubbleBoth, "Hai đầu"),
            new GridChoice(GridAxisDef.BubbleStart, "Đầu"),
            new GridChoice(GridAxisDef.BubbleEnd, "Cuối"),
            new GridChoice(GridAxisDef.BubbleNone, "Không"),
        };

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        /// <summary>Đổi tên thì đánh lại các trục sau trong nhóm (vd. đổi 2 → 11: 3, 4… thành 12, 13…).</summary>
        public bool Renumber
        {
            get => _renumber;
            set => SetProperty(ref _renumber, value);
        }

        public string Gap
        {
            get => _gap;
            set => SetProperty(ref _gap, value ?? string.Empty);
        }

        public string GapLabel
        {
            get => _gapLabel;
            private set => SetProperty(ref _gapLabel, value);
        }

        public bool HasGap
        {
            get => _hasGap;
            private set => SetProperty(ref _hasGap, value);
        }

        public GridChoice? Bubble
        {
            get => _bubble;
            set
            {
                if (SetProperty(ref _bubble, value) && !_loading && value != null)
                {
                    Raise(new GridAxisPatch { Bubble = value.Value });
                }
            }
        }

        /// <summary>Đầu đầu còn khóa gióng: kéo đầu này thì các đầu thẳng hàng chạy theo (bỏ chọn = kéo riêng).</summary>
        public bool AlignStart
        {
            get => _alignStart;
            set
            {
                if (SetProperty(ref _alignStart, value) && !_loading)
                {
                    Raise(new GridAxisPatch { StartFree = !value });
                }
            }
        }

        public bool AlignEnd
        {
            get => _alignEnd;
            set
            {
                if (SetProperty(ref _alignEnd, value) && !_loading)
                {
                    Raise(new GridAxisPatch { EndFree = !value });
                }
            }
        }

        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        public ICommand CommitNameCommand { get; }

        public ICommand CommitGapCommand { get; }

        public ICommand AutoEndsCommand { get; }

        public ICommand AddSubCommand { get; }

        public ICommand DeleteCommand { get; }

        /// <summary>Nạp thông số trục (không bắn <see cref="Changed"/>).</summary>
        public void Load(GridAxisInfo info)
        {
            _loading = true;
            try
            {
                Name = _nameCommitted = info.Name;
                Renumber = false;
                HasGap = info.Gap.HasValue;
                GapLabel = info.GapLabel;
                Gap = _gapCommitted = info.Gap.HasValue ? info.Gap.Value.ToString("0.###", CultureInfo.InvariantCulture) : string.Empty;
                Bubble = Bubbles.FirstOrDefault(b => b.Value == info.Bubble) ?? Bubbles[0];
                _manualEnds = info.ManualEnds;
                AlignStart = !info.StartFree;
                AlignEnd = !info.EndFree;
                Info = info.Title + (info.ManualEnds ? " · đầu trục đặt tay" : string.Empty);
                RelayCommand.RaiseCanExecuteChanged();
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitName()
        {
            string value = Name.Trim();
            if (value.Length == 0 || value == _nameCommitted)
            {
                Name = _nameCommitted;
                return;
            }

            _nameCommitted = value;
            Raise(new GridAxisPatch { Name = value, Renumber = Renumber });
        }

        private void CommitGap()
        {
            if (!HasGap || Gap.Trim() == _gapCommitted)
            {
                return;
            }

            if (!double.TryParse(Gap.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                Gap = _gapCommitted;
                return;
            }

            _gapCommitted = Gap.Trim();
            Raise(new GridAxisPatch { Gap = value });
        }

        private void Raise(GridAxisPatch patch) => Changed?.Invoke(this, patch);
    }
}
