using System.Globalization;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>
    /// Một mã cửa trong bảng Mã cửa (spec docs/specs/walls/door-codes.md): kiểu của bản vẽ (sửa được) hoặc mã chỉ có trong xref (chỉ xem). Số cửa chia nguồn File / Block / Xref
    /// (+ cửa chuyển sang từ mã vừa xóa). Thông số lẻ (loại, ký hiệu, model) sửa bằng bảng "Thông tin cửa".
    /// </summary>
    public sealed class DoorTypeRowViewModel : ObservableObject
    {
        private readonly ProjectSettings _settings;
        private readonly DoorType _type;
        private readonly DoorCodeUsage _usage;
        private string _code;
        private string _description;
        private int _incoming;
        private string _codeError = string.Empty;
        private string _sizeError = string.Empty;
        private string _widthText;
        private string _heightText;
        private string _sillText;

        internal DoorTypeRowViewModel(DoorType type, DoorCodeUsage usage, ProjectSettings settings)
        {
            _type = type.Clone();
            _settings = settings;
            _usage = usage ?? new DoorCodeUsage();
            _code = type.Code;
            _description = type.Description;
            _widthText = Format(type.Width);
            _heightText = Format(type.Height);
            _sillText = Format(type.SillHeight);
        }

        /// <summary>Mã chỉ có trong xref (file tổng chưa có kiểu) — chỉ xem.</summary>
        internal DoorTypeRowViewModel(XrefOnlyCode code, ProjectSettings settings)
            : this(FromXref(code), code.Usage, settings)
        {
            IsXrefOnly = true;
        }

        public string Id => _type.Id;

        public bool IsXrefOnly { get; }

        public bool IsEditable => !IsXrefOnly;

        public int FileCount => _usage.File;

        public int BlockCount => _usage.Block;

        public int XrefCount => _usage.Xref;

        /// <summary>Cửa của mã vừa xóa chuyển sang mã này (chưa Lưu).</summary>
        public int Incoming
        {
            get => _incoming;
            set
            {
                if (SetProperty(ref _incoming, value))
                {
                    OnPropertyChanged(nameof(Total));
                    OnPropertyChanged(nameof(Own));
                    OnPropertyChanged(nameof(IsUnused));
                    OnPropertyChanged(nameof(UsageText));
                    OnPropertyChanged(nameof(UsageDetail));
                }
            }
        }

        public int Total => _usage.Total + _incoming;

        /// <summary>Cửa trong file + block (+ chuyển sang) — xóa mã thì phải chuyển / xóa các cửa này.</summary>
        public int Own => _usage.Own + _incoming;

        public bool IsUnused => !_usage.InUse && _incoming == 0;

        /// <summary>Số lượng như bảng Dọn thấy (gồm cửa chuyển sang).</summary>
        internal DoorCodeUsage UsageNow => new DoorCodeUsage
        {
            File = _usage.File + _incoming,
            Block = _usage.Block,
            Xref = _usage.Xref,
            Defined = _usage.Defined || _incoming > 0,
        };

        public string UsageText => Total.ToString(CultureInfo.InvariantCulture);

        /// <summary>"File 8 · Block 2 · Xref 2 · Tổng 12".</summary>
        public string UsageDetail
        {
            get
            {
                string text = $"File {_usage.File + _incoming} · Block {_usage.Block} · Xref {_usage.Xref} · Tổng {Total}";
                if (_incoming > 0)
                {
                    text += $" (gồm {_incoming} cửa chuyển sang)";
                }

                return _usage.Defined && _usage.Total == 0 && _incoming == 0 ? text + " — có trong block chưa chèn" : text;
            }
        }

        public string Code
        {
            get => _code;
            set => SetProperty(ref _code, (value ?? string.Empty).Trim());
        }

        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value ?? string.Empty);
        }

        /// <summary>Lỗi ô Mã (trống / trùng) — bảng tính khi mã đổi.</summary>
        public string CodeError
        {
            get => _codeError;
            internal set
            {
                if (SetProperty(ref _codeError, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(HasFieldError));
                }
            }
        }

        /// <summary>Ô rộng (mm) — chữ sai / ≤ 0 → <see cref="SizeError"/>, giữ số cũ.</summary>
        public string WidthText
        {
            get => _widthText;
            set => SetSize(ref _widthText, value, positive: true, v => _type.Width = v);
        }

        public string HeightText
        {
            get => _heightText;
            set => SetSize(ref _heightText, value, positive: true, v => _type.Height = v);
        }

        public string SillText
        {
            get => _sillText;
            set => SetSize(ref _sillText, value, positive: false, v => _type.SillHeight = v);
        }

        /// <summary>Lỗi ô kích thước / bậu (FieldError).</summary>
        public string SizeError
        {
            get => _sizeError;
            private set => SetProperty(ref _sizeError, value);
        }

        public bool HasFieldError => _codeError.Length > 0 || _sizeError.Length > 0;

        /// <summary>"Cửa đi · Cửa 1 cánh · 900×2200 · đáy 0 · model …".</summary>
        public string Summary
        {
            get
            {
                string category = _settings.FindDoorType(_type.DoorTypeId)?.Name ?? "(không rõ loại)";
                string symbol = DoorSymbol.Label(DoorSymbol.IsValid(_type.Symbol) ? _type.Symbol : DoorSymbol.Guess(_type.DoorTypeId));
                string text = $"{category} · {symbol} · {_type.SizeText} · đáy {_type.SillHeight.ToString("0.#", CultureInfo.InvariantCulture)}";
                return _type.Style.HasModel ? text + " · model " + _type.Style.ModelName : text;
            }
        }

        public string SizeText => _type.SizeText;

        public DoorSample? PlanSample => _type.Style.Sample(DoorViewKind.Plan);

        public DoorSample? ElevationSample => _type.Style.Sample(DoorViewKind.Elevation);

        public DoorSample? SectionSample => _type.Style.Sample(DoorViewKind.Section);

        public bool HasPlanSample => PlanSample != null;

        public bool NoPlanSample => PlanSample is null;

        public bool NoElevationSample => ElevationSample is null;

        public bool NoSectionSample => SectionSample is null;

        /// <summary>Thông số hiện tại để mở bảng "Thông tin cửa".</summary>
        public OpeningTemplate Template => DoorTypeRules.ToTemplate(ToType());

        /// <summary>Nhận thông số từ bảng "Thông tin cửa" (giữ mã, mô tả).</summary>
        public void SetTemplate(OpeningTemplate template)
        {
            DoorTypeRules.FromTemplate(_type, template);
            RaiseShape();
            OnPropertyChanged(nameof(PlanSample));
            OnPropertyChanged(nameof(ElevationSample));
            OnPropertyChanged(nameof(SectionSample));
        }

        /// <summary>Ô mẫu bấm chọn trong thư viện (spec walls/door-folder-library.md câu 4): thay một mặt (chép, không liên kết — câu 7).</summary>
        public void SetSample(string view, DoorSample sample)
        {
            DoorSample copy = TPArch.Core.Persistence.JsonCodec.Deserialize<DoorSample>(TPArch.Core.Persistence.JsonCodec.Serialize(sample));
            copy.ForWidth = _type.Width; // cỡ của mã: block gốc <Mã>_CUA_<mã>_<mặt> (như quét trên panel)
            copy.ForHeight = _type.Height;
            _type.Style.SetSample(view, copy);
            _type.Style.Normalize();
            RaiseSamples();
        }

        /// <summary>Bộ cửa (câu 6 "Chỉ áp 3 mặt"): thay 3 mặt + vị trí trong tường; R × C, bậu, loại giữ nguyên.</summary>
        public void ApplySet(OpeningStyle library)
        {
            _type.Style.Samples = library.Clone().Samples;
            foreach (DoorSample sample in _type.Style.Samples)
            {
                sample.ForWidth = _type.Width;
                sample.ForHeight = _type.Height;
            }

            _type.Style.DepthPlacement = library.DepthPlacement;
            _type.Style.Normalize();
            RaiseSamples();
        }

        private void RaiseSamples()
        {
            OnPropertyChanged(nameof(PlanSample));
            OnPropertyChanged(nameof(ElevationSample));
            OnPropertyChanged(nameof(SectionSample));
            OnPropertyChanged(nameof(HasPlanSample));
            OnPropertyChanged(nameof(NoPlanSample));
            OnPropertyChanged(nameof(NoElevationSample));
            OnPropertyChanged(nameof(NoSectionSample));
            OnPropertyChanged(nameof(Summary));
        }

        public DoorType ToType()
        {
            DoorType type = _type.Clone();
            type.Code = Code;
            type.Description = Description.Trim();
            return type;
        }

        /// <summary>Bảng "Thông tin cửa" đổi số → ô chữ theo số mới, bỏ lỗi.</summary>
        private void RaiseShape()
        {
            _widthText = Format(_type.Width);
            _heightText = Format(_type.Height);
            _sillText = Format(_type.SillHeight);
            SizeError = string.Empty;
            OnPropertyChanged(nameof(WidthText));
            OnPropertyChanged(nameof(HeightText));
            OnPropertyChanged(nameof(SillText));
            OnPropertyChanged(nameof(HasFieldError));
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(SizeText));
        }

        private void SetSize(ref string field, string value, bool positive, System.Action<double> apply)
        {
            if (!SetProperty(ref field, value ?? string.Empty))
            {
                return;
            }

            if (Parse(field, positive) is double number)
            {
                apply(number);
            }

            // Lỗi theo cả ba ô (sửa đúng một ô không xóa lỗi ô khác).
            SizeError = Parse(_widthText, true) is null || Parse(_heightText, true) is null ? "Nhập số lớn hơn 0"
                : Parse(_sillText, false) is null ? "Nhập số từ 0 trở lên" : string.Empty;
            OnPropertyChanged(nameof(HasFieldError));
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(SizeText));
        }

        private static double? Parse(string text, bool positive) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            && (positive ? number > 0 : number >= 0) ? number : (double?)null;

        private static string Format(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static DoorType FromXref(XrefOnlyCode code)
        {
            WallOpening opening = code.Sample;
            return new DoorType
            {
                Id = "xref:" + code.Code,
                Code = code.Code,
                Description = "Chỉ có trong xref — sửa ở mini panel cửa xref",
                DoorTypeId = opening.DoorTypeId ?? string.Empty,
                Symbol = opening.Symbol ?? string.Empty,
                Width = opening.Width,
                Height = opening.Height,
                SillHeight = opening.SillHeight,
                Style = (opening.Style ?? new OpeningStyle()).Clone(),
            };
        }
    }
}
