using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Chỗ giao của một tường với tường khác (spec docs/specs/walls/wall-joins.md). Do <see cref="WallJoiner"/> tính, lưu trong
    /// tường để mỗi tường tự vẽ đủ. Station tính dọc đường vẽ của chính tường này.
    /// </summary>
    [DataContract]
    public sealed class WallJoins
    {
        public WallJoins()
        {
            SetDefaults();
        }

        [DataMember(Name = "start", Order = 1, EmitDefaultValue = false)]
        public EndJoin? Start { get; set; }

        [DataMember(Name = "end", Order = 2, EmitDefaultValue = false)]
        public EndJoin? End { get; set; }

        [DataMember(Name = "gaps", Order = 3)]
        public List<LineGap> Gaps { get; set; } = null!;

        [DataMember(Name = "hatchGaps", Order = 4)]
        public List<HatchGap> HatchGaps { get; set; } = null!;

        public bool IsEmpty => Start is null && End is null && Gaps.Count == 0 && HatchGaps.Count == 0;

        /// <summary>Id các tường đang nối với tường này.</summary>
        public IEnumerable<string> Partners =>
            new[] { Start?.OtherId, End?.OtherId }
                .Concat(Gaps.Select(g => g.OtherId))
                .Concat(HatchGaps.Select(g => g.OtherId))
                .Where(id => !string.IsNullOrEmpty(id))
                .Select(id => id!)
                .Distinct();

        public WallJoins Clone() => new WallJoins
        {
            Start = Start?.Clone(),
            End = End?.Clone(),
            Gaps = Gaps.Select(g => g.Clone()).ToList(),
            HatchGaps = HatchGaps.Select(g => g.Clone()).ToList(),
        };

        /// <summary>So sánh nội dung (sai số 0,01 mm) — để chỉ vẽ lại tường có thay đổi.</summary>
        public bool SameAs(WallJoins other)
        {
            if (other is null)
            {
                return false;
            }

            return EndJoin.Same(Start, other.Start)
                && EndJoin.Same(End, other.End)
                && Gaps.Count == other.Gaps.Count
                && Gaps.Zip(other.Gaps, (a, b) => a.SameAs(b)).All(x => x)
                && HatchGaps.Count == other.HatchGaps.Count
                && HatchGaps.Zip(other.HatchGaps, (a, b) => a.SameAs(b)).All(x => x);
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Gaps = (Gaps ?? new List<LineGap>()).Where(g => g != null && LineKind.IsValid(g.Line)).ToList();
            HatchGaps = (HatchGaps ?? new List<HatchGap>()).Where(g => g != null).ToList();
            if (Start != null && !EndJoinKind.IsValid(Start.Kind))
            {
                Start = null;
            }

            if (End != null && !EndJoinKind.IsValid(End.Kind))
            {
                End = null;
            }
        }

        private void SetDefaults()
        {
            Start = null;
            End = null;
            Gaps = new List<LineGap>();
            HatchGaps = new List<HatchGap>();
        }
    }

    /// <summary>Kiểu đầu nối.</summary>
    public static class EndJoinKind
    {
        /// <summary>Thân phụ (T, hoặc tường phụ của góc L): cắt / kéo tới mặt gần tường kia, không vẽ nắp.</summary>
        public const string Stem = "stem";

        /// <summary>Tường chính của góc L: kéo tới mặt xa tường kia, có nắp (mặt ngoài góc).</summary>
        public const string Extend = "extend";

        /// <summary>Nối thẳng hai đầu đối diện cùng dày: cắt tại đường giữa, không vẽ nắp.</summary>
        public const string Butt = "butt";

        public static bool IsValid(string? kind) => kind == Stem || kind == Extend || kind == Butt;

        public static bool HasCap(string? kind) => kind != Stem && kind != Butt;
    }

    /// <summary>Tên các nét của tường dùng trong <see cref="LineGap"/>.</summary>
    public static class LineKind
    {
        public const string Left = "left";
        public const string Right = "right";
        public const string LeftFinish = "leftFinish";
        public const string RightFinish = "rightFinish";

        public static bool IsValid(string? line) => line == Left || line == Right || line == LeftFinish || line == RightFinish;

        public static bool IsFinish(string line) => line == LeftFinish || line == RightFinish;
    }

    /// <summary>Đường thẳng vô hạn: điểm + hướng.</summary>
    [DataContract]
    public sealed class JoinLine
    {
        public JoinLine()
        {
        }

        public JoinLine(Vector2 point, Vector2 direction)
        {
            X = point.X;
            Y = point.Y;
            Dx = direction.X;
            Dy = direction.Y;
        }

        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }

        [DataMember(Name = "dx", Order = 3)]
        public double Dx { get; set; }

        [DataMember(Name = "dy", Order = 4)]
        public double Dy { get; set; }

        public Vector2 Point => new Vector2(X, Y);

        public Vector2 Direction => new Vector2(Dx, Dy);

        public JoinLine Clone() => (JoinLine)MemberwiseClone();

        public JoinLine Transform(Func<Vector2, Vector2> map)
        {
            Vector2 a = map(Point);
            Vector2 way = map(Point + Direction) - a;
            double ratio = Direction.Length > 0 ? way.Length / Direction.Length : 1;
            return new JoinLine(a, Math.Abs(ratio - 1) > 1e-6 && ratio > 0 ? way * (1 / ratio) : way); // SCALE: hướng vẫn dài như cũ
        }

        public bool SameAs(JoinLine? other) =>
            other != null
            && Math.Abs(X - other.X) < 0.01 && Math.Abs(Y - other.Y) < 0.01
            && Math.Abs(Dx - other.Dx) < 1e-6 && Math.Abs(Dy - other.Dy) < 1e-6;
    }

    /// <summary>Một đầu tường hở đã nối với tường khác.</summary>
    [DataContract]
    public sealed class EndJoin
    {
        [DataMember(Name = "kind", Order = 1)]
        public string Kind { get; set; } = EndJoinKind.Stem;

        [DataMember(Name = "otherId", Order = 2)]
        public string OtherId { get; set; } = string.Empty;

        /// <summary>Đường mép kết cấu kéo / cắt tới.</summary>
        [DataMember(Name = "cut", Order = 3)]
        public JoinLine Cut { get; set; } = new JoinLine();

        /// <summary>Đường nét trát kéo / cắt tới.</summary>
        [DataMember(Name = "finishCut", Order = 4)]
        public JoinLine FinishCut { get; set; } = new JoinLine();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Kind = EndJoinKind.Stem;
            OtherId = string.Empty;
            Cut = new JoinLine();
            FinishCut = new JoinLine();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            OtherId ??= string.Empty;
            Cut ??= new JoinLine();
            FinishCut ??= Cut.Clone();
        }

        public EndJoin Clone() => new EndJoin
        {
            Kind = Kind,
            OtherId = OtherId,
            Cut = Cut.Clone(),
            FinishCut = FinishCut.Clone(),
        };

        public static bool Same(EndJoin? a, EndJoin? b)
        {
            if (a is null || b is null)
            {
                return a is null && b is null;
            }

            return a.Kind == b.Kind && a.OtherId == b.OtherId && a.Cut.SameAs(b.Cut) && a.FinishCut.SameAs(b.FinishCut);
        }
    }

    /// <summary>Khoảng không vẽ của một nét (chỗ tường khác chạm / cắt qua).</summary>
    [DataContract]
    public sealed class LineGap
    {
        [DataMember(Name = "line", Order = 1)]
        public string Line { get; set; } = LineKind.Left;

        [DataMember(Name = "from", Order = 2)]
        public double From { get; set; }

        [DataMember(Name = "to", Order = 3)]
        public double To { get; set; }

        [DataMember(Name = "otherId", Order = 4)]
        public string OtherId { get; set; } = string.Empty;

        public LineGap Clone() => (LineGap)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Line = LineKind.Left;
            OtherId = string.Empty;
        }

        public bool SameAs(LineGap other) =>
            other != null && Line == other.Line && OtherId == other.OtherId
            && Math.Abs(From - other.From) < 0.01 && Math.Abs(To - other.To) < 0.01;
    }

    /// <summary>Vùng bỏ hatch (tường phụ ở chỗ giao X): biên riêng cho mặt trái và mặt phải (station).</summary>
    [DataContract]
    public sealed class HatchGap
    {
        [DataMember(Name = "leftFrom", Order = 1)]
        public double LeftFrom { get; set; }

        [DataMember(Name = "leftTo", Order = 2)]
        public double LeftTo { get; set; }

        [DataMember(Name = "rightFrom", Order = 3)]
        public double RightFrom { get; set; }

        [DataMember(Name = "rightTo", Order = 4)]
        public double RightTo { get; set; }

        [DataMember(Name = "otherId", Order = 5)]
        public string OtherId { get; set; } = string.Empty;

        /// <summary>Bề rộng trung bình (để trừ chiều dài tim khi tính khối lượng).</summary>
        public double MeanLength => ((LeftTo - LeftFrom) + (RightTo - RightFrom)) / 2;

        public HatchGap Clone() => (HatchGap)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => OtherId = string.Empty;

        public bool SameAs(HatchGap other) =>
            other != null && OtherId == other.OtherId
            && Math.Abs(LeftFrom - other.LeftFrom) < 0.01 && Math.Abs(LeftTo - other.LeftTo) < 0.01
            && Math.Abs(RightFrom - other.RightFrom) < 0.01 && Math.Abs(RightTo - other.RightTo) < 0.01;
    }
}
