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

        /// <param name="loop">Nét bao đang có, kèm cung nếu người dùng đã uốn cong: khung xương, ty treo của trần cong theo; lanh tô, vữa bọc của ô cửa tính theo các đỉnh.</param>
        public static List<SectionBit> Of(SectionPart part, IReadOnlyList<BulgePoint> loop)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            return part.IsCeiling ? SectionCeilings.Bits(part, loop) : SectionHoles.Bits(part, Vertices(loop));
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
        /// <param name="loop">Nét bao LÚC các nét đó được vẽ, kèm cung.</param>
        /// <param name="alive">Tên các nét còn sống.</param>
        public static void MarkMissing(SectionPart part, IReadOnlyList<BulgePoint> loop, ICollection<string> alive)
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
                SectionHoles.MarkMissing(part, Vertices(loop), alive);
                return;
            }

            foreach (SectionBit bit in SectionCeilings.Bits(part, loop).Where(b => !alive.Contains(b.Key)))
            {
                part.Ceiling!.SetOff(bit.Key, true);
            }
        }

        /// <summary>Tên này là nét đi theo cấu kiện — không phải lớp vữa của tường, sàn.</summary>
        public static bool IsBit(string? key) => SectionHoles.IsBit(key) || SectionCeilings.IsBit(key);

        private static List<Vector2> Vertices(IReadOnlyList<BulgePoint> loop) => loop.Select(p => p.Point).ToList();

        /// <summary>SCALE đều cả cấu kiện: mọi số đo nhân theo.</summary>
        public static void Rescale(SectionPart part, double factor)
        {
            SectionHoles.Rescale(part, factor);
            SectionCeilings.Rescale(part, factor);
        }
    }
}
