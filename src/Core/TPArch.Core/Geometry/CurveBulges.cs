using System;
using System.Collections.Generic;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Một <see cref="Curve2"/> dưới dạng đỉnh đa tuyến có bulge (người dùng 27/11: "chuyển nét trục thành pline"): đoạn thẳng → 2 đỉnh bulge 0; cung → 2 đỉnh, bulge
    /// tan(góc quét / 4); đường tròn trọn vòng → 2 nửa cung, khép kín. Dời / xoay (không lật) giữ nguyên bulge — người gọi chỉ cần biến đổi điểm.
    /// </summary>
    public static class CurveBulges
    {
        /// <summary>Sai số góc nhận cung trọn vòng (rad) — như GridRenderer trước đây.</summary>
        public const double FullCircleSlack = 1e-9;

        /// <summary>Đỉnh của đa tuyến (khép kín: đỉnh cuối nối về đỉnh đầu, không lặp đỉnh đầu).</summary>
        public static List<BulgePoint> Of(Curve2 curve, out bool closed)
        {
            closed = false;
            if (!curve.IsArc)
            {
                return new List<BulgePoint> { new BulgePoint(curve.Start, 0), new BulgePoint(curve.End, 0) };
            }

            if (IsFullCircle(curve))
            {
                closed = true;
                double half = Math.Tan(curve.Sweep / 8); // mỗi nửa quét Sweep / 2 → bulge tan(Sweep / 8)
                return new List<BulgePoint> { new BulgePoint(curve.Start, half), new BulgePoint(curve.PointAt(0.5), half) };
            }

            return new List<BulgePoint> { new BulgePoint(curve.Start, Math.Tan(curve.Sweep / 4)), new BulgePoint(curve.End, 0) };
        }

        /// <summary>Cung trọn vòng (lưới tròn).</summary>
        public static bool IsFullCircle(Curve2 curve) => curve.IsArc && Math.Abs(curve.Sweep) >= (2 * Math.PI) - FullCircleSlack;
    }
}
