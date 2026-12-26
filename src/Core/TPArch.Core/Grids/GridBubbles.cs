using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Một luật bóng tên theo phía (<see cref="GridSystem.BubbleSides"/>): đầu trục hướng ra ngoài theo <see cref="Direction"/> (trục song song, trục lẻ) — hoặc
    /// đầu <see cref="End"/> của mọi trục nhóm quạt / cung đồng tâm <see cref="Group"/> — hiện / ẩn bóng.
    /// </summary>
    [DataContract]
    public sealed class GridBubbleSide
    {
        /// <summary>Hướng ra ngoài của đầu trục (radian, toạ độ lưới) — khi <see cref="Group"/> trống.</summary>
        [DataMember(Name = "dir", Order = 1, EmitDefaultValue = false)]
        public double Direction { get; set; }

        /// <summary>Nhóm quạt / cung đồng tâm (đầu trục không cùng hướng): luật theo nhóm + đầu thay vì theo hướng.</summary>
        [DataMember(Name = "group", Order = 2, EmitDefaultValue = false)]
        public string? Group { get; set; }

        /// <summary>Đầu cuối (true) / đầu đầu — chỉ dùng với <see cref="Group"/>.</summary>
        [DataMember(Name = "end", Order = 3, EmitDefaultValue = false)]
        public bool End { get; set; }

        [DataMember(Name = "show", Order = 4)]
        public bool Show { get; set; }

        public GridBubbleSide Clone() => new GridBubbleSide { Direction = Direction, Group = Group, End = End, Show = Show };
    }

    /// <summary>Bóng tên hai đầu của một trục cho mini panel (toạ độ lưới).</summary>
    public sealed class GridBubbleState
    {
        internal GridBubbleState(bool start, bool end, Vector2 startOut, Vector2 endOut, bool own)
        {
            Start = start;
            End = end;
            StartOutward = startOut;
            EndOutward = endOut;
            Own = own;
        }

        /// <summary>Đầu đầu đang có bóng.</summary>
        public bool Start { get; }

        public bool End { get; }

        /// <summary>Hướng ra ngoài ở đầu đầu (đơn vị, toạ độ lưới).</summary>
        public Vector2 StartOutward { get; }

        public Vector2 EndOutward { get; }

        /// <summary>Trục đặt bóng riêng (<see cref="GridAxisDef.Bubble"/>) — không theo phía.</summary>
        public bool Own { get; }

        /// <summary>Trạng thái ở chỗ đặt mà người dùng đã xóa bóng (đầu / cuối) ngay trên bản vẽ: ô bóng đó hiện tắt.</summary>
        public GridBubbleState Without(bool start, bool end) =>
            start || end ? new GridBubbleState(Start && !start, End && !end, StartOutward, EndOutward, Own) : this;
    }

    /// <summary>
    /// Bóng tên trục THEO PHÍA (người dùng chốt 06/12: "tắt cùng lúc các bóng cùng hướng … thành mặc định, tắt bóng từng trục thành lựa chọn riêng cho từng trục").
    /// Thứ tự quyết định một đầu có bóng: bóng riêng của trục → luật phía (<see cref="GridSystem.BubbleSides"/>) → mặc định (quạt: đầu ngoài; còn lại
    /// <see cref="GridSystem.BubbleBothEnds"/>, tắt = chỉ đầu đầu). Toạ độ lưới.
    /// </summary>
    public static class GridBubbles
    {
        /// <summary>Sai số "cùng hướng" (sin góc lệch ≈ 0,006°) — nới hơn gióng đầu trục: trục nhập từ nét CAD lệch nhỏ vẫn cùng phía.</summary>
        public const double SideSine = 1e-4;

        /// <summary>Hướng ra ngoài tại đầu <paramref name="end"/> (false = đầu đầu) của đường trục.</summary>
        public static Vector2 Outward(Curve2 curve, bool end) => end ? curve.TangentAt(1) : curve.TangentAt(0) * -1;

        /// <summary>Đầu <paramref name="end"/> của trục đã bố trí có bóng tên.</summary>
        public static bool Shows(GridSystem system, LaidOutAxis axis, bool end)
        {
            if (system is null || axis is null)
            {
                return false;
            }

            string? own = axis.Definition.Bubble;
            if (own != null)
            {
                return own == GridAxisDef.BubbleBoth || own == (end ? GridAxisDef.BubbleEnd : GridAxisDef.BubbleStart);
            }

            bool grouped = GroupSided(system, axis);
            Vector2 outward = Outward(axis.Curve, end);
            GridBubbleSide? rule = system.BubbleSides?.LastOrDefault(r => r != null && Matches(r, axis, end, outward, grouped));
            if (rule != null)
            {
                return rule.Show;
            }

            return system.FindGroup(axis.GroupId)?.Kind == GridGroupKind.Radial ? end : system.BubbleBothEnds || !end; // quạt: mọi trục gặp nhau ở phía tâm → chỉ đầu ngoài (G4)
        }

        /// <summary>Nét trên màn hình đi NGƯỢC chiều trục mới (lật cả lưới, REVERSE…): bóng đang ở đầu nét là bóng cuối của trục và ngược lại.</summary>
        public static bool Reversed(Vector2 lineStart, Vector2 lineEnd, Curve2 axis) => Reversed(lineStart, lineEnd, axis.Start, axis.End);

        public static bool Reversed(Vector2 lineStart, Vector2 lineEnd, Vector2 axisStart, Vector2 axisEnd)
        {
            double straight = lineStart.DistanceTo(axisStart) + lineEnd.DistanceTo(axisEnd), crossed = lineStart.DistanceTo(axisEnd) + lineEnd.DistanceTo(axisStart);
            return crossed < straight - GridAxisLine.Tolerance;
        }

        /// <summary>
        /// Hai bóng đang có (theo lần vẽ trước) có đổi vai đầu ↔ cuối ở lần vẽ này không. Nét vừa quay ngược (<paramref name="flipped"/>: lật cả lưới, xoay 180°) → theo chỗ bóng đang nằm:
        /// bóng đi cùng nét nay ở đầu kia thì đổi, bóng đứng yên thì không. Nét không quay → chỉ đổi khi bóng duy nhất nay phải ở đầu kia. null = không có bóng / lưới không đặt bóng.
        /// </summary>
        public static bool Swapped(bool flipped, Vector2? start, Vector2? end, Vector2? wantStart, Vector2? wantEnd)
        {
            if (!flipped)
            {
                return start.HasValue != end.HasValue && wantStart.HasValue != wantEnd.HasValue && start.HasValue != wantStart.HasValue;
            }

            const double Lost = 1e9; // bóng không còn chỗ (sẽ bị bỏ): tránh trước tiên
            double Cost(Vector2? bubble, Vector2? want) => bubble is Vector2 b ? (want is Vector2 w ? b.DistanceTo(w) : Lost) : 0;
            return Cost(start, wantEnd) + Cost(end, wantStart) < Cost(start, wantStart) + Cost(end, wantEnd) - GridAxisLine.Tolerance;
        }

        /// <summary>
        /// Những bóng cùng đổi khi bật / tắt bóng đầu <paramref name="end"/> của trục (<see cref="SetSide"/>): trục bóng riêng → chỉ nó, còn lại → mọi đầu cùng phía. Trả (mã trục, đầu cuối).
        /// </summary>
        public static List<(string AxisId, bool End)> SameSide(GridSystem system, string axisId, bool end, GridLayoutOptions? options = null)
        {
            var result = new List<(string, bool)>();
            GridLayoutResult layout = GridLayout.Compute(system, options);
            LaidOutAxis? axis = layout.Axis(axisId);
            if (axis is null)
            {
                return result;
            }

            result.Add((axis.Id, end));
            if (axis.Definition.Bubble != null)
            {
                return result;
            }

            bool grouped = GroupSided(system, axis);
            var rule = grouped ? new GridBubbleSide { Group = axis.GroupId, End = end } : new GridBubbleSide { Direction = Outward(axis.Curve, end).Angle };
            foreach (LaidOutAxis other in layout.Axes.Where(a => a.Id != axis.Id && a.Definition.Bubble is null && GroupSided(system, a) == grouped))
            {
                foreach (bool last in new[] { false, true })
                {
                    if (Matches(rule, other, last, Outward(other.Curve, last), grouped))
                    {
                        result.Add((other.Id, last));
                    }
                }
            }

            return result;
        }

        /// <summary>Trạng thái bóng của trục cho mini panel; không còn trục → null.</summary>
        public static GridBubbleState? State(GridSystem system, string? axisId, GridLayoutOptions? options = null)
        {
            LaidOutAxis? axis = system is null ? null : GridLayout.Compute(system, options).Axis(axisId);
            if (axis is null)
            {
                return null;
            }

            return new GridBubbleState(Shows(system!, axis, false), Shows(system!, axis, true), Outward(axis.Curve, false), Outward(axis.Curve, true),
                axis.Definition.Bubble != null);
        }

        /// <summary>Kiểu bóng (both / start / end / none) từ hai đầu.</summary>
        public static string Mode(bool start, bool end) =>
            start && end ? GridAxisDef.BubbleBoth : start ? GridAxisDef.BubbleStart : end ? GridAxisDef.BubbleEnd : GridAxisDef.BubbleNone;

        /// <summary>
        /// Bật / tắt bóng đầu <paramref name="end"/> của trục: trục bóng riêng → chỉ trục đó; còn lại → mọi đầu CÙNG PHÍA (luật trong lưới, trục thêm sau cũng theo; trục bóng
        /// riêng giữ nguyên — như Đồng bộ | Riêng).
        /// </summary>
        public static GridTableResult SetSide(GridSystem source, string axisId, bool end, bool show, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? def = system.FindAxis(axisId);
            LaidOutAxis? axis = GridLayout.Compute(source, options).Axis(axisId);
            if (def is null || axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            if (def.Bubble != null)
            {
                bool start = end ? Shows(source, axis, false) : show;
                bool last = end ? show : Shows(source, axis, true);
                def.Bubble = Mode(start, last);
                return GridTable.Commit(source, system, result, options);
            }

            bool grouped = GroupSided(source, axis);
            Vector2 outward = Outward(axis.Curve, end);
            var rule = grouped
                ? new GridBubbleSide { Group = axis.GroupId, End = end, Show = show }
                : new GridBubbleSide { Direction = outward.Angle, Show = show };
            List<GridBubbleSide> sides = (system.BubbleSides ?? new List<GridBubbleSide>())
                .Where(r => r != null && !(grouped ? r.Group == rule.Group && r.End == end : r.Group is null && SameDirection(r.Direction, outward)))
                .ToList();
            sides.Add(rule);
            system.BubbleSides = sides;
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Bóng trục này Riêng (<paramref name="own"/> = true: giữ đúng hai đầu đang hiện, từ nay bật / tắt chỉ trục này) hoặc theo phía (bỏ bóng riêng).
        /// </summary>
        public static GridTableResult SetOwn(GridSystem source, string axisId, bool own, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? def = system.FindAxis(axisId);
            LaidOutAxis? axis = GridLayout.Compute(source, options).Axis(axisId);
            if (def is null || axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            def.Bubble = own ? Mode(Shows(source, axis, false), Shows(source, axis, true)) : null;
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Tên phía của hướng ra ngoài trên màn hình ("Trên", "Dưới", "Trái", "Phải"); <paramref name="rotation"/> = góc đặt lưới (radian).
        /// </summary>
        public static string SideLabel(Vector2 outward, double rotation = 0)
        {
            Vector2 d = Angles.Direction(outward.Angle + rotation);
            return Math.Abs(d.Y) >= Math.Abs(d.X) ? (d.Y > 0 ? "Trên" : "Dưới") : (d.X > 0 ? "Phải" : "Trái");
        }

        /// <summary>Tên hai đầu cho mini panel: theo phía trên màn hình; hai đầu cùng phía (cung lớn) → "Đầu" / "Cuối".</summary>
        public static (string Start, string End) SideLabels(GridBubbleState state, double rotation = 0)
        {
            string start = SideLabel(state.StartOutward, rotation);
            string end = SideLabel(state.EndOutward, rotation);
            return start == end ? ("Đầu", "Cuối") : (start, end);
        }

        /// <summary>Nhóm quạt / cung đồng tâm: đầu trục không cùng hướng (quạt) hoặc lệch góc (cung — đoạn thò theo chiều dài) → phía = cùng nhóm + cùng đầu.</summary>
        private static bool GroupSided(GridSystem system, LaidOutAxis axis) =>
            system.FindGroup(axis.GroupId)?.Kind is GridGroupKind kind && (kind == GridGroupKind.Radial || kind == GridGroupKind.Concentric);

        private static bool Matches(GridBubbleSide rule, LaidOutAxis axis, bool end, Vector2 outward, bool grouped) =>
            grouped ? rule.Group != null && rule.Group == axis.GroupId && rule.End == end : rule.Group is null && SameDirection(rule.Direction, outward);

        private static bool SameDirection(double angle, Vector2 outward)
        {
            Vector2 d = Angles.Direction(angle);
            Vector2 o = outward.Normalized();
            return d.Dot(o) > 0 && Math.Abs(d.Cross(o)) < SideSine;
        }
    }
}
