using System;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Chỗ cửa trong bề dày tường (người dùng 10/12: "cửa không thể chỉnh vị trí các nút phía mở – giữa – phía kia, cũng không dời tay được … tôi cấm tool ngăn cản thao tác tự do
    /// của người dùng"; AGENTS mục 29). Đỉnh = khoảng từ mặt tường phía mở tới mép thân cửa gần nhất (khuôn / khung trong tường), dương = lùi vào tường. Dời tay → ghi
    /// <see cref="WallOpening.Depth"/>; nút vị trí → <see cref="OpeningStyle.DepthPlacement"/>. Thuần — test <c>OpeningDepthTests</c>.
    /// </summary>
    public static class OpeningDepth
    {
        /// <summary>Sai số (mm) khi xét thân cửa còn chạm bề dày tường.</summary>
        private const double Slack = 1;

        /// <summary>Dời ngang dưới mức này (mm) coi như không dời ngang (bắt điểm lệch vài phần mm khi MOVE dọc tường).</summary>
        public const double MinMove = 1;

        /// <summary>
        /// (Đỉnh, Sâu thân) của cửa đang vẽ trong tường dày <paramref name="thickness"/> — đúng như bộ vẽ ký hiệu (<see cref="OpeningSymbolGeometry"/>): có mẫu mặt bằng → thân mẫu
        /// (<see cref="DoorSamples.PlanBody"/>), theo dời tay hoặc nút vị trí; ký hiệu tham số / block tự vẽ choán đủ bề dày (khuôn hai má — nút vị trí không dời được) → cả ký hiệu
        /// lệch theo dời tay (không có → 0).
        /// </summary>
        public static (double Top, double Body) Current(WallOpening opening, double thickness)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            OpeningStyle style = opening.Style ?? new OpeningStyle();
            if (opening.Symbol != DoorSymbol.Hole && style.Sample(DoorViewKind.Plan) is DoorSample sample && sample.Width > 1)
            {
                (double top, double body) = DoorSamples.PlanBody(DoorSamples.Fit(sample, Math.Max(1, opening.Width), 0));
                return (DoorSamples.PlanTop(top, body, thickness, style.DepthPlacement, opening.Depth), body);
            }

            return (opening.Depth ?? 0, Math.Max(0, thickness));
        }

        /// <summary>
        /// Người dùng dời cửa vuông góc tường <paramref name="into"/> mm (dương = từ phía mở lùi vào tường). Thân cửa còn trong tường hoặc lồi ra không quá nửa bề dày tường → true,
        /// <paramref name="depth"/> = chỗ mới (giữ đúng chỗ người dùng đặt, kể cả lồi khỏi mặt tường); ra xa hơn → false (rời tường — thành cửa tự do ở đúng chỗ đó).
        /// </summary>
        public static bool TryMove(WallOpening opening, double thickness, double into, out double depth)
        {
            (double top, double body) = Current(opening, thickness);
            depth = Math.Round(top + into, 1);
            double margin = (Math.Max(0, thickness) / 2) + Slack;
            return depth + body >= -margin && depth <= thickness + margin;
        }
    }
}
