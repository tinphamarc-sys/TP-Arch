using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Đường gãy nối đầu trục với bóng bị đẩy ra xa (lưới khít; chỗ lưới đặt = <see cref="GridBubblePose.Leader"/>): đường nào của đầu trục nào, và còn nối tới bóng đang nằm trên bản vẽ không.
    /// Người dùng dời / phóng bóng, sửa đường gãy → hình trên bản vẽ là đúng (AGENTS mục 29, 37). Thuần — test <c>GridLeadersTests</c>.
    /// </summary>
    public static class GridLeaders
    {
        /// <summary>Trong <see cref="GridAxisRef.Leaders"/>: người dùng đã xóa đường gãy ở đầu này → không vẽ lại.</summary>
        public const long Erased = 0;

        /// <summary>Trong <see cref="GridAxisRef.Leaders"/>: đầu này không có đường gãy.</summary>
        public const long None = -1;

        /// <summary>Đầu trục (<see cref="GridAxisObjects.NameTag"/> / <see cref="GridAxisObjects.EndNameTag"/>) mà đường gãy bắt đầu ở <paramref name="tail"/> đi với, theo nét đã ghi của trục
        /// (bản vẽ trước 25/12: đường gãy chưa ghi đầu nào).</summary>
        public static string TagAt(GridAxisRef axis, Vector2 tail)
        {
            if (axis is null)
            {
                throw new ArgumentNullException(nameof(axis));
            }

            List<BulgePoint> line = GridAxisPolyline.Unpack(axis.Tool ?? axis.Shape);
            return line.Count > 1 && tail.DistanceTo(line[line.Count - 1].Point) < tail.DistanceTo(line[0].Point) ? GridAxisObjects.EndNameTag : GridAxisObjects.NameTag;
        }

        /// <summary>
        /// Đầu ngoài của đường gãy đang nằm ở mép bóng (<paramref name="reach"/> = từ tâm bóng tới đầu vạch) và đường gãy không chạy xuyên qua bóng. Bóng đã về sát đầu trục / đã dời đi chỗ khác → false.
        /// </summary>
        /// <param name="end">Đầu trục mà đường gãy đi ra (để biết đầu nào của nó là đầu ngoài).</param>
        public static bool Reaches(IReadOnlyList<BulgePoint> leader, Vector2 end, Vector2 bubble, double reach)
        {
            if (leader is null || leader.Count < 2)
            {
                return false;
            }

            Vector2 first = leader[0].Point, last = leader[leader.Count - 1].Point;
            Vector2 tip = first.DistanceTo(end) > last.DistanceTo(end) ? first : last;
            double nearest = Enumerable.Range(0, leader.Count - 1).Min(i => new Segment2(leader[i].Point, leader[i + 1].Point).DistanceTo(bubble));
            return tip.DistanceTo(bubble) <= reach * 1.25 && nearest >= reach * 0.75;
        }
    }
}
