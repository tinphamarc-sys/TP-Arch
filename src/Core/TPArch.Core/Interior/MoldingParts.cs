using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Vai của nét phụ tool vẽ theo nét mang dữ liệu của chỉ (mép trên mặt bằng, nét đáy trên mặt cắt). Ghi vào bản vẽ (nét người dùng đã bỏ) → không đổi chữ.</summary>
    public static class MoldingRoles
    {
        /// <summary>Đầu chỉ ở điểm đầu của mép.</summary>
        public const string Start = "a";

        /// <summary>Đầu chỉ ở điểm cuối của mép.</summary>
        public const string End = "b";

        /// <summary>Nét lưng chỉ ở mặt tường.</summary>
        public const string Back = "w";

        /// <summary>Mặt cắt: nét đỉnh, dán trần (len: dán sàn).</summary>
        public const string Top = "t";

        private const string RibPrefix = "r";
        private const string CornerPrefix = "c";
        private const string StepPrefix = "h";
        private const string FoldPrefix = "g";
        private const string SeenPrefix = "e";
        private const string CutPrefix = "k";

        /// <summary>Gân thứ <paramref name="order"/> tính từ tường ra.</summary>
        public static string Rib(int order) => RibPrefix + order.ToString(CultureInfo.InvariantCulture);

        /// <summary>Nét vát ở góc gãy thứ <paramref name="order"/> theo chiều mép.</summary>
        public static string Corner(int order) => CornerPrefix + order.ToString(CultureInfo.InvariantCulture);

        /// <summary>Mặt cắt: nét thấy ngang của bậc thứ <paramref name="order"/> (từ 0, trên xuống).</summary>
        public static string Step(int order) => StepPrefix + order.ToString(CultureInfo.InvariantCulture);

        /// <summary>Mặt cắt: viền biên dạng ở góc gấp thứ <paramref name="order"/> (từ 1, theo chiều trạm).</summary>
        public static string Fold(int order) => FoldPrefix + order.ToString(CultureInfo.InvariantCulture);

        /// <summary>Mặt cắt: biên dạng CẮT ở đầu A (<paramref name="first"/>) hay đầu B.</summary>
        public static string CutEnd(bool first) => CutPrefix + (first ? Start : End);

        /// <summary>Mặt cắt: viền thấy hoặc nét đứng (đầu cụt) ở đầu A (<paramref name="first"/>) hay đầu B.</summary>
        public static string SeenEnd(bool first) => SeenPrefix + (first ? Start : End);

        /// <summary>Gân: số gân, chỗ gân do biên dạng quyết định.</summary>
        public static bool IsRib(string? role) => Is(role, RibPrefix) || Is(role, StepPrefix);

        public static bool IsCorner(string? role) => Is(role, CornerPrefix);

        public static bool IsFold(string? role) => Is(role, FoldPrefix);

        /// <summary>Nét mảnh.</summary>
        public static bool IsThin(string? role) => IsRib(role) || IsFold(role) || Is(role, SeenPrefix) || role == Top;

        /// <summary>Số thứ tự trong vai (góc gấp thứ mấy…).</summary>
        public static int OrderOf(string role) => int.TryParse(role.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out int order) ? order : -1;

        private static bool Is(string? role, string prefix) => role != null && role.StartsWith(prefix, StringComparison.Ordinal);
    }

    /// <summary>Một nét phụ của chỉ, hình đúng như tool ghi lên bản vẽ (đã nhận lại cung thật).</summary>
    public sealed class MoldingPart
    {
        public MoldingPart(string role, IReadOnlyList<BulgePoint> shape, bool closed, bool rib)
        {
            Role = role;
            Shape = shape;
            Closed = closed;
            Rib = rib;
        }

        /// <summary><see cref="MoldingRoles"/>.</summary>
        public string Role { get; }

        public IReadOnlyList<BulgePoint> Shape { get; }

        public bool Closed { get; }

        /// <summary>Nét mảnh.</summary>
        public bool Rib { get; }
    }

    /// <summary>Nét phụ đang có trên bản vẽ.</summary>
    public sealed class MoldingPartNow
    {
        public MoldingPartNow(long key, IReadOnlyList<BulgePoint>? shape, bool closed)
        {
            Key = key;
            Shape = shape;
            Closed = closed;
        }

        /// <summary>Handle.</summary>
        public long Key { get; }

        /// <summary>null = người dùng đã xóa nét này.</summary>
        public IReadOnlyList<BulgePoint>? Shape { get; }

        public bool Closed { get; }
    }

    /// <summary>Người dùng vừa làm gì với một chỉ (<see cref="MoldingEditRules.Read"/>).</summary>
    public sealed class MoldingEdit
    {
        /// <summary>Đã lật: tường nay ở phía bên kia của chiều vẽ mép.</summary>
        public bool Mirrored { get; internal set; }

        /// <summary>Phóng đều cả chỉ (1 = không).</summary>
        public double Factor { get; internal set; } = 1;

        /// <summary>Người dùng vừa cắt đầu chỉ (TRIM, BREAK cả dải): hai đầu nay nghiêng thế này; null = như cũ.</summary>
        public MoldingEndCut? Ends { get; internal set; }

        /// <summary>Chỉ trên mặt cắt: chỗ, độ nghiêng, trạm, đầu chỉ theo hình người dùng vừa để; null = như cũ.</summary>
        public MoldingRun? Run { get; internal set; }

        /// <summary>Phép dời, xoay, lật, phóng mà cả chỉ vừa trải qua; null = chỉ đổi hình (kéo, cắt).</summary>
        public PlanarMap? Map { get; internal set; }

        /// <summary>Nét đáy trên mặt cắt không còn là một đoạn thẳng (người dùng bẻ gãy, uốn cong): không còn là chỉ → mọi nét ở lại đúng chỗ, thành nét thường.</summary>
        public bool Lost { get; internal set; }

        /// <summary>Vai → nét tool còn lo: nắn lại tại chỗ, không xóa vẽ lại.</summary>
        public Dictionary<string, long> Kept { get; } = new Dictionary<string, long>(StringComparer.Ordinal);

        /// <summary>Nét người dùng đã sửa riêng → thành nét của người dùng, tool thôi đụng tới.</summary>
        public List<long> Own { get; } = new List<long>();

        /// <summary>Nét của tool không còn chỗ (góc đã mất) → xóa.</summary>
        public List<long> Extra { get; } = new List<long>();

        /// <summary>Vai người dùng đã xóa hoặc đã lấy làm nét riêng → không vẽ lại.</summary>
        public HashSet<string> Gone { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Không có gì phải ghi lại (người dùng chỉ đổi màu, layer…): số liệu như cũ, mọi nét còn đúng vai. <paramref name="gone"/> = các vai đã bỏ lúc tool ghi lần cuối.
        /// </summary>
        public bool IsQuiet(IEnumerable<string> gone) =>
            !Mirrored && !Lost && Ends is null && Run is null && Math.Abs(Factor - 1) <= MoldingEditRules.SameFactor && Own.Count == 0 && Extra.Count == 0 && Gone.SetEquals(gone);

        /// <summary>Số liệu theo hình người dùng vừa để.</summary>
        public void ApplyTo(CeilingMolding molding)
        {
            if (Mirrored)
            {
                molding.WallLeft = !molding.WallLeft;
            }

            if (Math.Abs(Factor - 1) > MoldingEditRules.SameFactor && !(molding.IsPlan && molding.IsFloor)) // len trên mặt bằng là một nét: phóng nét không đổi cỡ len
            {
                molding.Width = Math.Round(molding.Width * Factor, 2);
                molding.Height = Math.Round(molding.Height * Factor, 2);
            }

            if (Ends is MoldingEndCut ends)
            {
                molding.Ends = ends;
            }

            if (Run != null)
            {
                molding.Run = Run.Clone();
            }
        }
    }

    /// <summary>
    /// Bấm vào một nét của chỉ thì chọn cả dải, lúc không có lệnh nào và trong các lệnh dời, chép, xóa… nguyên món. Quét khung trúng MÉP chỉ cũng vậy; quét trúng riêng nét gân thì lấy đúng nét đó.
    /// </summary>
    public static class MoldingPickRules
    {
        /// <summary>Lệnh sửa NGUYÊN MÓN. Lệnh làm việc trên từng nét (JOIN, TRIM, OFFSET, FILLET, HATCH, PEDIT…) không có ở đây: bấm nét nào lấy đúng nét đó.</summary>
        private static readonly HashSet<string> WholeCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MOVE", "COPY", "ROTATE", "SCALE", "MIRROR", "STRETCH", "ALIGN", "3DMOVE", "3DROTATE", "3DALIGN", "ROTATE3D", "MIRROR3D", "ERASE", "EXPLODE",
            "ARRAY", "-ARRAY", "ARRAYRECT", "ARRAYPOLAR", "ARRAYPATH", "ARRAYCLASSIC", "COPYCLIP", "CUTCLIP", "COPYBASE", "CUTBASE",
            "BLOCK", "-BLOCK", "WBLOCK", "-WBLOCK", "GROUP", "-GROUP", "CHPROP", "CHANGE", "CHSPACE", "SETBYLAYER", "LAYCUR", "DRAWORDER", "MATCHPROP", "ISOLATEOBJECTS", "HIDEOBJECTS",
        };

        /// <param name="command">Lệnh đang hỏi chọn; null, rỗng = không có lệnh nào.</param>
        public static bool PicksWhole(string? command) => string.IsNullOrEmpty(command) || WholeCommands.Contains(Bare(command!));

        /// <summary>Quét khung trúng mép chỉ thì lấy cả dải. Trừ STRETCH: khung của nó chọn từng đỉnh, nét thêm vào ngoài khung sẽ bị dời nguyên.</summary>
        public static bool FramePicksWhole(string? command) => PicksWhole(command) && !string.Equals(Bare(command ?? string.Empty), "STRETCH", StringComparison.OrdinalIgnoreCase);

        private static string Bare(string command) => command.TrimStart('_', '.', '\'');
    }

    /// <summary>
    /// Đọc ra người dùng vừa làm gì với chỉ (AGENTS mục 29, 37: hình sau lệnh AutoCAD giữ nguyên, số liệu đọc theo hình). Mép chỉ mang dữ liệu, các nét phụ đi theo nó:
    /// MIRROR → tường đổi phía, SCALE → cỡ theo, sửa hoặc xóa riêng một nét phụ → nét đó là của người dùng. Nét phụ nào đã nằm đúng chỗ thì làm chứng cho cách đọc.
    /// </summary>
    public static partial class MoldingEditRules
    {
        /// <summary>Sai số so hình (mm): vân hình của mép ghi tới 0,01 mm, dây cung võng tới <see cref="MoldingRules.DenseSagitta"/>.</summary>
        public const double Tolerance = 0.06;

        /// <summary>
        /// Đời luật vẽ nét phụ (<see cref="MoldingRules.PlanLines"/>), ghi vào bản vẽ. Đổi luật làm nét nằm chỗ khác → tăng số này: nét vẽ theo luật cũ không bị hiểu nhầm là nét người
        /// dùng đã dời riêng.
        /// </summary>
        public const int LineRules = 1;

        /// <summary>Tỷ lệ phóng khác 1 ít hơn chừng này = không phóng.</summary>
        public const double SameFactor = 1e-6;

        private const double BulgeTolerance = 1e-3;

        /// <summary>Hai nét lệch hướng ít hơn chừng này (cos góc) = chạy song song.</summary>
        private const double Parallel = 0.999;

        /// <summary>Đầu chỉ cắt xiên hơn chừng này lần bề rộng thì không coi là đầu chỉ.</summary>
        private const double MaxEndCut = 10;

        /// <summary>
        /// Mọi nét phụ của chỉ có mép <paramref name="edge"/>; len mặt bằng (một polyline trùng mặt tường), biên dạng đơn không có nét phụ. Chỉ chạy dọc mặt cắt: theo số liệu
        /// <see cref="CeilingMolding.Run"/>, không theo mép.
        /// </summary>
        public static List<MoldingPart> PartsOf(CeilingMolding molding, IReadOnlyList<BulgePoint> edge, bool closed)
        {
            if (molding != null && molding.IsRun)
            {
                return RunPartsOf(molding);
            }

            if (molding is null || !molding.IsPlan || molding.IsFloor)
            {
                return new List<MoldingPart>();
            }

            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(molding), molding.Width, molding.OutlineOnly);
            return MoldingRules.PlanLines(MoldingRules.Dense(edge, closed), closed, molding.WallLeft, molding.Width, ribs, molding.Ends, back: true)
                .Where(l => l.Points.Count >= 2).Select(l => new MoldingPart(l.Role, MoldingRules.Drawn(l.Points, l.Closed), l.Closed, l.Rib)).ToList();
        }

        /// <summary>
        /// Người dùng vừa sửa chỉ bằng lệnh AutoCAD (mép trên mặt bằng, nét đáy trên mặt cắt). <paramref name="molding"/>, <paramref name="before"/>, <paramref name="gone"/> = số liệu, mép, các vai đã bỏ lúc tool ghi lần cuối;
        /// <paramref name="now"/> = mép đang có; <paramref name="parts"/> = nét phụ theo thứ tự tool đã ghi.
        /// </summary>
        /// <param name="strays">
        /// Nét mang dấu của chỉ này mà không có trong danh sách của nó: chép theo mép, tách ra khi BREAK, vừa được OOPS đưa lại. Nét nào nằm đúng chỗ một vai còn trống → nhận; nét
        /// khác không vào danh sách nào.
        /// </param>
        /// <param name="rules">Đời luật vẽ các nét đang có (<see cref="LineRules"/>).</param>
        /// <param name="command">Lệnh AutoCAD vừa chạy — chỉ hỏi khi hình không đủ nói lên (chỉ thẳng một đoạn: lật với xoay ra cùng một mép).</param>
        /// <param name="joined">Nét của chỉ vừa được nối vào chỉ này: không nhận, chỉ xem đầu bên đó cắt thế nào.</param>
        public static MoldingEdit Read(CeilingMolding molding, IReadOnlyList<BulgePoint> before, bool beforeClosed, IEnumerable<string>? gone, IReadOnlyList<BulgePoint> now,
            bool nowClosed, IReadOnlyList<MoldingPartNow> parts, IReadOnlyList<MoldingPartNow>? strays = null, int rules = LineRules, string? command = null,
            IReadOnlyList<MoldingPartNow>? joined = null)
        {
            var dropped = new HashSet<string>(gone ?? Array.Empty<string>(), StringComparer.Ordinal);
            List<MoldingPart> was = PartsOf(molding, before, beforeClosed);
            List<Reading> readings;
            if (molding.IsRun)
            {
                if (nowClosed || now.Count < 2 || !IsStraight(now) || IsCurved(now))
                {
                    return new MoldingEdit { Lost = true };
                }

                readings = RunReadings(molding, now, command);
            }
            else
            {
                CeilingMolding cut = molding.Clone();
                cut.Ends = EndsNow(molding, before, beforeClosed, now, nowClosed, parts.Concat(strays ?? Array.Empty<MoldingPartNow>()).Concat(joined ?? Array.Empty<MoldingPartNow>()));
                readings = Readings(cut, was, before, beforeClosed, now, nowClosed, command);
            }

            Dictionary<long, string> roles = ByOrder(was, dropped, parts) ?? ByShape(was, readings, parts);
            bool moved = beforeClosed != nowClosed || !Same(before, now, nowClosed);
            Reading best = Best(readings, was, parts, roles, moved) ?? Best(readings, was, strays ?? Array.Empty<MoldingPartNow>(), null, moved) ?? readings.OrderByDescending(r => r.Rank).First();
            if (molding.IsRun)
            {
                best = WithFolds(molding, best, was, parts.Concat(strays ?? Array.Empty<MoldingPartNow>()).ToList(), roles);
            }

            List<MoldingPart> places = was.Concat(best.Parts).Concat(best.Carried(was)).ToList();
            bool AtPlace(MoldingPartNow part, string role) => part.Shape != null && places.Any(p => p.Role == role && Same(p, part));
            bool known = rules == LineRules || parts.Any(p => roles.TryGetValue(p.Key, out string? role) && AtPlace(p, role)); // bản vẽ cũ: có nét đúng chỗ = cùng luật vẽ

            bool recut = Math.Abs(best.Ends.Start - molding.Ends.Start) > 1e-9 || Math.Abs(best.Ends.End - molding.Ends.End) > 1e-9;
            var edit = new MoldingEdit { Mirrored = best.Mirrored, Factor = best.Factor, Ends = recut ? best.Ends : (MoldingEndCut?)null, Map = best.Map };
            if (best.Run != null && !SameRun(best.Run, molding.Run!))
            {
                edit.Run = best.Run;
            }

            string? After(string role) => best.After(role);
            foreach (string role in dropped)
            {
                if (After(role) is string next)
                {
                    edit.Gone.Add(next);
                }
            }

            foreach (MoldingPartNow part in parts)
            {
                if (!roles.TryGetValue(part.Key, out string? role))
                {
                    if (part.Shape != null)
                    {
                        edit.Extra.Add(part.Key); // bản vẽ cũ, không rõ vai nào → vẽ lại như trước
                    }

                    continue;
                }

                string? next = After(role);
                if (part.Shape is null)
                {
                    if (next != null)
                    {
                        edit.Gone.Add(next);
                    }

                    continue;
                }

                MoldingPart? place = next is null ? null : best.Parts.FirstOrDefault(p => p.Role == next);
                bool follows = !known || best.Map is null || AtPlace(part, role);
                if (!follows)
                {
                    edit.Own.Add(part.Key);
                    edit.Gone.Add(next ?? role);
                }
                else if (place is null || edit.Kept.ContainsKey(place.Role))
                {
                    edit.Extra.Add(part.Key);
                }
                else
                {
                    edit.Kept[place.Role] = part.Key;
                }
            }

            Adopt(edit, best.Parts, strays ?? Array.Empty<MoldingPartNow>(), moved);
            return edit;
        }

        /// <summary>
        /// Hai đầu chỉ hở nay cắt thế nào: xem các gân, nét lưng đang dừng ở đâu so với đầu mép — cắt ngang cả dải thì vuông, cắt chéo thì đúng độ nghiêng đó. Nét không nói lên gì
        /// (chỉ kéo riêng mép dài ra) → như cũ.
        /// </summary>
        private static MoldingEndCut EndsNow(CeilingMolding molding, IReadOnlyList<BulgePoint> before, bool beforeClosed, IReadOnlyList<BulgePoint> now, bool nowClosed,
            IEnumerable<MoldingPartNow> lines)
        {
            MoldingEndCut was = molding.Ends;
            if (nowClosed || now.Count < 2)
            {
                return nowClosed ? molding.SquareEnds : was; // vòng kín: không còn đầu nào cắt tay
            }

            if (!beforeClosed && Same(before, now, false))
            {
                return was; // mép đứng yên: chỉ sửa riêng các nét phụ
            }

            List<Vector2> edge = MoldingRules.Dense(now, false);
            List<List<Vector2>> open = lines.Where(l => l.Shape != null && !l.Closed).Select(l => MoldingRules.Dense(l.Shape!, false)).Where(l => l.Count >= 2).ToList();
            double reach = 3 * molding.Width;
            return edge.Count < 2 ? was : new MoldingEndCut(EndCut(edge[0], edge[1], open, reach) ?? was.Start, EndCut(edge[edge.Count - 1], edge[edge.Count - 2], open, reach) ?? was.End);
        }

        /// <summary>
        /// Độ nghiêng của đầu chỉ ở <paramref name="end"/> mà nhiều nét chạy dọc mép (cách mép tới <paramref name="reach"/>) cùng dừng theo; chỉ một nét ở gần thì phải đúng vuông hoặc đúng
        /// 45°. null = các nét không dừng ở đầu này.
        /// </summary>
        private static double? EndCut(Vector2 end, Vector2 inner, List<List<Vector2>> lines, double reach)
        {
            Vector2 outward = (end - inner).Normalized();
            var stops = new List<(double Along, double Across)>();
            foreach (List<Vector2> line in lines)
            {
                bool first = line[0].DistanceTo(end) <= line[line.Count - 1].DistanceTo(end);
                Vector2 tip = first ? line[0] : line[line.Count - 1], next = first ? line[1] : line[line.Count - 2];
                double across = Math.Abs((tip - end).Cross(outward));
                if ((next - tip).Normalized().Dot(outward) < -Parallel && across > Tolerance && across <= reach) // nét đầu chỉ, nét góc, khúc bên kia chỗ cắt: không chạy vào trong
                {
                    stops.Add(((tip - end).Dot(outward), across));
                }
            }

            bool Agree((double Along, double Across) a, (double Along, double Across) b) => Math.Abs(b.Along - (a.Along / a.Across * b.Across)) <= 2 * Tolerance;
            List<((double Along, double Across) Stop, int Count)> cuts = stops.OrderByDescending(s => s.Across).Select(s => (s, stops.Count(o => Agree(s, o)))).ToList();
            int most = cuts.Count == 0 ? 0 : cuts.Max(c => c.Count);
            if (most > 1)
            {
                ((double Along, double Across) best, _) = cuts.First(c => c.Count == most);
                double cut = Tidy(best.Along, best.Across);
                return Math.Abs(cut) <= MaxEndCut && cuts.All(c => c.Count < most || Agree(best, c.Stop)) ? cut : (double?)null; // hai nhóm nét ngang nhau mà cắt khác nhau: không rõ
            }

            List<(double Along, double Across)> near = stops.Where(s => Math.Abs(s.Along) <= reach).ToList();
            double only = near.Count == 1 ? Tidy(near[0].Along, near[0].Across) : double.NaN;
            return only == MoldingEndCut.Square || only == MoldingEndCut.Miter ? only : (double?)null;
        }

        /// <summary>Độ nghiêng gọn số: vuông, vát 45° trong sai số so hình thì lấy đúng 0, 1.</summary>
        private static double Tidy(double along, double across) =>
            Math.Abs(along) <= 2 * Tolerance ? MoldingEndCut.Square : Math.Abs(along - across) <= 2 * Tolerance ? MoldingEndCut.Miter : Math.Round(along / across, 4);

        /// <summary>
        /// Nét lạc nằm đúng chỗ một vai còn trống → nhận. Mép cũng vừa bị cắt (<paramref name="cut"/>) → nhận cả nét chỉ trùng một phần: khúc của nét bị BREAK / TRIM cùng mép, nắn lại
        /// sau. Mép đứng yên mà có khúc lẻ = người dùng cắt riêng nét đó → để yên.
        /// </summary>
        private static void Adopt(MoldingEdit edit, List<MoldingPart> places, IReadOnlyList<MoldingPartNow> strays, bool cut)
        {
            var taken = new HashSet<long>();
            foreach (Func<MoldingPart, MoldingPartNow, bool> fits in cut ? new Func<MoldingPart, MoldingPartNow, bool>[] { Same, Overlaps } : new Func<MoldingPart, MoldingPartNow, bool>[] { Same })
            {
                foreach (MoldingPartNow stray in strays.Where(s => s.Shape != null && !taken.Contains(s.Key)))
                {
                    if (places.FirstOrDefault(p => !edit.Kept.ContainsKey(p.Role) && fits(p, stray)) is MoldingPart place)
                    {
                        edit.Kept[place.Role] = stray.Key;
                        edit.Gone.Remove(place.Role);
                        taken.Add(stray.Key);
                    }
                }
            }
        }

        /// <summary>Nét <paramref name="part"/> nằm đúng chỗ của <paramref name="place"/> (kể cả vẽ ngược chiều, thêm đỉnh trên cạnh thẳng).</summary>
        public static bool Same(MoldingPart place, MoldingPartNow part) => part.Shape != null && place.Closed == part.Closed && Same(place.Shape, part.Shape, part.Closed);

        /// <summary>Nét này nằm trọn trên nét kia.</summary>
        private static bool Overlaps(MoldingPart place, MoldingPartNow part)
        {
            List<Vector2> p = MoldingRules.Dense(place.Shape, place.Closed), q = MoldingRules.Dense(part.Shape!, part.Closed);
            return p.Count >= 2 && q.Count >= 2 && (Covers(p, q, place.Closed) || Covers(q, p, part.Closed));
        }

        /// <summary>Hai polyline trùng hình trong <see cref="Tolerance"/>.</summary>
        public static bool Same(IReadOnlyList<BulgePoint> a, IReadOnlyList<BulgePoint> b, bool closed)
        {
            if (a.Count == b.Count && Enumerable.Range(0, a.Count).All(i => a[i].Point.DistanceTo(b[i].Point) <= Tolerance && Sagitta(a, i, closed, a[i].Bulge - b[i].Bulge) <= Tolerance))
            {
                return true;
            }

            List<Vector2> p = MoldingRules.Dense(a, closed), q = MoldingRules.Dense(b, closed);
            if (p.Count < 2 || q.Count < 2 || !BoxesMeet(p, q) || (!closed && !EndsMeet(p, q)))
            {
                return false;
            }

            return Covers(q, p, closed) && Covers(p, q, closed);
        }

        /// <summary>
        /// Phần (0–1, theo chiều dài) của nét <paramref name="part"/> nằm trên nét <paramref name="path"/> — mép của một chỉ đã mất có đang nằm trong mép chỉ khác không (JOIN, FILLET nối
        /// hai chỉ thành một).
        /// </summary>
        public static double Share(IReadOnlyList<BulgePoint> path, bool closed, IReadOnlyList<BulgePoint> part, bool partClosed)
        {
            List<Segment2> under = Pieces(path, closed), over = Pieces(part, partClosed);
            double total = over.Sum(s => s.Length);
            return total > 0 ? 1 - (Outside(over, under) / total) : 0;
        }

        private static List<Segment2> Pieces(IReadOnlyList<BulgePoint> path, bool closed)
        {
            List<Vector2> dense = MoldingRules.Dense(path, closed);
            return dense.Count < 2 ? new List<Segment2>() : Polyline2.Segments(dense, closed);
        }

        /// <summary>Chiều dài phần của <paramref name="over"/> không nằm trên đoạn nào của <paramref name="under"/>.</summary>
        private static double Outside(List<Segment2> over, List<Segment2> under)
        {
            const int Steps = 40;
            double total = over.Sum(s => s.Length), outside = 0;
            foreach (Segment2 segment in over)
            {
                int n = Math.Max(1, (int)Math.Ceiling(segment.Length * Steps / Math.Max(total, 1e-9)));
                for (int i = 0; i < n; i++)
                {
                    Vector2 at = segment.Start + ((segment.End - segment.Start) * ((i + 0.5) / n));
                    outside += under.Any(s => s.DistanceTo(at) <= Tolerance) ? 0 : segment.Length / n;
                }
            }

            return outside;
        }

        /// <summary>Hai bản số liệu có cùng bộ gân (cùng số gân, cùng chỗ tính theo cỡ chỉ): đổi cỡ thì có, đổi biên dạng hoặc gạt "chỉ viền" thì không.</summary>
        public static bool SameRibs(CeilingMolding a, CeilingMolding b)
        {
            List<double> x = Ratios(a), y = Ratios(b);
            return x.Count == y.Count && x.Zip(y, (u, v) => Math.Abs(u - v) <= 0.01).All(same => same);
        }

        private static List<double> Ratios(CeilingMolding molding) =>
            molding.IsRun ? MoldingRunRules.Drops(molding).Select(d => d / Math.Max(molding.Height, 1e-9)).ToList() :
            molding.Width > 0 ? MoldingRules.Ribs(MoldingRules.Scaled(molding), molding.Width, molding.OutlineOnly).Select(r => r / molding.Width).ToList() : new List<double>();

        /// <summary>Lệnh lật (kể cả lật trong lúc kéo grip, MIRROR3D).</summary>
        private static bool IsMirror(string? command) => command != null && command.IndexOf("MIRROR", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsRotate(string? command) => command != null && command.IndexOf("ROTATE", StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsScale(string? command) => command != null && command.IndexOf("SCALE", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// Các cách đọc: số liệu như cũ (luôn có), và mỗi phép lật / phóng đưa mép cũ về đúng mép mới. Hạng (<see cref="Reading.Rank"/>) dùng khi không nét phụ nào làm chứng: mép có góc
        /// thì phép là chắc chắn; mép thẳng một đoạn thì lật với xoay, phóng với kéo dài ra cùng một hình → theo lệnh vừa chạy.
        /// </summary>
        private static List<Reading> Readings(CeilingMolding molding, List<MoldingPart> was, IReadOnlyList<BulgePoint> before, bool beforeClosed, IReadOnlyList<BulgePoint> now, bool nowClosed,
            string? command)
        {
            List<PlanarMap> maps = beforeClosed == nowClosed ? Maps(before, now) : new List<PlanarMap>();
            bool still = maps.Any(m => !m.Mirrored && m.IsIdentity(Tolerance));
            bool straight = !maps.Any() || IsStraight(before);
            List<MoldingPart> same = PartsOf(molding, now, nowClosed);
            PlanarMap? moved = maps.FirstOrDefault(m => !m.Mirrored && Math.Abs(m.Factor - 1) <= SameFactor);
            var result = new List<Reading> { new Reading(same, moved, false, 1, 1, molding.Ends, Carry(was, same, moved, false)) };
            if (beforeClosed == nowClosed && Turned(before, now, nowClosed))
            {
                // Mép vẫn chỗ đó, chỉ đổi chiều vẽ (REVERSE, PEDIT) → tường sang phía kia của chiều mới, đầu và cuối đổi chỗ.
                CeilingMolding data = molding.Clone();
                data.WallLeft = !molding.WallLeft;
                data.Ends = new MoldingEndCut(molding.Ends.End, molding.Ends.Start);
                List<MoldingPart> turned = PartsOf(data, now, nowClosed);
                result.Add(new Reading(turned, new PlanarMap(Vector2.Zero, Vector2.Zero, 0), true, 1, IsMirror(command) || IsRotate(command) ? 0 : 2, data.Ends, Carry(was, turned, null, true)));
            }

            foreach (PlanarMap map in maps.Where(m => m.Mirrored || Math.Abs(m.Factor - 1) > SameFactor))
            {
                bool sure = (!map.Mirrored || (!still && (maps.Count == 1 || IsMirror(command)))) && (Math.Abs(map.Factor - 1) <= SameFactor || !straight || IsScale(command));
                CeilingMolding data = molding.Clone();
                data.WallLeft = molding.WallLeft != map.Mirrored;
                data.Width = molding.Width * map.Factor;
                data.Height = molding.Height * map.Factor;
                List<MoldingPart> parts = PartsOf(data, now, nowClosed);
                result.Add(new Reading(parts, map, map.Mirrored, map.Factor, sure ? 2 : 0, data.Ends, Carry(was, parts, map, false)));
            }

            return result;
        }

        /// <summary>Phép dời / xoay / lật / phóng đều đưa mép cũ về mép mới, kể cả chiều cong của cung.</summary>
        private static List<PlanarMap> Maps(IReadOnlyList<BulgePoint> before, IReadOnlyList<BulgePoint> now)
        {
            if (before.Count != now.Count || before.Count < 2)
            {
                return new List<PlanarMap>();
            }

            return PlanarMap.Candidates(before.Select((p, i) => (p.Point, now[i].Point)).ToList(), Tolerance)
                .Where(m => Enumerable.Range(0, before.Count).All(i => Math.Abs(now[i].Bulge - (m.Mirrored ? -before[i].Bulge : before[i].Bulge)) <= BulgeTolerance)).ToList();
        }

        private static bool IsStraight(IReadOnlyList<BulgePoint> path)
        {
            Vector2 a = path[0].Point, b = path.OrderByDescending(p => p.Point.DistanceTo(path[0].Point)).First().Point;
            var chord = new Segment2(a, b);
            return path.Count == 2 || (path.All(p => Math.Abs(p.Bulge) < BulgeTolerance) && path.All(p => chord.DistanceTo(p.Point) <= Tolerance));
        }

        /// <summary>Có cạnh cong. Nét hai đỉnh thì <see cref="IsStraight"/> luôn đúng: kéo hay phóng một cung hai đỉnh cũng ra cùng một hình như nét thẳng.</summary>
        private static bool IsCurved(IReadOnlyList<BulgePoint> path) => Enumerable.Range(0, path.Count).Any(i => Sagitta(path, i, false, path[i].Bulge) > Tolerance);

        /// <summary>
        /// Cách đọc có nhiều nét phụ đã nằm đúng chỗ nhất; ngang nhau → số liệu như cũ. Không nét nào làm chứng → null. Mép đã đổi (<paramref name="moved"/>) thì nét còn đứng ở chỗ cũ
        /// không chứng được gì: người dùng chỉ sửa mép. <paramref name="roles"/> null = chưa biết vai.
        /// </summary>
        private static Reading? Best(List<Reading> readings, List<MoldingPart> was, IReadOnlyList<MoldingPartNow> parts, Dictionary<long, string>? roles, bool moved)
        {
            string? Role(MoldingPartNow part) => roles != null && roles.TryGetValue(part.Key, out string? role) ? role : null;
            List<MoldingPartNow> witnesses = parts.Where(p => p.Shape != null && (roles is null || Role(p) != null) && !(moved && was.Any(w => (roles is null || w.Role == Role(p)) && Same(w, p)))).ToList();
            int Count(Reading reading)
            {
                List<MoldingPart> carried = reading.Carried(was);
                return witnesses.Count(part => reading.Parts.Any(p => (roles is null || p.Role == reading.After(Role(part)!)) && Same(p, part))
                    || carried.Any(p => (roles is null || p.Role == Role(part)) && Same(p, part)));
            }

            List<(Reading Reading, int Count)> counted = readings.Select(r => (r, Count(r))).ToList();
            int most = counted.Max(c => c.Count);
            return most > 0 ? counted.First(c => c.Count == most).Reading : null;
        }

        /// <summary>Vai theo thứ tự tool đã ghi; số nét không khớp → null.</summary>
        private static Dictionary<long, string>? ByOrder(List<MoldingPart> was, HashSet<string> gone, IReadOnlyList<MoldingPartNow> parts)
        {
            List<string> roles = was.Select(p => p.Role).Where(r => !gone.Contains(r)).ToList();
            if (roles.Count != parts.Count || parts.Select(p => p.Key).Distinct().Count() != parts.Count)
            {
                return null;
            }

            return parts.Select((p, i) => (p.Key, Role: roles[i])).ToDictionary(p => p.Key, p => p.Role);
        }

        /// <summary>Vai theo hình: nét còn ở chỗ cũ, hoặc đã ở chỗ mới.</summary>
        private static Dictionary<long, string> ByShape(List<MoldingPart> was, List<Reading> readings, IReadOnlyList<MoldingPartNow> parts)
        {
            var result = new Dictionary<long, string>();
            List<MoldingPart> places = was.Concat(readings.SelectMany(r => r.Parts)).ToList();
            foreach (MoldingPartNow part in parts)
            {
                if (places.FirstOrDefault(p => !result.ContainsValue(p.Role) && Same(p, part)) is MoldingPart place)
                {
                    result[part.Key] = place.Role;
                }
            }

            return result;
        }

        /// <summary>
        /// Mép đổi hình (thêm / bỏ đỉnh, vòng kín bị cắt hở) hoặc đổi chiều → số thứ tự các góc trượt đi: mỗi nét vát góc theo ĐỈNH của nó (cùng chỗ); các góc vừa bị kéo đi thì theo thứ
        /// tự, góc không còn → null. Cả mép dời, xoay, lật, phóng (<paramref name="map"/>) → rỗng (vai giữ nguyên).
        /// </summary>
        private static Dictionary<string, string?> Carry(List<MoldingPart> was, List<MoldingPart> now, PlanarMap? map, bool turned)
        {
            var result = new Dictionary<string, string?>(StringComparer.Ordinal);
            if (map != null && !turned)
            {
                return result;
            }

            bool Placed(MoldingPart part) => MoldingRoles.IsCorner(part.Role) || (turned && (part.Role == MoldingRoles.Start || part.Role == MoldingRoles.End));
            List<MoldingPart> old = was.Where(Placed).ToList(), next = now.Where(Placed).ToList();
            bool sameCount = old.Count == next.Count;
            foreach (MoldingPart part in old.ToList())
            {
                if (next.FirstOrDefault(n => n.Shape[0].Point.DistanceTo(part.Shape[0].Point) <= Tolerance) is MoldingPart place)
                {
                    result[part.Role] = place.Role;
                    old.Remove(part);
                    next.Remove(place);
                }
            }

            for (int i = 0; i < old.Count; i++)
            {
                result[old[i].Role] = sameCount ? next[i].Role : null;
            }

            return result;
        }

        /// <summary>Mép vẫn đúng chỗ cũ nhưng vẽ ngược chiều (REVERSE, PEDIT, lật qua chính giữa nó).</summary>
        private static bool Turned(IReadOnlyList<BulgePoint> before, IReadOnlyList<BulgePoint> now, bool closed)
        {
            if (before.Count < 2 || now.Count < 2 || !Same(before, now, closed))
            {
                return false;
            }

            return closed
                ? Polyline2.SignedArea(MoldingRules.Dense(before, true)) * Polyline2.SignedArea(MoldingRules.Dense(now, true)) < 0
                : before[0].Point.DistanceTo(now[0].Point) > Tolerance;
        }

        private static double Sagitta(IReadOnlyList<BulgePoint> path, int index, bool closed, double bulge)
        {
            if (Math.Abs(bulge) < 1e-9 || (!closed && index == path.Count - 1))
            {
                return 0;
            }

            return Math.Abs(bulge) * path[index].Point.DistanceTo(path[(index + 1) % path.Count].Point) / 2;
        }

        private static bool BoxesMeet(List<Vector2> a, List<Vector2> b) =>
            Math.Abs(a.Min(p => p.X) - b.Min(p => p.X)) <= Tolerance && Math.Abs(a.Max(p => p.X) - b.Max(p => p.X)) <= Tolerance
            && Math.Abs(a.Min(p => p.Y) - b.Min(p => p.Y)) <= Tolerance && Math.Abs(a.Max(p => p.Y) - b.Max(p => p.Y)) <= Tolerance;

        private static bool EndsMeet(List<Vector2> a, List<Vector2> b)
        {
            Vector2 a0 = a[0], a1 = a[a.Count - 1], b0 = b[0], b1 = b[b.Count - 1];
            return (a0.DistanceTo(b0) <= Tolerance && a1.DistanceTo(b1) <= Tolerance) || (a0.DistanceTo(b1) <= Tolerance && a1.DistanceTo(b0) <= Tolerance);
        }

        private static bool Covers(List<Vector2> path, List<Vector2> points, bool closed)
        {
            List<Segment2> segments = Polyline2.Segments(path, closed);
            return points.All(p => segments.Any(s => s.DistanceTo(p) <= Tolerance));
        }

        /// <summary>Một cách hiểu điều người dùng vừa làm.</summary>
        private sealed class Reading
        {
            private readonly Dictionary<string, string?> _carried;

            public Reading(List<MoldingPart> parts, PlanarMap? map, bool mirrored, double factor, int rank, MoldingEndCut ends, Dictionary<string, string?> carried, MoldingRun? run = null)
            {
                _carried = carried;
                Run = run;
                Ends = ends;
                Parts = parts;
                Map = map;
                Mirrored = mirrored;
                Factor = factor;
                Rank = rank;
            }

            /// <summary>Nét phụ nếu hiểu như vậy.</summary>
            public List<MoldingPart> Parts { get; }

            /// <summary>null = mép đổi hình (kéo dài, kéo góc, cắt): nét phụ nắn theo mép.</summary>
            public PlanarMap? Map { get; }

            public bool Mirrored { get; }

            public double Factor { get; }

            public int Rank { get; }

            public MoldingEndCut Ends { get; }

            /// <summary>Chỉ trên mặt cắt: số liệu nếu hiểu như vậy.</summary>
            public MoldingRun? Run { get; }

            /// <summary>Cùng cách hiểu này, vài góc gấp nay ở chỗ khác.</summary>
            public Reading With(MoldingRun run, List<MoldingPart> parts) => new Reading(parts, Map, Mirrored, Factor, Rank, Ends, _carried, run);

            /// <summary>
            /// Các nét lúc trước, đi đúng theo phép dời, xoay, lật, phóng của cách đọc này. Tool vẽ lại ở cỡ khác thì cung của biên dạng chia khúc khác, lệch vài phần mười mm: nét người dùng
            /// vừa phóng cùng cả dải vẫn phải được nhận ra.
            /// </summary>
            public List<MoldingPart> Carried(List<MoldingPart> was) => Map is null || Math.Abs(Factor - 1) <= SameFactor ? new List<MoldingPart>() : was
                .Select(p => new MoldingPart(p.Role, p.Shape.Select(v => new BulgePoint(Map.Apply(v.Point), Map.Mirrored ? -v.Bulge : v.Bulge)).ToList(), p.Closed, p.Rib)).ToList();

            /// <summary>Vai <paramref name="role"/> lúc trước nay là vai nào; null = chỗ ấy không còn.</summary>
            public string? After(string role) => _carried.TryGetValue(role, out string? next) ? next : role;
        }
    }
}
