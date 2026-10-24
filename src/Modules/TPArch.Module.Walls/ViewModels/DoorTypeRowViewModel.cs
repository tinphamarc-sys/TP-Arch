using System.Globalization;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu cửa đang sửa trong bảng kiểu cửa. Thông số cửa (loại, ký hiệu, B × H, đáy, model) sửa bằng bảng "Thông tin cửa".</summary>
    public sealed class DoorTypeRowViewModel : ObservableObject
    {
        private readonly ProjectSettings _settings;
        private readonly DoorType _type;
        private string _code;
        private string _description;

        internal DoorTypeRowViewModel(DoorType type, int usage, ProjectSettings settings)
        {
            _type = type.Clone();
            _settings = settings;
            Usage = usage;
            _code = type.Code;
            _description = type.Description;
        }

        public string Id => _type.Id;

        public int Usage { get; }

        public string UsageText => Usage == 0 ? "chưa dùng" : Usage.ToString(CultureInfo.InvariantCulture) + " cửa";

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

        /// <summary>Thông số hiện tại để mở bảng "Thông tin cửa".</summary>
        public OpeningTemplate Template => DoorTypeRules.ToTemplate(ToType());

        /// <summary>Nhận thông số từ bảng "Thông tin cửa" (giữ mã, mô tả).</summary>
        public void SetTemplate(OpeningTemplate template)
        {
            DoorTypeRules.FromTemplate(_type, template);
            OnPropertyChanged(nameof(Summary));
            OnPropertyChanged(nameof(SizeText));
        }

        public DoorType ToType()
        {
            DoorType type = _type.Clone();
            type.Code = Code;
            type.Description = Description.Trim();
            return type;
        }
    }
}
