using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.UI.QuickPanel
{
    /// <summary>Một kiểu cửa trên ô Kiểu của mini panel cửa (<see cref="DoorPanel"/>): mã → ký hiệu thu nhỏ (<c>DoorTypeSwatch</c>) → kích thước; mô tả ở chú thích rê chuột.</summary>
    public sealed class DoorTypeItem
    {
        /// <param name="settings">Cài đặt để biết ký hiệu của loại cửa (kiểu chưa chọn ký hiệu riêng); null = đoán theo mã loại.</param>
        public DoorTypeItem(DoorType type, ProjectSettings? settings = null)
        {
            Id = type.Id;
            Code = type.Code;
            Size = type.SizeText;
            Detail = type.SizeText + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Template = DoorTypeRules.ToTemplate(type);
            Symbol = DoorSymbol.IsValid(type.Symbol) ? type.Symbol
                : settings?.FindDoorType(type.DoorTypeId)?.Symbol ?? DoorSymbol.Guess(type.DoorTypeId);
        }

        public string Id { get; }

        public string Code { get; }

        /// <summary>"900×2200" — chữ ngắn cạnh hình.</summary>
        public string Size { get; }

        /// <summary>"900×2200 · Cửa đi 1 cánh 900" — chú thích khi rê chuột.</summary>
        public string Detail { get; }

        /// <summary>Thông số để vẽ ký hiệu thu nhỏ.</summary>
        public OpeningTemplate Template { get; }

        public string Symbol { get; }
    }
}
