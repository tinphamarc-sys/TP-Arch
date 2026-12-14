using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Trục cos đang chọn (bộ theo dõi đọc ra) → nạp mini panel.</summary>
    public sealed class LevelAxisInfo
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>Chữ cos đang hiện (±0.000, +3.600…).</summary>
        public string Cos { get; set; } = string.Empty;

        /// <summary>Đồng bộ với Bảng cao độ (theo một tầng).</summary>
        public bool Synced { get; set; }

        /// <summary>Tên tầng đang theo (Đồng bộ) — dòng ngữ cảnh.</summary>
        public string LevelName { get; set; } = string.Empty;

        /// <summary>Mẫu ký hiệu chung của mọi trục cos (<see cref="LevelMarkTemplates"/>).</summary>
        public string Template { get; set; } = LevelMarkTemplates.Triangle;

        public bool NameHidden { get; set; }

        /// <summary>Tự đánh tên theo cos (cả bộ — 14/12).</summary>
        public bool AutoName { get; set; }

        /// <summary>Ký hiệu hai đầu (theo phía / Riêng) + tên phía theo màn hình.</summary>
        public LevelAxisMarkState Marks { get; set; } = new LevelAxisMarkState { Start = true, StartSide = "Trái", EndSide = "Phải" };

        public bool StartFree { get; set; }

        public bool EndFree { get; set; }

        /// <summary>Nét đứt gióng qua các đầu thẳng hàng (toạ độ thật) — bộ theo dõi vẽ khi panel hiện.</summary>
        public List<Segment2> Guides { get; set; } = new List<Segment2>();

        /// <summary>Tỷ lệ ký hiệu của trục (mẫu số; trục chưa đặt = tỷ lệ bản vẽ) — ô Tỷ lệ (13/12).</summary>
        public double Scale { get; set; } = TPArch.Core.Grids.GridScales.Default;

        /// <summary>Cos đang hiện (mm) — dim ảo tính cos mới từ đây.</summary>
        public double CosValue { get; set; }

        /// <summary>Dim ảo tới trục cos dưới / trên (14/12 — <see cref="LevelAxisDims"/>), toạ độ thật.</summary>
        public List<TPArch.Core.Walls.TempDim> Dims { get; set; } = new List<TPArch.Core.Walls.TempDim>();
    }

    /// <summary>Một thay đổi trên mini panel trục cos → lệnh <c>TPA_LEVEL_AXIS_EDIT</c>.</summary>
    public sealed class LevelAxisPatch
    {
        /// <summary>Tên mới; null = không đổi.</summary>
        public string? Name { get; set; }

        /// <summary>Chữ cos gõ (vd. +3.600, 3600); null = không đổi.</summary>
        public string? Cos { get; set; }

        /// <summary>Cos mới (mm) từ dim ảo (14/12); null = không đổi. Áp như ô Cos: Đồng bộ → đổi tầng trong Bảng cao độ, Riêng → chỉ nét này.</summary>
        public double? CosValue { get; set; }

        /// <summary>true = Riêng; false = Đồng bộ; null = không đổi.</summary>
        public bool? Own { get; set; }

        /// <summary>Mẫu ký hiệu (chung mọi trục cos); null = không đổi.</summary>
        public string? Template { get; set; }

        /// <summary>Ẩn (true) / hiện tên dưới vạch; null = không đổi.</summary>
        public bool? NameHidden { get; set; }

        /// <summary>Ô Tự đánh (cả bộ trục cos Riêng); null = không đổi.</summary>
        public bool? AutoName { get; set; }

        /// <summary>Bật / tắt ký hiệu đầu <see cref="MarkAtEnd"/> — mọi trục cùng phía (ký hiệu Riêng: chỉ trục này); null = không đổi.</summary>
        public bool? MarkShow { get; set; }

        public bool MarkAtEnd { get; set; }

        /// <summary>Ký hiệu Riêng (true) / theo phía (false); null = không đổi.</summary>
        public bool? MarkOwn { get; set; }

        /// <summary>Bỏ khóa gióng (true) / khóa lại — về hàng (false) đầu <see cref="FreeAtEnd"/>; null = không đổi.</summary>
        public bool? Free { get; set; }

        public bool FreeAtEnd { get; set; }

        /// <summary>Tỷ lệ ký hiệu cho cả BỘ trục cos chứa nét này (mẫu số, 13/12); null = không đổi.</summary>
        public double? Scale { get; set; }

        /// <summary>true = áp khi rời ô (không trả focus về bản vẽ); false = Enter / bấm ô khác.</summary>
        public bool Typed { get; set; }

        /// <summary>Bên host điền: handle nét trục cos.</summary>
        public long Anchor { get; set; }
    }

    /// <summary>
    /// Mini panel trục cos (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4 + V4-4b — ký hiệu như cos triển khai): Mẫu · Cos · Tên (ẩn / hiện) · Ký hiệu hai đầu (theo phía) ·
    /// Đồng bộ | Riêng · Bảng cao độ; ▸ Nâng cao: ký hiệu Cùng phía | Riêng, khóa gióng hai đầu. Đồng bộ: sửa tên / cos = sửa TẦNG trong Bảng cao độ (AGENTS mục 31); Riêng: chỉ nét
    /// này. Không gọi AutoCAD — đổi ô = sự kiện <see cref="Changed"/>.
    /// </summary>
    public sealed class LevelAxisQuickViewModel : ObservableObject
    {
        private bool _loading;
        private DeployLevelQuickViewModel.Choice? _template;
        private string _name = string.Empty;
        private string _committedName = string.Empty;
        private string _cos = string.Empty;
        private string _committedCos = string.Empty;
        private bool _own;
        private string _levelName = string.Empty;
        private bool _showName = true;
        private bool _autoName;
        private bool _firstIsEnd;
        private string _firstSide = "Trái";
        private string _secondSide = "Phải";
        private bool _firstMark;
        private bool _secondMark;
        private bool _markOwn;
        private bool _alignFirst = true;
        private bool _alignSecond = true;
        private string _scale = TPArch.Core.Grids.GridScales.Text(TPArch.Core.Grids.GridScales.Default);
        private string _scaleCommitted = TPArch.Core.Grids.GridScales.Text(TPArch.Core.Grids.GridScales.Default);

        /// <summary>Khóa ToolState: tỷ lệ chọn lần trước — bộ trục cos MỚI (Vẽ cao độ, Cos đơn, Quét, ★) lấy tỷ lệ này, chưa chọn = 1/100.</summary>
        public const string ScaleKey = "levels.scale";

        public LevelAxisQuickViewModel()
        {
            Templates = LevelMarkTemplates.All.Select(t => new DeployLevelQuickViewModel.Choice(t, LevelMarkTemplates.Label(t))).ToList();
            CommitNameCommand = new RelayCommand(p =>
            {
                if (Name.Trim().Length == 0)
                {
                    Name = _committedName; // ô trống → giữ chữ đang dùng
                }

                Commit(ref _committedName, Name.Trim(), !Equals(p, "enter"), t => new LevelAxisPatch { Name = t });
            });
            CommitCosCommand = new RelayCommand(p =>
            {
                if (Cos.Trim().Length == 0)
                {
                    Cos = _committedCos;
                }

                Commit(ref _committedCos, Cos.Trim(), !Equals(p, "enter"), t => new LevelAxisPatch { Cos = t });
            });
            LevelsCommand = new RelayCommand(() => LevelsRequested?.Invoke(this, EventArgs.Empty));
            SaveCommand = new RelayCommand(() => SaveRequested?.Invoke(this, EventArgs.Empty));
            CommitScaleCommand = new RelayCommand(CommitScale);
            ToggleNameCommand = new RelayCommand(() =>
            {
                FlushTyped();
                _showName = !_showName; // đổi ngay (bấm liên tiếp trước khi lệnh chạy vẫn đúng)
                OnPropertyChanged(nameof(ShowName));
                OnPropertyChanged(nameof(ShowNameTip));
                Changed?.Invoke(this, new LevelAxisPatch { NameHidden = !_showName });
            });
        }

        public event EventHandler<LevelAxisPatch>? Changed;

        /// <summary>Enter mà không đổi gì → trả focus về bản vẽ.</summary>
        public event EventHandler? FocusDrawingRequested;

        /// <summary>Nút Bảng cao độ.</summary>
        public event EventHandler? LevelsRequested;

        /// <summary>Nút ★ Lưu (bộ trục cos đang chọn → cao độ đã lưu).</summary>
        public event EventHandler? SaveRequested;

        public ICommand SaveCommand { get; }

        public ICommand CommitScaleCommand { get; }

        /// <summary>Tỷ lệ phổ thông (như ô Tỷ lệ của lưới).</summary>
        public IReadOnlyList<string> ScaleChoices { get; } = TPArch.Core.Grids.GridScales.Common.Select(TPArch.Core.Grids.GridScales.Text).ToList();

        /// <summary>Ô Tỷ lệ (chọn hoặc gõ "200", "1/200").</summary>
        public string ScaleText
        {
            get => _scale;
            set => SetProperty(ref _scale, value ?? string.Empty);
        }

        public IReadOnlyList<DeployLevelQuickViewModel.Choice> Templates { get; }

        public ICommand CommitNameCommand { get; }

        public ICommand CommitCosCommand { get; }

        public ICommand LevelsCommand { get; }

        public ICommand ToggleNameCommand { get; }

        /// <summary>Mẫu ký hiệu — chung mọi trục cos của bản vẽ (mục 31).</summary>
        public DeployLevelQuickViewModel.Choice? Template
        {
            get => _template;
            set
            {
                if (SetProperty(ref _template, value) && !_loading && value != null)
                {
                    FlushTyped();
                    Changed?.Invoke(this, new LevelAxisPatch { Template = value.Value });
                }
            }
        }

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public string Cos
        {
            get => _cos;
            set => SetProperty(ref _cos, value ?? string.Empty);
        }

        public bool ShowName => _showName;

        /// <summary>
        /// Ô "Tự đánh" cạnh ô Tên (14/12): tên các trục Riêng của bộ tự nhảy lại theo cos (Tầng 1, 2… · Mái trên cùng · Hầm dưới ±0.000) sau COPY / xóa / đổi cos. Chỉ hiện khi
        /// Riêng (Đồng bộ: tên theo Bảng cao độ).
        /// </summary>
        public bool AutoName
        {
            get => _autoName;
            set
            {
                if (SetProperty(ref _autoName, value) && !_loading)
                {
                    Raise(new LevelAxisPatch { AutoName = value });
                }
            }
        }

        public string ShowNameTip => _showName ? "Ẩn tên dưới vạch" : "Hiện tên dưới vạch";

        public string NameTip => _own ? "Tên riêng của nét này — Enter" : $"Đổi tên tầng \"{_levelName}\" ở mọi nơi — Enter";

        public string CosTip => _own ? "Cos riêng, vd. +3.550 — Enter" : $"Đổi cos tầng \"{_levelName}\" ở mọi nơi — Enter";

        /// <summary>Tên phía của ô ký hiệu / khóa gióng thứ nhất (Trái…) — theo màn hình.</summary>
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

        /// <summary>Ký hiệu ở phía <see cref="FirstSide"/>: đổi = mọi trục cos cùng phía (ký hiệu Riêng: chỉ trục này).</summary>
        public bool FirstMark
        {
            get => _firstMark;
            set
            {
                if (SetProperty(ref _firstMark, value) && !_loading)
                {
                    Raise(new LevelAxisPatch { MarkShow = value, MarkAtEnd = _firstIsEnd });
                }
            }
        }

        public bool SecondMark
        {
            get => _secondMark;
            set
            {
                if (SetProperty(ref _secondMark, value) && !_loading)
                {
                    Raise(new LevelAxisPatch { MarkShow = value, MarkAtEnd = !_firstIsEnd });
                }
            }
        }

        public string MarkTip => _markOwn ? "Ký hiệu riêng — chỉ trục này" : "Mọi trục cos cùng phía cùng bật / tắt";

        /// <summary>Ký hiệu trục này Riêng / theo phía (▸ Nâng cao).</summary>
        public bool MarkOwn
        {
            get => _markOwn;
            set
            {
                if (SetProperty(ref _markOwn, value))
                {
                    OnPropertyChanged(nameof(MarkShared));
                    OnPropertyChanged(nameof(MarkTip));
                    if (!_loading)
                    {
                        Raise(new LevelAxisPatch { MarkOwn = value });
                    }
                }
            }
        }

        public bool MarkShared
        {
            get => !_markOwn;
            set => MarkOwn = !value;
        }

        /// <summary>Khóa gióng đầu phía <see cref="FirstSide"/>: bật = kéo đầu này thì các đầu thẳng hàng chạy theo; bật lại = về hàng.</summary>
        public bool AlignFirst
        {
            get => _alignFirst;
            set
            {
                if (SetProperty(ref _alignFirst, value) && !_loading)
                {
                    Raise(new LevelAxisPatch { Free = !value, FreeAtEnd = _firstIsEnd });
                }
            }
        }

        public bool AlignSecond
        {
            get => _alignSecond;
            set
            {
                if (SetProperty(ref _alignSecond, value) && !_loading)
                {
                    Raise(new LevelAxisPatch { Free = !value, FreeAtEnd = !_firstIsEnd });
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

        public void Load(LevelAxisInfo info)
        {
            _loading = true;
            try
            {
                Template = Templates.FirstOrDefault(t => t.Value == LevelMarkTemplates.Normalize(info.Template)) ?? Templates[0];
                Name = info.Name;
                _committedName = info.Name.Trim();
                Cos = info.Cos;
                _committedCos = info.Cos.Trim();
                _own = !info.Synced;
                _levelName = info.LevelName;
                _showName = !info.NameHidden;
                _autoName = info.AutoName;
                ScaleText = _scaleCommitted = TPArch.Core.Grids.GridScales.Text(info.Scale > 0 ? info.Scale : TPArch.Core.Grids.GridScales.Default);

                // Ô thứ nhất = đầu bên trái (trên) trên màn hình, dù nét vẽ chiều nào — cùng thứ tự với panel trục mặt bằng.
                LevelAxisMarkState marks = info.Marks;
                _firstIsEnd = Rank(marks.EndSide) < Rank(marks.StartSide);
                FirstSide = _firstIsEnd ? marks.EndSide : marks.StartSide;
                SecondSide = _firstIsEnd ? marks.StartSide : marks.EndSide;
                FirstMark = _firstIsEnd ? marks.End : marks.Start;
                SecondMark = _firstIsEnd ? marks.Start : marks.End;
                MarkOwn = marks.Own;
                AlignFirst = !(_firstIsEnd ? info.EndFree : info.StartFree);
                AlignSecond = !(_firstIsEnd ? info.StartFree : info.EndFree);
                foreach (string name in new[] { nameof(IsShared), nameof(IsOwn), nameof(NameTip), nameof(CosTip), nameof(ShowName), nameof(ShowNameTip), nameof(MarkTip), nameof(AutoName) })
                {
                    OnPropertyChanged(name);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Chọn / gõ tỷ lệ → cả bộ trục cos này đổi cỡ ký hiệu; nhớ trên máy cho bộ mới (AGENTS mục 22). Gõ sai → trả số cũ.</summary>
        private void CommitScale()
        {
            if (_loading)
            {
                return;
            }

            if (!(TPArch.Core.Grids.GridScales.Parse(ScaleText) is double value))
            {
                ScaleText = _scaleCommitted;
                return;
            }

            string text = TPArch.Core.Grids.GridScales.Text(value);
            ScaleText = text;
            if (text == _scaleCommitted)
            {
                return;
            }

            _scaleCommitted = text;
            TPArch.UI.State.ToolState.SetNumber(ScaleKey, value);
            Raise(new LevelAxisPatch { Scale = value });
        }

        private static int Rank(string side) => side == "Trên" || side == "Trái" ? 0 : 1;

        private void Raise(LevelAxisPatch patch)
        {
            FlushTyped();
            Changed?.Invoke(this, patch);
        }

        /// <summary>Chữ đang gõ dở ở ô tên / cos → áp trước khi đổi ô khác (các ô chọn không lấy focus nên ô gõ không tự rời).</summary>
        private void FlushTyped()
        {
            if (_loading)
            {
                return;
            }

            if (Name.Trim().Length > 0 && !string.Equals(Name.Trim(), _committedName, StringComparison.Ordinal))
            {
                Commit(ref _committedName, Name.Trim(), true, t => new LevelAxisPatch { Name = t });
            }

            if (Cos.Trim().Length > 0 && !string.Equals(Cos.Trim(), _committedCos, StringComparison.Ordinal))
            {
                Commit(ref _committedCos, Cos.Trim(), true, t => new LevelAxisPatch { Cos = t });
            }
        }

        private void SetOwn(bool own)
        {
            if (_own == own)
            {
                return;
            }

            FlushTyped();
            _own = own;
            OnPropertyChanged(nameof(IsShared));
            OnPropertyChanged(nameof(IsOwn));
            OnPropertyChanged(nameof(NameTip));
            OnPropertyChanged(nameof(CosTip));
            if (!_loading)
            {
                Changed?.Invoke(this, new LevelAxisPatch { Own = own });
            }
        }

        private void Commit(ref string committed, string value, bool lostFocus, Func<string, LevelAxisPatch> patch)
        {
            if (_loading || value.Length == 0 || string.Equals(value, committed, StringComparison.Ordinal))
            {
                if (!lostFocus && !_loading)
                {
                    FocusDrawingRequested?.Invoke(this, EventArgs.Empty);
                }

                return;
            }

            committed = value;
            LevelAxisPatch result = patch(value);
            result.Typed = lostFocus;
            Changed?.Invoke(this, result);
        }
    }
}
