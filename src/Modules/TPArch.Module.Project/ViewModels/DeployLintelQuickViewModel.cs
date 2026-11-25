using System;
using System.Globalization;
using System.Windows.Input;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một thay đổi từ mini panel lanh tô (R5) — áp cho thiết lập lanh tô của bản vẽ bằng <c>TPA_ROOM_DEPLOY_LINTEL</c>.</summary>
    public sealed class DeployLintelPatch
    {
        public bool? Enabled { get; set; }

        public double? Height { get; set; }

        public double? Bearing { get; set; }
    }

    /// <summary>
    /// Mini panel lanh tô (R5, spec room-deploy câu 23 — bấm lanh tô trên mặt cắt triển khai): bật / tắt (nút mắt), cao, gối — thiết lập CHUNG của bản vẽ (mọi lanh tô), sửa
    /// thẳng mô hình (mọi bộ triển khai vẽ lại). Ô số áp khi Enter / rời ô. Không gọi AutoCAD.
    /// </summary>
    public sealed class DeployLintelQuickViewModel : ObservableObject
    {
        private bool _loading;
        private bool _enabled = true;
        private string _height = string.Empty;
        private string _bearing = string.Empty;
        private string _goodHeight = string.Empty;
        private string _goodBearing = string.Empty;

        public DeployLintelQuickViewModel()
        {
            ToggleCommand = new RelayCommand(() =>
            {
                _enabled = !_enabled; // đổi ngay (bấm liên tiếp trước khi lệnh chạy vẫn đúng)
                OnPropertyChanged(nameof(Enabled));
                OnPropertyChanged(nameof(EnabledTip));
                OnPropertyChanged(nameof(State));
                Raise(new DeployLintelPatch { Enabled = _enabled });
            });
        }

        public event EventHandler<DeployLintelPatch>? Changed;

        public ICommand ToggleCommand { get; }

        public bool Enabled => _enabled;

        public string EnabledTip => _enabled ? "Không vẽ lanh tô" : "Vẽ lanh tô";

        /// <summary>Chữ mờ cạnh nút mắt.</summary>
        public string State => _enabled ? "Đang vẽ" : "Không vẽ";

        /// <summary>Cao tiết diện (mm).</summary>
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
                    Raise(new DeployLintelPatch { Height = v });
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Cao lanh tô phải lớn hơn 0", "deploy.lintel");
                _height = _goodHeight; // số sai → trả ô về số đang dùng (bản vẽ giữ số cũ)
                OnPropertyChanged(nameof(Height));
            }
        }

        /// <summary>Gối mỗi bên (mm).</summary>
        public string Bearing
        {
            get => _bearing;
            set
            {
                if (!SetProperty(ref _bearing, value ?? string.Empty) || _loading)
                {
                    return;
                }

                if (TryParse(_bearing, out double v) && v >= 0)
                {
                    _goodBearing = _bearing;
                    Raise(new DeployLintelPatch { Bearing = v });
                    return;
                }

                TPArch.UI.Feedback.Toasts.Warning("Gối lanh tô không được âm", "deploy.lintel");
                _bearing = _goodBearing;
                OnPropertyChanged(nameof(Bearing));
            }
        }

        internal void Load(bool enabled, double height, double bearing)
        {
            _loading = true;
            try
            {
                _enabled = enabled;
                Height = height.ToString("0.#", CultureInfo.InvariantCulture);
                Bearing = bearing.ToString("0.#", CultureInfo.InvariantCulture);
                _goodHeight = _height;
                _goodBearing = _bearing;
                foreach (string property in new[] { nameof(Enabled), nameof(EnabledTip), nameof(State) })
                {
                    OnPropertyChanged(property);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private void Raise(DeployLintelPatch patch)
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
