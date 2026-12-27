using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một tỷ lệ bấm sẵn trên bảng nhỏ (1/10 … 1/200, người dùng 09/12); sáng khi đúng tỷ lệ đang dùng.</summary>
    public sealed class ScaleItem : ObservableObject
    {
        private readonly Action<double> _pick;
        private bool _isChecked;

        public ScaleItem(double value, Action<double> pick)
        {
            Value = value;
            _pick = pick;
        }

        public double Value { get; }

        /// <summary>Chữ trên nút: mẫu số (10, 20 … 200), đủ hẹp cho một hàng.</summary>
        public string Text => Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        public string Tip => DoorTagRules.ScaleText(Value);

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (SetProperty(ref _isChecked, value) && value)
                {
                    _pick(Value);
                }
            }
        }

        public static IReadOnlyList<ScaleItem> List(IEnumerable<double> values, Action<double> pick) => values.Select(v => new ScaleItem(v, pick)).ToList();

        /// <summary>Sáng đúng ô tỷ lệ đang dùng (không gửi lệnh); null = các hình đang chọn khác nhau, không ô nào sáng.</summary>
        internal static void Sync(IEnumerable<ScaleItem> items, double? scale)
        {
            foreach (ScaleItem item in items)
            {
                bool on = scale is double s && Math.Abs(item.Value - s) < 1e-6;
                if (item._isChecked != on)
                {
                    item._isChecked = on;
                    item.OnPropertyChanged(nameof(IsChecked));
                }
            }
        }
    }
}
