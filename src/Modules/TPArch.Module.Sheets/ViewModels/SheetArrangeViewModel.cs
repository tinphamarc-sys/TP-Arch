using System;
using System.Globalization;
using System.Windows.Input;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Sheets.ViewModels
{
    /// <summary>
    /// Mini panel Sắp xếp khung (người dùng chốt 27/11): ô "Khoảng cách khung" (mm thật, nhớ trên máy) + nút Sắp xếp. Không gọi AutoCAD — host gửi lệnh
    /// <c>TPA_SHEET_ARRANGE</c>.
    /// </summary>
    public sealed class SheetArrangeViewModel : ObservableObject
    {
        private string _gap = string.Empty;
        private double _committed;
        private double _fallback;

        public SheetArrangeViewModel()
        {
            ArrangeCommand = new RelayCommand(() =>
            {
                CommitGap();
                ArrangeRequested?.Invoke(this, EventArgs.Empty);
            });
            CommitGapCommand = new RelayCommand(CommitGap);
        }

        /// <summary>Bấm Sắp xếp.</summary>
        public event EventHandler? ArrangeRequested;

        /// <summary>Ô khoảng cách đổi (số mới, mm; 0 = mặc định).</summary>
        public event EventHandler<double>? GapChanged;

        /// <summary>Khoảng cách khung (mm thật) đang gõ.</summary>
        public string Gap
        {
            get => _gap;
            set => SetProperty(ref _gap, value ?? string.Empty);
        }

        public string GapTip => $"Khe giữa hai khung. Để trống: {_fallback.ToString("0", CultureInfo.InvariantCulture)} mm (20 mm giấy × tỷ lệ)";

        public ICommand ArrangeCommand { get; }

        public ICommand CommitGapCommand { get; }

        /// <param name="gap">Khoảng đã nhớ (≤ 0 = mặc định <paramref name="fallback"/>).</param>
        public void Load(double gap, double fallback)
        {
            _committed = gap > 0 ? gap : 0;
            _fallback = fallback;
            Gap = (gap > 0 ? gap : fallback).ToString("0.##", CultureInfo.InvariantCulture);
            OnPropertyChanged(nameof(GapTip));
        }

        private void CommitGap()
        {
            string text = (Gap ?? string.Empty).Trim().Replace(',', '.');
            double value = text.Length == 0 ? 0 : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && parsed >= 0 ? parsed : _committed;
            if (_committed <= 0 && Math.Abs(value - _fallback) < 0.5)
            {
                value = 0; // ô đang hiện số mặc định, người dùng không gõ số khác → vẫn "theo tỷ lệ", không ghi cứng
            }

            if (Math.Abs(value - _committed) < 1e-9)
            {
                Gap = (_committed > 0 ? _committed : _fallback).ToString("0.##", CultureInfo.InvariantCulture);
                return;
            }

            _committed = value;
            Gap = (value > 0 ? value : _fallback).ToString("0.##", CultureInfo.InvariantCulture);
            GapChanged?.Invoke(this, value);
        }
    }
}
