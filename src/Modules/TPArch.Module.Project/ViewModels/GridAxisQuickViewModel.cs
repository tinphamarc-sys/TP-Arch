using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Grids;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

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

        /// <summary>Dim ảo tới trục SAU (mm) — <see cref="GridAxisEdits.SetNextGap"/> (V4).</summary>
        public double? NextGap { get; set; }

        /// <summary>"Cả dãy" khi đổi khoảng (V4 câu 6): các trục sau dời theo.</summary>
        public bool Chain { get; set; }

        /// <summary>Đồng bộ (false) / Riêng (true) của LƯỚI chứa trục (V4-1); null = không đổi.</summary>
        public bool? Own { get; set; }

        /// <summary>Đoạn thò của lưới (mm); null = không đổi.</summary>
        public double? Overhang { get; set; }

        /// <summary>Bóng tên hai đầu (cả lưới); null = không đổi.</summary>
        public bool? BubbleBoth { get; set; }

        /// <summary>Cấu kiện đi theo lưới; null = không đổi.</summary>
        public bool? FollowComponents { get; set; }

        /// <summary>Bóng tên (null = không đổi; rỗng = theo lưới).</summary>
        public string? Bubble { get; set; }

        public bool AutoEnds { get; set; }

        /// <summary>Đầu đầu / đầu cuối bỏ khóa gióng (true = kéo riêng) — null = không đổi (26/11, như khóa gióng của Revit).</summary>
        public bool? StartFree { get; set; }

        public bool? EndFree { get; set; }

        public bool AddSub { get; set; }

        public bool Delete { get; set; }
    }

    /// <summary>Nút mở lệnh trên mini panel lưới (V4).</summary>
    public enum GridPanelCommand
    {
        Save,
        FullTable,
        Check,
        DrawAxis,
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

    /// <summary>Thông số cả LƯỚI chứa trục đang chọn (mini panel lưới — V4).</summary>
    public sealed class GridPanelInfo
    {
        public bool Own { get; set; }

        public double Overhang { get; set; }

        public bool BubbleBoth { get; set; }

        public bool FollowComponents { get; set; }

        /// <summary>Tóm tắt lưới ("Dọc 1–5 · Ngang A–D").</summary>
        public string Summary { get; set; } = string.Empty;
    }

    /// <summary>
    /// Nội dung mini panel trục + lưới (spec grid-v2 mục Giao diện 4, G3; V4 06/12 — spec free-drawing câu V4-1, V4-2, câu 6): lớp ngoài = tên (+ đánh lại các trục sau),
    /// khoảng tới trục trước + Cả dãy, lưới Đồng bộ | Riêng + ★ Lưu, thêm trục phụ / xóa; ▸ Nâng cao = bóng tên trục, khóa gióng, đoạn thò / bóng hai đầu / cấu kiện đi theo
    /// của lưới, vẽ trục, kiểm tra, bảng đầy đủ. Mỗi thay đổi → <see cref="Changed"/>; nút mở lệnh → <see cref="CommandRequested"/>.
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
        private bool _own;
        private string _overhang = string.Empty;
        private string _overhangCommitted = string.Empty;
        private bool _bubbleBoth;
        private bool _follow;
        private string _gridSummary = string.Empty;

        /// <summary>Khóa ToolState của "Cả dãy" (nhớ trên máy — AGENTS mục 22).</summary>
        public const string ChainKey = "grid.axis.chain";

        public GridAxisQuickViewModel()
        {
            CommitNameCommand = new RelayCommand(CommitName);
            CommitGapCommand = new RelayCommand(CommitGap);
            CommitOverhangCommand = new RelayCommand(CommitOverhang);
            AutoEndsCommand = new RelayCommand(() => Raise(new GridAxisPatch { AutoEnds = true }), () => _manualEnds);
            AddSubCommand = new RelayCommand(() => Raise(new GridAxisPatch { AddSub = true }));
            DeleteCommand = new RelayCommand(() => Raise(new GridAxisPatch { Delete = true }));
            SaveCommand = new RelayCommand(() => CommandRequested?.Invoke(this, GridPanelCommand.Save));
            FullTableCommand = new RelayCommand(() => CommandRequested?.Invoke(this, GridPanelCommand.FullTable));
            CheckCommand = new RelayCommand(() => CommandRequested?.Invoke(this, GridPanelCommand.Check));
            DrawAxisCommand = new RelayCommand(() => CommandRequested?.Invoke(this, GridPanelCommand.DrawAxis));
        }

        public event EventHandler<GridAxisPatch>? Changed;

        /// <summary>Nút mở lệnh / bảng (Lưu mẫu ★, Bảng đầy đủ, Kiểm tra, Vẽ trục) — host gửi lệnh kèm lưới đang chọn.</summary>
        public event EventHandler<GridPanelCommand>? CommandRequested;

        /// <summary>"Cả dãy": đổi khoảng thì các trục sau dời theo (mặc định tắt — trục độc lập như Revit, V4 câu 6). Nhớ trên máy.</summary>
        public bool Chain
        {
            get => ToolState.GetFlag(ChainKey, false);
            set
            {
                if (value != Chain)
                {
                    ToolState.SetFlag(ChainKey, value);
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>Lưới Riêng (sửa lưới này không đổi lưới khác) — nút gạt Đồng bộ | Riêng.</summary>
        public bool IsOwn
        {
            get => _own;
            set
            {
                if (SetProperty(ref _own, value))
                {
                    OnPropertyChanged(nameof(IsShared));
                    OnPropertyChanged(nameof(ScopeTip));
                    if (!_loading)
                    {
                        Raise(new GridAxisPatch { Own = value });
                    }
                }
            }
        }

        public bool IsShared
        {
            get => !_own;
            set => IsOwn = !value;
        }

        public string ScopeTip => _own ? "Lưới riêng — sửa lưới này không đổi lưới khác" : "Theo lưới chung — mọi lưới đồng bộ cùng đổi";

        public string Overhang
        {
            get => _overhang;
            set => SetProperty(ref _overhang, value ?? string.Empty);
        }

        public bool BubbleBoth
        {
            get => _bubbleBoth;
            set
            {
                if (SetProperty(ref _bubbleBoth, value) && !_loading)
                {
                    Raise(new GridAxisPatch { BubbleBoth = value });
                }
            }
        }

        public bool FollowComponents
        {
            get => _follow;
            set
            {
                if (SetProperty(ref _follow, value) && !_loading)
                {
                    Raise(new GridAxisPatch { FollowComponents = value });
                }
            }
        }

        public string GridSummary
        {
            get => _gridSummary;
            private set => SetProperty(ref _gridSummary, value);
        }

        public ICommand CommitOverhangCommand { get; }

        public ICommand SaveCommand { get; }

        public ICommand FullTableCommand { get; }

        public ICommand CheckCommand { get; }

        public ICommand DrawAxisCommand { get; }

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

        /// <summary>Nạp thông số trục + lưới (không bắn <see cref="Changed"/>).</summary>
        public void Load(GridAxisInfo info, GridPanelInfo grid)
        {
            _loading = true;
            try
            {
                IsOwn = grid.Own;
                Overhang = _overhangCommitted = grid.Overhang.ToString("0.###", CultureInfo.InvariantCulture);
                BubbleBoth = grid.BubbleBoth;
                FollowComponents = grid.FollowComponents;
                GridSummary = grid.Summary;
                OnPropertyChanged(nameof(Chain));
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
            Raise(new GridAxisPatch { Gap = value, Chain = Chain });
        }

        private void CommitOverhang()
        {
            if (Overhang.Trim() == _overhangCommitted)
            {
                return;
            }

            if (!double.TryParse(Overhang.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value < 0)
            {
                Overhang = _overhangCommitted;
                return;
            }

            _overhangCommitted = Overhang.Trim();
            Raise(new GridAxisPatch { Overhang = value });
        }

        private void Raise(GridAxisPatch patch) => Changed?.Invoke(this, patch);
    }
}
