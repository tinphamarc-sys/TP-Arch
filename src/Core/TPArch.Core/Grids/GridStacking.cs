using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Chỗ đặt lưới CHỒNG nhau (ảnh 23/11: chọn một trục ra "Block Reference (16)" — 16 lưới cùng gốc, cùng góc). Mọi chỗ đặt dùng chung lưới chung nên hai chỗ đặt
    /// cùng gốc + góc + tỷ lệ vẽ ra y hệt nhau — không bao giờ cần: không tạo chỗ đặt mới đè lên chỗ đặt có sẵn, và gộp các chỗ đặt đã chồng. Thuần — test
    /// <c>GridStackingTests</c>.
    /// </summary>
    public static class GridStacking
    {
        /// <summary>Gốc lệch dưới mức này (mm) coi là cùng chỗ.</summary>
        public const double OriginTolerance = 1;

        /// <summary>Góc lệch dưới mức này (radian) coi là cùng góc.</summary>
        public const double AngleTolerance = 1e-6;

        /// <summary>
        /// Hai chỗ đặt cùng gốc, cùng góc, cùng tỷ lệ riêng (B6c) → vẽ ra chồng khít nhau. Lưới RIÊNG (V4-1) chỉ "chồng" lưới riêng có CÙNG hệ trục; lưới riêng không bao
        /// giờ chồng lưới đồng bộ (hai lưới khác nhau đặt cùng gốc là ý người dùng — không gộp, không xóa).
        /// </summary>
        public static bool SamePlace(PlacedGrid a, PlacedGrid b)
        {
            if (a is null || b is null || a.Own != b.Own)
            {
                return false;
            }

            if (a.Own && !string.Equals(Persistence.JsonCodec.Serialize(a.System), Persistence.JsonCodec.Serialize(b.System), StringComparison.Ordinal))
            {
                return false;
            }

            double turn = Angles.Normalize(a.Angle - b.Angle);
            return a.Origin.DistanceTo(b.Origin) <= OriginTolerance
                && Math.Min(turn, (2 * Math.PI) - turn) <= AngleTolerance
                && Math.Abs(a.Scale - b.Scale) <= 1e-9;
        }

        /// <summary>Có chỗ đặt nào trong <paramref name="placed"/> trùng chỗ với <paramref name="candidate"/> không.</summary>
        public static bool AnyAt(IEnumerable<PlacedGrid> placed, PlacedGrid candidate)
        {
            foreach (PlacedGrid p in placed ?? Array.Empty<PlacedGrid>())
            {
                if (SamePlace(p, candidate))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Các cụm chỗ đặt chồng nhau (chỉ số trong <paramref name="placed"/>, mỗi cụm ≥ 2, theo thứ tự xuất hiện). Chỗ đặt không chồng ai không có trong kết quả.
        /// </summary>
        public static List<List<int>> Clusters(IReadOnlyList<PlacedGrid> placed)
        {
            var result = new List<List<int>>();
            var taken = new bool[placed?.Count ?? 0];
            for (int i = 0; i < taken.Length; i++)
            {
                if (taken[i])
                {
                    continue;
                }

                var cluster = new List<int> { i };
                for (int j = i + 1; j < taken.Length; j++)
                {
                    if (!taken[j] && SamePlace(placed![i], placed[j]))
                    {
                        cluster.Add(j);
                        taken[j] = true;
                    }
                }

                if (cluster.Count > 1)
                {
                    result.Add(cluster);
                }
            }

            return result;
        }

        /// <summary>
        /// Chỗ đặt giữ lại trong một cụm chồng: chỗ đặt có khung mặt bằng trỏ tới (<paramref name="planRefs"/>) trước, rồi chỗ đặt có bộ dim / tag / block nhóm trỏ tới
        /// (<paramref name="otherRefs"/>), rồi chỗ đặt cũ nhất (handle nhỏ nhất). Trả chỉ số trong <paramref name="handles"/>.
        /// </summary>
        public static int Keeper(IReadOnlyList<long> handles, ICollection<long> planRefs, ICollection<long> otherRefs)
        {
            int best = -1;
            int bestRank = int.MaxValue;
            for (int i = 0; i < handles.Count; i++)
            {
                int rank = planRefs.Contains(handles[i]) ? 0 : otherRefs.Contains(handles[i]) ? 1 : 2;
                if (rank < bestRank || (rank == bestRank && handles[i] < handles[best]))
                {
                    best = i;
                    bestRank = rank;
                }
            }

            return best;
        }
    }
}
