using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Nét đi theo một cấu kiện mà không phải lớp vữa: lanh tô, vữa bọc quanh ô cửa (<see cref="SectionHoles"/>); khung xương, dây LED, ty treo của trần (<see cref="SectionCeilings"/>). Bên vẽ chỉ hỏi ở
    /// đây, khỏi phải biết đang là cửa hay trần. Người dùng xóa hay lấy một nét làm nét riêng thì tool nhớ, không vẽ lại.
    /// </summary>
    public static class SectionBits
    {
        /// <summary>Loại cấu kiện có nét đi theo.</summary>
        public static bool Has(SectionPart? part) => part != null && (part.IsHole || part.IsCeiling);

        public static List<SectionBit> Of(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            return part.IsCeiling ? SectionCeilings.Bits(part, outline) : SectionHoles.Bits(part, outline);
        }

        /// <summary>Hình rê: nét sẽ vẽ, bỏ thứ đang tắt và các mảng hatch.</summary>
        public static List<SectionBit> Sketch(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            return part.IsCeiling ? SectionCeilings.Bits(part, outline).Where(b => b.Fill is null && !IsOff(part, b.Key)).ToList() : SectionHoles.Sketch(part, outline);
        }

        public static bool IsOff(SectionPart part, string key) => part?.Hole?.IsOff(key) ?? part?.Ceiling?.IsOff(key) ?? false;

        public static void SetOff(SectionPart part, string key, bool off)
        {
            part?.Hole?.SetOff(key, off);
            part?.Ceiling?.SetOff(key, off);
        }

        /// <summary>Nét đáng lẽ có mà không còn trên bản vẽ = người dùng đã xóa hoặc đã lấy làm nét riêng → ghi nhớ, không vẽ lại.</summary>
        /// <param name="outline">Nét bao LÚC các nét đó được vẽ.</param>
        /// <param name="alive">Tên các nét còn sống.</param>
        public static void MarkMissing(SectionPart part, IReadOnlyList<Vector2> outline, ICollection<string> alive)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (alive is null)
            {
                throw new ArgumentNullException(nameof(alive));
            }

            if (!part.IsCeiling)
            {
                SectionHoles.MarkMissing(part, outline, alive);
                return;
            }

            foreach (SectionBit bit in SectionCeilings.Bits(part, outline).Where(b => !alive.Contains(b.Key)))
            {
                part.Ceiling!.SetOff(bit.Key, true);
            }
        }

        /// <summary>Tên này là nét đi theo cấu kiện — không phải lớp vữa của tường, sàn.</summary>
        public static bool IsBit(string? key) => SectionHoles.IsBit(key) || SectionCeilings.IsBit(key);

        /// <summary>SCALE đều cả cấu kiện: mọi số đo nhân theo.</summary>
        public static void Rescale(SectionPart part, double factor)
        {
            SectionHoles.Rescale(part, factor);
            SectionCeilings.Rescale(part, factor);
        }
    }
}
