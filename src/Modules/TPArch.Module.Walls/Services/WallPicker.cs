using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Một lần hỏi "Chọn tường…": nhiều tường chung một nét biên mà AutoCAD chỉ nhận nét đó MỘT lần (bấm tường thứ hai: "1 duplicate"). Trong lúc hỏi, nét vừa bấm / quét được đổi
    /// thành NÉT TIM của đúng những tường đó → bấm bao nhiêu tường cũng nhận đủ, dòng lệnh đếm đúng, tim tường đang chọn sáng cam. Shift + bấm = bỏ tường ra. Thứ không phải tường
    /// (đồ, cột…) không vào vùng chọn. Spec: docs/specs/walls/wall-loose.md mục "Chọn tường"; so chỗ bấm, khung quét ở Core <see cref="WallPicks"/>.
    /// </summary>
    internal sealed class WallPicker : IDisposable
    {
        private readonly Editor _ed;
        private readonly Transaction _tr;
        private readonly List<string> _warnings;
        private readonly RegionWallReader _reader;
        private readonly IReadOnlyList<WallItem> _with;
        private readonly List<WallItem> _picked = new List<WallItem>(); // theo thứ tự bấm: tường đầu là tường gốc khi gộp
        private readonly Dictionary<ObjectId, string> _byObject = new Dictionary<ObjectId, string>(); // đối tượng trong vùng chọn → mã tường

        public WallPicker(Editor ed, Transaction tr, List<string> warnings, IReadOnlyList<WallItem>? with = null)
        {
            _ed = ed ?? throw new ArgumentNullException(nameof(ed));
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _warnings = warnings;
            _reader = new RegionWallReader(tr, warnings);
            _with = with ?? Array.Empty<WallItem>();
            _ed.SelectionAdded += OnAdded;
            _ed.SelectionRemoved += OnRemoved;
            if (_with.Count > 0)
            {
                Glow();
            }
        }

        public void Dispose()
        {
            _ed.SelectionAdded -= OnAdded;
            _ed.SelectionRemoved -= OnRemoved;
            WallAxisGlow.Clear();
        }

        /// <summary>Tường đã chọn, theo thứ tự bấm; ESC → rỗng.</summary>
        public List<WallItem> Walls(PromptSelectionResult result)
        {
            if (result.Status != PromptStatus.OK || result.Value is null)
            {
                return new List<WallItem>();
            }

            var kept = new HashSet<string>(result.Value.GetObjectIds().Where(_byObject.ContainsKey).Select(id => _byObject[id]), StringComparer.Ordinal); // U trong lúc chọn: AutoCAD đã bỏ
            return _picked.Where(w => kept.Contains(w.Wall.Id)).ToList();
        }

        private void OnAdded(object sender, SelectionAddedEventArgs e)
        {
            try
            {
                if (WallSelectionWatcher.IsHover(e.Flags))
                {
                    return;
                }

                var inside = new HashSet<ObjectId>(e.Selection.GetObjectIds());
                int before = _picked.Count;
                for (int i = 0; i < e.AddedObjects.Count; i++)
                {
                    SelectedObject selected = e.AddedObjects[i];
                    if (selected is null)
                    {
                        continue;
                    }

                    if (WallSelection.TryRead(_tr, selected.ObjectId, _warnings) is WallItem axis)
                    {
                        Pick(axis);
                        inside.Add(axis.Id);
                        continue;
                    }

                    // Cửa: bấm vào cửa = tường chứa nó; quét trúng cánh cửa thì chưa chắc muốn chọn tường.
                    if (selected is PickPointSelectedObject && WallSelection.TryReadOpening(_tr, selected.ObjectId, _warnings) is (WallItem holder, string _))
                    {
                        e.Remove(i);
                        Swap(e, holder, inside);
                        continue;
                    }

                    List<WallItem> walls = Meant(selected);
                    e.Remove(i);
                    foreach (WallItem wall in walls)
                    {
                        Swap(e, wall, inside);
                    }
                }

                if (_picked.Count != before)
                {
                    Glow();
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Lỗi khi chọn tường.", ex); // không để lọt ra AutoCAD (hộp lỗi)
            }
        }

        /// <summary>Đưa nét tim của tường vào vùng chọn thay cho nét biên (đã có rồi thì thôi: AutoCAD báo lỗi nếu thêm hai lần).</summary>
        private void Swap(SelectionAddedEventArgs e, WallItem wall, HashSet<ObjectId> inside)
        {
            Pick(wall);
            if (inside.Add(wall.Id))
            {
                e.Add(new SelectedObject(wall.Id, SelectionMethod.NonGraphical, IntPtr.Zero));
            }
        }

        private void Pick(WallItem wall)
        {
            _byObject[wall.Id] = wall.Wall.Id;
            if (_picked.All(p => p.Wall.Id != wall.Wall.Id))
            {
                _picked.Add(wall);
            }
        }

        /// <summary>Nét biên / hatch / nét trát vừa bấm, quét → các tường người dùng muốn nói tới.</summary>
        private List<WallItem> Meant(SelectedObject selected)
        {
            List<WallItem> walls = _reader.Of(selected.ObjectId);
            if (walls.Count == 0 || (!(selected is PickPointSelectedObject) && _reader.IsFinish(selected.ObjectId)))
            {
                return new List<WallItem>(); // quét trúng mỗi nét trát: đang chỉ nét trát, không phải tường
            }

            Dictionary<string, WallItem> byId = walls.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            switch (selected)
            {
                case PickPointSelectedObject pick:
                    return WallPicks.Nearest(walls.Select(w => w.Wall), pick.PickPoint.PointOnLine.ToVector2()) is Wall near ? new List<WallItem> { byId[near.Id] } : new List<WallItem>();
                case CrossingOrWindowSelectedObject window:
                    List<Vector2> corners = window.GetPickPoints().Select(p => p.PointOnLine.ToVector2()).ToList();
                    bool crossing = window.SelectionMethod == SelectionMethod.Crossing;
                    List<Wall> hit = WallPicks.InWindow(walls.Select(w => w.Wall), corners, crossing, WallSelectionWatcher.Slack());
                    if (hit.Count == 0 && crossing && WallPicks.NearestToWindow(walls.Select(w => w.Wall), corners) is Wall edge)
                    {
                        hit.Add(edge); // khung chạm nét người dùng đã sửa tay, nằm lệch thân tường trong dữ liệu
                    }

                    return hit.Select(w => byId[w.Id]).ToList();
                case FenceSelectedObject fence:
                    return fence.GetIntersectionPoints().Select(p => WallPicks.Nearest(walls.Select(w => w.Wall), p.PointOnLine.ToVector2())).Where(w => w != null)
                        .Select(w => byId[w!.Id]).Distinct().ToList();
                default:
                    return walls; // ALL, Previous, Last…
            }
        }

        private void OnRemoved(object sender, SelectionRemovedEventArgs e)
        {
            try
            {
                if (WallSelectionWatcher.IsHover(e.Flags))
                {
                    return;
                }

                int before = _picked.Count;
                bool direct = false;
                foreach (SelectedObject selected in e.RemovedObjects)
                {
                    if (selected != null && _byObject.TryGetValue(selected.ObjectId, out string? id))
                    {
                        direct = true;
                        _picked.RemoveAll(p => p.Wall.Id == id);
                    }
                }

                // Shift + bấm, Shift + quét lên nét biên: nét đó không nằm trong vùng chọn nên AutoCAD không bỏ được gì → bỏ tường dưới con trỏ, tường trong vùng quét. Nét tim vẫn nằm trong
                // vùng chọn của AutoCAD, tool không tính nữa.
                if (!direct)
                {
                    List<Wall> walls = _picked.Select(p => p.Wall).ToList();
                    Autodesk.AutoCAD.Geometry.Point3d? cursor = WallSelectionWatcher.LastPoint;
                    if (WallSelectionWatcher.Swept(cursor, out List<Vector2> area, out bool crossing))
                    {
                        List<Wall> hit = WallPicks.InWindow(walls, area, crossing, WallSelectionWatcher.Slack());
                        _picked.RemoveAll(p => hit.Contains(p.Wall));
                    }
                    else if (cursor.HasValue && WallPicks.Nearest(walls, cursor.Value.ToVector2(), WallSelectionWatcher.Reach()) is Wall wall)
                    {
                        _picked.RemoveAll(p => p.Wall.Id == wall.Id);
                    }
                }

                WallSelectionWatcher.Settled();

                if (_picked.Count != before)
                {
                    Glow();
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Lỗi khi bỏ chọn tường.", ex);
            }
        }

        private void Glow() => WallAxisGlow.Show(_with.Concat(_picked).Select(p => p.Wall));
    }
}
