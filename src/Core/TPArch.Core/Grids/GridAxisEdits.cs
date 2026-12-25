using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Thông số một trục cho mini panel trục (spec grid-v2 mục Giao diện 4, G3).</summary>
    public sealed class GridAxisInfo
    {
        internal GridAxisInfo(string id, string name, string title)
        {
            Id = id;
            Name = name;
            Title = title;
        }

        public string Id { get; }

        public string Name { get; }

        /// <summary>Dòng của trục trong bảng lưới ("Dọc 1–5", "Trục 2a · cách 2 + 1200").</summary>
        public string Title { get; }

        /// <summary>Nhãn ô khoảng ("Khoảng tới trục 1 (mm)", "Bước góc tới trục 9 (°)", "Bán kính (mm)"…); rỗng = trục không có ô này.</summary>
        public string GapLabel { get; internal set; } = string.Empty;

        /// <summary>Giá trị ô khoảng (mm hoặc độ); null = không sửa được ở đây (trục đầu nhóm, trục cố định).</summary>
        public double? Gap { get; internal set; }

        /// <summary>Bóng tên: both / start / end / none; rỗng = theo lưới.</summary>
        public string Bubble { get; internal set; } = string.Empty;

        /// <summary>Có đầu đặt tay (kéo grip đầu trục).</summary>
        public bool ManualEnds { get; internal set; }

        /// <summary>Đầu đầu / đầu cuối đã bỏ khóa gióng (kéo riêng) — <see cref="GridAxisDef.StartFree"/>.</summary>
        public bool StartFree { get; internal set; }

        public bool EndFree { get; internal set; }

        /// <summary>Bóng tên hai đầu (hiện / ẩn, hướng ra ngoài, riêng hay theo phía) — <see cref="GridBubbles.State"/>; null = trục chưa bố trí được.</summary>
        public GridBubbleState? Bubbles { get; internal set; }

        /// <summary>Tên nhóm chứa trục đang xếp giảm dần (E, D, C… / 5, 4, 3…) — <see cref="GridAxisEdits.IsDescending"/>; null = không đảo được (nhóm dưới 2 trục, trục lẻ).</summary>
        public bool? Descending { get; internal set; }
    }

    /// <summary>
    /// Sửa MỘT trục ngay trên bản vẽ (G3, spec grid-v2 mục Giao diện 3–4): mini panel trục, grip thân / đầu trục, vẽ trục mới hút trục / nút (lưu
    /// TƯƠNG ĐỐI). Toạ độ lưới (cục bộ). Mọi hàm trả bản sao; lỗi → lưới cũ (<see cref="GridTableResult.Ok"/> = false). Dấu khoảng "cách trục" như
    /// <see cref="GridTable"/>: dương = về phía các trục sau của nhóm chứa trục gốc.
    /// </summary>
    public static class GridAxisEdits
    {
        public static GridAxisInfo? Info(GridSystem system, string? axisId)
        {
            GridAxisDef? axis = system?.FindAxis(axisId);
            if (axis is null)
            {
                return null;
            }

            GridTableRow? row = GridTable.Rows(system!).FirstOrDefault(r => r.AxisIds.Contains(axis.Id));
            var info = new GridAxisInfo(axis.Id, axis.Name, row?.Title ?? axis.Name)
            {
                Bubble = axis.Bubble ?? string.Empty,
                ManualEnds = axis.StartManual || axis.EndManual,
                StartFree = axis.StartFree,
                EndFree = axis.EndFree,
                Bubbles = GridBubbles.State(system!, axis.Id),
                Descending = IsDescending(system!, axis.Id),
            };
            GridGroup? group = system!.FindGroup(axis.Group);
            if (group != null)
            {
                List<GridAxisDef> members = system.AxesOf(group.Id).ToList();
                int index = members.FindIndex(a => a.Id == axis.Id);
                string previous = index > 0 ? members[index - 1].Name : string.Empty;
                switch (group.Kind)
                {
                    case GridGroupKind.Parallel when index > 0 && index - 1 < group.Spacings.Count:
                        info.GapLabel = $"Khoảng tới trục {previous} (mm)";
                        info.Gap = group.Spacings[index - 1];
                        break;
                    case GridGroupKind.Radial when index > 0 && index - 1 < group.Steps.Count:
                        info.GapLabel = $"Bước góc tới trục {previous} (°)";
                        info.Gap = Math.Round(Angles.ToDegrees(group.Steps[index - 1]), 6);
                        break;
                    case GridGroupKind.Concentric when index < group.Radii.Count:
                        info.GapLabel = "Bán kính (mm)";
                        info.Gap = group.Radii[index];
                        break;
                    default:
                        info.GapLabel = "Trục đầu nhóm — dời bằng điểm gắn ở bảng lưới";
                        break;
                }
            }
            else if (axis.Ref != null)
            {
                info.GapLabel = $"Cách trục {system.FindAxis(axis.Ref)?.Name} (mm)";
                info.Gap = axis.Offset * GridTable.OffsetSign(system, axis.Ref);
            }
            else if (axis.Pivot != null)
            {
                info.GapLabel = "Phương trục (°)";
                info.Gap = Math.Round(Angles.ToDegrees(axis.Angle), 6);
            }

            return info;
        }

        /// <summary>Đổi tên (không trùng tên trục khác). <paramref name="renumberAfter"/>: các trục SAU trong nhóm đánh tiếp từ tên mới.</summary>
        public static GridTableResult Rename(GridSystem source, string axisId, string name, bool renumberAfter, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            string value = (name ?? string.Empty).Trim();
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null || value.Length == 0)
            {
                result.Errors.Add(axis is null ? "Không còn trục này." : "Trục cần có tên.");
                return result;
            }

            var changed = new List<GridAxisDef> { axis };
            axis.Name = value;
            if (renumberAfter && axis.Group != null)
            {
                List<GridAxisDef> members = system.AxesOf(axis.Group).ToList();
                int index = members.IndexOf(axis);
                List<string> names = GridNameSequence.From(value, members.Count - index);
                for (int i = index + 1; i < members.Count; i++)
                {
                    members[i].Name = names[i - index];
                    changed.Add(members[i]);
                }
            }

            foreach (GridAxisDef other in changed)
            {
                if (system.Axes.Any(a => !changed.Contains(a) && string.Equals(a.Name.Trim(), other.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    result.Errors.Add($"Đã có trục tên \"{other.Name}\" — chọn tên khác.");
                    return result;
                }
            }

            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Tên nhóm chứa trục đang xếp giảm dần theo thứ tự trục (tên trục đầu "lớn" hơn tên trục cuối: số theo giá trị, chữ theo bảng chữ trục). null = trục lẻ / nhóm dưới
        /// 2 trục / hai tên đầu cuối không so được.
        /// </summary>
        public static bool? IsDescending(GridSystem system, string? axisId)
        {
            GridAxisDef? axis = system?.FindAxis(axisId);
            if (axis?.Group is null)
            {
                return null;
            }

            List<GridAxisDef> members = system!.AxesOf(axis.Group).ToList();
            if (members.Count < 2)
            {
                return null;
            }

            int order = CompareNames(members[0].Name, members[members.Count - 1].Name);
            return order == 0 ? (bool?)null : order > 0;
        }

        /// <summary>
        /// Ô "Giảm dần" của mini panel (11/12): đảo tên các trục trong nhóm chứa trục (A, B… E ↔ E, D… A; 1… 5 ↔ 5… 1) khi thứ tự đang khác <paramref name="descending"/>.
        /// CHỈ đổi chữ trong bóng — vị trí, khoảng, đầu trục giữ nguyên; trục phụ gắn trục trong nhóm ("2a") đổi theo tên mới của trục gốc ("4a").
        /// </summary>
        public static GridTableResult SetDescending(GridSystem source, string axisId, bool descending, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            bool? now = IsDescending(system, axisId);
            if (now is null)
            {
                result.Errors.Add("Nhóm trục này không đảo thứ tự tên được.");
                return result;
            }

            if (now.Value == descending)
            {
                return GridTable.Commit(source, system, result, options);
            }

            List<GridAxisDef> members = system.AxesOf(axis.Group!).ToList();
            List<string> names = members.Select(a => a.Name).ToList();
            var renamed = new Dictionary<string, string>(StringComparer.Ordinal); // id trục gốc → tên mới
            var changed = new List<GridAxisDef>();
            for (int i = 0; i < members.Count; i++)
            {
                string name = names[members.Count - 1 - i];
                renamed[members[i].Id] = name;
                if (!string.Equals(members[i].Name, name, StringComparison.Ordinal))
                {
                    members[i].Name = name;
                    changed.Add(members[i]);
                }
            }

            // Trục phụ của nhóm mang tên trục đứng trước ("2a" giữa 2 và 3, kể cả khi gắn trục 3) → đổi phần đầu theo tên mới của trục đó.
            foreach (GridAxisDef sub in system.Axes.Where(a => a.Group is null && a.Ref != null && renamed.ContainsKey(a.Ref)))
            {
                string own = (sub.Name ?? string.Empty).Trim();
                int match = -1;
                for (int i = 0; i < members.Count; i++)
                {
                    string old = names[i].Trim();
                    if (old.Length > 0 && own.Length > old.Length && own.StartsWith(old, StringComparison.OrdinalIgnoreCase)
                        && (match < 0 || old.Length > names[match].Trim().Length))
                    {
                        match = i;
                    }
                }

                if (match >= 0)
                {
                    sub.Name = renamed[members[match].Id].Trim() + own.Substring(names[match].Trim().Length);
                    changed.Add(sub);
                }
            }

            foreach (GridAxisDef other in changed)
            {
                if (system.Axes.Any(a => !changed.Contains(a) && a != other && string.Equals(a.Name.Trim(), other.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    result.Errors.Add($"Đã có trục tên \"{other.Name}\" — chưa đảo được.");
                    return result;
                }
            }

            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>So hai tên trục: cùng là số → theo giá trị; cùng là chữ trục → theo bảng chữ (bỏ I, O); cùng phần đầu + đuôi số (X1, X12) → theo số; còn lại theo chữ.</summary>
        private static int CompareNames(string? a, string? b)
        {
            string x = (a ?? string.Empty).Trim(), y = (b ?? string.Empty).Trim();
            if (TrailingNumber(x, out string px, out long nx) && TrailingNumber(y, out string py, out long ny) && string.Equals(px, py, StringComparison.OrdinalIgnoreCase))
            {
                return nx.CompareTo(ny);
            }

            if (GridNameSequence.LetterIndex(x) is int lx && GridNameSequence.LetterIndex(y) is int ly)
            {
                return lx.CompareTo(ly);
            }

            return string.Compare(x, y, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TrailingNumber(string text, out string prefix, out long number)
        {
            int digits = 0;
            while (digits < text.Length && char.IsDigit(text[text.Length - 1 - digits]))
            {
                digits++;
            }

            prefix = text.Substring(0, text.Length - digits);
            number = 0;
            return digits > 0 && digits <= 18 && long.TryParse(text.Substring(text.Length - digits), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out number);
        }

        /// <summary>
        /// Ô khoảng của mini panel (xem <see cref="GridAxisInfo.Gap"/>): khoảng / bước góc tới trục trước, bán kính, khoảng cách trục gốc, phương.
        /// <paramref name="chain"/> = "Cả dãy" (V4 câu 6): true → các trục sau trong nhóm dời theo; false (mặc định của mini panel, như Revit) → CHỈ trục này dời, khoảng tới
        /// trục sau bù lại (trục sau đứng yên).
        /// </summary>
        public static GridTableResult SetGap(GridSystem source, string axisId, double value, GridLayoutOptions? options = null, bool chain = true)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            GridGroup? group = system.FindGroup(axis.Group);
            if (group != null)
            {
                List<GridAxisDef> members = system.AxesOf(group.Id).ToList();
                int index = members.IndexOf(axis);
                switch (group.Kind)
                {
                    case GridGroupKind.Parallel when index > 0:
                    case GridGroupKind.Radial when index > 0:
                        if (!(value > 0))
                        {
                            result.Errors.Add("Khoảng phải lớn hơn 0.");
                            return result;
                        }

                        if (group.Kind == GridGroupKind.Parallel)
                        {
                            if (!Shift(group.Spacings, index, value - group.Spacings[index - 1], chain, members, result))
                            {
                                return result;
                            }
                        }
                        else
                        {
                            if (!Shift(group.Steps, index, Angles.ToRadians(value) - group.Steps[index - 1], chain, members, result))
                            {
                                return result;
                            }
                        }

                        break;
                    case GridGroupKind.Concentric:
                        if (!(value > 0))
                        {
                            result.Errors.Add("Bán kính phải lớn hơn 0.");
                            return result;
                        }

                        ShiftRadii(group.Radii, index, value - group.Radii[index], chain);
                        break;
                    default:
                        result.Errors.Add("Trục đầu nhóm: dời bằng điểm gắn ở bảng lưới.");
                        return result;
                }
            }
            else if (axis.Ref != null)
            {
                axis.Offset = value * GridTable.OffsetSign(system, axis.Ref);
            }
            else if (axis.Pivot != null)
            {
                axis.Angle = Angles.ToRadians(value);
            }
            else
            {
                result.Errors.Add("Trục cố định (nét CAD): kéo grip hai đầu để sửa.");
                return result;
            }

            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Dim ảo tới trục SAU (V4 câu 6, gõ số trên dim như Revit): khoảng từ trục <paramref name="axisId"/> tới trục kế tiếp trong nhóm song song = <paramref name="value"/>.
        /// Không "Cả dãy" → trục ĐANG CHỌN dời (trục sau đứng yên); "Cả dãy" → trục sau + các trục sau nữa dời, trục đang chọn đứng yên. Trục cuối nhóm / nhóm không song song → lỗi.
        /// </summary>
        public static GridTableResult SetNextGap(GridSystem source, string axisId, double value, GridLayoutOptions? options = null, bool chain = true)
        {
            var result = new GridTableResult(source);
            GridAxisDef? axis = source.FindAxis(axisId);
            GridGroup? group = axis is null ? null : source.FindGroup(axis.Group);
            List<GridAxisDef> members = group is null ? new List<GridAxisDef>() : source.AxesOf(group.Id).ToList();
            int index = axis is null ? -1 : members.IndexOf(axis);
            if (group is null || group.Kind != GridGroupKind.Parallel || index < 0 || index >= members.Count - 1)
            {
                result.Errors.Add("Trục này không có trục song song phía sau.");
                return result;
            }

            if (!(value > 0))
            {
                result.Errors.Add("Khoảng phải lớn hơn 0.");
                return result;
            }

            if (chain)
            {
                return SetGap(source, members[index + 1].Id, value, options, chain: true);
            }

            LaidOutAxis? laid = GridLayout.Compute(source, options).Axis(axisId);
            if (laid is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            Vector2 u = laid.CarrierDirection;
            Vector2 n = group.StacksRight ? new Vector2(u.Y, -u.X) : u.PerpendicularLeft();
            double delta = group.Spacings[index] - value; // dời trục đang chọn về phía trục sau
            return MoveBody(source, axisId, laid.CarrierPoint + (n * delta), options, 0, chain: false);
        }

        /// <summary>
        /// Dim ảo của trục phụ (11/12, <see cref="GridAxisDims.Neighbor"/>): khoảng từ trục <paramref name="axisId"/> tới trục thẳng song song tên <paramref name="target"/> =
        /// <paramref name="value"/> — trục đang chọn dời (giữ bên của trục kia), trục kia đứng yên.
        /// </summary>
        public static GridTableResult SetDistance(GridSystem source, string axisId, string target, double value, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            if (!(value > 0))
            {
                result.Errors.Add("Khoảng phải lớn hơn 0.");
                return result;
            }

            GridLayoutResult layout = GridLayout.Compute(source, options);
            LaidOutAxis? self = layout.Axis(axisId);
            LaidOutAxis? other = layout.Axes.FirstOrDefault(a => a.Id != axisId && string.Equals(a.Name?.Trim(), (target ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));
            Vector2 u = self?.CarrierDirection.Normalized() ?? default;
            Vector2 v = other?.CarrierDirection.Normalized() ?? default;
            if (self is null || other is null || self.Curve.IsArc || other.Curve.IsArc || Math.Abs((u.X * v.Y) - (u.Y * v.X)) > 1e-3)
            {
                result.Errors.Add(self is null ? "Không còn trục này." : $"Không đo được tới trục \"{target}\".");
                return result;
            }

            Vector2 n = self.CarrierDirection.Normalized().PerpendicularLeft();
            double s = (other.CarrierPoint - self.CarrierPoint).Dot(n);
            if (Math.Abs(s) <= Tolerance.Length)
            {
                result.Errors.Add($"Trục trùng trục \"{target}\".");
                return result;
            }

            double delta = s - (Math.Sign(s) * value);
            return MoveBody(source, axisId, self.CarrierPoint + (n * delta), options, 0, chain: false);
        }

        /// <summary>Bóng tên: <see cref="GridAxisDef.BubbleBoth"/> / start / end / none; null / rỗng = theo lưới.</summary>
        public static GridTableResult SetBubble(GridSystem source, string axisId, string? mode, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            string? value = string.IsNullOrWhiteSpace(mode) ? null : mode!.Trim();
            if (value != null && value != GridAxisDef.BubbleBoth && value != GridAxisDef.BubbleStart && value != GridAxisDef.BubbleEnd
                && value != GridAxisDef.BubbleNone)
            {
                result.Errors.Add($"Kiểu bóng tên \"{mode}\" không hợp lệ.");
                return result;
            }

            axis.Bubble = value;
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Hai đầu về tự động (tới giao điểm ngoài cùng + đoạn thò). Trục cố định (nét CAD) → kéo dài tự động.</summary>
        public static GridTableResult AutoEnds(GridSystem source, string axisId, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            axis.StartMode = axis.EndMode = GridAxisDef.AutoMode;
            axis.Start = axis.End = 0;
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Grip ĐẦU trục (<paramref name="end"/> = false: đầu đầu): đầu đó thành đặt tay tại hình chiếu của <paramref name="to"/> lên đường chứa trục.
        /// </summary>
        public static GridTableResult MoveEnd(GridSystem source, string axisId, bool end, Vector2 to, GridLayoutOptions? options = null) =>
            end ? SetEnds(source, axisId, null, to, options) : SetEnds(source, axisId, to, null, options);

        /// <summary>
        /// Đặt tay một hoặc cả hai đầu cùng lúc (null = giữ đầu đó) tại hình chiếu lên đường chứa trục. Trục dời dọc theo chính nó xa hơn chiều dài của nó thì phải đặt hai đầu một
        /// lần: đặt từng đầu sẽ có lúc hai đầu trùng nhau.
        /// </summary>
        public static GridTableResult SetEnds(GridSystem source, string axisId, Vector2? start, Vector2? end, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            LaidOutAxis? laid = GridLayout.Compute(source, options).Axis(axisId);
            if (axis is null || laid is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            PutEnds(axis, laid, start, end);
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Ghi đầu đặt tay lên <paramref name="axis"/>; <paramref name="laid"/> = hình đang vẽ của chính trục đó.</summary>
        internal static void PutEnds(GridAxisDef axis, LaidOutAxis laid, Vector2? start, Vector2? end)
        {
            double Param(Vector2 to) => laid.Curve.IsArc
                ? Angles.Near((to - laid.Curve.Center).Angle, laid.Curve.StartAngle + (laid.Curve.Sweep / 2))
                : (to - laid.CarrierPoint).Dot(laid.CarrierDirection);
            if (start is Vector2 s)
            {
                axis.StartMode = GridAxisDef.ManualMode;
                axis.Start = Param(s);
            }

            if (end is Vector2 e)
            {
                axis.EndMode = GridAxisDef.ManualMode;
                axis.End = Param(e);
            }

            if ((axis.Line != null || axis.Arc != null) && start.HasValue != end.HasValue)
            {
                // Trục cố định: hai đầu lưu trong toạ độ nét — giữ đầu kia đúng chỗ đang vẽ (trục khác: đầu kia vẫn tự động).
                FixOtherEnd(axis, laid, end.HasValue);
            }
        }

        /// <summary>Trục cố định: mang đúng nét của nó (nét CAD, trục đơn), không theo nhóm / trục khác / nút.</summary>
        public static bool IsFixed(GridAxisDef? axis) =>
            axis != null && axis.Group is null && axis.Ref is null && axis.Pivot is null && (axis.Line != null || axis.Arc != null);

        /// <summary>Trục cố định nhận thẳng nét mới (toạ độ lưới): dời, xoay, lật, kéo lệch một đầu, uốn thành cung đều được.</summary>
        public static GridTableResult SetCurve(GridSystem source, string axisId, Curve2 curve, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            if (axis is null || !IsFixed(axis))
            {
                result.Errors.Add(axis is null ? "Không còn trục này." : "Trục này đi theo nhóm hoặc trục khác.");
                return result;
            }

            PutCurve(axis, curve);
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Thêm trục cố định đúng nét <paramref name="curve"/> (toạ độ lưới) — bản chép, trục lấy lại sau khi xóa. Tên trống → đánh tiếp dãy (<see cref="GridSingleAxis.Name"/>); bóng
        /// tên hai đầu như <paramref name="like"/>.
        /// </summary>
        public static GridTableResult AddCurve(GridSystem source, Curve2 curve, string? name = null, GridAxisDef? like = null, GridLayoutOptions? options = null)
        {
            if (curve is null)
            {
                throw new ArgumentNullException(nameof(curve));
            }

            GridSystem system = source.Clone();
            var axis = new GridAxisDef
            {
                Name = Name(system, name, () => curve.IsArc ? GridNameSequence.NextLetter(system) : GridSingleAxis.Name(system, curve.Start, curve.End, options?.Tolerances)),
                Bubble = like?.Bubble,
                StartFree = like?.StartFree ?? false,
                EndFree = like?.EndFree ?? false,
            };
            PutCurve(axis, curve);
            system.Axes.Add(axis);
            var result = new GridTableResult(source) { NewRowId = axis.Id };
            return GridTable.Commit(source, system, result, options);
        }

        internal static void PutCurve(GridAxisDef axis, Curve2 curve)
        {
            axis.Line = curve.IsArc ? null : new List<double> { curve.Start.X, curve.Start.Y, curve.End.X, curve.End.Y };
            axis.Arc = curve.IsArc ? new List<double> { curve.Center.X, curve.Center.Y, curve.Radius, curve.StartAngle, curve.EndAngle } : null;
            axis.StartMode = axis.EndMode = null; // trục cố định: hai đầu đúng như nét
            axis.Start = axis.End = 0;
        }

        /// <summary>
        /// Grip THÂN trục: song song (không phải trục đầu nhóm) → khoảng tới trục trước = khoảng tới <paramref name="to"/> (trục sau + thứ gắn vào dịch
        /// theo); trục đầu nhóm gắn ĐIỂM → dời cả nhóm; quạt → bước góc; cung → bán kính; trục phụ → khoảng cách trục gốc; trục xoay quanh nút → phương
        /// qua <paramref name="to"/>; trục cố định → dời song song. Kết quả khoảng ≤ 0 → lỗi. <paramref name="step"/> &gt; 0: khoảng / độ dời / bán
        /// kính làm tròn theo bước (mm) — kéo grip ra số tròn.
        /// </summary>
        /// <remarks><paramref name="chain"/> = "Cả dãy" (V4 câu 6): false → CHỈ trục này dời (khoảng tới trục sau bù lại; trục đầu nhóm: các trục sau đứng yên).</remarks>
        public static GridTableResult MoveBody(GridSystem source, string axisId, Vector2 to, GridLayoutOptions? options = null, double step = 0, bool chain = true)
        {
            double Snap(double value) => step > 0 ? Math.Round(value / step) * step : value;
            var result = new GridTableResult(source);
            GridLayoutResult layout = GridLayout.Compute(source, options);
            GridSystem system = source.Clone();
            GridAxisDef? axis = system.FindAxis(axisId);
            LaidOutAxis? laid = layout.Axis(axisId);
            if (axis is null || laid is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            GridGroup? group = system.FindGroup(axis.Group);
            if (group != null)
            {
                List<GridAxisDef> members = system.AxesOf(group.Id).ToList();
                int index = members.IndexOf(axis);
                switch (group.Kind)
                {
                    case GridGroupKind.Parallel:
                    {
                        Vector2 u = laid.CarrierDirection;
                        Vector2 n = group.StacksRight ? new Vector2(u.Y, -u.X) : u.PerpendicularLeft();
                        if (index == 0)
                        {
                            if (group.Anchor?.Point is null)
                            {
                                result.Errors.Add("Trục đầu nhóm gắn vào nút / trục khác — dời bằng điểm gắn ở bảng lưới.");
                                return result;
                            }

                            double shift = Snap((to - laid.CarrierPoint).Dot(n));
                            if (!chain && group.Spacings.Count > 0 && members.Count > 1)
                            {
                                if (!(group.Spacings[0] - shift > Tolerance.Length))
                                {
                                    result.Errors.Add($"Trục phải nằm trước trục {members[1].Name} (khoảng > 0).");
                                    return result;
                                }

                                group.Spacings[0] -= shift; // chỉ trục đầu dời, các trục sau đứng yên
                            }

                            Vector2 moved = new Vector2(group.Anchor.Point[0], group.Anchor.Point[1]) + (n * shift);
                            GridEditor.SetAnchorKeepingBlock(system, group, GridAnchor.AtPoint(moved.X, moved.Y)); // nhóm cắt nó (cùng điểm gắn cũ) vẫn kéo dài tới nhau
                            break;
                        }

                        LaidOutAxis? previous = layout.Axis(members[index - 1].Id);
                        double gap = Snap((to - (previous ?? laid).CarrierPoint).Dot(n));
                        if (!(gap > Tolerance.Length))
                        {
                            result.Errors.Add($"Trục phải nằm sau trục {members[index - 1].Name} (khoảng > 0).");
                            return result;
                        }

                        if (!Shift(group.Spacings, index, gap - group.Spacings[index - 1], chain, members, result))
                        {
                            return result;
                        }

                        break;
                    }

                    case GridGroupKind.Radial:
                    {
                        if (index == 0)
                        {
                            group.StartAngle = (to - laid.CarrierPoint).Angle;
                            break;
                        }

                        LaidOutAxis? previous = layout.Axis(members[index - 1].Id);
                        double from = (previous ?? laid).CarrierDirection.Angle;
                        double turn = Angles.Normalize((to - laid.CarrierPoint).Angle - from);
                        if (!(turn > Tolerance.Unit) || turn >= Math.PI)
                        {
                            result.Errors.Add($"Trục phải nằm sau trục {members[index - 1].Name} (ngược chiều kim đồng hồ).");
                            return result;
                        }

                        if (!Shift(group.Steps, index, turn - group.Steps[index - 1], chain, members, result))
                        {
                            return result;
                        }

                        break;
                    }

                    case GridGroupKind.Concentric:
                        ShiftRadii(group.Radii, index, Snap((to - laid.Curve.Center).Length) - group.Radii[index], chain);
                        break;
                }
            }
            else if (axis.Ref != null)
            {
                LaidOutAxis? reference = layout.Axis(axis.Ref);
                if (reference is null)
                {
                    result.Errors.Add("Trục gốc không dựng được.");
                    return result;
                }

                axis.Offset = Snap(reference.Curve.IsArc
                    ? (to - reference.Curve.Center).Length - reference.Curve.Radius
                    : (to - reference.CarrierPoint).Dot(reference.CarrierDirection.PerpendicularLeft()));
            }
            else if (axis.Pivot != null)
            {
                axis.Angle = (to - laid.CarrierPoint).Angle;
            }
            else if (axis.Line != null && axis.Line.Count == 4)
            {
                Vector2 n = laid.CarrierDirection.PerpendicularLeft();
                Vector2 shift = n * Snap((to - laid.CarrierPoint).Dot(n));
                axis.Line = new List<double> { axis.Line[0] + shift.X, axis.Line[1] + shift.Y, axis.Line[2] + shift.X, axis.Line[3] + shift.Y };
            }
            else if (axis.Arc != null && axis.Arc.Count == 5)
            {
                axis.Arc[2] = Snap((to - new Vector2(axis.Arc[0], axis.Arc[1])).Length);
            }

            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>
        /// Đổi khoảng / bước tới trục thứ <paramref name="index"/> (≥ 1) thêm <paramref name="delta"/>. Không "Cả dãy" và có trục sau → khoảng tới trục sau bù lại (trục sau
        /// đứng yên); khoảng bù ≤ 0 (trục vượt qua trục sau) → lỗi, không đổi.
        /// </summary>
        private static bool Shift(List<double> gaps, int index, double delta, bool chain, List<GridAxisDef> members, GridTableResult result)
        {
            if (!chain && index < gaps.Count)
            {
                if (!(gaps[index] - delta > Tolerance.Unit))
                {
                    result.Errors.Add($"Trục phải nằm trước trục {members[index + 1].Name} — bật \"Cả dãy\" để dời cả các trục sau.");
                    return false;
                }

                gaps[index] -= delta;
            }

            gaps[index - 1] += delta;
            return true;
        }

        /// <summary>Bán kính trục cung thứ <paramref name="index"/> thêm <paramref name="delta"/>; "Cả dãy" → các cung sau thêm cùng số.</summary>
        private static void ShiftRadii(List<double> radii, int index, double delta, bool chain)
        {
            for (int i = index; i < radii.Count && (i == index || chain); i++)
            {
                radii[i] += delta;
            }
        }

        /// <summary>Xóa trục (thứ gắn vào đứng yên tại chỗ + thông báo — <see cref="GridEditor.RemoveAxis"/>).</summary>
        public static GridTableResult Remove(GridSystem source, string axisId, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            if (source.FindAxis(axisId) is null)
            {
                result.Errors.Add("Không còn trục này.");
                return result;
            }

            if (source.Axes.Count <= 1)
            {
                result.Errors.Add("Lưới cần ít nhất một trục.");
                return result;
            }

            GridEditResult removed = GridEditor.RemoveAxis(source, axisId, options);
            result.Messages.AddRange(removed.Messages);
            return GridTable.Commit(source, removed.System, result, options);
        }

        /// <summary>
        /// Nhiều sửa nối tiếp (vd. kéo nhiều grip một lần): mỗi bước nhận lưới của bước trước; một bước lỗi → không đổi gì (lưới gốc + lỗi). Thông báo
        /// gom lại.
        /// </summary>
        public static GridTableResult Chain(GridSystem source, IEnumerable<Func<GridSystem, GridTableResult>> steps)
        {
            var result = new GridTableResult(source);
            GridSystem current = source;
            foreach (Func<GridSystem, GridTableResult> step in steps ?? Enumerable.Empty<Func<GridSystem, GridTableResult>>())
            {
                GridTableResult done = step(current);
                if (!done.Ok)
                {
                    result.Errors.AddRange(done.Errors);
                    result.Messages.Clear();
                    return result;
                }

                result.Messages.AddRange(done.Messages);
                current = done.System;
            }

            result.System = current;
            return result;
        }

        // ---------------------------------------------------------------- thêm trục (TPA_GRID_AXIS)

        /// <summary>
        /// Trục phụ song song / đồng tâm cách trục <paramref name="refAxisId"/> một khoảng <paramref name="distance"/> (dấu như bảng lưới). Tên trống →
        /// gợi ý (<see cref="SuggestSubName"/>: giữa 2 và 3 → "2a").
        /// </summary>
        public static GridTableResult AddOffset(GridSystem source, string refAxisId, double distance, string? name = null, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            if (source.FindAxis(refAxisId) is null)
            {
                result.Errors.Add("Không có trục gốc.");
                return result;
            }

            if (Math.Abs(distance) < Tolerance.Length)
            {
                result.Errors.Add("Khoảng cách phải khác 0 (trục mới trùng trục gốc).");
                return result;
            }

            GridSystem system = source.Clone();
            var axis = new GridAxisDef
            {
                Name = Name(system, name, () => SuggestSubName(system, refAxisId, distance)),
                Ref = refAxisId,
                Offset = distance * GridTable.OffsetSign(system, refAxisId),
            };
            system.Axes.Add(axis);
            result.NewRowId = axis.Id;
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Trục lẻ thẳng qua <paramref name="pivot"/> (nút / điểm / cách trục) theo phương <paramref name="angle"/> (radian).</summary>
        public static GridTableResult AddPivot(GridSystem source, GridAnchor pivot, double angle, string? name = null, GridLayoutOptions? options = null)
        {
            if (pivot is null)
            {
                throw new ArgumentNullException(nameof(pivot));
            }

            GridSystem system = source.Clone();
            var axis = new GridAxisDef { Name = Name(system, name, () => GridNameSequence.NextNumber(system)), Pivot = pivot, Angle = angle };
            system.Axes.Add(axis);
            var result = new GridTableResult(source) { NewRowId = axis.Id };
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Trục vuông góc trục <paramref name="axisId"/> (tại điểm gần nhất), qua <paramref name="at"/>.</summary>
        public static GridTableResult AddPerpendicular(GridSystem source, string axisId, GridAnchor at, Vector2 near, string? name = null,
            GridLayoutOptions? options = null)
        {
            LaidOutAxis? laid = GridLayout.Compute(source, options).Axis(axisId);
            if (laid is null)
            {
                var failed = new GridTableResult(source);
                failed.Errors.Add("Không có trục để vuông góc.");
                return failed;
            }

            Vector2 tangent = laid.Curve.TangentAt(laid.Curve.ClosestParameter(near));
            return AddPivot(source, at, tangent.Angle + (Math.PI / 2), name, options);
        }

        /// <summary>
        /// Trục thẳng vẽ từ <paramref name="a"/> tới <paramref name="b"/>: đầu <paramref name="a"/> hút nút / điểm gắn (<paramref name="at"/>) → trục lẻ
        /// TƯƠNG ĐỐI xoay quanh nút (đi theo lưới); không hút → trục cố định hai đầu như vẽ.
        /// </summary>
        public static GridTableResult AddLine(GridSystem source, Vector2 a, Vector2 b, GridAnchor? at, string? name = null, GridLayoutOptions? options = null)
        {
            if (a.DistanceTo(b) < Tolerance.Length)
            {
                var failed = new GridTableResult(source);
                failed.Errors.Add("Hai điểm trùng nhau.");
                return failed;
            }

            if (at != null)
            {
                return AddPivot(source, at, (b - a).Angle, name, options);
            }

            GridSystem system = source.Clone();
            var axis = new GridAxisDef { Name = Name(system, name, () => GridNameSequence.NextNumber(system)), Line = new List<double> { a.X, a.Y, b.X, b.Y } };
            system.Axes.Add(axis);
            var result = new GridTableResult(source) { NewRowId = axis.Id };
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Trục cung qua ba điểm (đầu → giữa → cuối); ba điểm thẳng hàng → lỗi. Trục cố định (cung tuyệt đối).</summary>
        public static GridTableResult AddArc(GridSystem source, Vector2 start, Vector2 middle, Vector2 end, string? name = null, GridLayoutOptions? options = null)
        {
            var result = new GridTableResult(source);
            if (!(ArcThrough(start, middle, end) is Curve2 arc))
            {
                result.Errors.Add("Ba điểm thẳng hàng — không dựng được cung.");
                return result;
            }

            GridSystem system = source.Clone();
            var axis = new GridAxisDef
            {
                Name = Name(system, name, () => GridNameSequence.NextLetter(system)),
                Arc = new List<double> { arc.Center.X, arc.Center.Y, arc.Radius, arc.StartAngle, arc.EndAngle },
            };
            system.Axes.Add(axis);
            result.NewRowId = axis.Id;
            return GridTable.Commit(source, system, result, options);
        }

        /// <summary>Cung qua ba điểm (quét ngược chiều kim đồng hồ, chứa điểm giữa); thẳng hàng → null.</summary>
        public static Curve2? ArcThrough(Vector2 a, Vector2 b, Vector2 c)
        {
            double d = 2 * ((a.X * (b.Y - c.Y)) + (b.X * (c.Y - a.Y)) + (c.X * (a.Y - b.Y)));
            if (Math.Abs(d) < Tolerance.Length * Math.Max(1, a.DistanceTo(c)))
            {
                return null;
            }

            double a2 = a.Dot(a), b2 = b.Dot(b), c2 = c.Dot(c);
            var center = new Vector2(
                ((a2 * (b.Y - c.Y)) + (b2 * (c.Y - a.Y)) + (c2 * (a.Y - b.Y))) / d,
                ((a2 * (c.X - b.X)) + (b2 * (a.X - c.X)) + (c2 * (b.X - a.X))) / d);
            double r = center.DistanceTo(a);
            double ta = (a - center).Angle, tb = Angles.Normalize((b - center).Angle - ta), tc = Angles.Normalize((c - center).Angle - ta);
            // Đi ngược chiều kim đồng hồ từ a: gặp b trước c → a là đầu; không thì c là đầu (đổi chiều).
            return tb < tc
                ? Curve2.Arc(center, r, ta, tc)
                : Curve2.Arc(center, r, (c - center).Angle, Angles.Normalize(ta - (c - center).Angle));
        }

        /// <summary>
        /// Tên trục phụ: trục gốc trong nhóm song song + khoảng cách về phía trục SAU → "&lt;gốc&gt;a"; về phía trục TRƯỚC → "&lt;trục trước&gt;a"
        /// (giữa 2 và 3 luôn là "2a"); không có nhóm → "&lt;gốc&gt;a".
        /// </summary>
        public static string SuggestSubName(GridSystem system, string refAxisId, double distance)
        {
            GridAxisDef? axis = system.FindAxis(refAxisId);
            if (axis is null)
            {
                return GridNameSequence.NextNumber(system);
            }

            GridAxisDef parent = axis;
            if (distance < 0 && system.FindGroup(axis.Group) is GridGroup group && group.Kind == GridGroupKind.Parallel)
            {
                List<GridAxisDef> members = system.AxesOf(group.Id).ToList();
                int index = members.IndexOf(axis);
                if (index > 0)
                {
                    parent = members[index - 1];
                }
            }

            return GridNameSequence.SubName(system, parent.Name);
        }

        // ---------------------------------------------------------------- hút

        /// <summary>Trục gần <paramref name="point"/> nhất trong <paramref name="radius"/> (khoảng tới đoạn trục đang vẽ); không có → null.</summary>
        public static string? NearestAxis(GridLayoutResult layout, Vector2 point, double radius)
        {
            LaidOutAxis? best = layout?.Axes.OrderBy(a => a.Curve.DistanceTo(point)).FirstOrDefault();
            return best != null && best.Curve.DistanceTo(point) <= radius ? best.Id : null;
        }

        /// <summary>Nút gần <paramref name="point"/> nhất trong <paramref name="radius"/> → điểm gắn nút (đi theo lưới); không có → null.</summary>
        public static GridAnchor? SnapNode(GridLayoutResult layout, Vector2 point, double radius, out Vector2 at)
        {
            at = point;
            LaidOutNode? best = layout?.Nodes.OrderBy(n => n.Point.DistanceTo(point)).FirstOrDefault();
            if (best is null || best.Point.DistanceTo(point) > radius)
            {
                return null;
            }

            at = best.Point;
            return GridAnchor.AtNode(best.Ref.A, best.Ref.B);
        }

        /// <summary>Khoảng (dấu như bảng lưới) từ trục <paramref name="axisId"/> tới <paramref name="point"/>: trục thẳng = theo pháp tuyến, cung = theo bán kính.</summary>
        public static double SignedDistance(GridSystem system, GridLayoutResult layout, string axisId, Vector2 point)
        {
            LaidOutAxis? laid = layout.Axis(axisId);
            if (laid is null)
            {
                return 0;
            }

            double stored = laid.Curve.IsArc
                ? (point - laid.Curve.Center).Length - laid.Curve.Radius
                : (point - laid.CarrierPoint).Dot(laid.CarrierDirection.PerpendicularLeft());
            return stored * GridTable.OffsetSign(system, axisId);
        }

        private static void FixOtherEnd(GridAxisDef axis, LaidOutAxis laid, bool movedEnd)
        {
            double Param(Vector2 p) => laid.Curve.IsArc
                ? Angles.Near((p - laid.Curve.Center).Angle, laid.Curve.StartAngle + (laid.Curve.Sweep / 2))
                : (p - laid.CarrierPoint).Dot(laid.CarrierDirection);
            if (movedEnd && !axis.StartManual)
            {
                axis.StartMode = GridAxisDef.ManualMode;
                axis.Start = Param(laid.Curve.Start);
            }
            else if (!movedEnd && !axis.EndManual)
            {
                axis.EndMode = GridAxisDef.ManualMode;
                axis.End = Param(laid.Curve.End);
            }
        }

        private static string Name(GridSystem system, string? name, Func<string> suggest)
        {
            string value = (name ?? string.Empty).Trim();
            return value.Length > 0 ? value : suggest();
        }
    }
}
