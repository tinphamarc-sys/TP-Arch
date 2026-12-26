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

        /// <summary>Ô "Giảm dần" (11/12): đảo tên cả nhóm A–E ↔ E–A, 1–5 ↔ 5–1 — chỉ chữ trong bóng (<see cref="GridAxisEdits.SetDescending"/>); null = không đổi.</summary>
        public bool? Descending { get; set; }

        /// <summary>Ô khoảng (mm / độ, xem <see cref="GridAxisInfo.Gap"/>).</summary>
        public double? Gap { get; set; }

        /// <summary>Dim ảo tới trục SAU (mm) — <see cref="GridAxisEdits.SetNextGap"/> (V4).</summary>
        public double? NextGap { get; set; }

        /// <summary>Dim ảo của trục phụ (11/12): tên trục đo tới — <see cref="GridAxisEdits.SetDistance"/> với <see cref="Distance"/>; null = không đổi.</summary>
        public string? DistanceTo { get; set; }

        /// <summary>Khoảng tới trục <see cref="DistanceTo"/> (mm).</summary>
        public double Distance { get; set; }

        /// <summary>"Cả dãy" khi đổi khoảng (V4 câu 6): các trục sau dời theo.</summary>
        public bool Chain { get; set; }

        /// <summary>Đồng bộ (false) / Riêng (true) của LƯỚI chứa trục (V4-1); null = không đổi.</summary>
        public bool? Own { get; set; }

        /// <summary>Đoạn thò của lưới (mm); null = không đổi.</summary>
        public double? Overhang { get; set; }

        /// <summary>Cấu kiện đi theo lưới; null = không đổi.</summary>
        public bool? FollowComponents { get; set; }

        /// <summary>Tỷ lệ của lưới chứa trục (mẫu số, 100 = 1/100 — 13/12); null = không đổi. Chỉ lưới này (<see cref="PlacedGrid.Scale"/>).</summary>
        public double? Scale { get; set; }

        /// <summary>Bật / tắt bóng đầu <see cref="BubbleAtEnd"/> (null = không đổi) — mọi đầu cùng phía, hoặc chỉ trục này khi bóng Riêng (<see cref="GridBubbles.SetSide"/>).</summary>
        public bool? BubbleShow { get; set; }

        /// <summary>Đầu của <see cref="BubbleShow"/>: true = đầu cuối.</summary>
        public bool BubbleAtEnd { get; set; }

        /// <summary>Bóng trục này Riêng (true) / theo phía (false); null = không đổi — <see cref="GridBubbles.SetOwn"/>.</summary>
        public bool? BubbleOwn { get; set; }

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

        /// <summary>Góc đặt lưới (radian) — tên phía của bóng ("Trên", "Trái"…) theo màn hình.</summary>
        public double Rotation { get; set; }

        public bool FollowComponents { get; set; }

        /// <summary>Tỷ lệ đang dùng của lưới (mẫu số; lưới cũ chưa đặt = tỷ lệ bản vẽ).</summary>
        public double Scale { get; set; } = GridScales.Default;

        /// <summary>Tóm tắt lưới ("Dọc 1–5 · Ngang A–D").</summary>
        public string Summary { get; set; } = string.Empty;

        /// <summary>Bóng đầu / cuối của trục này người dùng đã xóa ngay trên bản vẽ (ô bóng hiện tắt; bật = vẽ lại).</summary>
        public (bool Start, bool End) ErasedBubbles { get; set; }
    }

    /// <summary>
    /// Nội dung mini panel trục + lưới (spec grid-v2 mục Giao diện 4, G3; V4 06/12 — spec free-drawing câu V4-1, V4-2, câu 6): lớp ngoài = tên (+ đánh lại các trục sau),
    /// khoảng tới trục trước + Cả dãy, lưới Đồng bộ | Riêng + ★ Lưu, đoạn thò, bóng theo phía (06/12), thêm trục phụ / xóa; ▸ Nâng cao = bóng Cùng phía | Riêng, khóa gióng (khóa lại = về hàng), cấu kiện đi theo
    /// của lưới, vẽ trục, kiểm tra, bảng đầy đủ. Mỗi thay đổi → <see cref="Changed"/>; nút mở lệnh → <see cref="CommandRequested"/>.
    /// </summary>
    public sealed class GridAxisQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _name = string.Empty;
        private string _nameCommitted = string.Empty;
        private bool _renumber;
        private bool _descending;
        private bool _canReverse;
        private string _gap = string.Empty;
        private string _gapCommitted = string.Empty;
        private string _gapLabel = string.Empty;
        private bool _hasGap;
        private bool _firstIsEnd;
        private bool _firstBubble;
        private bool _secondBubble;
        private string _firstSide = "Đầu";
        private string _secondSide = "Cuối";
        private bool _bubbleOwn;
        private bool _manualEnds;
        private bool _alignStart = true;
        private bool _alignEnd = true;
        private string _info = string.Empty;
        private bool _own;
        private string _overhang = string.Empty;
        private string _overhangCommitted = string.Empty;
        private bool _follow;
        private string _gridSummary = string.Empty;
        private string _scale = GridScales.Text(GridScales.Default);
        private string _scaleCommitted = GridScales.Text(GridScales.Default);

        /// <summary>Khóa ToolState của "Cả dãy" (nhớ trên máy — AGENTS mục 22).</summary>
        public const string ChainKey = "grid.axis.chain";

        /// <summary>Khóa ToolState của tỷ lệ chọn lần trước — lưới mới lấy tỷ lệ này (chưa chọn = 1/100, 13/12).</summary>
        public const string ScaleKey = "grid.scale";

        public GridAxisQuickViewModel()
        {
            CommitNameCommand = new RelayCommand(CommitName);
            CommitGapCommand = new RelayCommand(CommitGap);
            CommitOverhangCommand = new RelayCommand(CommitOverhang);
            CommitScaleCommand = new RelayCommand(CommitScale);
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

        /// <summary>Tên phía của ô bóng thứ nhất ("Trên", "Trái"… — thứ tự đọc trên màn hình: trên trước dưới, trái trước phải).</summary>
        public string FirstSide
        {
            get => _firstSide;
            private set => SetProperty(ref _firstSide, value);
        }

        public string SecondSide
        {
            get => _secondSide;
            private set => SetProperty(ref _secondSide, value);
        }

        /// <summary>Bóng ở phía <see cref="FirstSide"/>: đổi = mọi trục cùng phía (bóng Riêng: chỉ trục này).</summary>
        public bool FirstBubble
        {
            get => _firstBubble;
            set
            {
                if (SetProperty(ref _firstBubble, value) && !_loading)
                {
                    Raise(new GridAxisPatch { BubbleShow = value, BubbleAtEnd = _firstIsEnd });
                }
            }
        }

        public bool SecondBubble
        {
            get => _secondBubble;
            set
            {
                if (SetProperty(ref _secondBubble, value) && !_loading)
                {
                    Raise(new GridAxisPatch { BubbleShow = value, BubbleAtEnd = !_firstIsEnd });
                }
            }
        }

        /// <summary>Chú thích ô bóng: cả phía hay chỉ trục này.</summary>
        public string BubbleTip => _bubbleOwn ? "Bóng riêng — chỉ trục này" : "Mọi trục cùng phía cùng bật / tắt";

        /// <summary>Bóng của trục này Riêng (bật / tắt chỉ trục này) — nút gạt Cùng phía | Riêng trong ▸ Nâng cao.</summary>
        public bool BubbleOwn
        {
            get => _bubbleOwn;
            set
            {
                if (SetProperty(ref _bubbleOwn, value))
                {
                    OnPropertyChanged(nameof(BubbleShared));
                    OnPropertyChanged(nameof(BubbleTip));
                    if (!_loading)
                    {
                        Raise(new GridAxisPatch { BubbleOwn = value });
                    }
                }
            }
        }

        public bool BubbleShared
        {
            get => !_bubbleOwn;
            set => BubbleOwn = !value;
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

        /// <summary>Tỷ lệ hiện sẵn (gõ tay được tỷ lệ khác).</summary>
        public IReadOnlyList<string> ScaleChoices { get; } = GridScales.Common.Select(GridScales.Text).ToList();

        /// <summary>Ô tỷ lệ lưới ("1/100"; gõ "200", "1:75"… rồi Enter).</summary>
        public string ScaleText
        {
            get => _scale;
            set => SetProperty(ref _scale, value ?? string.Empty);
        }

        public ICommand CommitScaleCommand { get; }

        public ICommand SaveCommand { get; }

        public ICommand FullTableCommand { get; }

        public ICommand CheckCommand { get; }

        public ICommand DrawAxisCommand { get; }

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

        /// <summary>Tên nhóm chứa trục xếp giảm dần (E, D… A / 5, 4… 1): bật / tắt = đảo tên cả nhóm, không dời trục.</summary>
        public bool Descending
        {
            get => _descending;
            set
            {
                if (SetProperty(ref _descending, value) && !_loading)
                {
                    Raise(new GridAxisPatch { Descending = value });
                }
            }
        }

        /// <summary>Có ô "Giảm dần" (trục thuộc nhóm từ 2 trục, tên so được).</summary>
        public bool CanReverse
        {
            get => _canReverse;
            private set => SetProperty(ref _canReverse, value);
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
                FollowComponents = grid.FollowComponents;
                ScaleText = _scaleCommitted = GridScales.Text(grid.Scale > 0 ? grid.Scale : GridScales.Default);
                GridSummary = grid.Summary;
                OnPropertyChanged(nameof(Chain));
                Name = _nameCommitted = info.Name;
                Renumber = false;
                CanReverse = info.Descending.HasValue;
                Descending = info.Descending ?? false;
                HasGap = info.Gap.HasValue;
                GapLabel = info.GapLabel;
                Gap = _gapCommitted = info.Gap.HasValue ? info.Gap.Value.ToString("0.###", CultureInfo.InvariantCulture) : string.Empty;
                LoadBubbles(info.Bubbles?.Without(grid.ErasedBubbles.Start, grid.ErasedBubbles.End), grid.Rotation);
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

        /// <summary>Hai ô bóng theo thứ tự đọc (trên → dưới, trái → phải); trục chưa bố trí được → "Đầu" / "Cuối" theo bóng riêng đang lưu.</summary>
        private void LoadBubbles(GridBubbleState? state, double rotation)
        {
            (string start, string end) = state is null ? ("Đầu", "Cuối") : GridBubbles.SideLabels(state, rotation);
            _firstIsEnd = Rank(end) < Rank(start);
            FirstSide = _firstIsEnd ? end : start;
            SecondSide = _firstIsEnd ? start : end;
            bool startOn = state?.Start ?? true, endOn = state?.End ?? true;
            FirstBubble = _firstIsEnd ? endOn : startOn;
            SecondBubble = _firstIsEnd ? startOn : endOn;
            BubbleOwn = state?.Own ?? false;
            OnPropertyChanged(nameof(BubbleTip));
        }

        private static int Rank(string side) => side == "Trên" || side == "Trái" || side == "Đầu" ? 0 : 1;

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

        /// <summary>Chọn / gõ tỷ lệ → chỉ lưới này đổi; nhớ trên máy cho lưới mới (AGENTS mục 22). Gõ sai → trả số cũ.</summary>
        private void CommitScale()
        {
            if (!(GridScales.Parse(ScaleText) is double value))
            {
                ScaleText = _scaleCommitted;
                return;
            }

            string text = GridScales.Text(value);
            ScaleText = text;
            if (text == _scaleCommitted)
            {
                return;
            }

            _scaleCommitted = text;
            ToolState.SetNumber(ScaleKey, value);
            Raise(new GridAxisPatch { Scale = value });
        }

        private void Raise(GridAxisPatch patch) => Changed?.Invoke(this, patch);
    }
}
