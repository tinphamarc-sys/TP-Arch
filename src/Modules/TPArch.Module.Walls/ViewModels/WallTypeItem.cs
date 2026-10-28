using System.Globalization;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu tường trên danh sách của tab Tường / mini panel (chỉ đọc): mã + hình cấu tạo thu nhỏ (WallTypeSwatch) + bề dày.</summary>
    public sealed class WallTypeItem
    {
        internal WallTypeItem(WallType type)
        {
            Id = type.Id;
            Code = type.Code;
            Description = type.Description;
            CoreThickness = type.Thickness;
            LeftCoat = Coat(type.Finishes?.Left);
            RightCoat = Coat(type.Finishes?.Right);
            Hatch = type.Hatch;
            ThicknessText = (CoreThickness + LeftCoat + RightCoat).ToString("0.#", CultureInfo.InvariantCulture);
            Detail = string.Format(CultureInfo.InvariantCulture, "dày {0:0.#}", type.Thickness)
                + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
        }

        public string Id { get; }

        public string Code { get; }

        public string Description { get; }

        /// <summary>"dày 110 · Tường gạch 110 trát 2 mặt" — chú thích khi rê chuột.</summary>
        public string Detail { get; }

        /// <summary>Bề dày tổng (lõi + trát), chữ ngắn cạnh hình: "140".</summary>
        public string ThicknessText { get; }

        public double CoreThickness { get; }

        public double LeftCoat { get; }

        public double RightCoat { get; }

        public bool Hatch { get; }

        private static double Coat(WallFinish? finish) => finish is null || !finish.IsApplied || finish.Thickness < 0 ? 0 : finish.Thickness;
    }
}
