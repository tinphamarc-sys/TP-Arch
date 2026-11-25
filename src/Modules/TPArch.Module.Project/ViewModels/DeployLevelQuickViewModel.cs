using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Ký hiệu cos đang chọn (bộ theo dõi đọc ra) → nạp mini panel cos.</summary>
    public sealed class DeployLevelInfo
    {
        /// <summary><see cref="LevelMarkRules.Floor"/> / <see cref="LevelMarkRules.Level"/> / <see cref="LevelMarkRules.Upper"/>.</summary>
        public string Kind { get; set; } = string.Empty;

        public string View { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        /// <summary>Cao độ thật của ký hiệu (mm) — khóa chung theo cao độ.</summary>
        public double Elevation { get; set; }

        public LevelMarkLook Look { get; set; } = new LevelMarkLook();

        public bool Left { get; set; }
    }

    /// <summary>Một thay đổi trên mini panel cos → lệnh <c>TPA_ROOM_DEPLOY_LEVEL</c>.</summary>
    public sealed class DeployLevelPatch
    {
        public string? Template { get; set; }

        /// <summary>Tên gõ tay; null = không đổi.</summary>
        public string? Name { get; set; }

        /// <summary>Về tên tự (tên tầng).</summary>
        public bool AutoName { get; set; }

        public bool? NameHidden { get; set; }

        /// <summary>Số cos gõ tay; null = không đổi.</summary>
        public string? Cos { get; set; }

        /// <summary>Về số cos tự (theo mô hình).</summary>
        public bool AutoCos { get; set; }

        public bool? Left { get; set; }

        /// <summary>Nút gạt: true = Riêng; false = Đồng bộ; null = không đổi.</summary>
        public bool? Own { get; set; }

        /// <summary>Đang ở chế độ Riêng lúc đổi ô.</summary>
        public bool OwnMode { get; set; }

        public bool Typed { get; set; }

        // Bên host điền: ký hiệu đang sửa.
        public long Anchor { get; set; }

        public string View { get; set; } = string.Empty;

        public string Kind { get; set; } = string.Empty;

        public double Elevation { get; set; }

        /// <summary>Thay đổi theo luật Core (<see cref="LevelMarkRules.Apply"/>).</summary>
        public LevelMarkEdit ToEdit() => new LevelMarkEdit
        {
            View = View,
            Kind = Kind,
            Elevation = Elevation,
            Template = Template,
            Name = Name,
            AutoName = AutoName,
            NameHidden = NameHidden,
            Cos = Cos,
            AutoCos = AutoCos,
            Left = Left,
            Own = Own,
            OwnMode = OwnMode,
        };
    }

    /// <summary>
    /// Mini panel ký hiệu cao độ (25/11 — người dùng chốt: mẫu · tên dưới vạch (tự / gõ, ẩn / hiện) · số cos (tự / gõ tay) · phía · Đồng bộ | Riêng; spec room-deploy câu 22).
    /// Không gọi AutoCAD — đổi ô = sự kiện <see cref="Changed"/>.
    /// </summary>
    public sealed class DeployLevelQuickViewModel : ObservableObject
    {
        private bool _loading;
        private Choice? _template;
        private string _name = string.Empty;
        private string _committedName = string.Empty;
        private string _cos = string.Empty;
        private string _committedCos = string.Empty;
        private bool _showName = true;
        private bool _left;
        private bool _own;
        private bool _nameManual;
        private bool _cosManual;

        public DeployLevelQuickViewModel()
        {
            Templates = LevelMarkTemplates.All.Select(t => new Choice(t, LevelMarkTemplates.Label(t))).ToList();
            CommitNameCommand = new RelayCommand(p => CommitName(!Equals(p, "enter")));
            CommitCosCommand = new RelayCommand(p => CommitCos(!Equals(p, "enter")));
            AutoNameCommand = new RelayCommand(
                () =>
                {
                    FlushTyped();
                    _nameManual = false;
                    _committedName = string.Empty; // gõ lại cùng chữ sau khi về tự vẫn áp
                    RelayCommand.RaiseCanExecuteChanged();
                    Changed?.Invoke(this, new DeployLevelPatch { AutoName = true, OwnMode = _own });
                },
                () => _nameManual);
            AutoCosCommand = new RelayCommand(
                () =>
                {
                    FlushTyped();
                    _cosManual = false;
                    _committedCos = string.Empty;
                    RelayCommand.RaiseCanExecuteChanged();
                    Changed?.Invoke(this, new DeployLevelPatch { AutoCos = true, OwnMode = _own });
                },
                () => _cosManual);
            ToggleNameCommand = new RelayCommand(() =>
            {
                FlushTyped();
                _showName = !_showName; // đổi ngay (bấm liên tiếp trước khi lệnh chạy vẫn đúng)
                OnPropertyChanged(nameof(ShowName));
                OnPropertyChanged(nameof(ShowNameTip));
                Changed?.Invoke(this, new DeployLevelPatch { NameHidden = !_showName, OwnMode = _own });
            });
        }

        public event EventHandler<DeployLevelPatch>? Changed;

        /// <summary>Enter mà không đổi gì → vẫn trả focus về bản vẽ (host gọi FocusDrawing).</summary>
        public event EventHandler? FocusDrawingRequested;

        public IReadOnlyList<Choice> Templates { get; }

        public ICommand CommitNameCommand { get; }

        public ICommand CommitCosCommand { get; }

        public ICommand AutoNameCommand { get; }

        public ICommand AutoCosCommand { get; }

        public ICommand ToggleNameCommand { get; }

        public string NameTip => _own ? "Tên riêng của ký hiệu này — Enter để áp" : "Tên dưới vạch của cao độ này ở mọi mặt cắt — Enter để áp";

        public string CosTip => "Gõ số cos riêng (vd. +3.550 (TCN)) rồi Enter — số tự theo mô hình bị thay";

        public string ShowNameTip => _showName ? "Ẩn tên dưới vạch" : "Hiện tên dưới vạch";

        public Choice? Template
        {
            get => _template;
            set
            {
                if (SetProperty(ref _template, value) && !_loading && value != null)
                {
                    FlushTyped();
                    Changed?.Invoke(this, new DeployLevelPatch { Template = value.Value, OwnMode = _own });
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

        public bool IsRight
        {
            get => !_left;
            set
            {
                if (value)
                {
                    SetLeft(false);
                }
            }
        }

        public bool IsLeft
        {
            get => _left;
            set
            {
                if (value)
                {
                    SetLeft(true);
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

        public void Load(DeployLevelInfo info)
        {
            _loading = true;
            try
            {
                LevelMarkLook look = info.Look;
                Template = Templates.FirstOrDefault(t => t.Value == look.Template) ?? Templates[0];
                Name = look.Name;
                _committedName = look.Name;
                Cos = look.Cos;
                _committedCos = look.Cos;
                _showName = look.ShowName;
                _nameManual = look.NameManual;
                _cosManual = look.CosManual;
                _own = look.Own;
                _left = info.Left;
                foreach (string name in new[] { nameof(ShowName), nameof(ShowNameTip), nameof(IsRight), nameof(IsLeft), nameof(IsShared), nameof(IsOwn), nameof(NameTip) })
                {
                    OnPropertyChanged(name);
                }

                RelayCommand.RaiseCanExecuteChanged();
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitName(bool typed)
        {
            string name = Name.Trim();
            if (_loading || string.Equals(name, _committedName, StringComparison.Ordinal))
            {
                if (!typed && !_loading)
                {
                    FocusDrawingRequested?.Invoke(this, EventArgs.Empty);
                }

                return;
            }

            _committedName = name;
            _nameManual = name.Length > 0; // trống = về tên tự
            RelayCommand.RaiseCanExecuteChanged();
            Changed?.Invoke(this, name.Length > 0
                ? new DeployLevelPatch { Name = name, OwnMode = _own, Typed = typed }
                : new DeployLevelPatch { AutoName = true, OwnMode = _own, Typed = typed });
        }

        private void CommitCos(bool typed)
        {
            string cos = Cos.Trim();
            if (_loading || cos.Length == 0 || string.Equals(cos, _committedCos, StringComparison.Ordinal))
            {
                if (cos.Length == 0 && !_loading)
                {
                    Cos = _committedCos; // ô trống → giữ số đang dùng
                }

                if (!typed && !_loading)
                {
                    FocusDrawingRequested?.Invoke(this, EventArgs.Empty);
                }

                return;
            }

            _committedCos = cos;
            _cosManual = true;
            RelayCommand.RaiseCanExecuteChanged();
            Changed?.Invoke(this, new DeployLevelPatch { Cos = cos, OwnMode = _own, Typed = typed });
        }

        /// <summary>Chữ đang gõ dở ở ô tên / số cos → áp trước khi đổi ô khác (các nút không lấy focus nên ô gõ không tự rời).</summary>
        private void FlushTyped()
        {
            if (_loading)
            {
                return;
            }

            if (!string.Equals(Name.Trim(), _committedName, StringComparison.Ordinal))
            {
                CommitName(true);
            }

            if (Cos.Trim().Length > 0 && !string.Equals(Cos.Trim(), _committedCos, StringComparison.Ordinal))
            {
                CommitCos(true);
            }
        }

        private void SetLeft(bool left)
        {
            if (_left == left)
            {
                return;
            }

            FlushTyped();
            _left = left;
            OnPropertyChanged(nameof(IsRight));
            OnPropertyChanged(nameof(IsLeft));
            if (!_loading)
            {
                Changed?.Invoke(this, new DeployLevelPatch { Left = left, OwnMode = _own });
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
            if (!_loading)
            {
                Changed?.Invoke(this, new DeployLevelPatch { Own = own });
            }
        }

        /// <summary>Một lựa chọn trong ô chọn (giá trị + nhãn).</summary>
        public sealed class Choice
        {
            public Choice(string value, string label)
            {
                Value = value;
                Label = label;
            }

            public string Value { get; }

            public string Label { get; }

            public override string ToString() => Label;
        }
    }
}
