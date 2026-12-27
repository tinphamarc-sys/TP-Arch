using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Vị trí cửa tính được khi rê chuột (spec opening.md mục "Đặt cửa kiểu Revit"). Station tính tuyệt đối.</summary>
    public sealed class OpeningSpot
    {
        public bool Valid { get; set; }

        /// <summary>Lý do không đặt được (để hiện cho người dùng).</summary>
        public string Reason { get; set; } = string.Empty;

        public int Segment { get; set; }

        public double Center { get; set; }

        public double Start { get; set; }

        public double End { get; set; }

        /// <summary>Nách / vật cản gần nhất phía điểm đầu và phía điểm cuối (station).</summary>
        public double Lower { get; set; }

        public double Upper { get; set; }

        /// <summary>Khoảng cách từ nách phía điểm đầu tới mép cửa (mm).</summary>
        public double StartClearance => Start - Lower;

        public double EndClearance => Upper - End;

        /// <summary>Con trỏ ở bên trái đường vẽ.</summary>
        public bool CursorOnLeft { get; set; }

        /// <summary>Đã hút vào giữa khoảng trống (hai bên bằng nhau — "EQ").</summary>
        public bool Centered { get; set; }

        /// <summary>Đã hút mép cửa cách nách gần một khoảng cố định (spec door-free-place "Mép cách nách").</summary>
        public bool NachSnapped { get; set; }

        /// <summary>Chỉ số station thẳng hàng (trong <see cref="OpeningSnapOptions.AlignStations"/>) đã hút vào; -1 = không.</summary>
        public int Aligned { get; set; } = -1;

        /// <summary>Nách phía điểm đầu gần mép cửa hơn (bản lề "sát nách" đặt phía này).</summary>
        public bool NearStart => StartClearance <= EndClearance;
    }

    /// <summary>Các kiểu hút khi rê cửa (spec door-free-place.md). Thứ tự ưu tiên: giữa (EQ) → thẳng tâm cửa khác → cách nách → bước.</summary>
    public sealed class OpeningSnapOptions
    {
        /// <summary>Bước làm tròn khoảng cách tới nách gần (mm); 0 = không làm tròn.</summary>
        public double Step { get; set; }

        /// <summary>Bán kính hút vào giữa khoảng trống (mm); 0 = tắt.</summary>
        public double CenterMagnet { get; set; }

        /// <summary>Mép cửa cách nách gần (mm); 0 = tắt.</summary>
        public double NachOffset { get; set; }

        /// <summary>Bán kính hút "cách nách" (mm).</summary>
        public double NachMagnet { get; set; } = 50;

        /// <summary>Station (trên đường vẽ tường này) của tâm cửa trên tường song song — hút thẳng hàng.</summary>
        public IReadOnlyList<double> AlignStations { get; set; } = Array.Empty<double>();

        /// <summary>Bán kính hút thẳng hàng (mm).</summary>
        public double AlignMagnet { get; set; } = 80;

        /// <summary>Bộ hút của Đặt cửa / kéo tay nắm cửa rộng <paramref name="width"/> (ô Bước, Giữa, Cách nách trên mini panel).</summary>
        public static OpeningSnapOptions ForDoor(double width, double step, bool center, double nachOffset) =>
            new OpeningSnapOptions { Step = step, CenterMagnet = center ? Math.Max(width * 0.15, 100) : 0, NachOffset = nachOffset };
    }

    /// <summary>
    /// Bộ giải vị trí cửa theo con trỏ: chiếu lên tường, kẹp trong khoảng trống giữa hai "nách" (đầu đoạn, cửa khác,
    /// mặt tường khác cắt qua), hút vào giữa khoảng trống, làm tròn khoảng cách tới nách theo bước. Thuần, có test.
    /// </summary>
    public static class OpeningPlacementSolver
    {
        /// <param name="limits">WallGeometry.SegmentLimits (theo từng đoạn, tính trong đoạn).</param>
        /// <param name="others">Các cửa đang có trên tường (trừ cửa đang dời / sửa).</param>
        /// <param name="crossings">Station những chỗ mặt tường khác cắt qua đường vẽ tường này.</param>
        /// <param name="snapStep">Bước làm tròn khoảng cách tới nách (mm); 0 = không làm tròn.</param>
        /// <param name="centerMagnet">Bán kính hút vào giữa khoảng trống (mm); 0 = tắt.</param>
        public static OpeningSpot Solve(
            WallPathFrame frame,
            IReadOnlyList<(double Lo, double Hi)> limits,
            IEnumerable<WallOpening> others,
            IEnumerable<double> crossings,
            Vector2 cursor,
            double width,
            double snapStep,
            double centerMagnet) =>
            Solve(frame, limits, others, crossings, cursor, width, new OpeningSnapOptions { Step = snapStep, CenterMagnet = centerMagnet });

        /// <summary>Như trên, với đủ kiểu hút (cách nách, thẳng tâm cửa tường song song — spec door-free-place.md).</summary>
        public static OpeningSpot Solve(
            WallPathFrame frame,
            IReadOnlyList<(double Lo, double Hi)> limits,
            IEnumerable<WallOpening> others,
            IEnumerable<double> crossings,
            Vector2 cursor,
            double width,
            OpeningSnapOptions options)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            options ??= new OpeningSnapOptions();
            var spot = new OpeningSpot();
            double station = frame.Project(cursor, out double side);
            spot.CursorOnLeft = side >= 0;
            if (!TryGap(frame, limits, others, crossings, station, out int segment, out double lower, out double upper, out WallOpening? blocking))
            {
                spot.Reason = "Ngoài tường.";
                return spot;
            }

            frame.Locate(station, out _, out double t);
            station = frame.SegmentStart(segment) + t;
            spot.Segment = segment;
            if (blocking != null)
            {
                spot.Reason = "Đã có cửa ở đây.";
                spot.Center = station;
                spot.Start = station - (width / 2);
                spot.End = station + (width / 2);
                spot.Lower = blocking.Start;
                spot.Upper = blocking.End;
                return spot;
            }

            spot.Lower = lower;
            spot.Upper = upper;

            double center = station;
            if (upper - lower < width - Tolerance.Length)
            {
                spot.Reason = $"Khoảng trống {Math.Max(upper - lower, 0):0} mm < bề rộng {width:0} mm.";
                SetSpan(spot, center, width);
                return spot;
            }

            center = SnapInGap(spot, center, width, options);
            SetSpan(spot, center, width);
            spot.Valid = true;
            return spot;
        }

        /// <summary>
        /// Hút tâm vật rộng <paramref name="width"/> trong khoảng trống [<see cref="OpeningSpot.Lower"/>, <see cref="OpeningSpot.Upper"/>] của <paramref name="spot"/>: giữa (EQ) → thẳng
        /// tâm vật khác → cách nách → bước; ghi cờ vào <paramref name="spot"/>. Dùng chung cho cửa và đồ nội thất (spec furniture-free-place). Khoảng trống phải đủ chỗ.
        /// </summary>
        public static double SnapInGap(OpeningSpot spot, double center, double width, OpeningSnapOptions options)
        {
            if (spot is null)
            {
                throw new ArgumentNullException(nameof(spot));
            }

            options ??= new OpeningSnapOptions();
            double lower = spot.Lower, upper = spot.Upper;
            double snapStep = options.Step;
            double centerMagnet = options.CenterMagnet;
            double middle = (lower + upper) / 2;
            double toNearLower = center - (width / 2) - lower;
            double toNearUpper = upper - (center + (width / 2));
            int aligned = AlignIndex(options, center, lower + (width / 2), upper - (width / 2));
            if (centerMagnet > 0 && Math.Abs(center - middle) <= centerMagnet)
            {
                center = middle;
                spot.Centered = true;
            }
            else if (aligned >= 0)
            {
                center = options.AlignStations[aligned];
                spot.Aligned = aligned;
            }
            else if (options.NachOffset > 0
                && Math.Abs(Math.Min(toNearLower, toNearUpper) - options.NachOffset) <= options.NachMagnet
                && upper - lower >= width + options.NachOffset - Tolerance.Length)
            {
                center = toNearLower <= toNearUpper
                    ? lower + options.NachOffset + (width / 2)
                    : upper - options.NachOffset - (width / 2);
                spot.NachSnapped = true;
            }
            else if (snapStep > 0)
            {
                // Làm tròn khoảng cách tới NÁCH GẦN HƠN (số người dùng đang nhìn trên dim tạm — góp ý 27/10: bước 100 mà dim ra 170).
                double toLower = center - (width / 2) - lower;
                double toUpper = upper - (center + (width / 2));
                if (toLower <= toUpper)
                {
                    center = lower + (Math.Round(toLower / snapStep) * snapStep) + (width / 2);
                }
                else
                {
                    center = upper - (Math.Round(toUpper / snapStep) * snapStep) - (width / 2);
                }
            }

            return Math.Min(Math.Max(center, lower + (width / 2)), upper - (width / 2));
        }

        /// <summary>
        /// Khoảng trống chứa <paramref name="station"/>: từ nách / cửa khác / tường cắt qua gần nhất phía điểm đầu (lower)
        /// tới phía điểm cuối (upper), trong cùng đoạn. <paramref name="blocking"/> khác null nếu station nằm trong một cửa khác.
        /// </summary>
        public static bool TryGap(
            WallPathFrame frame,
            IReadOnlyList<(double Lo, double Hi)> limits,
            IEnumerable<WallOpening> others,
            IEnumerable<double> crossings,
            double station,
            out int segment,
            out double lower,
            out double upper,
            out WallOpening? blocking)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            blocking = null;
            lower = upper = 0;
            if (!frame.Locate(station, out segment, out double t))
            {
                return false;
            }

            double segmentStart = frame.SegmentStart(segment);
            station = segmentStart + t;
            lower = segmentStart + limits[segment].Lo;
            upper = segmentStart + limits[segment].Hi;
            double from = lower, to = upper;

            foreach (WallOpening o in others ?? Enumerable.Empty<WallOpening>())
            {
                // Cùng đoạn = tâm nằm trong khoảng nách của đoạn (đoạn cung gồm nhiều dây cung — G5: giới hạn đã gộp theo cung).
                if (o.Station < from - Tolerance.Length || o.Station > to + Tolerance.Length)
                {
                    continue;
                }

                if (station > o.Start + Tolerance.Length && station < o.End - Tolerance.Length)
                {
                    blocking = o;
                    return true;
                }

                if (o.Station <= station)
                {
                    lower = Math.Max(lower, o.End);
                }
                else
                {
                    upper = Math.Min(upper, o.Start);
                }
            }

            foreach (double c in crossings ?? Enumerable.Empty<double>())
            {
                if (c <= lower || c >= upper)
                {
                    continue;
                }

                if (c <= station)
                {
                    lower = c;
                }
                else
                {
                    upper = c;
                }
            }

            return true;
        }

        /// <summary>
        /// Tâm mới khi đổi bề rộng cửa đã đặt (spec opening.md "Đổi bề rộng"): giữ nguyên khoảng cách tới nách GẦN hơn
        /// (mép cửa phía đó đứng yên, cửa nở / co về phía xa); cửa đang ở giữa (EQ, lệch ≤ 1 mm) thì giữ giữa.
        /// Nếu phía xa không đủ chỗ thì dịch vừa khít khoảng trống; khoảng trống nhỏ hơn bề rộng → giữ cách tính trên (validator báo).
        /// </summary>
        public static double ResizeCenter(double start, double end, double lower, double upper, double newWidth)
        {
            double startClearance = start - lower;
            double endClearance = upper - end;
            double center;
            if (Math.Abs(startClearance - endClearance) <= 1.0)
            {
                center = (start + end) / 2;
            }
            else if (startClearance < endClearance)
            {
                center = start + (newWidth / 2);
            }
            else
            {
                center = end - (newWidth / 2);
            }

            if (upper - lower >= newWidth - Tolerance.Length)
            {
                center = Math.Min(Math.Max(center, lower + (newWidth / 2)), upper - (newWidth / 2));
            }

            return center;
        }

        /// <summary>
        /// Đặt cửa cách nách phía điểm đầu một khoảng chính xác (người dùng gõ số). Trả về null nếu không vừa.
        /// </summary>
        public static OpeningSpot? AtClearance(OpeningSpot reference, double clearanceFromStartSide, double width)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            double start = reference.Lower + clearanceFromStartSide;
            if (clearanceFromStartSide < -Tolerance.Length || start + width > reference.Upper + Tolerance.Length)
            {
                return null;
            }

            var spot = new OpeningSpot
            {
                Valid = true,
                Segment = reference.Segment,
                Lower = reference.Lower,
                Upper = reference.Upper,
                CursorOnLeft = reference.CursorOnLeft,
            };
            SetSpan(spot, start + (width / 2), width);
            return spot;
        }

        /// <summary>
        /// Station (trên đoạn <paramref name="segment"/> của <paramref name="frame"/>) của các điểm tâm cửa trên tường khác
        /// có hướng song song đoạn đó (lệch ≤ ~3°). Điểm nằm ngoài đoạn vẫn trả về — bộ giải tự bỏ khi không vừa khoảng trống.
        /// </summary>
        /// <param name="sources">Nếu có: nhận thứ tự (trong <paramref name="doors"/>) của từng station trả về — để vẽ nét dóng tới đúng cửa.</param>
        public static List<double> AlignStations(
            WallPathFrame frame, int segment, IEnumerable<(Vector2 Center, Vector2 Direction)> doors, List<int>? sources = null)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            var result = new List<double>();
            if (segment < 0 || segment >= frame.Segments.Count)
            {
                return result;
            }

            Vector2 dir = frame.Direction(segment);
            Vector2 origin = frame.PointAt(segment, 0, 0);
            int index = -1;
            foreach ((Vector2 center, Vector2 direction) in doors ?? Enumerable.Empty<(Vector2, Vector2)>())
            {
                index++;
                double length = direction.Length;
                if (length < Tolerance.Length || Math.Abs(dir.Cross(direction) / length) > 0.05)
                {
                    continue;
                }

                result.Add(frame.SegmentStart(segment) + (center - origin).Dot(dir));
                sources?.Add(index);
            }

            return result;
        }

        /// <summary>Bản lề "sát nách": phía nách gần (đảo khi người dùng bấm F) → "start" / "end" của mô hình.</summary>
        public static string NearHinge(OpeningSpot spot, bool flipped)
        {
            if (spot is null)
            {
                throw new ArgumentNullException(nameof(spot));
            }

            return spot.NearStart ^ flipped ? "start" : "end";
        }

        private static int AlignIndex(OpeningSnapOptions options, double center, double min, double max)
        {
            int best = -1;
            double bestGap = double.MaxValue;
            IReadOnlyList<double> stations = options.AlignStations ?? Array.Empty<double>();
            for (int i = 0; i < stations.Count; i++)
            {
                double s = stations[i];
                double gap = Math.Abs(s - center);
                if (gap <= options.AlignMagnet && gap < bestGap && s >= min - Tolerance.Length && s <= max + Tolerance.Length)
                {
                    best = i;
                    bestGap = gap;
                }
            }

            return best;
        }

        private static void SetSpan(OpeningSpot spot, double center, double width)
        {
            spot.Center = center;
            spot.Start = center - (width / 2);
            spot.End = center + (width / 2);
        }
    }
}
