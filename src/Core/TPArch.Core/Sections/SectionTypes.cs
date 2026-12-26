using System;
using System.Collections.Generic;
using System.Globalization;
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

        /// <summary>Cửa, hốc: đáy ô cao hơn sàn.</summary>
        public double Sill { get; private set; }

        /// <summary>Cửa: kiểu ký hiệu (<see cref="DoorSymbol"/>); loại khác rỗng.</summary>
        public string Symbol { get; private set; } = string.Empty;

        /// <summary>Hốc: sâu từ mặt tường hoàn thiện; loại khác = 0.</summary>
        public double Depth { get; private set; }

        /// <summary>Cửa: mẫu đứng đâu trong bề dày tường (<see cref="SectionPart.Align"/>); chưa có mẫu → giữa.</summary>
        public int Place { get; private set; }

        private OpeningStyle? Style { get; set; }

        /// <summary>Cửa: mẫu của kiểu cho hình <paramref name="view"/> (<see cref="Palette.DrawViews"/>); chưa chọn → null.</summary>
        public DoorSample? SampleOf(string view)
        {
            string side = view == Palette.DrawViews.Elevation ? DoorViewKind.Elevation : DoorViewKind.Section;
            return Style?.Sample(side) is DoorSample sample && SectionBody.Usable(sample, side) ? sample : null;
        }

        /// <summary>Cửa, hốc: cao lanh tô trên / đà dưới bậu; 0 = không làm.</summary>
        public double LintelTop { get; private set; }

        public double LintelBottom { get; private set; }

        /// <summary>Trần: hình bấm sẵn với số dùng lần gần nhất; loại khác null.</summary>
        public SectionCeiling? Template { get; private set; }

        /// <summary>Dấu của mọi số trong kiểu: khác lần trước = kiểu vừa được sửa trong bảng kiểu.</summary>
        public string Stamp => string.Join("|", new[] { Width, Height, Other, LeftCoat, RightCoat, Sill, Depth, LintelTop, LintelBottom }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)).Concat(new[] { MaterialId, Symbol }));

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

        /// <param name="lintels">Cài đặt lanh tô của bản vẽ; null = mặc định.</param>
        public static SectionType Of(DoorType type, LintelSettings? lintels)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            string symbol = DoorSymbol.Normalize(type.Symbol, type.DoorTypeId);
            (double top, double bottom) = SectionHoles.DefaultLintels(lintels, symbol == DoorSymbol.Window || symbol == DoorSymbol.Glass, type.Width);
            var result = new SectionType(type.Id, type.Code, type.Width, type.Height) { Symbol = symbol, Sill = type.SillHeight, LintelTop = top, LintelBottom = bottom, Style = type.Style };
            result.Place = result.SampleOf(Palette.DrawViews.Section) is null ? 0 : SectionBody.AlignOf(type.Style?.DepthPlacement);
            return result;
        }

        /// <summary>Hốc không có bảng kiểu: "kiểu" là bộ số dùng lần gần nhất (chung với mặt bằng), mã kiểu chính là bộ số đó.</summary>
        public static SectionType Niche(double width, double height, double depth, double sill, double lintelTop, double lintelBottom)
        {
            string id = "niche:" + string.Join(":", new[] { width, height, depth, sill }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
            return new SectionType(id, string.Empty, width, height) { Sill = sill, Depth = depth, LintelTop = lintelTop, LintelBottom = lintelBottom };
        }

        /// <summary>Trần không có bảng kiểu: bốn "kiểu" là bốn hình (<see cref="SectionCeilingKinds.Shapes"/>), mỗi hình nhớ bộ số dùng lần gần nhất.</summary>
        public static SectionType Ceiling(string shape, double thickness, SectionCeiling template) => new SectionType(shape, string.Empty, thickness)
        {
            Template = template ?? throw new ArgumentNullException(nameof(template)),
        };

        public static SectionType? Find(IEnumerable<SectionType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        /// <summary>
        /// Kiểu khớp cỡ của cấu kiện: kiểu đang gắn được ưu tiên, rồi tới kiểu đầu tiên trong bảng; cột khớp cạnh nào cũng được; cửa khớp rộng × cao, loại và mẫu (cao đáy là của từng cửa; kéo cửa D1 bằng cỡ
        /// D2 không tự đổi sang hình D2). Nhìn dọc / mặt đứng tường, mặt cắt cửa không thấy bề rộng nên bề rộng lấy theo dữ liệu đang có. Không khớp → null (cỡ tự do).
        /// </summary>
        public static SectionType? Match(SectionPart part, IReadOnlyList<SectionType>? types)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (part.IsCeiling)
            {
                return Find(types, SectionCeilings.IsTemplate(part.Ceiling) ? part.TypeId : SectionCeilings.ShapeOf(part.Ceiling)); // trần: "kiểu" là hình đang có, không phải cỡ
            }

            bool Fits(SectionType type) =>
                (Same(type.Width, part.Width) || (part.IsColumn && Same(type.Other, part.Width))) && ((!part.IsBeam && !part.IsHole) || Same(type.Height, part.Height))
                && (!part.IsOpening || type.Symbol == part.Hole?.Symbol) && (!part.IsNiche || Same(type.Depth, part.Hole?.Depth ?? 0));
            bool Alike(SectionType type) => !part.IsOpening || SectionBody.Print(type.SampleOf(part.View)) == SectionBody.Print(part.Hole?.Sample);
            SectionType? current = Find(types, part.TypeId);
            return current != null && Fits(current) ? current : types?.FirstOrDefault(t => Fits(t) && Alike(t));
        }

        private static bool Same(double a, double b) => Math.Abs(a - b) <= SectionShapes.Tol;
    }
}
