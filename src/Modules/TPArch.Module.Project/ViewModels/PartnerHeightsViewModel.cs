using System.Globalization;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Kết quả bảng chiều cao nền đối tác (spec partner-base câu 5).</summary>
    public sealed class PartnerHeightsResult
    {
        public double Floor { get; set; }

        public double Storey { get; set; }

        public double Ceiling { get; set; }

        public double FloorFinish { get; set; }
    }

    /// <summary>
    /// Bảng "Chiều cao nền đối tác" hỏi MỘT lần cho cả bản vẽ (người dùng chốt 27/11 câu 5): cos sàn, cao tầng, cao trần, lớp sàn — điền sẵn số. Lỗi theo ô (quy tắc 26).
    /// Không gọi AutoCAD.
    /// </summary>
    public sealed class PartnerHeightsViewModel : ObservableObject
    {
        private string _floor;
        private string _storey;
        private string _ceiling;
        private string _finish;
        private string _floorError = string.Empty;
        private string _storeyError = string.Empty;
        private string _ceilingError = string.Empty;
        private string _finishError = string.Empty;

        public PartnerHeightsViewModel(double floor, double storey, double ceiling, double finish)
        {
            _floor = ProjectRules.FormatCos(floor);
            _storey = Number(storey);
            _ceiling = Number(ceiling);
            _finish = Number(finish);
        }

        public string Floor
        {
            get => _floor;
            set => Edit(ref _floor, value, nameof(FloorError));
        }

        public string Storey
        {
            get => _storey;
            set => Edit(ref _storey, value, nameof(StoreyError));
        }

        public string Ceiling
        {
            get => _ceiling;
            set => Edit(ref _ceiling, value, nameof(CeilingError));
        }

        public string Finish
        {
            get => _finish;
            set => Edit(ref _finish, value, nameof(FinishError));
        }

        public string FloorError => _floorError;

        public string StoreyError => _storeyError;

        public string CeilingError => _ceilingError;

        public string FinishError => _finishError;

        /// <summary>Lỗi đầu tiên (chân bảng) — rỗng khi không lỗi.</summary>
        public string Error => FirstError();

        /// <summary>Dòng nhắc chân bảng — lỗi thay chỗ (quy tắc 26).</summary>
        public string Hint => Error.Length > 0 ? string.Empty : "Áp cho mọi phòng trong bản vẽ";

        /// <summary>Số hợp lệ → kết quả; sai → null + lỗi theo ô.</summary>
        public PartnerHeightsResult? TryBuild()
        {
            _floorError = ProjectRules.TryParseCos(_floor, out double floor) ? string.Empty : "Cos sàn chưa đúng (vd. ±0.000, +0.450).";
            _storeyError = TryMm(_storey, out double storey) ? string.Empty : "Cao tầng phải là số (mm).";
            _ceilingError = TryMm(_ceiling, out double ceiling) ? string.Empty : "Cao trần phải là số (mm).";
            _finishError = TryMm(_finish, out double finish) ? string.Empty : "Lớp sàn phải là số (mm).";
            if (_storeyError.Length == 0 && _ceilingError.Length == 0 && _finishError.Length == 0)
            {
                string error = PartnerHeights.Validate(storey, ceiling, finish);
                if (error.StartsWith("Cao tầng", System.StringComparison.Ordinal))
                {
                    _storeyError = error;
                }
                else if (error.StartsWith("Cao trần", System.StringComparison.Ordinal))
                {
                    _ceilingError = error;
                }
                else
                {
                    _finishError = error;
                }
            }

            RaiseErrors();
            return Error.Length > 0 ? null : new PartnerHeightsResult { Floor = floor, Storey = storey, Ceiling = ceiling, FloorFinish = finish };
        }

        private void Edit(ref string field, string? value, string errorName)
        {
            if (!SetProperty(ref field, value ?? string.Empty))
            {
                return;
            }

            switch (errorName)
            {
                case nameof(FloorError):
                    _floorError = string.Empty;
                    break;
                case nameof(StoreyError):
                    _storeyError = string.Empty;
                    break;
                case nameof(CeilingError):
                    _ceilingError = string.Empty;
                    break;
                default:
                    _finishError = string.Empty;
                    break;
            }

            RaiseErrors();
        }

        private void RaiseErrors()
        {
            OnPropertyChanged(nameof(FloorError));
            OnPropertyChanged(nameof(StoreyError));
            OnPropertyChanged(nameof(CeilingError));
            OnPropertyChanged(nameof(FinishError));
            OnPropertyChanged(nameof(Error));
            OnPropertyChanged(nameof(Hint));
        }

        private string FirstError() =>
            _floorError.Length > 0 ? _floorError : _storeyError.Length > 0 ? _storeyError : _ceilingError.Length > 0 ? _ceilingError : _finishError;

        private static bool TryMm(string text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
