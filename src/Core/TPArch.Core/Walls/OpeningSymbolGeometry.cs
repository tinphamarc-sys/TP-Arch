using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>Cung tròn (radian, đi ngược chiều kim đồng hồ từ StartAngle tới EndAngle).</summary>
    public sealed class ArcData
    {
        public ArcData(Vector2 center, double radius, double startAngle, double endAngle)
        {
            Center = center;
            Radius = radius;
            StartAngle = startAngle;
            EndAngle = endAngle;
        }

        public Vector2 Center { get; }

        public double Radius { get; }

        public double StartAngle { get; }

        public double EndAngle { get; }
    }

    /// <summary>
    /// Vị trí chèn block tự vẽ của cửa (quy ước block: gốc = mép ô cửa phía bản lề trên mặt tường phía cửa mở;
    /// trục X dọc tường về phía mép kia; trục Y vuông góc ra phía cửa mở). Spec door-library.md.
    /// </summary>
    public sealed class BlockPlacement
    {
        public BlockPlacement(string name, Vector2 origin, double rotation, double scale, bool mirror)
        {
            Name = name;
            Origin = origin;
            Rotation = rotation;
            Scale = scale;
            Mirror = mirror;
        }

        public string Name { get; }

        public Vector2 Origin { get; }

        /// <summary>Góc trục X của block (radian).</summary>
        public double Rotation { get; }

        /// <summary>Hệ số co giãn đều = B / bề rộng gốc của block.</summary>
        public double Scale { get; }

        /// <summary>Lật trục Y (cửa mở về phía tay phải của trục X).</summary>
        public bool Mirror { get; }
    }

    /// <summary>Nét ký hiệu của một ô cửa.</summary>
    public sealed class OpeningSymbol
    {
        public OpeningSymbol(string openingId, string symbol)
        {
            OpeningId = openingId;
            Symbol = symbol;
        }

        public string OpeningId { get; }

        public string Symbol { get; }

        public List<Segment2> Lines { get; } = new List<Segment2>();

        public List<ArcData> Arcs { get; } = new List<ArcData>();

        /// <summary>Chỉ số trong <see cref="Lines"/> là nét ĐỨT (nét khuất của mẫu — vd. cung mở cửa nét đứt của block đối tác; 10/12: "giống cửa trong bảng thống kê cửa").</summary>
        public HashSet<int> HiddenLines { get; } = new HashSet<int>();

        /// <summary>Chỉ số trong <see cref="Arcs"/> là nét ĐỨT (như <see cref="HiddenLines"/>).</summary>
        public HashSet<int> HiddenArcs { get; } = new HashSet<int>();

        /// <summary>Khác null khi cửa dùng block tự vẽ: lớp vẽ chèn block thay cho Lines / Arcs (Lines / Arcs = hình dự phòng).</summary>
        public BlockPlacement? Block { get; set; }

        /// <summary>
        /// Khung mẫu mặt bằng của ô cửa (toạ độ bản vẽ — gốc = góc bản lề trên mặt tường phía mở, X dọc ô cửa, Y ra phía mở; 14/12): đọc ngược nét trong block cửa sửa bằng BEDIT thành
        /// mẫu mặt bằng của mã (<see cref="DoorSamples.FromPlanBlock"/>). Null = lỗ trống / block thư viện (không đọc ngược).
        /// </summary>
        public DoorPlanFrame? PlanFrame { get; set; }

        /// <summary>Khoảng cả hình đã lùi vào tường khi vẽ (mm — <see cref="DoorSamples.PlanShift"/> của mẫu, hoặc chỗ dời tay của ký hiệu tham số).</summary>
        public double PlanShift { get; set; }
    }

    /// <summary>Vẽ ký hiệu cửa trên mặt bằng theo kiểu + chi tiết (spec opening.md mục "Vẽ", door-library.md).</summary>
    public static class OpeningSymbolGeometry
    {
        /// <param name="t0">Vị trí mép ô cửa phía điểm đầu, tính trong đoạn <paramref name="segment"/>.</param>
        /// <param name="leftFace">Khoảng dời tới mặt trái tường (dương).</param>
        /// <param name="rightFace">Khoảng dời tới mặt phải tường (âm).</param>
        public static OpeningSymbol Build(
            WallPathFrame frame, int segment, double t0, double t1, double leftFace, double rightFace, WallOpening opening, string symbol)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            OpeningStyle style = (opening.Style ?? new OpeningStyle()).Clone().Normalize();
            var result = new OpeningSymbol(opening.Id, symbol);
            double mid = (leftFace + rightFace) / 2;
            double thickness = leftFace - rightFace;
            Vector2 P(double t, double offset) => frame.PointAt(segment, t, offset);
            void Line(double ta, double oa, double tb, double ob) => result.Lines.Add(new Segment2(P(ta, oa), P(tb, ob)));

            // Mẫu MẶT BẰNG người dùng chọn (spec walls/door-views.md): thay ký hiệu tham số + block tự vẽ; giãn theo ô cửa, khung đặt như block tự vẽ (PlaceBlock).
            if (symbol != DoorSymbol.Hole && style.Sample(DoorViewKind.Plan) is DoorSample sample && sample.Width > 1)
            {
                AddSample(result, frame, segment, t0, t1, leftFace, rightFace, opening, style, sample);
                return result;
            }

            if (symbol != DoorSymbol.Hole && !style.HasBlock)
            {
                result.PlanFrame = PlanFrameOf(frame, segment, t0, t1, leftFace, rightFace, opening); // ký hiệu tham số: sửa BEDIT → thành mẫu (14/12)
                result.PlanShift = opening.Depth ?? 0;
            }

            // Ký hiệu tham số / block tự vẽ choán đủ bề dày tường (khuôn hai má) → nút vị trí không dời được; người dùng DỜI TAY (WallOpening.Depth, 10/12) → cả ký hiệu dời theo.
            if (opening.Depth is double hand && Math.Abs(hand) > 1e-9)
            {
                double inward = opening.Swing != OpeningSwing.Right ? hand : -hand;
                leftFace -= inward;
                rightFace -= inward;
                mid -= inward;
            }

            // Khuôn cửa ở hai má (bỏ qua nếu khuôn chiếm quá 40% ô cửa hoặc là lỗ thủng).
            double fw = symbol == DoorSymbol.Hole || style.FrameWidth * 2 > (t1 - t0) * 0.8 ? 0 : style.FrameWidth;
            if (fw > 0)
            {
                Line(t0, leftFace, t0 + fw, leftFace);
                Line(t0 + fw, leftFace, t0 + fw, rightFace);
                Line(t0, rightFace, t0 + fw, rightFace);
                Line(t1, leftFace, t1 - fw, leftFace);
                Line(t1 - fw, leftFace, t1 - fw, rightFace);
                Line(t1, rightFace, t1 - fw, rightFace);
            }

            double a0 = t0 + fw;
            double a1 = t1 - fw;
            double width = a1 - a0;
            bool hingeAtStart = opening.Hinge != OpeningHinge.End;
            var leaf = new LeafStyle(style.SwingAngle, style.LeafThickness);

            switch (symbol)
            {
                case DoorSymbol.Window:
                    Line(a0, leftFace, a1, leftFace);
                    Line(a0, mid, a1, mid);
                    Line(a0, rightFace, a1, rightFace);
                    break;

                case DoorSymbol.Glass:
                    double gap = Math.Min(thickness * 0.15, 20);
                    Line(a0, mid + gap, a1, mid + gap);
                    Line(a0, mid - gap, a1, mid - gap);
                    break;

                case DoorSymbol.Hole:
                    Line(t0, leftFace, t1, rightFace);
                    Line(t0, rightFace, t1, leftFace);
                    break;

                case DoorSymbol.Sliding:
                    double offset = thickness * 0.2;
                    double panel = width * 0.55;
                    Line(a0, mid + offset, a0 + panel, mid + offset);
                    Line(a1 - panel, mid - offset, a1, mid - offset);
                    break;

                case DoorSymbol.Door4:
                    // Hai bộ cửa xếp: mỗi bên 2 cánh rộng B/4.
                    AddLeaf(result, frame, segment, a0, +1, width / 4, opening.Swing, leftFace, rightFace, leaf);
                    AddLeaf(result, frame, segment, a0 + (width / 4), +1, width / 4, opening.Swing, leftFace, rightFace, leaf);
                    AddLeaf(result, frame, segment, a1, -1, width / 4, opening.Swing, leftFace, rightFace, leaf);
                    AddLeaf(result, frame, segment, a1 - (width / 4), -1, width / 4, opening.Swing, leftFace, rightFace, leaf);
                    break;

                case DoorSymbol.Door2:
                    // Cánh phía bản lề rộng LeafRatio × B (cửa lệch cánh: mẹ / con).
                    double startLeaf = width * (hingeAtStart ? style.LeafRatio : 1 - style.LeafRatio);
                    AddLeaf(result, frame, segment, a0, +1, startLeaf, opening.Swing, leftFace, rightFace, leaf);
                    AddLeaf(result, frame, segment, a1, -1, width - startLeaf, opening.Swing, leftFace, rightFace, leaf);
                    break;

                default: // door1
                    AddLeaf(result, frame, segment, hingeAtStart ? a0 : a1, hingeAtStart ? +1 : -1, width, opening.Swing, leftFace, rightFace, leaf);
                    break;
            }

            if (style.HasBlock)
            {
                result.Block = PlaceBlock(frame, segment, t0, t1, leftFace, rightFace, opening, style);
            }

            return result;
        }

        /// <summary>Nét mẫu mặt bằng (đã giãn, vị trí trong tường theo mẫu) đưa về toạ độ bản vẽ: đoạn thẳng → Lines, cạnh cong → Arcs (ngược chiều kim đồng hồ). Hatch không vẽ ở ký hiệu.</summary>
        private static void AddSample(OpeningSymbol result, WallPathFrame frame, int segment, double t0, double t1, double leftFace, double rightFace, WallOpening opening,
            OpeningStyle style, DoorSample sample)
        {
            DoorPlanFrame place = PlanFrameOf(frame, segment, t0, t1, leftFace, rightFace, opening);
            double flip = place.Mirrored ? -1 : 1;
            result.PlanFrame = place;
            result.PlanShift = DoorSamples.PlanShift(DoorSamples.Fit(sample, place.Width, 0), place.Thickness, style.DepthPlacement, opening.Depth);
            foreach (DoorSampleShape shape in DoorSamples.PlanShapes(sample, place, style.DepthPlacement, opening.Depth).Where(x => !x.IsHatch))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    int n = loop.Count;
                    for (int i = 0; i + 1 < n || (shape.Closed && i < n && n > 2); i++)
                    {
                        Vector2 a = place.Map(loop[i].Point);
                        Vector2 b = place.Map(loop[(i + 1) % n].Point);
                        if (a.DistanceTo(b) < Tolerance.Length)
                        {
                            continue;
                        }

                        if (DoorSamples.ArcOf(a, b, loop[i].Bulge * flip) is Curve2 arc)
                        {
                            if (shape.Hidden)
                            {
                                result.HiddenArcs.Add(result.Arcs.Count);
                            }

                            result.Arcs.Add(new ArcData(arc.Center, arc.Radius, arc.StartAngle, arc.StartAngle + arc.Sweep));
                        }
                        else
                        {
                            if (shape.Hidden)
                            {
                                result.HiddenLines.Add(result.Lines.Count);
                            }

                            result.Lines.Add(new Segment2(a, b));
                        }
                    }
                }
            }
        }

        /// <summary>Khung mẫu mặt bằng của ô cửa (gốc = góc bản lề trên mặt tường phía mở, X dọc ô cửa về má kia, Y ra phía mở) — toạ độ bản vẽ.</summary>
        public static DoorPlanFrame PlanFrameOf(WallPathFrame frame, int segment, double t0, double t1, double leftFace, double rightFace, WallOpening opening)
        {
            if (frame is null || opening is null)
            {
                throw new ArgumentNullException(frame is null ? nameof(frame) : nameof(opening));
            }

            bool hingeAtStart = opening.Hinge != OpeningHinge.End;
            bool toLeft = opening.Swing != OpeningSwing.Right;
            return new DoorPlanFrame(frame.PointAt(segment, hingeAtStart ? t0 : t1, toLeft ? leftFace : rightFace), frame.Direction(segment) * (hingeAtStart ? 1 : -1),
                frame.Normal(segment) * (toLeft ? 1 : -1), t1 - t0, leftFace - rightFace);
        }

        /// <summary>Vị trí chèn block theo quy ước (xem <see cref="BlockPlacement"/>).</summary>
        public static BlockPlacement PlaceBlock(
            WallPathFrame frame, int segment, double t0, double t1, double leftFace, double rightFace, WallOpening opening, OpeningStyle style)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            bool hingeAtStart = opening.Hinge != OpeningHinge.End;
            bool toLeft = opening.Swing != OpeningSwing.Right;
            Vector2 origin = frame.PointAt(segment, hingeAtStart ? t0 : t1, toLeft ? leftFace : rightFace);
            Vector2 xAxis = frame.Direction(segment) * (hingeAtStart ? 1 : -1);
            Vector2 yAxis = frame.Normal(segment) * (toLeft ? 1 : -1);
            bool mirror = xAxis.Cross(yAxis) < 0;
            // Block động có tham số rộng (I8a): rộng đặt bằng tham số, không co giãn reference.
            double scale = DynamicDoors.ScalesByParameter(style) ? 1 : style.BlockBaseWidth > 0 ? (t1 - t0) / style.BlockBaseWidth : 1;
            return new BlockPlacement(style.BlockName, origin, Math.Atan2(xAxis.Y, xAxis.X), scale, mirror);
        }

        private readonly struct LeafStyle
        {
            public LeafStyle(double angleDegrees, double thickness)
            {
                Angle = angleDegrees * Math.PI / 180;
                Thickness = thickness;
            }

            public double Angle { get; }

            public double Thickness { get; }
        }

        /// <summary>Một cánh cửa: nét cánh (hoặc hình chữ nhật nếu có bề dày) ở góc mở + cung quét.</summary>
        /// <param name="along">+1: cánh đóng nằm về phía điểm cuối tường; -1: về phía điểm đầu.</param>
        private static void AddLeaf(
            OpeningSymbol result, WallPathFrame frame, int segment, double hingeT, int along, double leafLength, string swing,
            double leftFace, double rightFace, LeafStyle style)
        {
            if (leafLength <= 1e-9)
            {
                return;
            }

            bool toLeft = swing != OpeningSwing.Right;
            double face = toLeft ? leftFace : rightFace;
            Vector2 hinge = frame.PointAt(segment, hingeT, face);
            Vector2 closedDir = frame.Direction(segment) * along;
            Vector2 openDir = frame.Normal(segment) * (toLeft ? 1 : -1);
            double sign = closedDir.Cross(openDir) > 0 ? 1 : -1;

            double a = Math.Atan2(closedDir.Y, closedDir.X);
            double leafAngle = a + (sign * style.Angle);
            var leafDir = new Vector2(Math.Cos(leafAngle), Math.Sin(leafAngle));
            Vector2 tip = hinge + (leafDir * leafLength);

            if (style.Thickness > 0)
            {
                // Bề dày cánh nằm phía trong cung (về phía vị trí đóng).
                Vector2 side = Rotate(leafDir, -sign * Math.PI / 2) * style.Thickness;
                result.Lines.Add(new Segment2(hinge, tip));
                result.Lines.Add(new Segment2(tip, tip + side));
                result.Lines.Add(new Segment2(tip + side, hinge + side));
                result.Lines.Add(new Segment2(hinge + side, hinge));
            }
            else
            {
                result.Lines.Add(new Segment2(hinge, tip));
            }

            result.Arcs.Add(sign > 0 ? new ArcData(hinge, leafLength, a, leafAngle) : new ArcData(hinge, leafLength, leafAngle, a));
        }

        private static Vector2 Rotate(Vector2 v, double angle) =>
            new Vector2((v.X * Math.Cos(angle)) - (v.Y * Math.Sin(angle)), (v.X * Math.Sin(angle)) + (v.Y * Math.Cos(angle)));
    }
}
