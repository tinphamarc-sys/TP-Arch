using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Thế đứng của một block: gốc + hai trục (độ dài trục = tỷ lệ, X và Y ngược chiều nhau = block lật). Viết thành ba điểm thì so và ghi dấu được y như một nét (<see cref="Points"/>).
    /// </summary>
    public sealed class SectionPose
    {
        /// <summary>Hai điểm đầu trục cách gốc chừng này (đơn vị của block): lệch 0,03° đã thấy.</summary>
        private const double Arm = 1000;

        public SectionPose(Vector2 origin, Vector2 x, Vector2 y)
        {
            Origin = origin;
            X = x;
            Y = y;
        }

        public Vector2 Origin { get; }

        public Vector2 X { get; }

        public Vector2 Y { get; }

        /// <summary>Góc xoay bản chèn (radian).</summary>
        public double Rotation => new Vector2(Y.Y, -Y.X).Angle;

        /// <summary>Tỷ lệ X của bản chèn; lật → âm.</summary>
        public double ScaleX => X.Length * (X.Cross(Y) < 0 ? -1 : 1);

        public double ScaleY => Y.Length;

        public Vector2 Map(Vector2 local) => Origin + (X * local.X) + (Y * local.Y);

        public List<Vector2> Map(IEnumerable<Vector2> points) => points.Select(Map).ToList();

        public List<Vector2> Points() => new List<Vector2> { Origin, Origin + (X * Arm), Origin + (Y * Arm) };

        /// <summary>Đọc lại từ ba điểm; thiếu điểm hoặc trục dài 0 → null.</summary>
        public static SectionPose? Of(IReadOnlyList<Vector2>? points) =>
            points is null || points.Count != 3 || points[1].DistanceTo(points[0]) < Tolerance.Length || points[2].DistanceTo(points[0]) < Tolerance.Length
                ? null
                : new SectionPose(points[0], (points[1] - points[0]) / Arm, (points[2] - points[0]) / Arm);

        public bool IsSame(SectionPose? other) => other != null && SectionShapes.Same(Points(), other.Points());

        /// <summary>Cùng chỗ, cùng hướng, chỉ có thể khác chiều trục X (block có chữ được lật sẵn nét bên trong thay vì lật bản chèn).</summary>
        public bool IsSameSpot(SectionPose? other) =>
            other != null && (IsSame(other) || IsSame(new SectionPose(other.Origin, -other.X, other.Y)));

        /// <summary>Điểm / hướng đi theo khi block được dời từ <paramref name="was"/> sang thế này.</summary>
        public Vector2 Carry(SectionPose was, Vector2 point) => Origin + CarryWay(was, point - was.Origin);

        public Vector2 CarryWay(SectionPose was, Vector2 way) => (X * (way.Dot(was.X) / was.X.LengthSquared)) + (Y * (way.Dot(was.Y) / was.Y.LengthSquared));
    }

    /// <summary>
    /// THÂN CỬA: khung + kính, khuôn + cánh, hoặc mẫu của kiểu cửa — trên bản vẽ là MỘT block, bấm chỗ nào cũng trúng cả cửa. Hệ trục của thân: gốc = góc dưới phía cửa mở, X vào trong tường (mặt cắt)
    /// hoặc dọc ô (mặt đứng), Y lên trên, cỡ thật (chưa phóng). Tính lại từ ô cửa lúc nào cũng ra đúng một kết quả nên không phải lưu. Thuần — test <c>SectionBodyTests</c>.
    /// </summary>
    public sealed class SectionBody
    {
        /// <summary>Lệch dưới số này (mm) coi như thân vẫn ở chỗ canh sẵn.</summary>
        private const double Snap = 0.5;

        private static readonly ConditionalWeakTable<DoorSample, string> Prints = new ConditionalWeakTable<DoorSample, string>();

        private readonly List<(List<Vector2> Points, bool Closed)>? _default;

        private SectionBody(string view, DoorSample? sample, double width, double height, double offset, SectionPose pose, bool window, List<(List<Vector2>, bool)>? lines)
        {
            View = view;
            Sample = sample;
            Width = width;
            Height = height;
            Offset = offset;
            Pose = pose;
            IsWindow = window;
            _default = lines;
        }

        /// <summary><see cref="DoorViewKind.Section"/> hoặc <see cref="DoorViewKind.Elevation"/>.</summary>
        public string View { get; }

        /// <summary>Mẫu của kiểu cửa; null = hình mặc định như hình triển khai.</summary>
        public DoorSample? Sample { get; }

        public bool IsWindow { get; }

        /// <summary>Mặt cắt: sâu của thân qua bề dày tường. Mặt đứng: rộng ô.</summary>
        public double Width { get; }

        public double Height { get; }

        /// <summary>Mặt cắt: từ mặt tường hoàn thiện phía cửa mở tới thân (mm bản vẽ).</summary>
        public double Offset { get; }

        public SectionPose Pose { get; }

        /// <summary>Tên gốc block của hình mặc định (mọi cửa cùng cỡ dùng chung một định nghĩa).</summary>
        public string DefaultName => PlainPrefix(IsWindow) + Size(Width) + "x" + Size(Height);

        /// <summary>Phần đầu tên gốc block của hình mặc định.</summary>
        public static string PlainPrefix(bool window) => OpeningObjects.BlockPrefix + (window ? "CUASO" : "CUADI") + "_" + DoorViewKind.Suffix(DoorViewKind.Section) + "_";

        /// <summary>Thân của ô ở chỗ đang đứng. Lỗ thủng, hốc, mặt đứng chưa có mẫu (chỉ biên dạng ô) → null.</summary>
        public static SectionBody? Of(SectionPart part, IReadOnlyList<Vector2>? outline)
        {
            if (part is null)
            {
                throw new ArgumentNullException(nameof(part));
            }

            if (!part.IsOpening || !(part.Hole is SectionHole hole) || hole.IsEmpty || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            double zoom = hole.Zoom > 0 ? hole.Zoom : 1, height = frame.Height / zoom, wall = frame.Width / zoom;
            string view = part.IsCut ? DoorViewKind.Section : DoorViewKind.Elevation;
            DoorSample? sample = Usable(hole.Sample, view) ? hole.Sample : null;
            if (height <= SectionShapes.Tol || wall <= SectionShapes.Tol)
            {
                return null;
            }

            SectionPose At(double offset) => new SectionPose(frame.ToWorld(new Vector2(offset, 0)), frame.X * zoom, frame.Y * zoom);
            if (!part.IsCut)
            {
                return sample is null ? null : new SectionBody(view, sample, wall, height, 0, At(0), hole.IsWindow, null);
            }

            double core0 = hole.Bed?.Core0 ?? 0, core1 = hole.Bed?.Core1 ?? frame.Width, depth;
            List<(List<Vector2>, bool)>? lines = null;
            if (sample is null)
            {
                List<List<Vector2>> shapes = RoomDeployRules.CutOpeningShapes(core0 / zoom, core1 / zoom, 0, height, hole.IsWindow).Select(s => s.Rect).ToList();
                if (shapes.Count == 0)
                {
                    return null;
                }

                double from = shapes.SelectMany(s => s).Min(p => p.X);
                depth = shapes.SelectMany(s => s).Max(p => p.X) - from;
                lines = shapes.Select(s => (s.Select(p => new Vector2(p.X - from, p.Y)).ToList(), s.Count > 2)).ToList();
            }
            else
            {
                depth = Math.Abs(sample.Width - wall) <= Tolerance.Draft ? wall : sample.Width; // khuôn lệch bề dày tường vài mm → vừa khít, như hình triển khai
            }

            double place = hole.Offset ?? (sample is null && part.Align == 0
                ? core0 + ((core1 - core0 - (depth * zoom)) / 2) // hình mặc định đứng giữa LÕI tường
                : DoorSamples.DepthOffset(PlacementOf(part.Align), wall, depth) * zoom);
            return new SectionBody(view, sample, depth, height, place, At(place), hole.IsWindow, lines);
        }

        /// <summary>Nét của thân trong hệ trục riêng — hình rê, hình trên bảng nhỏ, block mặc định. Mẫu: hatch và chữ chỉ có trong block thật.</summary>
        public List<(List<Vector2> Points, bool Closed)> Lines()
        {
            if (Sample is null)
            {
                return _default ?? new List<(List<Vector2>, bool)>();
            }

            return DoorSamples.Fit(Sample, Width, Height, View == DoorViewKind.Section ? Width : (double?)null).Where(s => !s.IsHatch && !s.IsText)
                .SelectMany(s => s.Points().Select(l => (DoorSamples.Flatten(l, s.Closed), s.Closed))).Where(l => l.Item1.Count >= 2).ToList();
        }

        /// <summary>
        /// Người dùng dời / xoay / lật / co giãn RIÊNG thân cửa → cả ô cửa đi theo. Thân còn nằm trong bề dày tường thì ô chỉ chạy dọc tường, phần lệch ngang thành <see cref="SectionHole.Offset"/>; ra
        /// khỏi tường, bị xoay thì ô theo nguyên thế mới. Mặt cắt: kéo to thân = đổi cao ô (bề dày là của tường); mặt đứng: đổi cả rộng lẫn cao.
        /// </summary>
        /// <param name="was">Thế đứng bản chèn lúc tool đặt.</param>
        /// <param name="now">Thế đứng bây giờ.</param>
        /// <returns>null khi ô không có thân.</returns>
        public static (SectionPart Part, List<Vector2> Outline)? Follow(SectionPart part, IReadOnlyList<Vector2> outline, SectionPose was, SectionPose now)
        {
            if (was is null)
            {
                throw new ArgumentNullException(nameof(was));
            }

            if (now is null)
            {
                throw new ArgumentNullException(nameof(now));
            }

            if (!(Of(part, outline) is SectionBody body) || !(SectionFrame.Of(outline) is SectionFrame frame))
            {
                return null;
            }

            SectionPart after = part.Clone();
            Vector2 at = now.Carry(was, body.Pose.Origin), x = now.CarryWay(was, body.Pose.X), y = now.CarryWay(was, body.Pose.Y);
            Vector2 right = x.Normalized(), up = y.Normalized();
            double height = frame.Height * y.Length / body.Pose.Y.Length;
            if (!SectionShapes.IsRect(outline))
            {
                return (after, outline.Select(p => now.Carry(was, p)).ToList()); // hình tự do: đi nguyên dáng
            }

            if (!part.IsCut)
            {
                return (after, Box(at, right * (frame.Width * x.Length / body.Pose.X.Length), up * height));
            }

            Vector2 centre = at + (x * (body.Width / 2));
            double middle = frame.ToLocal(centre).X, way = right.Dot(frame.X), half = body.Width * body.Pose.X.Length / 2;
            if (part.Hole!.Bed is null || Math.Abs(way) < 0.9999 || middle < -SectionShapes.Tol || middle > frame.Width + SectionShapes.Tol)
            {
                // Ngoài tường không còn lớp vữa hai bên dày mỏng khác nhau: thân đứng đúng chỗ vừa thả, nét bao chia lại quanh nó.
                SectionPart alone = part.Clone();
                alone.Hole!.Bed = null;
                double before = Of(alone, SectionShapes.Rect(0, frame.Width, 0, frame.Height))?.Offset ?? body.Offset;
                return (after, Box(centre - (right * (before + half)), right * frame.Width, up * height)); // phóng to: bề dày thân không đổi, tim giữ
            }

            bool same = way > 0;
            double low = frame.ToLocal(at).Y, high = low + (Math.Sign(up.Dot(frame.Y)) * height), near = same ? 0 : frame.Width, far = same ? frame.Width : 0;
            List<Vector2> next = frame.ToWorld(new[] { new Vector2(near, low), new Vector2(far, low), new Vector2(far, high), new Vector2(near, high) });
            double offset = (same ? middle : frame.Width - middle) - half;
            after.Hole!.Offset = null;
            double placed = Of(after, next)?.Offset ?? offset;
            after.Hole.Offset = Math.Abs(offset - placed) <= Snap ? (double?)null : Math.Round(offset, 1);
            return (after, next);
        }

        /// <summary>Cách canh trên bảng nhỏ (−1 sát phía mở, 0 giữa, +1 sát phía kia) ↔ vị trí trong tường của kiểu cửa.</summary>
        public static string PlacementOf(int align) => align < 0 ? DoorDepthPlacement.Open : align > 0 ? DoorDepthPlacement.Other : DoorDepthPlacement.Center;

        public static int AlignOf(string? placement) =>
            DoorDepthPlacement.Normalize(placement) == DoorDepthPlacement.Open ? -1 : DoorDepthPlacement.Normalize(placement) == DoorDepthPlacement.Other ? 1 : 0;

        /// <summary>Mẫu dùng được cho mặt này.</summary>
        public static bool Usable(DoorSample? sample, string view) => sample != null && sample.View == view && sample.Width > 1 && sample.Height > 1;

        /// <summary>Vân nội dung của mẫu (rỗng = không có mẫu): hai cửa có cùng mẫu hay không.</summary>
        public static string Print(DoorSample? sample) => sample is null ? string.Empty : Prints.GetValue(sample, s => DeployFingerprint.Hash(JsonCodec.Serialize(s)));

        /// <summary>Mẫu chỉ còn cỡ, không nét — bản sao dữ liệu trong dấu XData (tối đa 16 KB); nét đọc lại được từ block.</summary>
        public static DoorSample? Stub(DoorSample? sample) => sample is null ? null : new DoorSample
        {
            View = sample.View,
            Width = sample.Width,
            Height = sample.Height,
            ForWidth = sample.ForWidth,
            ForHeight = sample.ForHeight,
        };

        private static List<Vector2> Box(Vector2 at, Vector2 across, Vector2 up) => new List<Vector2> { at, at + across, at + across + up, at + up };

        private static string Size(double value) => value.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', '-');
    }
}
