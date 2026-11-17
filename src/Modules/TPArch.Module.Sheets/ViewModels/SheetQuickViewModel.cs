using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Sheets.ViewModels
{
    /// <summary>Một lựa chọn trong ô của mini panel khung tên.</summary>
    public sealed class SheetChoice
    {
        public SheetChoice(string id, string label)
        {
            Id = id;
            Label = label;
        }

        public string Id { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }

    /// <summary>
    /// Mini panel khung bản vẽ (B6b, người dùng chốt 16/11): Khổ / Hướng / Tỷ lệ riêng bản vẽ đó + "Tự" (hình có cách tự chọn — bộ triển khai). Đổi ô = áp ngay
    /// (<see cref="Changed"/> → lệnh <c>TPA_SHEET_SETUP</c>). Không gọi AutoCAD.
    /// </summary>
    public sealed class SheetQuickViewModel : ObservableObject
    {
        /// <summary>Tỷ lệ chọn được (dãy chuẩn triển khai + 1:150, 1:200 cho mặt bằng tầng).</summary>
        public static readonly IReadOnlyList<double> ScaleValues = LevelScales.SheetScales;

        private SheetChoice _paper;
        private bool _landscape = true;
        private SheetChoice _scale;
        private bool _auto;
        private bool _canAuto;
        private string _hint = string.Empty;
        private bool _loading;

        public SheetQuickViewModel()
        {
            Papers = new ObservableCollection<SheetChoice>(SheetPapers.All.Select(p => new SheetChoice(p, p)));
            Scales = new ObservableCollection<SheetChoice>(ScaleValues.Select(ScaleChoice));
            _paper = Papers[1];
            _scale = Scales[3];
        }

        /// <summary>Người dùng đổi một ô (không phát khi đang nạp).</summary>
        public event EventHandler? Changed;

        public ObservableCollection<SheetChoice> Papers { get; }

        public ObservableCollection<SheetChoice> Scales { get; }

        public SheetChoice SelectedPaper
        {
            get => _paper;
            set
            {
                if (value != null && SetProperty(ref _paper, value))
                {
                    Raise();
                }
            }
        }

        public bool IsLandscape
        {
            get => _landscape;
            set
            {
                if (SetProperty(ref _landscape, value))
                {
                    OnPropertyChanged(nameof(IsPortrait));
                    Raise();
                }
            }
        }

        public bool IsPortrait
        {
            get => !_landscape;
            set => IsLandscape = !value;
        }

        public SheetChoice SelectedScale
        {
            get => _scale;
            set
            {
                if (value != null && SetProperty(ref _scale, value))
                {
                    Raise();
                }
            }
        }

        /// <summary>Hình tự chọn khổ / tỷ lệ (ô khổ, hướng, tỷ lệ mờ).</summary>
        public bool Auto
        {
            get => _auto;
            set
            {
                if (SetProperty(ref _auto, value))
                {
                    OnPropertyChanged(nameof(Manual));
                    Raise();
                }
            }
        }

        public bool Manual => !_auto;

        public bool CanAuto
        {
            get => _canAuto;
            private set => SetProperty(ref _canAuto, value);
        }

        /// <summary>Dòng nhắc vàng (hình không vừa khổ…); rỗng = ẩn.</summary>
        public string Hint
        {
            get => _hint;
            private set
            {
                if (SetProperty(ref _hint, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasHint));
                }
            }
        }

        public bool HasHint => _hint.Length > 0;

        public string Paper => _paper.Id;

        public double Scale => double.Parse(_scale.Id, CultureInfo.InvariantCulture);

        /// <summary>Nạp giá trị khung đang chọn (không phát <see cref="Changed"/>).</summary>
        public void Load(string paper, bool landscape, double scale, bool auto, bool canAuto, string hint = "")
        {
            _loading = true;
            try
            {
                Hint = hint;
                SelectedPaper = PaperChoice(paper);
                IsLandscape = landscape;
                SelectedScale = ScaleOf(scale);
                CanAuto = canAuto;
                Auto = canAuto && auto;
            }
            finally
            {
                _loading = false;
            }
        }

        private static SheetChoice ScaleChoice(double s) =>
            new SheetChoice(s.ToString(CultureInfo.InvariantCulture), "1:" + s.ToString("0.##", CultureInfo.InvariantCulture));

        /// <summary>Tỷ lệ của khung; ngoài dãy (khung đặt tay 1:10, 1:500…) → thêm đúng giá trị đó, KHÔNG làm tròn (đổi hướng không lặng lẽ đổi tỷ lệ).</summary>
        private SheetChoice ScaleOf(double scale)
        {
            if (!(scale > 0))
            {
                return Scales[3];
            }

            SheetChoice? same = Scales.FirstOrDefault(s => Math.Abs(double.Parse(s.Id, CultureInfo.InvariantCulture) - scale) < 1e-6);
            if (same != null)
            {
                return same;
            }

            SheetChoice added = ScaleChoice(scale);
            int at = Scales.TakeWhile(s => double.Parse(s.Id, CultureInfo.InvariantCulture) < scale).Count();
            Scales.Insert(at, added);
            return added;
        }

        /// <summary>Khổ của khung; khổ lạ → thêm đúng khổ đó (không về A3).</summary>
        private SheetChoice PaperChoice(string paper)
        {
            SheetChoice? same = Papers.FirstOrDefault(p => string.Equals(p.Id, paper, StringComparison.OrdinalIgnoreCase));
            if (same != null || string.IsNullOrWhiteSpace(paper))
            {
                return same ?? Papers[1];
            }

            var added = new SheetChoice(paper, paper);
            Papers.Add(added);
            return added;
        }

        private void Raise()
        {
            if (!_loading)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
