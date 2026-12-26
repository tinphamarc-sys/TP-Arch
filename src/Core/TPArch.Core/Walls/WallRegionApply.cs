using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả áp vùng gộp bị sửa vào các tường của nó.</summary>
    public sealed class WallRegionApplyResult
    {
        /// <summary>Vùng không đổi (không làm gì).</summary>
        public bool Unchanged { get; set; }

        /// <summary>Không hiểu → GIỮ hình người dùng vẽ, không đổi tường (người dùng chốt 10/11 — ADR-0021).</summary>
        public string Reason { get; set; } = string.Empty;

        public bool Unknown => Reason.Length > 0;

        /// <summary>Tường đã đổi (bản sao đã sửa — người gọi chép đè vào dữ liệu thật), theo mã tường.</summary>
        public Dictionary<string, Wall> Updated { get; } = new Dictionary<string, Wall>(StringComparer.Ordinal);

        /// <summary>Tường mới (mảnh tách ra / đoạn của tường gấp khúc — <see cref="WallRegionFree"/>).</summary>
        public List<Wall> Added { get; } = new List<Wall>();

        /// <summary>Mã tường không còn thân (hình đã gộp vào tường khác).</summary>
        public List<string> Removed { get; } = new List<string>();

        /// <summary>Mã ô cửa rời tường: nét người dùng vẽ lấn vào chỗ cửa, hoặc hai bên cửa không còn tường nào ôm nó → block cửa đứng nguyên chỗ, thành cửa đứng riêng.</summary>
        public List<string> Loosened { get; } = new List<string>();

        /// <summary>Đã thêm kiểu tường mới vào bộ kiểu — người gọi phải lưu bộ kiểu.</summary>
        public bool TypesChanged { get; set; }

        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>
    /// Áp vùng gộp bị sửa bằng lệnh AutoCAD / đối tác vào tường (ADR-0021, spec walls/wall-loose.md "Hiểu lại"): dời / xoay cả vùng → mọi tường của vùng dời / xoay; mặt
    /// tường dời → tường dời (hai mặt cùng dời) hoặc đổi bề dày (một mặt — kiểu tường cùng vật liệu có bề dày đó, không có → thông số riêng); đầu tường kéo dọc tim → tường
    /// dài / ngắn (cửa giữ chỗ). Cạnh má cửa / chỗ nối, cạnh xiên, thêm đỉnh, cung bị sửa → không hiểu (giữ hình). Kiểm tra hết trước: lỗi thì không đổi tường nào.
    /// Thuần — test <c>WallRegionApplyTests</c>.
    /// </summary>
    public static class WallRegionApply
    {
        /// <param name="data">Vùng lúc tool vẽ (envelope trên polyline biên ngoài).</param>
        /// <param name="current">Polyline hiện tại từng vòng, cùng thứ tự <see cref="WallRegionData.Loops"/>; null = không đọc được (coi như không đổi).</param>
        /// <param name="walls">Tường hiện tại theo mã (không bị sửa — kết quả là bản sao).</param>
        /// <param name="shared">Tường còn mảnh ở vùng KHÔNG bị sửa (cửa / cột chia tường thành nhiều vùng): dời / đổi mặt tường đó → không hiểu (giữ hình); kéo đầu thì được.</param>
        /// <param name="create">Bộ kiểu được thêm kiểu mới khi bề dày kéo ra chưa có kiểu nào (người dùng 02/12); null = không tạo (tường thành thông số riêng).</param>
        public static WallRegionApplyResult Apply(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current, IReadOnlyDictionary<string, Wall> walls,
            IReadOnlyList<WallType>? types, IReadOnlyCollection<string>? shared = null, List<WallType>? create = null)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var result = new WallRegionApplyResult();
            var edits = new List<WallRegionEdit>();
            for (int i = 0; i < data.Loops.Count; i++)
            {
                IReadOnlyList<BulgePoint>? loop = current != null && i < current.Count ? current[i] : null;
                WallRegionEdit edit = loop is null ? new WallRegionEdit { Unchanged = true } : WallRegionEdits.InterpretDrawn(data.Loops[i].ToLoop(), loop);
                if (edit.Unknown)
                {
                    result.Reason = edit.Reason;
                    return result;
                }

                edits.Add(edit);
            }

            if (edits.All(e => e.Unchanged))
            {
                result.Unchanged = true;
                return result;
            }

            var copies = new Dictionary<string, Wall>(StringComparer.Ordinal);
            Wall? Copy(string id)
            {
                if (copies.TryGetValue(id, out Wall? copy))
                {
                    return copy;
                }

                if (walls is null || !walls.TryGetValue(id, out Wall? wall))
                {
                    return null;
                }

                copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));
                copies[id] = copy;
                return copy;
            }

            WallRegionEdit outer = edits[0];
            if (edits.Any(e => e.Moved))
            {
                // Dời / xoay cả vùng: biên ngoài dời, lỗ dời cùng phép (hoặc để nguyên — vẽ lại theo tường).
                if (!outer.Moved || edits.Skip(1).Any(e => !e.Unchanged && !(e.Moved && SameMap(e, outer))))
                {
                    result.Reason = "Biên ngoài và lỗ của vùng tường bị dời khác nhau.";
                    return result;
                }

                if (data.WallIds.FirstOrDefault(id => IsShared(shared, id)) is string partial)
                {
                    result.Reason = Partial(walls, partial);
                    return result;
                }

                foreach (string id in data.WallIds)
                {
                    if (Copy(id) is Wall wall)
                    {
                        WallTransform.Apply(wall, outer.Map, outer.Mirrored, outer.Scale);
                        if (outer.Scale != 1 && !wall.IsFree)
                        {
                            TakeType(wall, types, create, result); // SCALE: tường dày lên theo hình
                        }
                    }
                }

                return Finish(result, copies);
            }

            var faces = new Dictionary<string, (double Left, double Right)>(StringComparer.Ordinal);
            var ends = new HashSet<string>(StringComparer.Ordinal);
            foreach (WallRegionShift shift in edits.SelectMany(e => e.Shifts))
            {
                Wall? wall = Copy(shift.WallId);
                if (wall is null)
                {
                    result.Reason = "Cạnh vùng thuộc tường không còn trên bản vẽ.";
                    return result;
                }

                if (wall.IsFree)
                {
                    result.Reason = WallFree.NotEditable; // kéo cạnh tường vùng tự do: chưa hiểu → giữ hình người dùng sửa + báo
                    return result;
                }

                switch (shift.Role)
                {
                    case WallRegionRoles.Left:
                    case WallRegionRoles.Right:
                        if (IsShared(shared, shift.WallId))
                        {
                            result.Reason = Partial(walls, shift.WallId);
                            return result;
                        }

                        faces.TryGetValue(shift.WallId, out (double Left, double Right) face);
                        double earlier = shift.Role == WallRegionRoles.Left ? face.Left : face.Right;
                        if (Math.Abs(earlier) > WallRegionEdits.Tolerance && Math.Abs(earlier - shift.Distance) > WallRegionEdits.Tolerance)
                        {
                            result.Reason = $"Tường {wall.Name}: một mặt bị dời khác nhau ở hai vòng của vùng.";
                            return result;
                        }

                        faces[shift.WallId] = shift.Role == WallRegionRoles.Left ? (shift.Distance, face.Right) : (face.Left, shift.Distance);
                        break;
                    case WallRegionRoles.End:
                        if (ExtendEnd(wall, shift) is string error)
                        {
                            result.Reason = error;
                            return result;
                        }

                        ends.Add(shift.WallId);
                        break;
                    default:
                        result.Reason = "Cạnh vùng không rõ thuộc mặt / đầu tường nào.";
                        return result;
                }
            }

            foreach (KeyValuePair<string, (double Left, double Right)> face in faces)
            {
                Wall wall = copies[face.Key];
                double left = wall.LeftFaceOffset + face.Value.Left;
                double right = wall.LeftFaceOffset - wall.Thickness - face.Value.Right;
                double thickness = left - right;
                if (thickness <= Tolerance.Length)
                {
                    result.Reason = $"Tường {wall.Name}: hai mặt chạm / vượt nhau.";
                    return result;
                }

                bool thicker = Math.Abs(thickness - wall.Thickness) > Tolerance.Length;
                wall.Justification = WallJustification.Center;
                wall.AxisOffset = (left + right) / 2;
                wall.Thickness = thickness;
                if (thicker)
                {
                    TakeType(wall, types, create, result);
                }
            }

            foreach (string id in ends)
            {
                WallGripRules.CloseLoop(copies[id], copies[id].Thickness); // kéo đầu tường chạm đầu kia → góc liền
            }

            return Finish(result, copies);
        }

        /// <summary>
        /// Cả nét (nét trát) bị dời / xoay / lật / phóng nguyên hình: nó đã rời mặt tường, thành nét của người dùng (AGENTS mục 37). Kéo vài đỉnh thì không phải.
        /// </summary>
        /// <param name="current">Polyline hiện tại từng vòng, cùng thứ tự <see cref="WallRegionData.Loops"/>; null = không đọc được (coi như không đổi).</param>
        public static bool IsStray(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current) => data != null && data.Loops.Count > 0
            && data.Loops.Select((loop, i) => current != null && i < current.Count && current[i] is { } now && WallRegionEdits.InterpretDrawn(loop.ToLoop(), now).Moved).All(moved => moved);

        /// <summary>
        /// Vùng TRÁT bị sửa (W5b — người dùng chốt 11/11: kéo grip mặt trát = đổi bề dày trát): cạnh mặt trát (vai trò trái / phải) dời d → lớp trát mặt đó dày thêm d
        /// (dương = ra ngoài); kiểu tường cùng lõi + cùng hai lớp trát nếu có, không → thông số riêng. Dời / xoay riêng lớp trát, kéo đầu / mép lõi / cột, trát mỏng hơn
        /// 1 mm → không hiểu (giữ hình). Mặt trát còn mảnh ở vùng trát khác chưa sửa (<paramref name="shared"/> = "mã tường|trái / phải") → không hiểu.
        /// </summary>
        /// <param name="ignore">Tường đã đổi LÕI trong cùng lần đồng bộ (STRETCH bắt cả lõi lẫn trát ở đầu tường): tầng vẽ lại theo dữ liệu → bỏ qua cạnh của các tường này
        /// và cạnh phía lõi; chỉ áp mặt trát của tường KHÁC.</param>
        public static WallRegionApplyResult ApplyFinish(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current, IReadOnlyDictionary<string, Wall> walls,
            IReadOnlyList<WallType>? types, IReadOnlyCollection<string>? shared = null, IReadOnlyCollection<string>? ignore = null)
        {
            bool lenient = ignore != null && ignore.Count > 0;
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var result = new WallRegionApplyResult();
            var edits = new List<WallRegionEdit>();
            for (int i = 0; i < data.Loops.Count; i++)
            {
                IReadOnlyList<BulgePoint>? loop = current != null && i < current.Count ? current[i] : null;
                WallRegionEdit edit = loop is null ? new WallRegionEdit { Unchanged = true } : WallRegionEdits.InterpretDrawn(data.Loops[i].ToLoop(), loop);
                if (edit.Unknown)
                {
                    if (lenient)
                    {
                        result.Unchanged = true; // tường trong vùng đã đổi lõi → tầng vẽ lại, hình trát này về theo dữ liệu
                        return result;
                    }

                    result.Reason = edit.Reason;
                    return result;
                }

                edits.Add(edit);
            }

            if (edits.All(e => e.Unchanged))
            {
                result.Unchanged = true;
                return result;
            }

            if (edits.Any(e => e.Moved))
            {
                if (lenient)
                {
                    result.Unchanged = true;
                    return result;
                }

                result.Reason = "Lớp trát bị dời / xoay riêng — chỉ hiểu kéo mặt trát (đổi bề dày trát).";
                return result;
            }

            var copies = new Dictionary<string, Wall>(StringComparer.Ordinal);
            var faces = new Dictionary<(string, string), double>();
            foreach (WallRegionShift shift in edits.SelectMany(e => e.Shifts))
            {
                if (lenient && (shift.WallId.Length == 0 || ignore!.Contains(shift.WallId)))
                {
                    continue; // cạnh của tường đã đổi lõi / cạnh phía lõi — vẽ lại theo dữ liệu
                }

                if (shift.Role != WallRegionRoles.Left && shift.Role != WallRegionRoles.Right)
                {
                    result.Reason = "Đầu / mép lõi của lớp trát bị kéo — chưa hiểu (muốn đổi tường thì kéo vùng lõi hoặc nét tim).";
                    return result;
                }

                if (walls is null || !walls.TryGetValue(shift.WallId, out Wall? wall))
                {
                    result.Reason = "Cạnh vùng trát thuộc tường không còn trên bản vẽ.";
                    return result;
                }

                if (IsShared(shared, WallRegionRoles.Source(shift.WallId, shift.Role)))
                {
                    result.Reason = Partial(walls, shift.WallId); // mặt trát này còn mảnh ở vùng trát khác chưa sửa
                    return result;
                }

                if (faces.TryGetValue((shift.WallId, shift.Role), out double earlier) && Math.Abs(earlier - shift.Distance) > WallRegionEdits.Tolerance)
                {
                    result.Reason = $"Tường {wall.Name}: một mặt trát bị dời khác nhau ở hai vòng của vùng.";
                    return result;
                }

                faces[(shift.WallId, shift.Role)] = shift.Distance;
                if (!copies.ContainsKey(shift.WallId))
                {
                    copies[shift.WallId] = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));
                }
            }

            foreach (KeyValuePair<(string WallId, string Role), double> face in faces)
            {
                Wall wall = copies[face.Key.WallId];
                bool left = face.Key.Role == WallRegionRoles.Left;
                WallFinish finish = left ? wall.Finishes.Left : wall.Finishes.Right;
                double thickness = finish.Thickness + face.Value;
                if (thickness < 1)
                {
                    result.Reason = $"Tường {wall.Name}: lớp trát mỏng hơn 1 mm.";
                    return result;
                }

                result.Notes.Add($"tường {wall.Name}: trát {(left ? "trái" : "phải")} {finish.Thickness:0.#} → {thickness:0.#}");
                finish.Thickness = thickness;
            }

            foreach (Wall wall in copies.Values)
            {
                bool Fits(WallType t) => Math.Abs(t.Thickness - wall.Thickness) <= Tolerance.Length
                    && string.Equals(t.MaterialId, wall.MaterialId, StringComparison.Ordinal)
                    && SameFinish(t.Finishes?.Left, wall.Finishes.Left) && SameFinish(t.Finishes?.Right, wall.Finishes.Right);
                IReadOnlyList<WallType> list = types ?? Array.Empty<WallType>();
                WallType? match = list.FirstOrDefault(t => t.Id == wall.TypeId && Fits(t)) ?? list.FirstOrDefault(Fits); // kiểu hiện tại còn khớp → giữ
                if (match?.Id != wall.TypeId)
                {
                    wall.TypeId = match?.Id ?? string.Empty;
                    result.Notes.Add(match is null ? $"tường {wall.Name}: chưa có kiểu với lớp trát này — tường thành thông số riêng" : $"tường {wall.Name}: → kiểu {match.Code}");
                }
            }

            return Finish(result, copies);
        }

        /// <summary>Bề dày tường vừa đổi → kiểu khớp; chưa có thì tự tạo (<paramref name="create"/>), không cho tạo → thông số riêng.</summary>
        internal static void TakeType(Wall wall, IReadOnlyList<WallType>? types, List<WallType>? create, WallRegionApplyResult result)
        {
            if (create != null)
            {
                WallType type = WallTypeRules.ForEdited(create, wall, out bool created);
                wall.TypeId = type.Id;
                result.TypesChanged |= created;
                result.Notes.Add($"tường {wall.Name}: dày {wall.Thickness:0.#} → kiểu {type.Code}" + (created ? " (mới)" : string.Empty));
                return;
            }

            WallType? match = WallTypeRules.Match(types ?? Array.Empty<WallType>(), wall);
            wall.TypeId = match?.Id ?? string.Empty;
            result.Notes.Add(match is null
                ? $"tường {wall.Name}: chưa có kiểu dày {wall.Thickness:0.#} — tường thành thông số riêng"
                : $"tường {wall.Name}: dày {wall.Thickness:0.#} → kiểu {match.Code}");
        }

        private static bool SameFinish(WallFinish? a, WallFinish b) =>
            a != null && string.Equals(a.Type, b.Type, StringComparison.Ordinal)
            && (!b.IsApplied || (Math.Abs(a.Thickness - b.Thickness) <= Tolerance.Length && a.FullHeight == b.FullHeight
                && (b.FullHeight || Math.Abs(a.Height - b.Height) <= Tolerance.Length)));

        /// <summary>
        /// Hai kết quả cho cùng một tường khớp nhau (tường ở nhiều vùng cùng bị sửa — vd. dời cả tầng): giống hệt, trừ số lệch dưới 0,001 (sai số dấu phẩy động khi
        /// mỗi vùng tự tính phép dời).
        /// </summary>
        public static bool SameResult(Wall a, Wall b)
        {
            if (a is null || b is null)
            {
                return ReferenceEquals(a, b);
            }

            string left = JsonCodec.Serialize(a);
            string right = JsonCodec.Serialize(b);
            if (left == right)
            {
                return true;
            }

            MatchCollection x = NumberPattern.Matches(left);
            MatchCollection y = NumberPattern.Matches(right);
            if (x.Count != y.Count || NumberPattern.Replace(left, "#") != NumberPattern.Replace(right, "#"))
            {
                return false;
            }

            for (int i = 0; i < x.Count; i++)
            {
                if (x[i].Value == y[i].Value)
                {
                    continue; // giống hệt (kể cả mẩu số trong mã GUID — vd. "5e412" tràn số khi đọc)
                }

                if (!double.TryParse(x[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double p)
                    || !double.TryParse(y[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double q)
                    || Math.Abs(p - q) > 1e-3)
                {
                    return false;
                }
            }

            return true;
        }

        private static readonly Regex NumberPattern = new Regex(@"-?\d+(\.\d+)?([eE][+-]?\d+)?", RegexOptions.CultureInvariant);

        private static WallRegionApplyResult Finish(WallRegionApplyResult result, Dictionary<string, Wall> copies)
        {
            foreach (Wall wall in copies.Values)
            {
                IReadOnlyList<string> errors = WallValidator.Validate(wall);
                if (errors.Count > 0)
                {
                    result.Reason = $"Tường {wall.Name}: {errors[0]}";
                    result.Notes.Clear();
                    return result;
                }
            }

            foreach (KeyValuePair<string, Wall> copy in copies)
            {
                result.Updated[copy.Key] = copy.Value;
            }

            result.Unchanged = result.Updated.Count == 0;
            return result;
        }

        /// <summary>Kéo cạnh đầu tường dọc tim: dời đỉnh đầu / cuối đường vẽ (cửa giữ chỗ như grip R2e). Cạnh không ở đầu tường (má cửa, chỗ nối) → lỗi.</summary>
        private static string? ExtendEnd(Wall wall, WallRegionShift shift)
        {
            if (wall.Closed || wall.Path.Count < 2)
            {
                return $"Tường {wall.Name}: cạnh má cửa / chỗ nối bị kéo — chưa hiểu.";
            }

            WallPathFrame frame = WallGripRules.FrameOf(wall);
            Vector2 middle = (shift.Edge.Start + shift.Edge.End) / 2;
            double station = frame.Project(middle, out _);
            double reach = Math.Max(wall.Thickness, 1);
            bool atStart = station <= reach;
            bool atEnd = station >= frame.Total - reach;
            if (atStart == atEnd)
            {
                return $"Tường {wall.Name}: cạnh má cửa / chỗ nối bị kéo — chưa hiểu.";
            }

            int index = atStart ? 0 : wall.Path.Count - 1;
            int neighbour = atStart ? 1 : wall.Path.Count - 2;
            WallVertex end = wall.Path[index];
            WallVertex next = wall.Path[neighbour];
            double bulge = atStart ? end.Bulge : next.Bulge;
            if (Math.Abs(bulge) > 1e-9)
            {
                return $"Tường {wall.Name}: đầu tường cong — chưa hiểu kéo dài.";
            }

            var tip = new Vector2(end.X, end.Y);
            Vector2 outward = tip - new Vector2(next.X, next.Y);
            if (outward.Length <= Tolerance.Length)
            {
                return $"Tường {wall.Name}: đoạn đầu tường quá ngắn.";
            }

            // Cạnh đầu xiên (không vuông góc tim) → khoảng dọc tim = khoảng vuông góc cạnh / cos góc lệch.
            double along = shift.Distance / Math.Max(Math.Abs(outward.Normalized().Dot(-shift.Edge.LeftNormal)), 0.1);
            if (frame.Total + along <= Tolerance.Length * 10)
            {
                return $"Tường {wall.Name}: kéo đầu tường quá dài về phía kia.";
            }

            WallGripRules.MoveVertex(wall, index, tip + (outward.Normalized() * along));
            return null;
        }

        private static bool IsShared(IReadOnlyCollection<string>? shared, string id) => shared != null && shared.Contains(id);

        private static string Partial(IReadOnlyDictionary<string, Wall> walls, string id) =>
            $"Tường {(walls != null && walls.TryGetValue(id, out Wall? wall) ? wall.Name : id)} còn đoạn khác (cửa / cột chia tường) không sửa cùng — chưa hiểu.";

        private static bool SameMap(WallRegionEdit a, WallRegionEdit b)
        {
            foreach (Vector2 probe in new[] { new Vector2(0, 0), new Vector2(10000, 0), new Vector2(0, 10000) })
            {
                if (a.Map(probe).DistanceTo(b.Map(probe)) > WallRegionEdits.Tolerance * 4)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
