using System;
using System.Globalization;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Mini panel CỬA của nền đối tác (đợt 2b, spec partner-base): bấm một cửa trên hình triển khai → loại (Cửa đi / Cửa sổ / Bỏ), cao, bậu, Đồng bộ (sửa cả mẫu block) |
    /// Riêng (chỉ ô này). Ô cửa bấm 2 mép: không có Đồng bộ / Riêng, "Bỏ" = xóa ô. Đổi ô = áp ngay (lệnh). Không gọi AutoCAD.
    /// </summary>
    public sealed class PartnerOpeningQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _kind = PartnerOpeningType.Door;
        private string _height = string.Empty;
        private string _sill = string.Empty;
        private string _goodHeight = string.Empty;
        private string _goodSill = string.Empty;
        private bool _own;
        private bool _manual;
        private string _code = string.Empty;
        private bool _lintelTop = true;
        private bool _lintelBottom;

        public PartnerOpeningQuickViewModel()
        {
            DeleteCommand = new RelayCommand(() => Raise(new PartnerOpeningPatch { Kind = PartnerOpeningType.Skip }));
        }

        public event EventHandler<PartnerOpeningPatch>? Changed;

        /// <summary>Xóa ô cửa tự thêm (thùng rác).</summary>
        public ICommand DeleteCommand { get; }

        public bool IsManual => _manual;

        /// <summary>Ô cửa tự thêm không có "Bỏ" (xóa = thùng rác).</summary>
        public int KindColumns => _manual ? 2 : 3;

        public bool HasCode => _code.Length > 0;

        public bool IsDoor
        {
            get => _kind == PartnerOpeningType.Door;
            set => SetKind(value, PartnerOpeningType.Door);
        }

        public bool IsWindow
        {
            get => _kind == PartnerOpeningType.Window;
            set => SetKind(value, PartnerOpeningType.Window);
        }

        public bool IsSkip
        {
            get => _kind == PartnerOpeningType.Skip;
            set => SetKind(value, PartnerOpeningType.Skip);
        }

        public bool HasSize => _kind != PartnerOpeningType.Skip;

        /// <summary>Đồng bộ | Riêng chỉ có ở ô cửa theo mẫu block.</summary>
        public bool HasScope => !_manual;

        public bool IsShared
        {
            get => !_own;
            set
            {
                if (value && _own)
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
                if (value && !_own)
                {
                    SetOwn(true);
                }
            }
        }

        /// <summary>Dòng mờ: mã ô cửa (hiện trên mặt bằng / mặt cắt).</summary>
        public string Scope => "Mã " + _code;

        public string Height
        {
            get => _height;
            set
            {
                if (!SetProperty(ref _height, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (TryParse(_height, out double v) && v > 0)
                {
                    _goodHeight = _height;
                    Raise(new PartnerOpeningPatch { Height = v });
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Cao là số > 0 (mm)", "partner.opening");
                _height = _goodHeight;
                OnPropertyChanged(nameof(Height));
            }
        }

        public string Sill
        {
            get => _sill;
            set
            {
                if (!SetProperty(ref _sill, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (TryParse(_sill, out double v) && v >= 0)
                {
                    _goodSill = _sill;
                    Raise(new PartnerOpeningPatch { Sill = v });
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Bậu là số ≥ 0 (mm)", "partner.opening");
                _sill = _goodSill;
                OnPropertyChanged(nameof(Sill));
            }
        }

        /// <summary>Đà lanh tô trên cửa (cao / gối chung panel Lanh tô — spec deploy-components câu 4).</summary>
        public bool LintelTop
        {
            get => _lintelTop;
            set
            {
                if (SetProperty(ref _lintelTop, value))
                {
                    Raise(new PartnerOpeningPatch { LintelTop = value });
                }
            }
        }

        /// <summary>Đà lanh tô dưới bậu (cửa sổ mặc định có).</summary>
        public bool LintelBottom
        {
            get => _lintelBottom;
            set
            {
                if (SetProperty(ref _lintelBottom, value))
                {
                    Raise(new PartnerOpeningPatch { LintelBottom = value });
                }
            }
        }

        internal void Load(PartnerOpeningState state)
        {
            _loading = true;
            try
            {
                _kind = state.Kind;
                _own = state.Own;
                _manual = state.Manual;
                _code = state.Code;
                LintelTop = state.LintelTop;
                LintelBottom = state.LintelBottom;
                Height = state.Height.ToString("0.#", CultureInfo.InvariantCulture);
                Sill = state.Sill.ToString("0.#", CultureInfo.InvariantCulture);
                _goodHeight = _height;
                _goodSill = _sill;
                RaiseAll();
            }
            finally
            {
                _loading = false;
            }
        }

        private void SetKind(bool on, string kind)
        {
            if (!on || _kind == kind)
            {
                return;
            }

            _kind = kind;
            RaiseAll();
            Raise(new PartnerOpeningPatch { Kind = kind });
        }

        private void SetOwn(bool own)
        {
            _own = own;
            RaiseAll();
            Raise(new PartnerOpeningPatch { Own = own });
        }

        private void RaiseAll()
        {
            foreach (string property in new[] { nameof(IsDoor), nameof(IsWindow), nameof(IsSkip), nameof(HasSize), nameof(HasScope), nameof(IsShared), nameof(IsOwn), nameof(Scope), nameof(IsManual), nameof(KindColumns), nameof(HasCode) })
            {
                OnPropertyChanged(property);
            }
        }

        private void Raise(PartnerOpeningPatch patch)
        {
            if (!_loading)
            {
                Changed?.Invoke(this, patch);
            }
        }

        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
