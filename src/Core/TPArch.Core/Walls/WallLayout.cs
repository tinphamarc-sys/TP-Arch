using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Các đường song song của một tường (mép trái / phải, nét trát) + nơi mỗi đường bắt đầu / kết thúc sau khi nối
    /// (spec wall-joins.md). Dùng chung cho vẽ (WallGeometry), nách cửa, khối lượng và bộ tính giao.
    /// Khoảng dời: dương = sang trái đường vẽ, âm = sang phải.
    /// </summary>
    public sealed class WallLayout
    {
        /// <summary>Kéo dài / cắt đầu tối đa (× bề dày + 1000 mm) — vượt quá coi như dữ liệu nối hỏng, bỏ qua.</summary>
        private const double MaxEndShiftFactor = 20;

        private readonly EndJoin? _start;
        private readonly EndJoin? _end;

        /// <param name="useJoins">false = bỏ qua dữ liệu nối (bộ tính giao dùng hình gốc).</param>
        public WallLayout(Wall wall, bool useJoins = true)
        {
            Wall = wall ?? throw new ArgumentNullException(nameof(wall));
            Path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            Frame = new WallPathFrame(Path, wall.Closed);
            Thickness = wall.Thickness;
            LeftFace = wall.LeftFaceOffset;
            RightFace = LeftFace - wall.Thickness;
            HasLeftFinish = wall.Finishes.Left.IsApplied && wall.Finishes.Left.Thickness > 0;
            HasRightFinish = wall.Finishes.Right.IsApplied && wall.Finishes.Right.Thickness > 0;
            LeftFinish = HasLeftFinish ? LeftFace + wall.Finishes.Left.Thickness : LeftFace;
            RightFinish = HasRightFinish ? RightFace - wall.Finishes.Right.Thickness : RightFace;
            EndCoat = Math.Max(HasLeftFinish ? wall.Finishes.Left.Thickness : 0, HasRightFinish ? wall.Finishes.Right.Thickness : 0);
            MaxMiter = WallGeometry.MiterLimitFactor * Math.Max(
                wall.Thickness, wall.Finishes.Left.Thickness + wall.Finishes.Right.Thickness + wall.Thickness);

            if (useJoins && !wall.Closed && wall.Joins != null && !wall.NoJoin)
            {
                _start = Valid(wall.Joins.Start, atStart: true);
                _end = Valid(wall.Joins.End, atStart: false);
            }
        }

        public Wall Wall { get; }

        public List<Vector2> Path { get; }

        public WallPathFrame Frame { get; }

        public bool Closed => Wall.Closed;

        public double Thickness { get; }

        /// <summary>Khoảng dời mặt trái (mép kết cấu).</summary>
        public double LeftFace { get; }

        /// <summary>Khoảng dời mặt phải (âm hoặc 0).</summary>
        public double RightFace { get; }

        /// <summary>Khoảng dời nét trát trái; không trát = <see cref="LeftFace"/>.</summary>
        public double LeftFinish { get; }

        public double RightFinish { get; }

        public bool HasLeftFinish { get; }

        public bool HasRightFinish { get; }

        /// <summary>Tim thật của thân tường (giữa hai mặt).</summary>
        public double Center => (LeftFace + RightFace) / 2;

        public double MaxMiter { get; }

        /// <summary>
        /// Lớp trát bọc đầu tường HỞ (đầu không nối): dày = lớp trát dày nhất của hai mặt; 0 = không trát. Nét trát kéo qua đầu lõi đúng bề dày này
        /// rồi nối hai mặt bằng nắp trát (người dùng báo 27/10: đầu tường hở phải có lớp vữa kết thúc).
        /// </summary>
        public double EndCoat { get; }

        /// <summary>Lớp vữa bọc ở điểm đầu (<paramref name="atStart"/>) / điểm cuối: <see cref="EndCoat"/>, hoặc 0 nếu đầu đó tắt bọc (<see cref="Wall.NoStartCoat"/>).</summary>
        /// <summary>
        /// Hình bo góc đặc (<see cref="Wall.FillAt"/>) ở một đầu đã nối kiểu thân phụ: góc giữa mặt <paramref name="left"/> của tường này và mặt tường kia
        /// (đường cắt của chỗ nối). <paramref name="finish"/> = nét trát (bán kính trừ lớp trát mặt đó; mặt không trát → null). Null nếu không có bo / không nối.
        /// Xây rỗng (<see cref="CornerFill.Hollow"/>) chỉ ở nét lõi: hình có mép trong của vỏ.
        /// </summary>
        public CornerFillShape? FillShape(bool atStart, bool left, bool finish)
        {
            CornerFill? fill = Closed ? null : Wall.FillAt(atStart, left);
            EndJoin? join = atStart ? _start : _end;
            if (fill is null || join is null || join.Kind != EndJoinKind.Stem)
            {
                return null;
            }

            double side = left ? 1 : -1;
            if (finish && !HasFinishOn(side))
            {
                return null;
            }

            double offset = FaceOn(side, finish);
            double station = atStart ? StartStation(offset, finish) : EndStation(offset, finish);
            Vector2 corner = PointAtStation(station, offset);
            int segment = atStart ? 0 : LastSegment;
            Vector2 along = atStart ? Frame.Direction(0) : Frame.Direction(LastSegment) * -1;
            JoinLine cut = finish ? join.FinishCut : join.Cut;
            Vector2 other = cut.Direction;
            if (other.Dot(Frame.Normal(segment)) * side < 0)
            {
                other *= -1;
            }

            double coat = finish ? (left ? Wall.Finishes.Left.Thickness : Wall.Finishes.Right.Thickness) : 0;
            double radius = fill.Chamfer ? fill.Radius : Math.Max(fill.Radius - coat, 1);
            return CornerFillGeometry.Compute(corner, along, other, radius, fill.Chamfer, finish ? 0 : fill.ShellFor(Wall.Thickness));
        }

        /// <summary>Lớp vữa bọc má cửa: <see cref="EndCoat"/>, 0 nếu cửa tắt bọc (<see cref="WallOpening.NoJambCoat"/>) hoặc tường không trát.</summary>
        public double JambCoat(WallOpening opening) => opening is null || opening.NoJambCoat ? 0 : EndCoat;

        public double CoatAt(bool atStart) => (atStart ? Wall.NoStartCoat : Wall.NoEndCoat) ? 0 : EndCoat;

        public EndJoin? JoinAtStart => _start;

        public EndJoin? JoinAtEnd => _end;

        public int LastSegment => Frame.Segments.Count - 1;

        /// <summary>Khoảng dời của một nét theo tên (LineKind).</summary>
        public double OffsetOf(string line)
        {
            switch (line)
            {
                case LineKind.Right:
                    return RightFace;
                case LineKind.LeftFinish:
                    return LeftFinish;
                case LineKind.RightFinish:
                    return RightFinish;
                default:
                    return LeftFace;
            }
        }

        /// <summary>Khoảng dời mặt (kết cấu hoặc trát) phía <paramref name="side"/> (&gt; 0 trái).</summary>
        public double FaceOn(double side, bool finish) =>
            side > 0 ? (finish ? LeftFinish : LeftFace) : (finish ? RightFinish : RightFace);

        public bool HasFinishOn(double side) => side > 0 ? HasLeftFinish : HasRightFinish;

        /// <summary>
        /// Station điểm đầu của đường dời <paramref name="offset"/> (âm = kéo dài ra ngoài điểm đầu). Tường kín = 0. Đầu hở: nét trát kéo ra
        /// <see cref="EndCoat"/> (bọc đầu tường).
        /// </summary>
        public double StartStation(double offset, bool finish) =>
            _start is null ? (finish && !Closed ? -CoatAt(true) : 0) : CutStation(0, offset, finish ? _start.FinishCut : _start.Cut) ?? 0;

        /// <summary>Station điểm cuối của đường dời <paramref name="offset"/> (&gt; tổng chiều dài = kéo dài).</summary>
        public double EndStation(double offset, bool finish)
        {
            if (_end is null)
            {
                return finish && !Closed ? Frame.Total + CoatAt(false) : Frame.Total;
            }

            double? t = CutStation(LastSegment, offset, finish ? _end.FinishCut : _end.Cut);
            return t.HasValue ? Frame.SegmentStart(LastSegment) + t.Value : Frame.Total;
        }

        /// <summary>Đường dời (đỉnh nối vát), hai đầu đã kéo / cắt theo chỗ nối.</summary>
        public List<Vector2> Polyline(double offset, bool finish)
        {
            List<Vector2> points = Polyline2.Offset(Path, Closed, offset, MaxMiter);
            if (!Closed)
            {
                points[0] = EndPoint(offset, finish, atStart: true);
                points[points.Count - 1] = EndPoint(offset, finish, atStart: false);
            }

            return points;
        }

        /// <summary>Đầu / cuối của đường dời ở tường hở, đã kéo / cắt theo chỗ nối.</summary>
        public Vector2 EndPoint(double offset, bool finish, bool atStart) => atStart
            ? Frame.PointAt(0, StartStation(offset, finish), offset)
            : Frame.PointAt(LastSegment, EndStation(offset, finish) - Frame.SegmentStart(LastSegment), offset);

        /// <summary>Điểm trên đường dời tại station (cho phép ngoài [0, L] ở tường hở — đoạn kéo dài).</summary>
        public Vector2 PointAtStation(double station, double offset)
        {
            if (!Closed && station < 0)
            {
                return Frame.PointAt(0, station, offset);
            }

            if (!Closed && station > Frame.Total)
            {
                return Frame.PointAt(LastSegment, station - Frame.SegmentStart(LastSegment), offset);
            }

            Frame.Locate(station, out int segment, out double t);
            return Frame.PointAt(segment, t, offset);
        }

        /// <summary>
        /// t trên đoạn <paramref name="segment"/> nơi đường dời <paramref name="offset"/> cắt đường <paramref name="line"/>;
        /// null nếu song song.
        /// </summary>
        public double? CutStation(int segment, double offset, JoinLine line)
        {
            Segment2 s = Frame.Segments[segment];
            Vector2 u = s.Direction;
            Vector2 v = line.Direction;
            double denominator = u.Cross(v);
            if (Math.Abs(denominator) < 1e-9)
            {
                return null;
            }

            Vector2 origin = s.Start + (Frame.Normal(segment) * offset);
            return (line.Point - origin).Cross(v) / denominator;
        }

        /// <summary>Đầu nối dùng được: đường cắt không song song, mọi nét còn dài &gt; 1 mm, không kéo / cắt quá xa.</summary>
        private EndJoin? Valid(EndJoin? join, bool atStart)
        {
            if (join is null || !EndJoinKind.IsValid(join.Kind) || Frame.Segments.Count == 0)
            {
                return null;
            }

            int segment = atStart ? 0 : LastSegment;
            double length = Frame.Segments[segment].Length;
            double maxShift = (MaxEndShiftFactor * Thickness) + 1000;
            foreach ((double offset, JoinLine line) in new[]
            {
                (LeftFace, join.Cut), (RightFace, join.Cut), (LeftFinish, join.FinishCut), (RightFinish, join.FinishCut),
            })
            {
                double? t = CutStation(segment, offset, line);
                if (!t.HasValue)
                {
                    return null;
                }

                double shift = atStart ? t.Value : t.Value - length;
                bool keepsLength = atStart ? t.Value < length - 1 : t.Value > 1; // cắt không quá đoạn đầu / cuối
                if (Math.Abs(shift) > maxShift || !keepsLength)
                {
                    return null;
                }
            }

            return join;
        }
    }
}
