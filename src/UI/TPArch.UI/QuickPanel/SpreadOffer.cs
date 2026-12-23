using System;
using System.Windows.Input;
using TPArch.UI.Mvvm;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Lời mời "Áp cho N … khác" của mini panel (người dùng chốt 23/12: bỏ nút gạt Đồng bộ | Riêng — sửa chỉ đổi món đang chọn, muốn lan thì bấm nút). ViewModel của panel giữ một
    /// bản; host đặt chữ sau khi lệnh sửa xong, nghe bấm / rê chuột. Hiện bằng <see cref="SpreadButton"/>.
    /// </summary>
    public sealed class SpreadOffer : ObservableObject
    {
        private string _label = string.Empty;
        private string _tip = string.Empty;

        public SpreadOffer()
        {
            Command = new RelayCommand(() =>
            {
                if (HasOffer)
                {
                    Requested?.Invoke(this, EventArgs.Empty);
                }
            });
        }

        /// <summary>Người dùng bấm nút.</summary>
        public event EventHandler? Requested;

        /// <summary>Rê chuột vào (true) / ra (false) — host tô nhẹ các món sắp đổi.</summary>
        public event EventHandler<bool>? Hover;

        public ICommand Command { get; }

        public string Label
        {
            get => _label;
            private set
            {
                if (SetProperty(ref _label, value))
                {
                    OnPropertyChanged(nameof(HasOffer));
                }
            }
        }

        public string Tip
        {
            get => _tip;
            private set => SetProperty(ref _tip, value);
        }

        public bool HasOffer => _label.Length > 0;

        /// <summary>Chữ rỗng = ẩn nút.</summary>
        public void Show(string? label, string? tip = null)
        {
            Tip = string.IsNullOrEmpty(tip) ? "Áp thông số vừa đổi" : tip!;
            Label = label ?? string.Empty;
        }

        public void Clear() => Show(null);

        internal void RaiseHover(bool over) => Hover?.Invoke(this, over);
    }
}
