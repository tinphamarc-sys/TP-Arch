using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Lưới đi theo NÉT người dùng vừa sửa (AGENTS mục 29, 37): nét trên màn hình là đúng, số liệu lưới tính lại cho khớp — kể cả dời dọc theo chính trục, vượt qua trục bên cạnh,
    /// dời cả dãy một lượt, lấy lại trục vừa xóa. Toạ độ lưới (cục bộ). Mọi hàm trả bản sao; lỗi → lưới cũ. Thuần — test <c>GridLineEditsTests</c>.
    /// </summary>
    public static class GridLineEdits
    {
        /// <summary>Lệch dưới mức này (mm) coi là đúng chỗ.</summary>
        public const double Tolerance = GridAxisLine.Tolerance;

        /// <summary>
        /// Nét <paramref name="now"/> còn giữ được quan hệ của trục trong lưới: trục cố định luôn được; trục nhóm song song / trục phụ = còn song song; quạt = còn đi ra từ tâm; cung =
        /// còn cùng tâm; trục xoay quanh nút = còn qua nút.
        /// </summary>
        public static bool Keeps(GridSystem system, LaidOutAxis laid, Curve2 now)
        {
            GridAxisDef def = laid.Definition;
            if (GridAxisEdits.IsFixed(def))
            {
                return true;
            }

            if (now.IsArc != laid.Curve.IsArc)
            {
                return false;
            }

            if (now.IsArc)
            {
                return now.Center.DistanceTo(laid.Curve.Center) <= Tolerance;
            }

            Vector2 along = (now.End - now.Start).Normalized();
            double off = Math.Abs((laid.CarrierPoint - now.Start).Cross(along));
            if (system.FindGroup(def.Group)?.Kind == GridGroupKind.Radial)
            {
                double s = (now.Start - laid.CarrierPoint).Dot(along), e = (now.End - laid.CarrierPoint).Dot(along);
                return off <= Tolerance && (s >= -Tolerance || e <= Tolerance);
            }

            return def.Pivot != null
                ? off <= Tolerance
                : Math.Abs((now.End - now.Start).Dot(laid.CarrierDirection.PerpendicularLeft())) <= Tolerance;
        }

        /// <summary>
        /// Nét lệch phương / gãy khúc → nét ngay ngắn gần nhất mà lưới giữ được: hai đầu chiếu lên phương trục (cung: lên cung cùng tâm bán kính trung bình) — người dùng chốt 27/11,
        /// spec grid-v2 "Trục = Polyline" câu 3. Hai đầu chiếu trùng nhau → null.
        /// </summary>
        public static Curve2? Straightened(LaidOutAxis laid, Vector2 start, Vector2 end)
        {
            Curve2 curve = laid.Curve;
            if (curve.IsArc)
            {
                double radius = (start.DistanceTo(curve.Center) + end.DistanceTo(curve.Center)) / 2;
                double from = (start - curve.Center).Angle, sweep = Angles.Normalize((end - curve.Center).Angle - from);
                if (sweep > Math.PI && curve.Sweep < Math.PI)
                {
                    from += sweep; // hai đầu ghi ngược chiều
                    sweep = (2 * Math.PI) - sweep;
                }

                return radius > Geometry.Tolerance.Length && sweep * radius > Tolerance ? Curve2.Arc(curve.Center, radius, from, sweep) : null;
            }

            Vector2 mid = (start + end) / 2, d = laid.CarrierDirection;
            Vector2 a = mid + (d * (start - mid).Dot(d)), b = mid + (d * (end - mid).Dot(d));
            return a.DistanceTo(b) > Tolerance ? Curve2.Line(a, b) : null;
        }

        /// <summary>
        /// Các trục <paramref name="lines"/> (mã trục → nét mới) sang đúng nét mới CÙNG MỘT LƯỢT (dời cả dãy không va nhau giữa chừng): trong nhóm thì thứ tự, khoảng, góc, bán kính
        /// tính lại theo chỗ thật, trục khác đứng yên; hai đầu khác chỗ tự động → đặt tay. Trục lẻ rời khỏi trục / nút nó gắn → thành trục cố định đúng nét. Nằm trùng trục
        /// khác cùng nhóm → lỗi.
        /// </summary>
        public static GridTableResult Place(GridSystem source, IReadOnlyDictionary<string, Curve2> lines, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridLayoutResult layout = GridLayout.Compute(source, options);
            foreach (GridGroup group in system.Groups.ToList())
            {
                List<GridAxisDef> members = system.AxesOf(group.Id).ToList();
                if (members.Any(m => lines.ContainsKey(m.Id)) && Arrange(system, group, members, layout, lines) is string problem)
                {
                    result.Errors.Add(problem);
                    return result;
                }
            }

            // Trục lẻ sau, trục gốc trước trục phụ của nó: khoảng tính tới chỗ MỚI của trục gốc.
            foreach (GridAxisDef axis in system.Axes.Where(a => a.Group is null && lines.ContainsKey(a.Id)).OrderBy(a => Depth(system, a)).ToList())
            {
                Curve2 now = lines[axis.Id];
                LaidOutAxis? laid = GridLayout.Compute(system, options).Axis(axis.Id);
                LaidOutAxis? reference = axis.Ref is null ? null : GridLayout.Compute(system, options).Axis(axis.Ref);
                if (GridAxisEdits.IsFixed(axis) || laid is null || !Keeps(system, laid, now) || (axis.Ref != null && reference is null))
                {
                    axis.Ref = null;
                    axis.Offset = 0;
                    axis.Pivot = null;
                    axis.Angle = 0;
                    GridAxisEdits.PutCurve(axis, now);
                }
                else if (reference != null)
                {
                    axis.Offset = Clean(reference.Curve.IsArc
                        ? now.Radius - reference.Curve.Radius
                        : (now.PointAt(0.5) - reference.CarrierPoint).Dot(reference.CarrierDirection.PerpendicularLeft()));
                }
                else
                {
                    axis.Angle = (now.End - now.Start).Angle;
                }
            }

            // Hai đầu: chỗ nào khác hình lưới tự tính thì đặt tay đúng chỗ người dùng để.
            GridLayoutResult after = GridLayout.Compute(system, options);
            foreach (KeyValuePair<string, Curve2> line in lines)
            {
                if (system.FindAxis(line.Key) is GridAxisDef axis && !GridAxisEdits.IsFixed(axis) && after.Axis(line.Key) is LaidOutAxis laid)
                {
                    PutEnds(axis, laid, line.Value);
                }
            }

            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Đầu nào của <paramref name="now"/> khác hình đang tính → đặt tay (nét đi ngược chiều trục thì đổi hai đầu cho nhau).</summary>
        private static void PutEnds(GridAxisDef axis, LaidOutAxis laid, Curve2 now)
        {
            if (CurveBulges.IsFullCircle(now))
            {
                return;
            }

            bool reversed = !now.IsArc && (now.End - now.Start).Dot(laid.CarrierDirection) < 0;
            Vector2 start = reversed ? now.End : now.Start, end = reversed ? now.Start : now.End;
            GridAxisEdits.PutEnds(axis, laid,
                laid.Curve.Start.DistanceTo(start) > Tolerance ? start : (Vector2?)null,
                laid.Curve.End.DistanceTo(end) > Tolerance ? end : (Vector2?)null);
        }

        /// <summary>Xếp lại một nhóm theo chỗ thật của các trục vừa sửa; không xếp được → lý do.</summary>
        private static string? Arrange(GridSystem system, GridGroup group, List<GridAxisDef> members, GridLayoutResult layout, IReadOnlyDictionary<string, Curve2> lines)
        {
            if (group.Kind == GridGroupKind.Concentric)
            {
                for (int i = 0; i < members.Count && i < group.Radii.Count; i++)
                {
                    if (lines.TryGetValue(members[i].Id, out Curve2? now) && Math.Abs(now.Radius - group.Radii[i]) > Geometry.Tolerance.Length)
                    {
                        group.Radii[i] = Clean(now.Radius);
                    }
                }

                return null;
            }

            bool fan = group.Kind == GridGroupKind.Radial;
            List<double> gaps = fan ? group.Steps : group.Spacings;
            LaidOutAxis? first = layout.Axis(members[0].Id);
            if (first is null || gaps.Count != members.Count - 1)
            {
                return "Nhóm trục đang có lỗi — sửa ở bảng lưới.";
            }

            Vector2 u = first.CarrierDirection;
            Vector2 n = group.StacksRight ? new Vector2(u.Y, -u.X) : u.PerpendicularLeft();
            double slack = fan ? 1e-7 : Tolerance; // lệch dưới mức này: coi như chỉ kéo đầu, khoảng giữ nguyên
            double close = fan ? 1e-6 : Geometry.Tolerance.Length;
            var at = new Dictionary<string, double>(StringComparer.Ordinal);
            double sum = 0;
            bool moved = false;
            for (int i = 0; i < members.Count; i++)
            {
                sum += i == 0 ? 0 : gaps[i - 1];
                at[members[i].Id] = sum;
                if (lines.TryGetValue(members[i].Id, out Curve2? now))
                {
                    double to = fan
                        ? Angles.Near((now.PointAt(0.5) - first.CarrierPoint).Angle - group.StartAngle, sum)
                        : (now.PointAt(0.5) - first.CarrierPoint).Dot(n);
                    if (Math.Abs(to - sum) > slack)
                    {
                        at[members[i].Id] = to;
                        moved = true;
                    }
                }
            }

            if (!moved)
            {
                return null;
            }

            List<GridAxisDef> sorted = members.OrderBy(m => at[m.Id]).ToList();
            for (int i = 1; i < sorted.Count; i++)
            {
                if (!(at[sorted[i].Id] - at[sorted[i - 1].Id] > close))
                {
                    bool later = lines.ContainsKey(sorted[i].Id);
                    return $"trục {(later ? sorted[i] : sorted[i - 1]).Name} nằm trùng trục {(later ? sorted[i - 1] : sorted[i]).Name}.";
                }
            }

            if (fan && at[sorted[sorted.Count - 1].Id] - at[sorted[0].Id] >= 2 * Math.PI)
            {
                return "Các trục quạt trải quá một vòng.";
            }

            List<int> slots = members.Select(m => system.Axes.IndexOf(m)).ToList();
            for (int i = 0; i < slots.Count; i++)
            {
                system.Axes[slots[i]] = sorted[i];
            }

            // Bước góc (radian) giữ đủ số lẻ: làm tròn 1e-6 rad đã lệch 0,01 mm ở bán kính 10 m.
            List<double> fresh = Enumerable.Range(1, sorted.Count - 1).Select(i => at[sorted[i].Id] - at[sorted[i - 1].Id]).Select(d => fan ? Math.Round(d, 12) : Clean(d)).ToList();
            double start = at[sorted[0].Id];
            if (fan)
            {
                group.StartAngle += start;
                group.Steps = fresh;
                return null;
            }

            group.Spacings = fresh;
            if (sorted[0] != members[0] || Math.Abs(start) > Geometry.Tolerance.Length)
            {
                Vector2 p = first.CarrierPoint + (n * start);
                GridEditor.SetAnchorKeepingBlock(system, group, GridAnchor.AtPoint(p.X, p.Y));
            }

            return null;
        }

        private static int Depth(GridSystem system, GridAxisDef axis)
        {
            int depth = 0;
            for (GridAxisDef? a = axis; a?.Ref != null && depth < 16; a = system.FindAxis(a.Ref))
            {
                depth++;
            }

            return depth;
        }

        // ---------------------------------------------------------------- bản chép

        /// <summary>
        /// Bản CHÉP của trục <paramref name="axisId"/> nằm tại <paramref name="now"/> → trục mới đúng nét đó. Trục gốc trong nhóm / trục phụ mà bản chép còn song song (đồng tâm) → trục phụ
        /// cách trục gốc đúng khoảng chép ("2a" — ADR-0012); còn lại (trục cố định, chép rồi xoay, chép dọc theo chính nó) → trục cố định, tên đánh tiếp dãy. Bóng hai đầu như trục gốc.
        /// <paramref name="name"/> trùng tên trục đang có → tự đặt tên.
        /// </summary>
        public static GridTableResult Copy(GridSystem source, string axisId, Curve2 now, string? name = null, GridLayoutOptions? options = null)
        {
            GridLayoutResult layout = GridLayout.Compute(source, options);
            LaidOutAxis? laid = layout.Axis(axisId);
            GridAxisDef? def = source.FindAxis(axisId);
            if (laid is null || def is null)
            {
                var gone = new GridTableResult(source);
                gone.Errors.Add("Không còn trục này.");
                return gone;
            }

            if (name != null && source.Axes.Any(a => string.Equals(a.Name?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                name = null; // tên ghi ở bóng chép đã có trục khác mang → tự đặt tên tiếp
            }

            double distance = now.IsArc == laid.Curve.IsArc
                ? GridAxisEdits.SignedDistance(source, layout, axisId, now.IsArc ? now.Center + new Vector2(now.Radius, 0) : now.PointAt(0.5))
                : 0;
            bool fan = source.FindGroup(def.Group)?.Kind == GridGroupKind.Radial; // quạt: "cách trục" không có nghĩa, mọi trục đi ra từ tâm
            if (GridAxisEdits.IsFixed(def) || def.Pivot != null || fan || !Keeps(source, laid, now) || !(Math.Abs(distance) > Tolerance))
            {
                return GridAxisEdits.AddCurve(source, now, name, def, options);
            }

            GridTableResult added = GridAxisEdits.AddOffset(source, axisId, Clean(distance), name, options);
            if (!added.Ok || !(added.System.FindAxis(added.NewRowId) is GridAxisDef fresh))
            {
                return added;
            }

            fresh.Bubble = def.Bubble;
            fresh.StartFree = def.StartFree;
            fresh.EndFree = def.EndFree;
            GridTableResult placed = Place(added.System, new Dictionary<string, Curve2>(StringComparer.Ordinal) { [fresh.Id] = now }, options);
            placed.NewRowId = fresh.Id;
            return placed;
        }

        // ---------------------------------------------------------------- lấy lại trục đã xóa

        /// <summary>
        /// Trục vừa xóa nay có lại nét (OOPS, cắt rồi dán): lưới chưa đổi gì từ lúc xóa (<paramref name="after"/>) → về ĐÚNG lưới trước khi xóa; đã đổi → từng trục vào lại nhóm cũ tại
        /// chỗ nét đang nằm (nhóm còn, nét còn song song), không thì thành trục cố định — giữ mã và tên cũ. Sau đó mọi trục theo đúng nét <paramref name="lines"/>.
        /// </summary>
        public static GridTableResult Restore(GridSystem now, GridSystem before, GridSystem? after, IReadOnlyDictionary<string, Curve2> lines, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(now);
            GridSystem system;
            if (after != null && SameData(now, after))
            {
                system = before.Clone();
            }
            else
            {
                system = now.Clone();
                foreach (KeyValuePair<string, Curve2> line in lines)
                {
                    if (before.FindAxis(line.Key) is GridAxisDef def && system.FindAxis(line.Key) is null)
                    {
                        PutBack(system, def, line.Value, options);
                    }
                }
            }

            GridTableResult back = GridTable.Commit(now, system, result, options);
            if (!back.Ok)
            {
                return back;
            }

            GridTableResult placed = Place(back.System, lines, options);
            return placed.Ok ? placed : back; // nét nằm trùng trục khác → vẫn có lại trục, nét giữ hình người dùng
        }

        private static void PutBack(GridSystem system, GridAxisDef def, Curve2 line, GridLayoutOptions? options)
        {
            string name = def.Name;
            if (system.Axes.Any(a => string.Equals(a.Name.Trim(), def.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                name = line.IsArc ? GridNameSequence.NextLetter(system) : GridSingleAxis.Name(system, line.Start, line.End, options?.Tolerances);
            }

            var axis = new GridAxisDef { Id = def.Id, Name = name, Bubble = def.Bubble, StartFree = def.StartFree, EndFree = def.EndFree };
            GridGroup? group = system.FindGroup(def.Group);
            List<GridAxisDef> members = group is null ? new List<GridAxisDef>() : system.AxesOf(group.Id).ToList();
            LaidOutAxis? last = members.Count == 0 ? null : GridLayout.Compute(system, options).Axis(members[members.Count - 1].Id);
            if (group is null || last is null || !Keeps(system, last, line) || group.Kind == GridGroupKind.Concentric)
            {
                GridAxisEdits.PutCurve(axis, line);
                system.Axes.Add(axis);
                return;
            }

            // Vào cuối nhóm với khoảng tạm, rồi Place xếp về đúng chỗ của nét.
            axis.Group = group.Id;
            system.Axes.Insert(system.Axes.IndexOf(members[members.Count - 1]) + 1, axis);
            if (group.Kind == GridGroupKind.Radial)
            {
                group.Steps.Add(0.01);
            }
            else
            {
                group.Spacings.Add(1000);
            }
        }

        /// <summary>Hai hệ lưới cùng dữ liệu.</summary>
        public static bool SameData(GridSystem a, GridSystem b) => string.Equals(JsonCodec.Serialize(a), JsonCodec.Serialize(b), StringComparison.Ordinal);

        private static double Clean(double value) => Math.Round(value, 6);
    }
}
