using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Việc của bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md): sửa, lan sang hình khác, xóa cả cặp, vẽ nửa còn thiếu.</summary>
    internal sealed partial class ViewFrameSet
    {
        /// <summary>Các cặp ký hiệu + hình ứng với đối tượng đang chọn (<see cref="ViewPairs"/>).</summary>
        public List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> Pairs(ICollection<long> chosen) => ViewPairs.Of(_items, chosen);

        /// <summary>Các hình khác cùng họ (mặt cắt, mặt đứng / trích đoạn) với những cặp đang chọn: nút "Áp cho N…".</summary>
        public List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> Others(IReadOnlyCollection<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> pairs)
        {
            bool detail = pairs.Any(p => p.Frame?.Detail != null);
            return _items.Where(i => i.IsFrame && (i.Detail != null) == detail && pairs.All(p => p.Frame != i)).Select(i => (ViewPairs.Symbol(_items, i), (ViewFrameItem?)i)).ToList();
        }

        /// <summary>Trong các hình khác, hình nào sẽ đổi nếu áp <paramref name="patch"/>. Chỉ tính trên bản vừa đọc ra, không ghi: gọi trong giao dịch chỉ đọc.</summary>
        public List<ViewFrameItem> WouldChange(IReadOnlyCollection<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> pairs, ViewFramePatch patch) =>
            Others(pairs).Select(p => p.Frame!).Where(f => Take(f, patch, alone: false)).ToList();

        /// <summary>Áp một lần sửa. Gọi sau <see cref="Settle"/>, trước khi vẽ.</summary>
        public void Edit(IReadOnlyCollection<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> pairs, ViewFramePatch patch)
        {
            foreach (ViewFrameItem symbol in pairs.Select(p => p.Symbol).OfType<ViewFrameItem>().Distinct().Where(s => patch.TouchesSymbol && !s.Held && Reshape(s, patch)))
            {
                symbol.Redraw = true;
                foreach (ViewFrameItem frame in ViewPairs.Frames(_items, symbol).Where(f => !f.Held))
                {
                    frame.Redraw = true; // khung chép thêm của cùng đường cắt cũng theo
                }
            }

            foreach ((ViewFrameItem? symbol, ViewFrameItem? frame) in pairs.Where(p => p.Frame?.Held == false))
            {
                frame!.Redraw |= Take(frame, patch, symbol is null);
                frame.Fresh |= patch.Fresh;
            }
        }

        private bool Take(ViewFrameItem frame, ViewFramePatch patch, bool alone) => frame.Section is SectionView view
            ? ViewFrameEdits.Apply(patch, view, alone, _renderer.DefaultScale, patch.Title is null ? null : _renderer.SectionAutoTitle(view))
            : ViewFrameEdits.Apply(patch, frame.Detail!, alone);

        /// <summary>Sửa ký hiệu trên mặt bằng. Khối của công ty không có tham số lật thì lật cả bản chèn, như MIRROR qua đường cắt.</summary>
        private bool Reshape(ViewFrameItem symbol, ViewFramePatch patch)
        {
            BlockPose pose = symbol.After;
            if (symbol.Callout != null)
            {
                return ViewFrameEdits.Apply(patch, symbol.Callout, pose.ScaleX);
            }

            SectionCut cut = symbol.Cut!;
            bool look = cut.LookLeft, changed = ViewFrameEdits.Apply(patch, cut, pose.ScaleX);
            if (look != cut.LookLeft && _renderer.CutBlockMap.FlipParam.Length == 0 && _renderer.IsCustomCut(symbol.Reference))
            {
                cut.LookLeft = look;
                _renderer.Place(symbol.Reference, new BlockPose(pose.At, pose.X, pose.Y * -1));
            }

            return changed;
        }

        /// <summary>Xóa cả cặp. Chỉ chọn hình mà ký hiệu của nó còn hình khác đang dùng (khung chép thêm) thì chỉ hình đó đi.</summary>
        /// <returns>Số đối tượng đã xóa.</returns>
        public int Delete(ICollection<long> chosen)
        {
            var gone = new HashSet<ViewFrameItem>(_items.Where(i => chosen.Contains(i.Handle)));
            foreach (ViewFrameItem symbol in _items.Where(i => !i.IsFrame))
            {
                List<ViewFrameItem> frames = ViewPairs.Frames(_items, symbol).ToList();
                if (gone.Contains(symbol))
                {
                    gone.UnionWith(frames);
                }
                else if (frames.Count > 0 && frames.All(gone.Contains))
                {
                    gone.Add(symbol);
                }
            }

            foreach (ViewFrameItem item in gone)
            {
                _tr.ForWriting(item.Reference).Erase();
            }

            return gone.Count;
        }

        /// <summary>Vẽ lại đường cắt, vùng trích đã xóa, đúng chỗ hình đang cắt. Hình đứng yên, từ đó lại đi theo ký hiệu mới.</summary>
        public ObjectId DrawSymbol(ViewFrameItem frame)
        {
            ObjectId id = frame.Section is SectionView view
                ? _renderer.CreateCut(ViewHalves.CutOf(view), view.PathPoints[0], SectionPaths.Direction(view.PathPoints).Angle)
                : _renderer.CreateCallout(ViewHalves.CalloutOf(frame.Detail!), frame.Detail!.Center, frame.Detail.Angle);
            if (ViewFrameItem.Read(_tr, _tr.GetObject(id, OpenMode.ForRead)) is ViewFrameItem symbol)
            {
                foreach (ViewFrameItem follower in ViewPairs.Frames(_items, symbol).Where(f => !f.Held))
                {
                    follower.Follow(symbol);
                    _renderer.Keep(follower);
                }
            }

            return id;
        }

        /// <summary>Vẽ hình cho đường cắt, vùng trích chưa có hình (hình cũ đã xóa, hoặc ký hiệu vừa chép ra).</summary>
        /// <param name="at">Mặt cắt, mặt đứng: cos ±0.000 ở đầu trái. Trích đoạn: tâm hình.</param>
        public ObjectId DrawFrame(ViewFrameItem symbol, Point3d at)
        {
            string id = _items.Any(i => i.IsFrame && i.Id == symbol.Id) ? NewId() : symbol.Id;
            if (symbol.Cut is SectionCut cut)
            {
                _renderer.ReadCustomCut(symbol.Reference, cut); // khối động của công ty: dài, hướng nhìn theo tham số
                SectionView view = ViewHalves.SectionOf(cut, symbol.After, id);
                view.CutHandle = symbol.Handle;
                view.Scale = SectionRules.NewScale(_items.Where(i => i.Section != null).Select(i => i.Section!), view.IsElevation);
                view.PlanIds = _renderer.PlansFor(view, _items.Where(i => i.Section != null).Select(i => i.Section!.PlanIds));
                return _renderer.CreateSection(view, at);
            }

            DetailView detail = ViewHalves.DetailOf(symbol.Callout!, symbol.After, id);
            detail.BoundaryHandle = symbol.Handle;
            _renderer.Fill(detail, _items.Where(i => i.Detail != null).Select(i => i.Detail!));
            return _renderer.CreateDetail(detail, at);
        }
    }
}
