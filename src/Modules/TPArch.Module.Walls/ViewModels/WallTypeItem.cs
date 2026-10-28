using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một kiểu tường trên danh sách của tab Tường / mini panel (chỉ đọc): mã + hình cấu tạo thu nhỏ (WallTypeSwatch) + bề dày.</summary>
    public sealed class WallTypeItem
    {
        internal WallTypeItem(WallType type, IEnumerable<MaterialDefinition>? materials)
        {
            MaterialDefinition? material = materials?.FirstOrDefault(m => string.Equals(m.Id, type.MaterialId, StringComparison.Ordinal));
            Id = type.Id;
            Code = type.Code;
            Description = type.Description;
            CoreThickness = type.Thickness;
            LeftCoat = Coat(type.Finishes?.Left);
            RightCoat = Coat(type.Finishes?.Right);
            LeftOuter = type.Finishes?.Left?.Type == FinishType.Outer;
            RightOuter = type.Finishes?.Right?.Type == FinishType.Outer;
            Hatch = type.Hatch;
            Pattern = type.Hatch && material != null && material.HasHatch ? material.Hatch.Trim() : string.Empty;
            ThicknessText = (CoreThickness + LeftCoat + RightCoat).ToString("0.#", CultureInfo.InvariantCulture);
            Detail = string.Format(CultureInfo.InvariantCulture, "Dày {0:0.#}", type.Thickness)
                + (material is null || material.Name.Length == 0 ? string.Empty : " · " + material.Name)
                + (LeftCoat + RightCoat > 0 ? string.Format(CultureInfo.InvariantCulture, " · trát {0:0.#} / {1:0.#}", LeftCoat, RightCoat) : string.Empty)
                + (type.Description.Length > 0 ? " · " + type.Description : string.Empty);
            Signature = string.Join("|", Id, Code, CoreThickness, LeftCoat, RightCoat, LeftOuter, RightOuter, Pattern, Detail);
        }

        public string Id { get; }

        public string Code { get; }

        public string Description { get; }

        /// <summary>"Dày 110 · Gạch đất sét nung · trát 15 / 15 · Tường gạch 110" — chú thích khi rê chuột.</summary>
        public string Detail { get; }

        /// <summary>Bề dày tổng (lõi + trát), chữ ngắn cạnh hình: "140".</summary>
        public string ThicknessText { get; }

        public double CoreThickness { get; }

        public double LeftCoat { get; }

        public double RightCoat { get; }

        public bool Hatch { get; }

        /// <summary>Mặt trái / phải là vữa ngoài nhà.</summary>
        public bool LeftOuter { get; }

        public bool RightOuter { get; }

        /// <summary>Mẫu hatch của vật liệu (rỗng = không hatch) — hình mẫu vẽ đúng hoa văn này.</summary>
        public string Pattern { get; }

        /// <summary>Mọi thứ hình / chữ phụ thuộc — đổi thì danh sách dựng lại.</summary>
        internal string Signature { get; }

        private static double Coat(WallFinish? finish) => finish is null || !finish.IsApplied || finish.Thickness < 0 ? 0 : finish.Thickness;
    }
}
