using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Sections
{
    /// <summary>Kiểu của bản vẽ (dầm, cột, sàn, tường — CÙNG kiểu với mặt bằng) quy về thứ mặt cắt cần: mã, cỡ, vật liệu, lớp trát.</summary>
    public sealed class SectionType
    {
        public SectionType(string id, string code, double width, double height = 0, double other = 0, string materialId = "", double leftCoat = 0, double rightCoat = 0)
        {
            Id = id ?? string.Empty;
            Code = code ?? string.Empty;
            Width = width;
            Height = height;
            Other = other;
            MaterialId = materialId ?? string.Empty;
            LeftCoat = leftCoat;
            RightCoat = rightCoat;
        }

        public string Id { get; }

        public string Code { get; }

        /// <summary>Rộng dầm / cột, dày sàn / lõi tường.</summary>
        public double Width { get; }

        /// <summary>Cao dầm; loại khác = 0.</summary>
        public double Height { get; }

        /// <summary>Cạnh kia của cột (nhìn từ phía vuông góc); loại khác = 0.</summary>
        public double Other { get; }

        /// <summary>Vật liệu hatch; rỗng = kiểu tắt hatch.</summary>
        public string MaterialId { get; }

        public double LeftCoat { get; }

        public double RightCoat { get; }

        public static SectionType Of(BeamType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return new SectionType(type.Id, type.Code, type.Width, type.Depth, materialId: ConstructionMaterials.Concrete);
        }

        public static SectionType Of(SlabType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return new SectionType(type.Id, type.Code, type.Thickness, materialId: ConstructionMaterials.Concrete);
        }

        public static SectionType Of(ColumnType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return new SectionType(type.Id, type.Code, type.Width, other: type.Shape == ColumnShape.Round ? type.Width : type.Depth, materialId: type.Hatch ? type.MaterialId : string.Empty);
        }

        public static SectionType Of(WallType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            double Coat(WallFinish? finish) => finish is null || !finish.IsApplied || finish.Thickness < 0 ? 0 : finish.Thickness;
            return new SectionType(type.Id, type.Code, type.Thickness, materialId: type.Hatch ? type.MaterialId : string.Empty,
                leftCoat: Coat(type.Finishes?.Left), rightCoat: Coat(type.Finishes?.Right));
        }

        public static SectionType? Find(IEnumerable<SectionType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        /// <summary>
        /// Kiểu khớp cỡ của cấu kiện: kiểu đang gắn được ưu tiên, rồi tới kiểu đầu tiên trong bảng; cột khớp cạnh nào cũng được. Nhìn dọc / mặt đứng tường không thấy bề rộng nên bề rộng lấy theo dữ
        /// liệu đang có. Không khớp → null (cỡ tự do).
        /// </summary>
        public static SectionType? Match(SectionPart part, IReadOnlyList<SectionType>? types)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            bool Fits(SectionType type) =>
                (Same(type.Width, part.Width) || (part.IsColumn && Same(type.Other, part.Width))) && (!part.IsBeam || Same(type.Height, part.Height));
            SectionType? current = Find(types, part.TypeId);
            return current != null && Fits(current) ? current : types?.FirstOrDefault(Fits);
        }

        private static bool Same(double a, double b) => Math.Abs(a - b) <= SectionShapes.Tol;
    }
}
