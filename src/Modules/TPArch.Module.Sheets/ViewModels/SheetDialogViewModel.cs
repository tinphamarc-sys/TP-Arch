using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Sheets;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Sheets.ViewModels
{
    /// <summary>Bảng "Khung bản vẽ" (tạo / sửa): tên, nhóm, khổ giấy, hướng, tỷ lệ, ngày. Số hiệu do bộ tự đánh.</summary>
    public sealed class SheetDialogViewModel : ObservableObject
    {
        private readonly SheetFrame _frame;
        private string _name;
        private string _group;
        private string _paper;
        private bool _landscape;
        private string _scale;
        private string _date;
        private string _error = string.Empty;

        public SheetDialogViewModel(SheetFrame frame, bool isNew)
        {
            _frame = frame ?? new SheetFrame();
            IsNew = isNew;
            _name = _frame.Name;
            _group = Groups.Contains(_frame.Group) ? _frame.Group : Groups[0];
            _paper = Papers.Contains(_frame.Paper) ? _frame.Paper : "A1";
            _landscape = _frame.Landscape;
            _scale = _frame.Scale.ToString("0.##", CultureInfo.InvariantCulture);
            _date = _frame.Date;
        }

        public bool IsNew { get; }

        public string Title => IsNew ? "Khung bản vẽ mới" : "Sửa khung bản vẽ " + _frame.Number;

        public string OkText => IsNew ? "Đặt khung trên Model" : "Lưu";

        public IReadOnlyList<string> Groups { get; } = SheetRules.Groups.Select(g => g.Name).ToList();

        public IReadOnlyList<string> Papers { get; } = SheetRules.Papers.Select(p => p.Name).ToList();

        public IReadOnlyList<string> Orientations { get; } = new[] { "Ngang", "Dọc" };

        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value ?? string.Empty);
        }

        public string Group
        {
            get => _group;
            set
            {
                if (SetProperty(ref _group, value))
                {
                    OnPropertyChanged(nameof(NumberHint));
                }
            }
        }

        public string Paper
        {
            get => _paper;
            set
            {
                if (SetProperty(ref _paper, value))
                {
                    OnPropertyChanged(nameof(SizeHint));
                }
            }
        }

        public string Orientation
        {
            get => _landscape ? Orientations[0] : Orientations[1];
            set
            {
                bool landscape = value != Orientations[1];
                if (landscape != _landscape)
                {
                    _landscape = landscape;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(SizeHint));
                }
            }
        }

        public string Scale
        {
            get => _scale;
            set
            {
                if (SetProperty(ref _scale, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(SizeHint));
                }
            }
        }

        public string Date
        {
            get => _date;
            set => SetProperty(ref _date, value ?? string.Empty);
        }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        /// <summary>"Số hiệu: KT-.. (tự đánh theo thứ tự trong nhóm)".</summary>
        public string NumberHint => IsNew || _frame.Group != _group
            ? $"Số hiệu: {SheetRules.Prefix(_group)}-.. — tự đánh theo thứ tự trong nhóm"
            : $"Số hiệu: {_frame.Number} — đổi thứ tự bằng ↑ ↓ trên tab";

        /// <summary>Cỡ tờ giấy trên Model với tỷ lệ đang gõ.</summary>
        public string SizeHint
        {
            get
            {
                if (!TryScale(out double scale))
                {
                    return "Tỷ lệ phải là số > 0 (vd. 100 = 1:100).";
                }

                var probe = new SheetFrame { Paper = _paper, Landscape = _landscape, Scale = scale };
                (double w, double h) = SheetRules.Size(probe);
                return string.Format(CultureInfo.InvariantCulture, "Khung trên Model: {0:0} × {1:0}", w, h);
            }
        }

        /// <summary>Kiểm tra rồi trả về khung (bản sao, giữ Id / số hiệu / thứ tự); null nếu sai (xem <see cref="Error"/>).</summary>
        public SheetFrame? TryBuild()
        {
            if (string.IsNullOrWhiteSpace(_name))
            {
                Error = "Nhập tên bản vẽ (vd. MẶT BẰNG TẦNG 1).";
                return null;
            }

            if (!TryScale(out double scale))
            {
                Error = "Tỷ lệ phải là số > 0 (vd. 100 = 1:100).";
                return null;
            }

            Error = string.Empty;
            SheetFrame result = _frame.Clone();
            result.Name = _name.Trim();
            result.Group = _group;
            result.Paper = _paper;
            result.Landscape = _landscape;
            result.Scale = scale;
            result.Date = _date.Trim();
            return result;
        }

        private bool TryScale(out double scale)
        {
            string text = (_scale ?? string.Empty).Trim().Replace(',', '.');
            if (text.StartsWith("1:", System.StringComparison.Ordinal))
            {
                text = text.Substring(2);
            }

            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out scale) && scale > 0;
        }
    }
}
