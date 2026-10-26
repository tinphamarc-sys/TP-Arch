using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Một chuỗi dim của một nhóm song song: điểm chân dim trên từng trục (theo thứ tự trong nhóm), cùng nằm trên một đường vuông góc trục.</summary>
    public sealed class GridDimChain
    {
        internal GridDimChain(string groupId, List<string> axisIds, List<Vector2> points, Vector2 axisDirection)
        {
            GroupId = groupId;
            AxisIds = axisIds;
            Points = points;
            AxisDirection = axisDirection;
        }

        public string GroupId { get; }

        public List<string> AxisIds { get; }

        public List<Vector2> Points { get; }

        /// <summary>Phương trục của nhóm (dim xiên: đường dim vuông góc phương này).</summary>
        public Vector2 AxisDirection { get; }

        /// <summary>Phương đường dim (từ trục đầu sang trục cuối).</summary>
        public Vector2 DimDirection => Points.Count >= 2 ? (Points[Points.Count - 1] - Points[0]).Normalized() : AxisDirection.PerpendicularLeft();
    }

    /// <summary>
    /// Dim theo NHÓM (spec grid-v2 mục "Ảnh hưởng" — dim tự động: mỗi nhóm song song một chuỗi dim vuông góc, dim xiên). Dùng cho ảnh xem trước
    /// bảng lưới (G2); dim tự động trên bản vẽ chuyển sang đây ở bước sau của G2.
    /// </summary>
    public static class GridDims
    {
        /// <summary>
        /// Mỗi nhóm song song ≥ 2 trục → chuỗi dim đặt phía ĐẦU trục (đầu có bóng tên khi chỉ một đầu), lùi vào trong <paramref name="inset"/> mm
        /// tính từ đầu trục thò ra xa nhất (dương = về phía lưới).
        /// </summary>
        public static List<GridDimChain> Chains(GridSystem system, GridLayoutResult layout, double inset)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (layout is null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            var chains = new List<GridDimChain>();
            foreach (GridGroup group in system.Groups.Where(g => g.Kind == GridGroupKind.Parallel))
            {
                List<LaidOutAxis> axes = system.AxesOf(group.Id).Select(a => layout.Axis(a.Id)).Where(a => a != null && !a.Curve.IsArc).Select(a => a!).ToList();
                if (axes.Count < 2)
                {
                    continue;
                }

                Vector2 u = axes[0].CarrierDirection;
                double start = axes.Min(a => Math.Min(a.Curve.Start.Dot(u), a.Curve.End.Dot(u))) + inset;
                List<Vector2> points = axes.Select(a => a.CarrierPoint + (u * (start - a.CarrierPoint.Dot(u)))).ToList();
                chains.Add(new GridDimChain(group.Id, axes.Select(a => a.Id).ToList(), points, u));
            }

            return chains;
        }
    }
}
