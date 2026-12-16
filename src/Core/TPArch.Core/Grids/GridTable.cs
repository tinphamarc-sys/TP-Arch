using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Loại dòng trong bảng lưới v2: một nhóm hoặc một trục lẻ.</summary>
    public enum GridRowKind
    {
        Parallel,
        Radial,
        Concentric,

        /// <summary>Trục lẻ song song / đồng tâm cách một trục ("2a = trục 2 + 1200").</summary>
        OffsetAxis,

        /// <summary>Trục lẻ thẳng xoay quanh một nút / điểm.</summary>
        PivotAxis,

        /// <summary>Trục lẻ tuyệt đối (nét CAD lẻ, trục đóng băng) — chỉ sửa tên.</summary>
        FixedAxis,
    }

    /// <summary>
    /// Một dòng của bảng lưới v2 (spec grid-v2 mục Giao diện 1) dạng CHỮ như người dùng gõ: điểm gắn ("D-5", "2 + 1200", "gốc", "x, y",
    /// "quạt 9"), góc (độ), "3x3600 4500" / "3x15" / "R6000 R8000", tên ("1.." hoặc "A B C"). Đọc bằng <see cref="GridTable.Rows"/>,
    /// sửa rồi áp bằng <see cref="GridTable.Apply"/>.
    /// </summary>
    public sealed class GridTableRow
    {
        public GridRowKind Kind { get; set; }

        /// <summary>Mã nhóm (dòng nhóm) hoặc mã trục (dòng trục lẻ).</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>Mã các trục của dòng, theo thứ tự.</summary>
        public List<string> AxisIds { get; set; } = new List<string>();

        /// <summary>Dòng tóm tắt cho danh sách ("Dọc 1–5", "Song song 120° 6–8 tại D-5", "Quạt 9–12 tại A-1").</summary>
        public string Title { get; set; } = string.Empty;

        public string AnchorText { get; set; } = string.Empty;

        /// <summary>Song song: phương trục; quạt: phương trục đầu; cung: "a0..a1" (trống = theo quạt); xoay quanh nút: phương (độ).</summary>
        public string AngleText { get; set; } = string.Empty;

        /// <summary>Song song: các trục xếp về bên phải theo phương trục (false = bên trái).</summary>
        public bool StacksRight { get; set; }

        /// <summary>Song song: khoảng (mm); quạt: bước góc (độ); cung: bán kính ("R6000 R8000", số không có R = cộng thêm); trục phụ: khoảng cách.</summary>
        public string ValuesText { get; set; } = string.Empty;

        public string NamesText { get; set; } = string.Empty;

        public bool IsGroup => Kind == GridRowKind.Parallel || Kind == GridRowKind.Radial || Kind == GridRowKind.Concentric;

        public GridTableRow Clone()
        {
            var copy = (GridTableRow)MemberwiseClone();
            copy.AxisIds = AxisIds.ToList();
            return copy;
        }
    }

    /// <summary>Một gợi ý gộp trục lẻ thành nhóm (<see cref="GridTable.MergeSuggestions"/>).</summary>
    public sealed class GridMergeSuggestion
    {
        internal GridMergeSuggestion(GridSuggestion suggestion, List<string> axisIds)
        {
            Suggestion = suggestion;
            AxisIds = axisIds;
        }

        public GridSuggestion Suggestion { get; }

        /// <summary>Mã các trục, theo thứ tự trong nhóm sẽ gộp.</summary>
        public List<string> AxisIds { get; }

        /// <summary>"3 trục song song 90° — 2x3600".</summary>
        public string Description => Suggestion.Description;
    }

    public sealed class GridTableResult
    {
        internal GridTableResult(GridSystem system)
        {
            System = system;
        }

        /// <summary>Lưới sau khi sửa (lỗi → lưới cũ, không đổi).</summary>
        public GridSystem System { get; internal set; }

        public List<string> Errors { get; } = new List<string>();

        /// <summary>Thông báo (trục bị đóng băng tại chỗ khi bớt trục…).</summary>
        public List<string> Messages { get; } = new List<string>();

        /// <summary>Mã dòng vừa thêm (nhóm / trục lẻ).</summary>
        public string? NewRowId { get; internal set; }

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Bảng lưới v2 (spec grid-v2 mục Giao diện 1, G2): lưới = danh sách DÒNG (nhóm + trục lẻ). Đọc / sửa / thêm / xóa dòng; mọi sửa trả bản sao mới,
    /// giữ mã trục (cấu kiện, nhóm khác gắn vào vẫn đúng); lỗi (chữ sai, vòng lặp gắn, nút không cắt nhau) → không đổi lưới.
    /// Quy ước dấu khoảng cách "cách trục": dương = về phía các trục sau của nhóm chứa trục đó (trục lẻ / cung: bên trái / ra xa tâm).
    /// </summary>
    public static class GridTable
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ---------------------------------------------------------------- đọc

        public static List<GridTableRow> Rows(GridSystem system)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            var rows = new List<GridTableRow>();
            foreach (GridGroup group in system.Groups)
            {
                rows.Add(GroupRow(system, group));
            }

            foreach (GridAxisDef axis in system.Axes.Where(a => string.IsNullOrEmpty(a.Group)))
            {
                rows.Add(AxisRow(system, axis));
            }

            return rows;
        }

        public static GridTableRow? Row(GridSystem system, string? id) => Rows(system).FirstOrDefault(r => r.Id == id);

        /// <summary>
        /// Tóm tắt ngắn cho THẺ lưới đã lưu (kiểu C, 15/12): số trục từng nhóm nối "×" + tên đầu–cuối từng nhóm, vd. "8 × 6 trục · 1–8, A–F". Trục lẻ (không nhóm) tính
        /// là một nhóm cuối. Quá 3 nhóm → "4 nhóm · 20 trục". Một dòng, không kích thước (ảnh nhỏ đã cho thấy hình).
        /// </summary>
        public static string CardSummary(GridSystem system)
        {
            if (system is null || system.Axes.Count == 0)
            {
                return "Chưa có trục";
            }

            var buckets = system.Groups.Select(g => system.AxesOf(g.Id).Select(a => a.Name.Trim()).ToList()).Where(b => b.Count > 0).ToList();
            List<string> free = system.Axes.Where(a => string.IsNullOrEmpty(a.Group)).Select(a => a.Name.Trim()).ToList();
            if (free.Count > 0)
            {
                buckets.Add(free);
            }

            if (buckets.Count > 3)
            {
                return $"{buckets.Count.ToString(Inv)} nhóm · {system.Axes.Count.ToString(Inv)} trục";
            }

            string counts = string.Join(" × ", buckets.Select(b => b.Count.ToString(Inv)));
            string names = string.Join(", ", buckets.Select(b => b.Count == 1 ? b[0] : b[0] + "–" + b[b.Count - 1]));
            return $"{counts} trục · {names}";
        }

        /// <summary>Tóm tắt ("2 nhóm, 9 trục — tổng 14400 × 9000").</summary>
        public static string Summary(GridSystem system, GridLayoutResult? layout = null)
        {
            if (system is null || system.Axes.Count == 0)
            {
                return "Chưa có trục.";
            }

            int free = system.Axes.Count(a => string.IsNullOrEmpty(a.Group));
            string text = $"{system.Groups.Count} nhóm, {system.Axes.Count} trục" + (free > 0 ? $" ({free} trục lẻ)" : string.Empty);
            GridLayoutResult laid = layout ?? GridLayout.Compute(system);
            if (laid.Bounds != null && laid.Nodes.Count >= 2)
            {
                // Kích thước giữa các nút ngoài cùng (không kể đoạn thò), theo phương khung bao.
                Vector2 u = Angles.Direction(-laid.Bounds.Angle);
                List<Vector2> nodes = laid.Nodes.Select(n => new Vector2((n.Point.X * u.X) - (n.Point.Y * u.Y), (n.Point.X * u.Y) + (n.Point.Y * u.X))).ToList();
                text += $" — tổng {Mm(nodes.Max(p => p.X) - nodes.Min(p => p.X))} × {Mm(nodes.Max(p => p.Y) - nodes.Min(p => p.Y))}";
            }

            return text;
        }

        private static GridTableRow GroupRow(GridSystem system, GridGroup group)
        {
            List<GridAxisDef> axes = system.AxesOf(group.Id).ToList();
            var row = new GridTableRow
            {
                Id = group.Id,
                AxisIds = axes.Select(a => a.Id).ToList(),
                NamesText = FormatNames(axes.Select(a => a.Name).ToList()),
                AnchorText = group.Kind == GridGroupKind.Concentric && system.FindGroup(group.Center) is GridGroup fan
                    ? "quạt " + (system.AxesOf(fan.Id).FirstOrDefault()?.Name ?? string.Empty)
                    : FormatAnchor(system, group.Anchor),
            };
            switch (group.Kind)
            {
                case GridGroupKind.Radial:
                    row.Kind = GridRowKind.Radial;
                    row.AngleText = Deg(group.StartAngle);
                    row.ValuesText = GridSpacing.Format(group.Steps.Select(s => Round(Angles.ToDegrees(s))));
                    break;
                case GridGroupKind.Concentric:
                    row.Kind = GridRowKind.Concentric;
                    row.AngleText = group.A0.HasValue && group.A1.HasValue ? $"{Deg(group.A0.Value)}..{Deg(group.A1.Value)}" : string.Empty;
                    row.ValuesText = string.Join(" ", group.Radii.Select(r => "R" + Mm(r)));
                    break;
                default:
                    row.Kind = GridRowKind.Parallel;
                    row.AngleText = Deg(group.Angle);
                    row.StacksRight = group.StacksRight;
                    row.ValuesText = GridSpacing.Format(group.Spacings);
                    break;
            }

            row.Title = Title(system, group, axes, row.AnchorText);
            return row;
        }

        private static GridTableRow AxisRow(GridSystem system, GridAxisDef axis)
        {
            var row = new GridTableRow { Id = axis.Id, AxisIds = new List<string> { axis.Id }, NamesText = axis.Name };
            if (axis.Ref != null)
            {
                row.Kind = GridRowKind.OffsetAxis;
                row.AnchorText = system.FindAxis(axis.Ref)?.Name ?? string.Empty;
                row.ValuesText = Mm(axis.Offset * OffsetSign(system, axis.Ref));
                row.Title = $"Trục {axis.Name} · cách {row.AnchorText} {Signed(row.ValuesText)}";
            }
            else if (axis.Pivot != null)
            {
                row.Kind = GridRowKind.PivotAxis;
                row.AnchorText = FormatAnchor(system, axis.Pivot);
                row.AngleText = Deg(axis.Angle);
                row.Title = $"Trục {axis.Name} · {row.AngleText}° qua {row.AnchorText}";
            }
            else
            {
                row.Kind = GridRowKind.FixedAxis;
                row.ValuesText = axis.Line != null && axis.Line.Count == 4
                    ? $"({Mm(axis.Line[0])}, {Mm(axis.Line[1])}) → ({Mm(axis.Line[2])}, {Mm(axis.Line[3])})"
                    : axis.Arc != null && axis.Arc.Count == 5 ? $"cung tâm ({Mm(axis.Arc[0])}, {Mm(axis.Arc[1])}) R{Mm(axis.Arc[2])}" : string.Empty;
                row.Title = $"Trục {axis.Name} · cố định";
            }

            return row;
        }

        private static string Title(GridSystem system, GridGroup group, List<GridAxisDef> axes, string anchor)
        {
            List<string> names = axes.Select(a => a.Name).Where(n => n.Trim().Length > 0).ToList();
            string range = names.Count == 0 ? string.Empty : names.Count == 1 ? " " + names[0] : $" {names[0]}–{names[names.Count - 1]}";
            string at = group.Anchor?.Node != null || group.Anchor?.Axis != null ? " tại " + anchor : string.Empty;
            switch (group.Kind)
            {
                case GridGroupKind.Radial:
                    return "Quạt" + range + at;
                case GridGroupKind.Concentric:
                    return "Cung" + range + (group.Center != null ? " · " + anchor : at);
                default:
                    double deg = Angles.ToDegrees(Angles.Normalize(group.Angle)) % 180;
                    deg = deg < 0 ? deg + 180 : deg;
                    string kind = Math.Abs(deg - 90) < 1e-6 ? "Dọc" : deg < 1e-6 || Math.Abs(deg - 180) < 1e-6 ? "Ngang" : $"Song song {Deg(group.Angle)}°";
                    return kind + range + at;
            }
        }

        // ---------------------------------------------------------------- sửa

        /// <summary>Áp một dòng đã sửa. Chữ không đổi → giữ đúng số cũ (không làm tròn lại). Lỗi mới (so với lưới cũ) → không đổi lưới.</summary>
        public static GridTableResult Apply(GridSystem source, GridTableRow row, GridLayoutOptions? options = null)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (row is null)
            {
                throw new ArgumentNullException(nameof(row));
            }

            var result = new GridTableResult(source);
            GridTableRow? current = Row(source, row.Id);
            if (current is null)
            {
                result.Errors.Add("Dòng này không còn trong lưới.");
                return result;
            }

            GridSystem system = source.Clone();
            if (current.IsGroup)
            {
                ApplyGroup(source, ref system, current, row, result, options);
            }
            else
            {
                ApplyAxis(source, system, current, row, result);
            }

            if (!result.Ok)
            {
                return result;
            }

            return Commit(source, system, result, options);
        }

        private static void ApplyGroup(GridSystem source, ref GridSystem system, GridTableRow current, GridTableRow row, GridTableResult result,
            GridLayoutOptions? options)
        {
            GridGroup before = source.FindGroup(current.Id)!;
            string label = before.Label();

            // 1. Đọc chữ (theo lưới cũ — tên trục để tra điểm gắn).
            GridAnchor? anchor = before.Anchor;
            string? center = before.Center;
            if (!Same(row.AnchorText, current.AnchorText))
            {
                if (!TryParseAnchor(source, row.AnchorText, before.Kind == GridGroupKind.Concentric, out anchor, out center, out string error))
                {
                    result.Errors.Add(error);
                    return;
                }

                if (anchor?.AxisDependencies().Any(id => source.FindAxis(id)?.Group == before.Id) == true || center == before.Id)
                {
                    result.Errors.Add($"{label}: không gắn vào chính trục của nhóm.");
                    return;
                }
            }

            double angle = before.Kind == GridGroupKind.Radial ? before.StartAngle : before.Angle;
            double? a0 = before.A0, a1 = before.A1;
            if (!Same(row.AngleText, current.AngleText))
            {
                if (before.Kind == GridGroupKind.Concentric)
                {
                    if (!TryParseRange(row.AngleText, out a0, out a1, out string error))
                    {
                        result.Errors.Add(error);
                        return;
                    }
                }
                else if (!TryParseDegrees(row.AngleText, out angle))
                {
                    result.Errors.Add($"Góc \"{row.AngleText}\" không phải số (độ).");
                    return;
                }
            }

            List<double> values;
            switch (before.Kind)
            {
                case GridGroupKind.Radial:
                    values = before.Steps.ToList();
                    if (!Same(row.ValuesText, current.ValuesText))
                    {
                        if (!GridSpacing.TryParse(StripDegrees(row.ValuesText), out List<double> steps, out string error))
                        {
                            result.Errors.Add(error.Replace("(mm)", "(độ)"));
                            return;
                        }

                        if (steps.Sum() > 360 + 1e-9)
                        {
                            result.Errors.Add("Tổng bước góc quá 360°.");
                            return;
                        }

                        values = steps.Select(Angles.ToRadians).ToList();
                    }

                    break;
                case GridGroupKind.Concentric:
                    values = before.Radii.ToList();
                    if (!Same(row.ValuesText, current.ValuesText))
                    {
                        if (!TryParseRadii(row.ValuesText, out values, out string error))
                        {
                            result.Errors.Add(error);
                            return;
                        }
                    }

                    break;
                default:
                    values = before.Spacings.ToList();
                    if (!Same(row.ValuesText, current.ValuesText))
                    {
                        if (!GridSpacing.TryParse(row.ValuesText, out values, out string error))
                        {
                            result.Errors.Add(error);
                            return;
                        }
                    }

                    break;
            }

            int count = before.Kind == GridGroupKind.Concentric ? values.Count : values.Count + 1;
            if (count == 0)
            {
                result.Errors.Add($"{label}: cần ít nhất một bán kính.");
                return;
            }

            List<string> names = ParseNames(row.NamesText, count, source.AxesOf(before.Id).Select(a => a.Name).ToList());

            // 2. Đủ số trục (bớt = xóa trục cuối, thứ gắn vào nó đứng yên tại chỗ).
            system = Resize(system, before.Id, count, result, options);
            GridGroup group = system.FindGroup(before.Id)!;
            group.Anchor = anchor;
            group.Center = center;
            if (center != null)
            {
                group.Anchor = null;
            }

            switch (group.Kind)
            {
                case GridGroupKind.Radial:
                    group.StartAngle = angle;
                    group.Steps = values;
                    break;
                case GridGroupKind.Concentric:
                    group.Radii = values;
                    group.A0 = a0;
                    group.A1 = a1;
                    break;
                default:
                    group.Angle = angle;
                    group.Spacings = values;
                    group.Side = row.StacksRight ? GridGroup.RightSide : before.Side is null ? null : GridGroup.LeftSide;
                    break;
            }

            List<GridAxisDef> axes = system.AxesOf(group.Id).ToList();
            for (int i = 0; i < axes.Count; i++)
            {
                axes[i].Name = names[i];
            }
        }

        private static void ApplyAxis(GridSystem source, GridSystem system, GridTableRow current, GridTableRow row, GridTableResult result)
        {
            GridAxisDef axis = system.FindAxis(current.Id)!;
            string name = (row.NamesText ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                result.Errors.Add("Trục cần có tên.");
                return;
            }

            axis.Name = name;
            switch (current.Kind)
            {
                case GridRowKind.OffsetAxis:
                {
                    string refId = axis.Ref!;
                    if (!Same(row.AnchorText, current.AnchorText))
                    {
                        GridAxisDef? target = FindByName(source, row.AnchorText);
                        if (target is null || target.Id == axis.Id)
                        {
                            result.Errors.Add($"Không có trục \"{row.AnchorText.Trim()}\" để làm trục gốc.");
                            return;
                        }

                        refId = target.Id;
                    }

                    double offset = axis.Offset;
                    if (!Same(row.ValuesText, current.ValuesText) || refId != axis.Ref)
                    {
                        if (!TryParseNumber(row.ValuesText, out double shown))
                        {
                            result.Errors.Add($"Khoảng cách \"{row.ValuesText}\" không phải số (mm).");
                            return;
                        }

                        offset = shown * OffsetSign(source, refId);
                    }

                    axis.Ref = refId;
                    axis.Offset = offset;
                    break;
                }

                case GridRowKind.PivotAxis:
                {
                    if (!Same(row.AnchorText, current.AnchorText))
                    {
                        if (!TryParseAnchor(source, row.AnchorText, false, out GridAnchor? pivot, out _, out string error))
                        {
                            result.Errors.Add(error);
                            return;
                        }

                        if (pivot!.AxisDependencies().Contains(axis.Id))
                        {
                            result.Errors.Add($"Trục \"{name}\" không xoay quanh nút có chính nó.");
                            return;
                        }

                        axis.Pivot = pivot;
                    }

                    if (!Same(row.AngleText, current.AngleText))
                    {
                        if (!TryParseDegrees(row.AngleText, out double angle))
                        {
                            result.Errors.Add($"Góc \"{row.AngleText}\" không phải số (độ).");
                            return;
                        }

                        axis.Angle = angle;
                    }

                    break;
                }
            }
        }

        /// <summary>Đủ <paramref name="count"/> trục trong nhóm: thêm trục mới sau trục cuối của nhóm; bớt = xóa từ cuối (<see cref="GridEditor.RemoveAxis"/>).</summary>
        private static GridSystem Resize(GridSystem system, string groupId, int count, GridTableResult result, GridLayoutOptions? options)
        {
            List<GridAxisDef> members = system.AxesOf(groupId).ToList();
            for (int i = members.Count - 1; i >= count; i--)
            {
                // Thông số mới (khoảng / bước / bán kính) đặt lại sau — RemoveAxis chỉ để đóng băng thứ gắn vào trục bị bớt.
                GridEditResult removed = GridEditor.RemoveAxis(system, members[i].Id, options);
                system = removed.System;
                result.Messages.AddRange(removed.Messages);
            }

            members = system.AxesOf(groupId).ToList();
            int insertAt = members.Count == 0 ? system.Axes.Count : system.Axes.IndexOf(members[members.Count - 1]) + 1;
            for (int i = members.Count; i < count; i++)
            {
                system.Axes.Insert(insertAt++, new GridAxisDef { Group = groupId });
            }

            return system;
        }

        // ---------------------------------------------------------------- thêm / xóa

        /// <summary>
        /// Thêm nhóm song song: lưới trống → "Dọc 1..: 4x3600" tại gốc; có một nhóm → nhóm vuông góc cùng điểm gắn (trục ngang A.. / dọc 1..);
        /// có khối chính → cánh xoay 30° gắn tại nút góc của khối (trục cuối nhóm 2 × trục cuối nhóm 1, vd. D-5), đánh số tiếp.
        /// </summary>
        public static GridTableResult AddParallel(GridSystem source)
        {
            GridSystem system = Prepare(source);
            var group = new GridGroup { KindText = GridGroup.ParallelKind };
            List<GridGroup> parallels = system.Groups.Where(g => g.Kind == GridGroupKind.Parallel).ToList();
            string start;
            List<double> spacings;
            if (parallels.Count == 0)
            {
                group.Anchor = GridAnchor.AtPoint(0, 0);
                group.Angle = Math.PI / 2;
                group.Side = GridGroup.RightSide;
                spacings = Repeat(3600, 4);
                start = GridNameSequence.NextNumber(system);
            }
            else if (parallels.Count == 1 && system.Groups.Count == 1)
            {
                GridGroup first = parallels[0];
                group.Anchor = CloneAnchor(first.Anchor) ?? GridAnchor.AtPoint(0, 0);
                group.Angle = first.Angle - (first.StacksRight ? Math.PI / 2 : -Math.PI / 2);
                group.Side = first.StacksRight ? GridGroup.LeftSide : GridGroup.RightSide;
                spacings = Repeat(3000, 3);
                bool numbered = system.AxesOf(first.Id).Any(a => long.TryParse(a.Name, out _));
                start = numbered ? GridNameSequence.NextLetter(system) : GridNameSequence.NextNumber(system);
            }
            else
            {
                GridGroup main = parallels[0];
                group.Anchor = CornerNode(system) ?? GridAnchor.AtPoint(0, 0);
                group.Angle = main.Angle + Angles.ToRadians(30);
                group.Side = main.Side;
                spacings = Repeat(4200, 2);
                start = GridNameSequence.NextNumber(system);
            }

            group.Spacings = spacings;
            return AddGroup(source, system, group, spacings.Count + 1, start);
        }

        /// <summary>Thêm nhóm quạt "3x15°" tại nút góc của khối chính (lưới trống → gốc), đánh số tiếp.</summary>
        public static GridTableResult AddRadial(GridSystem source)
        {
            GridSystem system = Prepare(source);
            var group = new GridGroup
            {
                KindText = GridGroup.RadialKind,
                Anchor = CornerNode(system) ?? GridAnchor.AtPoint(0, 0),
                StartAngle = 0,
                Steps = Repeat(Angles.ToRadians(15), 3),
            };
            return AddGroup(source, system, group, 4, GridNameSequence.NextNumber(system));
        }

        /// <summary>Thêm nhóm cung đồng tâm "R6000 R8000": tâm = nhóm quạt cuối (nếu có), không có → nút góc / gốc, góc 0..90°; đánh chữ tiếp.</summary>
        public static GridTableResult AddConcentric(GridSystem source)
        {
            GridSystem system = Prepare(source);
            var group = new GridGroup { KindText = GridGroup.ConcentricKind, Radii = new List<double> { 6000, 8000 } };
            GridGroup? fan = system.Groups.LastOrDefault(g => g.Kind == GridGroupKind.Radial);
            if (fan != null)
            {
                group.Center = fan.Id;
                double max = system.Groups.Where(g => g.Kind == GridGroupKind.Concentric && g.Center == fan.Id).SelectMany(g => g.Radii).DefaultIfEmpty(0).Max();
                if (max > 0)
                {
                    group.Radii = new List<double> { max + 2000, max + 4000 };
                }
            }
            else
            {
                group.Anchor = CornerNode(system) ?? GridAnchor.AtPoint(0, 0);
                group.A0 = 0;
                group.A1 = Math.PI / 2;
            }

            return AddGroup(source, system, group, 2, GridNameSequence.NextLetter(system));
        }

        /// <summary>Thêm trục phụ "2a" cách trục <paramref name="refAxisId"/> (trống = trục đầu tiên) 1200 mm về phía trục sau.</summary>
        public static GridTableResult AddOffsetAxis(GridSystem source, string? refAxisId = null)
        {
            GridSystem system = Prepare(source);
            GridAxisDef? target = system.FindAxis(refAxisId) ?? system.Axes.FirstOrDefault();
            var result = new GridTableResult(source);
            if (target is null)
            {
                result.Errors.Add("Lưới chưa có trục để làm trục gốc.");
                return result;
            }

            var axis = new GridAxisDef { Name = GridNameSequence.SubName(system, target.Name), Ref = target.Id, Offset = 1200 * OffsetSign(system, target.Id) };
            system.Axes.Add(axis);
            result.NewRowId = axis.Id;
            return Commit(source, system, result, null);
        }

        /// <summary>Thêm trục lẻ thẳng xoay 45° quanh nút góc của khối chính (lưới trống → gốc).</summary>
        public static GridTableResult AddPivotAxis(GridSystem source)
        {
            GridSystem system = Prepare(source);
            var axis = new GridAxisDef
            {
                Name = GridNameSequence.NextNumber(system),
                Pivot = CornerNode(system) ?? GridAnchor.AtPoint(0, 0),
                Angle = Math.PI / 4,
            };
            system.Axes.Add(axis);
            var result = new GridTableResult(source) { NewRowId = axis.Id };
            return Commit(source, system, result, null);
        }

        /// <summary>Xóa một dòng (nhóm / trục lẻ): nhóm / trục gắn vào nó đứng yên tại chỗ (<see cref="GridEditor.RemoveAxis"/>) + thông báo.</summary>
        public static GridTableResult Remove(GridSystem source, string rowId, GridLayoutOptions? options = null)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var result = new GridTableResult(source);
            GridTableRow? row = Row(source, rowId);
            if (row is null)
            {
                return result;
            }

            GridSystem system = source.Clone();
            foreach (string id in Enumerable.Reverse(row.AxisIds))
            {
                GridEditResult removed = GridEditor.RemoveAxis(system, id, options);
                system = removed.System;
                result.Messages.AddRange(removed.Messages);
            }

            system.Groups.RemoveAll(g => g.Id == rowId);
            result.System = system;
            return result;
        }

        private static GridTableResult AddGroup(GridSystem source, GridSystem system, GridGroup group, int count, string start)
        {
            system.Groups.Add(group);
            foreach (string name in GridNameSequence.From(start, count))
            {
                system.Axes.Add(new GridAxisDef { Name = name, Group = group.Id });
            }

            var result = new GridTableResult(source) { NewRowId = group.Id };
            return Commit(source, system, result, null);
        }

        private static GridSystem Prepare(GridSystem source) => (source ?? throw new ArgumentNullException(nameof(source))).Clone();

        /// <summary>Nhận lưới mới nếu không thêm lỗi cấu trúc / dựng hình so với lưới cũ.</summary>
        internal static GridTableResult Commit(GridSystem source, GridSystem system, GridTableResult result, GridLayoutOptions? options)
        {
            var before = new HashSet<string>(source.Validate().Concat(GridLayout.Compute(source, options).Errors));
            List<string> added = system.Validate().Concat(GridLayout.Compute(system, options).Errors).Where(e => !before.Contains(e)).Distinct().ToList();
            if (added.Count > 0)
            {
                result.Errors.AddRange(added);
                result.Messages.Clear();
                result.System = source;
                result.NewRowId = null;
                return result;
            }

            result.System = system;
            return result;
        }

        /// <summary>Nút góc khối chính: trục cuối nhóm song song thứ hai × trục cuối nhóm song song đầu (vd. D-5); không có / song song nhau → null.</summary>
        private static GridAnchor? CornerNode(GridSystem system)
        {
            List<GridGroup> parallels = system.Groups.Where(g => g.Kind == GridGroupKind.Parallel).Take(2).ToList();
            if (parallels.Count < 2 || Math.Abs(Math.Sin(parallels[0].Angle - parallels[1].Angle)) < 1e-6)
            {
                return null;
            }

            GridAxisDef? a = system.AxesOf(parallels[1].Id).LastOrDefault();
            GridAxisDef? b = system.AxesOf(parallels[0].Id).LastOrDefault();
            return a is null || b is null ? null : GridAnchor.AtNode(a.Id, b.Id);
        }

        private static GridAnchor? CloneAnchor(GridAnchor? anchor) => anchor is null
            ? null
            : new GridAnchor { Point = anchor.Point?.ToList(), Node = anchor.Node?.ToList(), Axis = anchor.Axis, Offset = anchor.Offset };

        private static List<double> Repeat(double value, int count) => Enumerable.Repeat(value, count).ToList();

        // ---------------------------------------------------------------- gộp trục lẻ (G3)

        /// <summary>
        /// Gợi ý gộp các trục lẻ CỐ ĐỊNH (nét CAD, trục đóng băng) thành nhóm (<see cref="GridSuggest"/>, spec grid-v2 mục Giao diện 1 — "Gộp?").
        /// Trục lẻ tương đối (trục phụ, xoay quanh nút) không gộp — giữ quan hệ gắn. Không đổi dữ liệu.
        /// </summary>
        public static List<GridMergeSuggestion> MergeSuggestions(GridSystem system, GridTolerances? tolerances = null)
        {
            List<GridAxisDef> loose = (system ?? throw new ArgumentNullException(nameof(system))).Axes
                .Where(a => string.IsNullOrEmpty(a.Group) && FixedCurve(a) != null).ToList();
            List<Curve2> curves = loose.Select(a => FixedCurve(a)!).ToList();
            return GridSuggest.Suggest(curves, tolerances)
                .Select(s => new GridMergeSuggestion(s, s.Indices.Select(i => loose[i].Id).ToList()))
                .ToList();
        }

        /// <summary>
        /// Gộp theo gợi ý: các trục (giữ mã + tên) thành một nhóm; hai đầu giữ đúng chỗ đang vẽ (đầu đặt tay), khoảng / bước / bán kính theo gợi ý
        /// (đã làm tròn). Trục đã đổi / mất → lỗi, không đổi lưới.
        /// </summary>
        public static GridTableResult Merge(GridSystem source, GridMergeSuggestion suggestion, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            List<GridAxisDef> axes = suggestion.AxisIds.Select(id => system.FindAxis(id)).Where(a => a != null).Select(a => a!).ToList();
            if (axes.Count != suggestion.AxisIds.Count || axes.Count < 2 || axes.Any(a => a.Group != null || FixedCurve(a) is null))
            {
                result.Errors.Add("Các trục của gợi ý đã đổi — mở lại bảng để gợi ý lại.");
                return result;
            }

            List<Curve2> before = axes.Select(a => FixedCurve(a)!).ToList();
            GridSuggestion s = suggestion.Suggestion;
            var group = new GridGroup();
            switch (s.Kind)
            {
                case GridGroupKind.Parallel:
                    group.KindText = GridGroup.ParallelKind;
                    group.Anchor = GridAnchor.AtPoint(s.Anchor.X, s.Anchor.Y);
                    group.Angle = s.Angle;
                    group.Side = s.Side;
                    group.Spacings = s.Spacings.ToList();
                    break;
                case GridGroupKind.Radial:
                    group.KindText = GridGroup.RadialKind;
                    group.Anchor = GridAnchor.AtPoint(s.Anchor.X, s.Anchor.Y);
                    group.StartAngle = s.StartAngle;
                    group.Steps = s.Steps.ToList();
                    break;
                default:
                    group.KindText = GridGroup.ConcentricKind;
                    group.Anchor = GridAnchor.AtPoint(s.Anchor.X, s.Anchor.Y);
                    group.Radii = s.Radii.ToList();
                    group.A0 = s.A0;
                    group.A1 = s.A1;
                    break;
            }

            system.Groups.Add(group);
            int at = axes.Select(a => system.Axes.IndexOf(a)).Min();
            foreach (GridAxisDef axis in axes)
            {
                system.Axes.Remove(axis);
                axis.Group = group.Id;
                axis.Line = null;
                axis.Arc = null;
            }

            system.Axes.InsertRange(Math.Min(at, system.Axes.Count), axes);

            // Hai đầu đặt tay đúng chỗ nét cũ (theo đường chứa mới của trục).
            GridLayoutResult laid = GridLayout.Compute(system, options);
            for (int i = 0; i < axes.Count; i++)
            {
                LaidOutAxis? now = laid.Axis(axes[i].Id);
                if (now is null)
                {
                    continue;
                }

                double Param(Vector2 p) => now.Curve.IsArc
                    ? Angles.Near((p - now.Curve.Center).Angle, now.Curve.StartAngle + (now.Curve.Sweep / 2))
                    : (p - now.CarrierPoint).Dot(now.CarrierDirection);
                double a = Param(before[i].Start), b = Param(before[i].End);
                axes[i].StartMode = axes[i].EndMode = GridAxisDef.ManualMode;
                axes[i].Start = Math.Min(a, b);
                axes[i].End = Math.Max(a, b);
            }

            return Commit(source, system, result, options);
        }

        private static Curve2? FixedCurve(GridAxisDef axis)
        {
            if (axis.Line != null && axis.Line.Count == 4)
            {
                var a = new Vector2(axis.Line[0], axis.Line[1]);
                var b = new Vector2(axis.Line[2], axis.Line[3]);
                return a.DistanceTo(b) > Tolerance.Length ? Curve2.Line(a, b) : null;
            }

            if (axis.Arc != null && axis.Arc.Count == 5 && axis.Arc[2] > 0)
            {
                double sweep = axis.Arc[4] - axis.Arc[3];
                return Curve2.Arc(new Vector2(axis.Arc[0], axis.Arc[1]), axis.Arc[2], axis.Arc[3], sweep > 0 ? sweep : sweep + (2 * Math.PI));
            }

            return null;
        }

        // ---------------------------------------------------------------- chữ ↔ số

        /// <summary>Dấu hiển thị của khoảng "cách trục": trục trong nhóm song song xếp phải → −1 (lưu = bên trái trục); còn lại +1.</summary>
        public static double OffsetSign(GridSystem system, string? axisId)
        {
            GridAxisDef? axis = system?.FindAxis(axisId);
            GridGroup? group = axis is null ? null : system!.FindGroup(axis.Group);
            return group != null && group.Kind == GridGroupKind.Parallel && group.StacksRight ? -1 : 1;
        }

        /// <summary>Điểm gắn → chữ: "gốc", "x, y", "D-5" (nút), "2 + 1200" (cách trục).</summary>
        public static string FormatAnchor(GridSystem system, GridAnchor? anchor)
        {
            if (anchor is null)
            {
                return string.Empty;
            }

            if (anchor.Node != null && anchor.Node.Count == 2)
            {
                return $"{NameOf(system, anchor.Node[0])}-{NameOf(system, anchor.Node[1])}";
            }

            if (anchor.Axis != null)
            {
                return $"{NameOf(system, anchor.Axis)} {Signed(Mm(anchor.Offset * OffsetSign(system, anchor.Axis)))}";
            }

            if (anchor.Point != null && anchor.Point.Count == 2)
            {
                return Math.Abs(anchor.Point[0]) < 1e-9 && Math.Abs(anchor.Point[1]) < 1e-9 ? "gốc" : $"{Mm(anchor.Point[0])}, {Mm(anchor.Point[1])}";
            }

            return string.Empty;
        }

        /// <summary>
        /// Chữ → điểm gắn: trống / "gốc" → (0, 0); "x, y" → điểm; "D-5" (hai tên trục, dấu - – × /) → nút; "2 + 1200" / "2 - 600" → cách trục;
        /// <paramref name="allowFan"/>: "quạt" / "quạt 9" → tâm = nhóm quạt (trả qua <paramref name="center"/>).
        /// </summary>
        public static bool TryParseAnchor(GridSystem system, string? text, bool allowFan, out GridAnchor? anchor, out string? center, out string error)
        {
            anchor = null;
            center = null;
            error = string.Empty;
            string value = (text ?? string.Empty).Trim();
            string lower = value.ToLowerInvariant();
            if (value.Length == 0 || lower == "gốc" || lower == "goc" || lower == "0")
            {
                anchor = GridAnchor.AtPoint(0, 0);
                return true;
            }

            foreach (string prefix in new[] { "tâm quạt", "tam quat", "quạt", "quat" })
            {
                if (lower.StartsWith(prefix, StringComparison.Ordinal))
                {
                    if (!allowFan)
                    {
                        error = "Chỉ nhóm cung mới lấy tâm theo nhóm quạt.";
                        return false;
                    }

                    string rest = value.Substring(prefix.Length).Trim();
                    GridGroup? fan = rest.Length == 0
                        ? system.Groups.LastOrDefault(g => g.Kind == GridGroupKind.Radial)
                        : system.FindGroup(FindByName(system, rest)?.Group);
                    if (fan is null || fan.Kind != GridGroupKind.Radial)
                    {
                        error = rest.Length == 0 ? "Lưới chưa có nhóm quạt." : $"Trục \"{rest}\" không thuộc nhóm quạt nào.";
                        return false;
                    }

                    center = fan.Id;
                    return true;
                }
            }

            int plus = value.LastIndexOf('+');
            if (plus > 0 && FindByName(system, value.Substring(0, plus)) is GridAxisDef baseAxis
                && TryParseNumber(value.Substring(plus + 1), out double ahead))
            {
                anchor = GridAnchor.OnAxis(baseAxis.Id, ahead * OffsetSign(system, baseAxis.Id));
                return true;
            }

            for (int i = 1; i < value.Length - 1; i++)
            {
                if ("-–×/".IndexOf(value[i]) < 0)
                {
                    continue;
                }

                GridAxisDef? left = FindByName(system, value.Substring(0, i));
                string rightText = value.Substring(i + 1);
                GridAxisDef? right = FindByName(system, rightText);
                if (left != null && right != null && left.Id != right.Id)
                {
                    anchor = GridAnchor.AtNode(left.Id, right.Id);
                    return true;
                }

                if (left != null && value[i] == '-' && TryParseNumber(rightText, out double back))
                {
                    anchor = GridAnchor.OnAxis(left.Id, -back * OffsetSign(system, left.Id));
                    return true;
                }
            }

            string[] parts = value.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && TryParseNumber(parts[0], out double x) && TryParseNumber(parts[1], out double y))
            {
                anchor = GridAnchor.AtPoint(x, y);
                return true;
            }

            error = $"Không hiểu điểm gắn \"{value}\" — gõ nút (vd. D-5), \"2 + 1200\" (cách trục 2), \"gốc\" hoặc toạ độ \"x, y\".";
            return false;
        }

        /// <summary>"R6000 R8000" (bán kính), số không có R = cộng thêm vào bán kính trước ("R6000 2x2000" = 6000, 8000, 10000).</summary>
        public static bool TryParseRadii(string? text, out List<double> radii, out string error)
        {
            radii = new List<double>();
            error = string.Empty;
            double last = 0;
            foreach (string raw in (text ?? string.Empty).Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string token = raw.Trim();
                if (token.StartsWith("R", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryParseNumber(token.Substring(1), out double r) || !(r > 0))
                    {
                        error = $"\"{raw}\": bán kính phải là số dương (mm).";
                        return false;
                    }

                    radii.Add(r);
                    last = r;
                    continue;
                }

                if (!GridSpacing.TryParse(token, out List<double> steps, out error))
                {
                    return false;
                }

                foreach (double step in steps)
                {
                    last += step;
                    radii.Add(last);
                }
            }

            if (radii.Count == 0)
            {
                error = "Cần ít nhất một bán kính (vd. R6000 R8000).";
                return false;
            }

            return true;
        }

        /// <summary>Tên trục: "1.." / một tên = dãy từ tên đó; nhiều tên = đúng các tên, thiếu thì đánh tiếp. Trống → giữ tên cũ, thiếu đánh tiếp.</summary>
        public static List<string> ParseNames(string? text, int count, IReadOnlyList<string>? previous = null)
        {
            string value = (text ?? string.Empty).Trim();
            if (value.EndsWith("..", StringComparison.Ordinal))
            {
                value = value.Substring(0, value.Length - 2).Trim();
            }

            List<string> tokens = value.Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
            if (tokens.Count == 0)
            {
                tokens = (previous ?? Array.Empty<string>()).Take(count).ToList();
                if (tokens.Count == 0)
                {
                    tokens.Add("1");
                }
            }

            if (tokens.Count == 1)
            {
                return GridNameSequence.From(tokens[0], count);
            }

            var names = tokens.Take(count).ToList();
            while (names.Count < count)
            {
                names.Add(GridNameSequence.Next(names[names.Count - 1]));
            }

            return names;
        }

        /// <summary>Tên → chữ gọn: dãy liên tiếp "1.."; còn lại liệt kê.</summary>
        public static string FormatNames(IReadOnlyList<string> names)
        {
            if (names.Count == 0)
            {
                return string.Empty;
            }

            if (names.Count > 1 && GridNameSequence.IsSequence(names))
            {
                return names[0].Trim() + "..";
            }

            return string.Join(" ", names.Select(n => n.Trim()));
        }

        private static bool TryParseRange(string? text, out double? a0, out double? a1, out string error)
        {
            a0 = a1 = null;
            error = string.Empty;
            string value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return true; // theo nhóm quạt / mặc định 0..90°
            }

            string[] parts = StripDegrees(value).Split(new[] { "..", "→", " " }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && TryParseNumber(parts[0], out double from) && TryParseNumber(parts[1], out double to) && to > from && to - from <= 360 + 1e-9)
            {
                a0 = Angles.ToRadians(from);
                a1 = Angles.ToRadians(to);
                return true;
            }

            error = $"Góc cung \"{value}\" — gõ \"đầu..cuối\" (độ, vd. 0..90), hoặc để trống theo nhóm quạt.";
            return false;
        }

        private static bool TryParseDegrees(string? text, out double radians)
        {
            bool ok = TryParseNumber(StripDegrees(text ?? string.Empty), out double degrees);
            radians = Angles.ToRadians(degrees);
            return ok;
        }

        private static string StripDegrees(string? text) => (text ?? string.Empty).Replace("°", string.Empty).Replace("độ", string.Empty);

        private static bool TryParseNumber(string? text, out double value) =>
            double.TryParse((text ?? string.Empty).Trim().Replace(" ", string.Empty), NumberStyles.Float, Inv, out value);

        private static GridAxisDef? FindByName(GridSystem system, string? name)
        {
            string key = (name ?? string.Empty).Trim();
            return key.Length == 0 ? null : system.Axes.FirstOrDefault(a => string.Equals(a.Name.Trim(), key, StringComparison.OrdinalIgnoreCase));
        }

        private static string NameOf(GridSystem system, string id) => system.FindAxis(id)?.Name ?? "?";

        private static bool Same(string? a, string? b) => string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.Ordinal);

        private static string Deg(double radians) => Round(Angles.ToDegrees(radians)).ToString("0.###", Inv);

        private static double Round(double value) => Math.Round(value, 6);

        private static string Mm(double value) => Math.Round(value, 2).ToString("0.##", Inv);

        private static string Signed(string number) => number.StartsWith("-", StringComparison.Ordinal) ? "- " + number.Substring(1) : "+ " + number;
    }
}
