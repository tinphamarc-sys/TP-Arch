using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một thay đổi trên mini panel Nhóm cửa (chỉ trường khác null là đổi).</summary>
    public sealed class DoorGroupPatch
    {
        /// <summary><see cref="XrefDoorKind"/> (gồm Skip = bỏ qua nhóm).</summary>
        public string? Kind { get; set; }

        public double? Height { get; set; }

        public double? Sill { get; set; }

        public string? Code { get; set; }
    }

    /// <summary>
    /// Mini panel "Nhóm cửa" của bước Cửa khi chuẩn hóa (V7-3b, spec docs/specs/project/normalize.md mục 3): Loại (Cửa đi / Cửa sổ / Ô trống / Bỏ qua) · Cao · Bậu · Mã · Nhận.
    /// Đổi ô → <see cref="Changed"/> (lệnh đang chạy đổi nhóm + nhãn ảo ngay); không gọi AutoCAD.
    /// </summary>
    public sealed class DoorGroupQuickViewModel : ObservableObject
    {
        private bool _loading;
        private OptionItem? _kind;
        private string _height = string.Empty;
        private string _sill = string.Empty;
        private string _code = string.Empty;
        private string _info = string.Empty;
        private string _error = string.Empty;

        public DoorGroupQuickViewModel()
        {
            Kinds = new List<OptionItem>
            {
                new OptionItem(XrefDoorKind.Door, "Cửa đi"),
                new OptionItem(XrefDoorKind.Window, "Cửa sổ"),
                new OptionItem(XrefDoorKind.Hole, "Ô trống"),
                new OptionItem(XrefDoorKind.Skip, "Bỏ qua"),
            };
            CommitSizeCommand = new RelayCommand(CommitSize);
            CommitCodeCommand = new RelayCommand(CommitCode);
            AcceptCommand = new RelayCommand(() => AcceptRequested?.Invoke(this, EventArgs.Empty));
        }

        public event EventHandler<DoorGroupPatch>? Changed;

        public event EventHandler? AcceptRequested;

        public IReadOnlyList<OptionItem> Kinds { get; }

        public OptionItem? Kind
        {
            get => _kind;
            set
            {
                if (SetProperty(ref _kind, value))
                {
                    OnPropertyChanged(nameof(IsDoor));
                    OnPropertyChanged(nameof(HasSill));
                    if (!_loading && value != null)
                    {
                        Changed?.Invoke(this, new DoorGroupPatch { Kind = value.Value });
                    }
                }
            }
        }

        /// <summary>Nhóm là cửa (không bỏ qua) → các ô Cao / Mã dùng được.</summary>
        public bool IsDoor => _kind != null && _kind.Value != XrefDoorKind.Skip;

        /// <summary>Chỉ cửa sổ có bậu.</summary>
        public bool HasSill => _kind != null && _kind.Value == XrefDoorKind.Window;

        public string Height
        {
            get => _height;
            set => SetProperty(ref _height, value);
        }

        public string Sill
        {
            get => _sill;
            set => SetProperty(ref _sill, value);
        }

        public string Code
        {
            get => _code;
            set => SetProperty(ref _code, value);
        }

        /// <summary>"5 cửa · D1_plan" — chữ mờ.</summary>
        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        /// <summary>Lỗi ô Mã (mã đang là kiểu khác…); trống = không lỗi.</summary>
        public string Error
        {
            get => _error;
            private set
            {
                if (SetProperty(ref _error, value))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError => _error.Length > 0;

        public ICommand CommitSizeCommand { get; }

        public ICommand CommitCodeCommand { get; }

        public ICommand AcceptCommand { get; }

        /// <summary>Nạp nhóm đang chọn (không phát <see cref="Changed"/>).</summary>
        public void Load(XrefDoorGroup group, string sampleLabel, string? error = null)
        {
            if (group is null)
            {
                throw new ArgumentNullException(nameof(group));
            }

            _loading = true;
            try
            {
                Kind = Kinds.FirstOrDefault(k => k.Value == (group.Skip ? XrefDoorKind.Skip : group.Kind));
                Height = Number(group.Height);
                Sill = Number(group.Sill);
                Code = group.Code;
                Info = group.Members.Count.ToString(CultureInfo.InvariantCulture) + " cửa · " + sampleLabel;
                Error = error ?? string.Empty;
            }
            finally
            {
                _loading = false;
            }
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static double? Parse(string text) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : (double?)null;

        private void CommitSize()
        {
            if (_loading || !IsDoor)
            {
                return;
            }

            double? height = Parse(_height);
            double? sill = HasSill ? Parse(_sill) : 0;
            if (!(height > 0) || !(sill >= 0))
            {
                Error = "Cao / bậu phải là số (mm)";
                return;
            }

            Changed?.Invoke(this, new DoorGroupPatch { Height = height, Sill = sill });
        }

        private void CommitCode()
        {
            if (!_loading && IsDoor)
            {
                Changed?.Invoke(this, new DoorGroupPatch { Code = _code });
            }
        }
    }
}
