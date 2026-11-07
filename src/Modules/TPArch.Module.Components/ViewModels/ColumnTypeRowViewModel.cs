using System.Globalization;
using TPArch.Core.Components;
using TPArch.Core.Settings;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Một kiểu cột đang sửa trong bảng kiểu cột (giữ Id).</summary>
    public sealed class ColumnTypeRowViewModel : ObservableObject
    {
        private string _code;
        private string _description;
        private string _shape;
        private double _width;
        private double _depth;
        private bool _hatch;
        private string _hatchPattern;
        private string _concrete;
        private string _materialId;

        internal ColumnTypeRowViewModel(ColumnType type, int usage)
        {
            Id = type.Id;
            Usage = usage;
            _code = type.Code;
            _description = type.Description;
            _shape = type.Shape;
            _width = type.Width;
            _depth = type.Depth;
            _hatch = type.Hatch;
            _hatchPattern = type.HatchPattern;
            _concrete = type.Concrete;
            _materialId = type.MaterialId;
        }

        public string Id { get; }

        /// <summary>Số cột đang dùng kiểu này (không xóa được khi &gt; 0).</summary>
        public int Usage { get; }

        public string UsageText => Usage == 0 ? "chưa dùng" : Usage.ToString(CultureInfo.InvariantCulture) + " cột";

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

        public string Shape
        {
            get => _shape;
            set
            {
                if (SetProperty(ref _shape, ColumnShape.Normalize(value)))
                {
                    OnPropertyChanged(nameof(IsRound));
                    OnPropertyChanged(nameof(IsRectangle));
                    OnPropertyChanged(nameof(WidthLabel));
                    OnPropertyChanged(nameof(SizeText));
                }
            }
        }

        public bool IsRound => _shape == ColumnShape.Round;

        public bool IsRectangle => !IsRound;

        /// <summary>"B (mm)" hoặc "D (mm)" cho cột tròn.</summary>
        public string WidthLabel => IsRound ? "D (mm)" : "B (mm)";

        public double Width
        {
            get => _width;
            set
            {
                if (SetProperty(ref _width, value))
                {
                    OnPropertyChanged(nameof(SizeText));
                }
            }
        }

        public double Depth
        {
            get => _depth;
            set
            {
                if (SetProperty(ref _depth, value))
                {
                    OnPropertyChanged(nameof(SizeText));
                }
            }
        }

        public bool Hatch
        {
            get => _hatch;
            set => SetProperty(ref _hatch, value);
        }

        /// <summary>Vật liệu ⚙ Tiêu chuẩn (id) — hatch + mật độ mặt cắt lấy theo vật liệu (người dùng chốt 07/11).</summary>
        public string MaterialId
        {
            get => _materialId;
            set => SetProperty(ref _materialId, (value ?? string.Empty).Trim());
        }

        public string Concrete
        {
            get => _concrete;
            set => SetProperty(ref _concrete, (value ?? string.Empty).Trim());
        }

        public string SizeText => ColumnRules.SizeText(_shape, _width, _depth);

        public ColumnType ToType() => new ColumnType
        {
            Id = Id,
            Code = Code,
            Description = Description,
            Shape = _shape,
            Width = _width,
            Depth = _shape == ColumnShape.Round ? _width : _depth,
            Hatch = _hatch,
            HatchPattern = _hatchPattern.Length == 0 ? "SOLID" : _hatchPattern,
            Concrete = _concrete,
            MaterialId = _materialId.Length == 0 ? ConstructionMaterials.Concrete : _materialId,
        };
    }
}
