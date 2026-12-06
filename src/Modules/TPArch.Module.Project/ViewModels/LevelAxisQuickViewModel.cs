using System;
using System.Windows.Input;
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
    }

    /// <summary>Một thay đổi trên mini panel trục cos → lệnh <c>TPA_LEVEL_AXIS_EDIT</c>.</summary>
    public sealed class LevelAxisPatch
    {
        /// <summary>Tên mới; null = không đổi.</summary>
        public string? Name { get; set; }

        /// <summary>Chữ cos gõ (vd. +3.600, 3600); null = không đổi.</summary>
        public string? Cos { get; set; }

        /// <summary>true = Riêng; false = Đồng bộ; null = không đổi.</summary>
        public bool? Own { get; set; }

        public bool Typed { get; set; }

        /// <summary>Bên host điền: handle nét trục cos.</summary>
        public long Anchor { get; set; }
    }

    /// <summary>
    /// Mini panel trục cos (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4): Tên · Cos · Đồng bộ | Riêng · Bảng cao độ. Đồng bộ: sửa tên / cos = sửa TẦNG trong Bảng cao
    /// độ (mọi trục cos, ký hiệu cos, mặt cắt cùng đổi — AGENTS mục 31); Riêng: chỉ nét này. Không gọi AutoCAD — đổi ô = sự kiện <see cref="Changed"/>.
    /// </summary>
    public sealed class LevelAxisQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _name = string.Empty;
        private string _committedName = string.Empty;
        private string _cos = string.Empty;
        private string _committedCos = string.Empty;
        private bool _own;
        private string _levelName = string.Empty;

        public LevelAxisQuickViewModel()
        {
            CommitNameCommand = new RelayCommand(p => Commit(ref _committedName, Name.Trim(), !Equals(p, "enter"), t => new LevelAxisPatch { Name = t }));
            CommitCosCommand = new RelayCommand(p => Commit(ref _committedCos, Cos.Trim(), !Equals(p, "enter"), t => new LevelAxisPatch { Cos = t }));
            LevelsCommand = new RelayCommand(() => LevelsRequested?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler<LevelAxisPatch>? Changed;

        /// <summary>Enter mà không đổi gì → trả focus về bản vẽ.</summary>
        public event EventHandler? FocusDrawingRequested;

        /// <summary>Nút Bảng cao độ.</summary>
        public event EventHandler? LevelsRequested;

        public ICommand CommitNameCommand { get; }

        public ICommand CommitCosCommand { get; }

        public ICommand LevelsCommand { get; }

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

        public string NameTip => _own ? "Tên riêng của nét này — Enter" : $"Đổi tên tầng \"{_levelName}\" ở mọi nơi — Enter";

        public string CosTip => _own ? "Cos riêng, vd. +3.550 — Enter" : $"Đổi cos tầng \"{_levelName}\" ở mọi nơi — Enter";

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
                Name = info.Name;
                _committedName = info.Name;
                Cos = info.Cos;
                _committedCos = info.Cos;
                _own = !info.Synced;
                _levelName = info.LevelName;
                foreach (string name in new[] { nameof(IsShared), nameof(IsOwn), nameof(NameTip), nameof(CosTip) })
                {
                    OnPropertyChanged(name);
                }
            }
            finally
            {
                _loading = false;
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
