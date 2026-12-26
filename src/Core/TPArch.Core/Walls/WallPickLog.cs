using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Ghi lại người dùng đang chỉ tường nào: từng lần bấm, quét khung, bấm lại, theo đúng thứ tự. Nhiều tường chung một nét nên nét đang chọn không nói lên là tường nào (AutoCAD còn
    /// bỏ qua lần bấm thứ hai lên cùng một nét). Spec: docs/specs/walls/wall-loose.md mục "Chọn tường". Thuần — test <c>WallPickLogTests</c>.
    /// </summary>
    public sealed class WallPickLog
    {
        private enum Act
        {
            Click,
            Again,
            Only,
            Window,
        }

        private readonly List<Step> _steps = new List<Step>();
        private readonly HashSet<long> _held = new HashSet<long>();

        public bool IsEmpty => _steps.Count == 0;

        /// <summary>Số lần bấm / quét đã ghi (biết có gì mới từ lần xem trước không).</summary>
        public int Count => _steps.Count;

        /// <summary>Bấm vào một nét chưa chọn → tường gần chỗ bấm nhất trong các tường của nét đó.</summary>
        public void Click(long target, Vector2 at) => _steps.Add(new Step(Act.Click, new[] { target }, new[] { at }, double.PositiveInfinity, false));

        /// <summary>
        /// Bấm lại vào thứ đã chọn (AutoCAD không thêm gì) → tường dưới con trỏ, không xa quá <paramref name="reach"/>. <paramref name="only"/> = PICKADD 0: tường này thay các
        /// tường đang chọn.
        /// </summary>
        public void Again(Vector2 at, double reach, bool only = false) => _steps.Add(new Step(only ? Act.Only : Act.Again, Array.Empty<long>(), new[] { at }, reach, false));

        /// <summary>Quét khung bắt được các nét <paramref name="targets"/> (rỗng = không biết nét nào) → các tường của chúng mà khung chạm tới (hoặc trùm hết).</summary>
        /// <param name="slack">Xem <see cref="WallPicks.InWindow(IEnumerable{Wall}, IReadOnlyList{Vector2}, bool, double)"/>.</param>
        /// <param name="already">Những nét đã chọn từ trước: khung chạm tường nào của chúng thì tường đó cũng được thêm, nhưng AutoCAD không báo nét bị quét trúng lần nữa.</param>
        public void Window(IEnumerable<long> targets, IReadOnlyList<Vector2> corners, bool crossing, double slack = 0, IEnumerable<long>? already = null) =>
            _steps.Add(new Step(Act.Window, targets, corners.ToArray(), slack, crossing, already));

        public void Clear()
        {
            _steps.Clear();
            _held.Clear();
        }

        /// <summary>Chỉ giữ lần bấm / quét của những nét còn đang chọn (Shift + bấm bỏ một nét ra thì các tường bấm trên nét đó cũng thôi).</summary>
        public void Keep(ICollection<long> selected)
        {
            _steps.RemoveAll(s => s.Ids != null ? !s.Targets.Any(selected.Contains) : s.Targets.Count > 0 && !s.Targets.Any(selected.Contains));
            _held.IntersectWith(selected);
        }

        /// <summary>
        /// Tool sắp tự chọn lại một phần những nét đang chọn (chip "Chỉ chọn" trên bảng nhỏ): AutoCAD sẽ thôi kể chỗ bấm, nhưng người dùng vẫn đang chỉ đúng những tường đó →
        /// <see cref="Forget"/> không bỏ chúng.
        /// </summary>
        public void Hold()
        {
            _held.Clear();
            _held.UnionWith(_steps.SelectMany(s => s.Targets));
        }

        /// <summary>Người dùng chạy lệnh tự gom đối tượng (Select Similar, QSELECT): vùng chọn sau đó là của lệnh, không phải của lần bấm.</summary>
        public void Release() => _held.Clear();

        /// <summary>
        /// Nét nay được chọn bằng cách khác (Select Similar, QSELECT, LISP, cả nhóm GROUP): lần bấm, quét trước đó thôi không nói người dùng chỉ tường nào của nó → cả nét, như
        /// Ctrl + A.
        /// </summary>
        public void Forget(long target)
        {
            if (_held.Contains(target))
            {
                return;
            }

            foreach (Step step in _steps.Where(s => s.Targets.Contains(target) || s.Already.Contains(target)).ToList())
            {
                step.Already.Remove(target);
                if (step.Targets.Remove(target) && step.Targets.Count == 0)
                {
                    _steps.Remove(step);
                }
            }
        }

        public WallPickLog Copy()
        {
            var copy = new WallPickLog();
            copy._steps.AddRange(_steps.Select(s => s.Copy()));
            return copy;
        }

        /// <summary>Có biết nét này được chọn bằng cách nào không (không: LISP, Ctrl + A, QSELECT…).</summary>
        public bool Knows(long target) => _steps.Any(s => s.Targets.Contains(target));

        public bool Clicked(long target) => _steps.Any(s => s.Act != Act.Window && s.Targets.Contains(target));

        /// <summary>
        /// Các tường đang chỉ, theo thứ tự bấm. <paramref name="targets"/> = từng nét đang chọn → các tường của nét. Lần bấm nào đã biết là tường nào thì nhớ luôn: tường dời đi rồi
        /// vẫn là tường đó. Nét không biết chọn bằng cách nào (<see cref="Knows"/>) thì không tính ở đây.
        /// </summary>
        public List<Wall> Walls(IReadOnlyDictionary<long, IReadOnlyList<Wall>> targets) => Walls(targets, clicksOnly: false);

        /// <summary>
        /// Như <see cref="Walls(IReadOnlyDictionary{long, IReadOnlyList{Wall}})"/> nhưng chỉ tính bấm (xóa tường: bấm = cả tường, quét = khúc trong khung, xem <see cref="Swept"/>). Khung nhỏ nằm
        /// lọt trong thân tường cũng là bấm.
        /// </summary>
        public List<Wall> ClickedWalls(IReadOnlyDictionary<long, IReadOnlyList<Wall>> targets) => Walls(targets, clicksOnly: true);

        /// <summary>
        /// Các tường của vùng <paramref name="region"/> có thân (phần nằm trong vùng này) trúng khung quét đã bắt nét <paramref name="target"/>. Khung chạm nét mà không trúng thân
        /// tường nào (nét người dùng sửa tay): tường gần khung nhất; <paramref name="outline"/> = nét biên ngoài nằm gọn trong khung thì mọi tường của vùng.
        /// </summary>
        public List<Wall> Swept(IReadOnlyList<Wall> walls, WallRegion region, long target, bool outline)
        {
            List<Step> windows = _steps.Where(s => s.Act == Act.Window && (s.Targets.Contains(target) || s.Already.Contains(target))).ToList();
            List<Wall> hit = walls.Where(w => windows.Any(s => WallPicks.InWindow(w, region, s.Points, s.Crossing, s.Reach)
                || (s.Ids?.Contains(w.Id) == true && WallPicks.InWindow(new[] { w }, s.Points, s.Crossing, s.Reach).Count == 0))).ToList(); // quét trúng rồi tường mới dời đi
            windows.RemoveAll(s => !s.Targets.Contains(target)); // không trúng tường nào: chỉ đoán theo khung đã thật sự bắt nét này
            if (hit.Count > 0 || windows.Count == 0)
            {
                return hit;
            }

            if (windows.Any(s => !s.Crossing))
            {
                return outline ? walls.ToList() : hit;
            }

            return WallPicks.NearestToWindow(walls, windows[0].Points) is Wall near ? new List<Wall> { near } : hit;
        }

        private List<Wall> Walls(IReadOnlyDictionary<long, IReadOnlyList<Wall>> targets, bool clicksOnly)
        {
            var all = new Dictionary<string, Wall>(StringComparer.Ordinal);
            foreach (Wall wall in targets.Values.SelectMany(w => w))
            {
                if (!all.ContainsKey(wall.Id))
                {
                    all[wall.Id] = wall;
                }
            }

            var picked = new List<Wall>();
            foreach (Step step in _steps)
            {
                if (step.Ids is null)
                {
                    Resolve(step, targets, all.Values);
                }

                List<Wall> walls = step.Ids.Where(all.ContainsKey).Select(id => all[id]).ToList();
                if (step.Act == Act.Only && walls.Count > 0)
                {
                    picked.Clear();
                }

                if (!clicksOnly || step.Act != Act.Window || step.Inside)
                {
                    picked.AddRange(walls.Where(w => !picked.Contains(w))); // bấm lại tường đã chọn: vẫn ở thứ tự cũ (tường đầu là tường gốc khi gộp)
                }
            }

            return picked;
        }

        private static void Resolve(Step step, IReadOnlyDictionary<long, IReadOnlyList<Wall>> targets, IEnumerable<Wall> all)
        {
            var walls = new List<Wall>();
            switch (step.Act)
            {
                case Act.Click:
                    Add(walls, WallPicks.Nearest(Of(step, targets), step.Points[0]));
                    break;
                case Act.Again:
                case Act.Only:
                    Add(walls, WallPicks.Nearest(all, step.Points[0], step.Reach));
                    step.Targets.UnionWith(targets.Where(t => walls.Any(w => t.Value.Contains(w))).Select(t => t.Key)); // nét đó còn chọn thì lần bấm này còn giá trị
                    break;
                default:
                    walls.AddRange(WallPicks.InWindow(Of(step, targets).Concat(Of(step.Already, targets)).Distinct(), step.Points, step.Crossing, step.Reach));
                    step.Inside = step.Crossing && walls.Count == 1 && WallPicks.Holds(walls[0], step.Points);
                    if (step.Targets.Count == 0)
                    {
                        step.Targets.UnionWith(step.Already.Where(t => targets.TryGetValue(t, out IReadOnlyList<Wall>? own) && own.Any(walls.Contains)));
                    }

                    if (walls.Count == 0 && step.Crossing)
                    {
                        Add(walls, WallPicks.NearestToWindow(Of(step, targets), step.Points));
                    }

                    break;
            }

            step.Ids = walls.Select(w => w.Id).Distinct(StringComparer.Ordinal).ToList();
        }

        private static void Add(List<Wall> walls, Wall? wall)
        {
            if (wall != null)
            {
                walls.Add(wall);
            }
        }

        private static List<Wall> Of(Step step, IReadOnlyDictionary<long, IReadOnlyList<Wall>> targets) => Of(step.Targets, targets);

        private static List<Wall> Of(IEnumerable<long> lines, IReadOnlyDictionary<long, IReadOnlyList<Wall>> targets) =>
            lines.Where(targets.ContainsKey).SelectMany(t => targets[t]).Distinct().ToList();

        private sealed class Step
        {
            public Step(Act act, IEnumerable<long> targets, IReadOnlyList<Vector2> points, double reach, bool crossing, IEnumerable<long>? already = null)
            {
                Already = new HashSet<long>(already ?? Array.Empty<long>());
                Act = act;
                Targets = new HashSet<long>(targets);
                Points = points;
                Reach = reach;
                Crossing = crossing;
            }

            public Act Act { get; }

            public HashSet<long> Targets { get; }

            /// <summary>Quét khung: những nét đã chọn từ trước đó.</summary>
            public HashSet<long> Already { get; }

            public IReadOnlyList<Vector2> Points { get; }

            /// <summary>Bấm: xa tới đâu còn tính; quét: nới khung bao nhiêu.</summary>
            public double Reach { get; }

            public bool Crossing { get; }

            /// <summary>Tường đã tìm ra ở lần xem đầu tiên; null = chưa xem.</summary>
            public List<string>? Ids { get; set; }

            /// <summary>Khung nằm lọt trong thân một tường (biết sau lần xem đầu tiên).</summary>
            public bool Inside { get; set; }

            public Step Copy() => new Step(Act, Targets, Points, Reach, Crossing, Already) { Ids = Ids?.ToList(), Inside = Inside };
        }
    }
}
