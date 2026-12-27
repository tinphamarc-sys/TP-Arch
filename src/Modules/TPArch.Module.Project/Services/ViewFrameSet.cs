using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đường cắt, khung mặt cắt, vùng trích, trích đoạn của bản vẽ trong một lượt vẽ lại (AGENTS mục 29, 32, 37). Ký hiệu trên mặt bằng là tay cầm của hình: dời, xoay, kéo dài nó thì hình
    /// vẽ lại theo. Khung hình bị dời, xoay, phóng, lật một mình thì đứng đúng như người dùng đặt. Bản chép là hình sống có mã riêng. Chữ gõ tay giữ đúng. Gọi <see cref="Settle"/> trước rồi
    /// mới vẽ, trong cùng giao dịch.
    /// </summary>
    internal sealed partial class ViewFrameSet
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ViewRenderer _renderer;
        private readonly ICollection<string> _notes;
        private readonly List<ViewFrameItem> _items;
        private Dictionary<string, ViewFrameItem> _symbols = new Dictionary<string, ViewFrameItem>(StringComparer.Ordinal);

        /// <param name="ids">Bản chèn cần xét (không phải bốn loại này thì bỏ qua).</param>
        public ViewFrameSet(Transaction tr, Database db, ViewRenderer renderer, IEnumerable<ObjectId> ids, ICollection<string> notes)
        {
            _tr = tr;
            _db = db;
            _renderer = renderer;
            _notes = notes;
            _items = ids.Where(id => !id.IsNull && !id.IsErased).Distinct().Select(id => ViewFrameItem.Read(tr, tr.GetObject(id, OpenMode.ForRead)))
                .Where(i => i != null).Select(i => i!).OrderBy(i => i.Handle).ToList();
        }

        /// <summary>Số đối tượng có chữ sửa ngoài phiên này, để yên chờ quét.</summary>
        public int Held => _items.Count(i => i.Held);

        /// <summary>Nhận mọi điều người dùng vừa làm (chép, gõ chữ, lật, phóng, dời cả mặt bằng), ghi dữ liệu, rồi xác định phải vẽ lại những gì.</summary>
        /// <param name="edited">Đối tượng người dùng vừa sửa trong phiên: nhận chữ họ gõ.</param>
        /// <param name="all">Vẽ lại tất cả (⟳), không chỉ hình có ký hiệu vừa đổi.</param>
        public void Settle(ICollection<long> edited, bool all)
        {
            SplitCopies();
            _symbols = _items.Where(i => !i.IsFrame).GroupBy(i => i.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            foreach (ViewFrameItem item in _items)
            {
                Accept(item, edited);
                Reshape(item);
            }

            Straighten();
            FollowPlans();
            foreach (ViewFrameItem item in _items)
            {
                ViewFrameItem? symbol = item.IsFrame ? SymbolOf(item) : null;
                if (symbol != null)
                {
                    item.Follow(symbol);
                }

                if (!item.Held && (item.Copied || item.Moved || item.Edited))
                {
                    _renderer.Keep(item); // dữ liệu + vân tay = đúng như người dùng vừa để
                }

                item.Redraw = !item.Held && (all || item.Copied || item.Edited
                    || (item.IsFrame ? symbol != null && (symbol.Copied || symbol.Edited || symbol.Moved) : item.Moved)); // khung bị dời một mình: không vẽ lại gì
            }
        }

        /// <summary>Đường cắt rồi khung mặt cắt.</summary>
        public void DrawSections(Action? step = null)
        {
            foreach (ViewFrameItem item in Kind(BimKinds.SectionCut, step))
            {
                ObjectId id = _renderer.UpdateCut(item.Reference, item.Cut!);
                if (id != item.Reference.ObjectId)
                {
                    item.Replace((BlockReference)_tr.GetObject(id, OpenMode.ForRead)); // đổi kiểu ký hiệu → bản chèn mới
                }
            }

            _renderer.CacheModel(); // nhiều mặt cắt đọc mô hình một lần
            try
            {
                foreach (ViewFrameItem item in Kind(BimKinds.Section, step))
                {
                    if (SymbolOf(item) is ViewFrameItem cut)
                    {
                        item.Follow(cut);
                    }

                    _renderer.Fresh = item.Fresh;
                    _renderer.UpdateSection(item.Reference, item.Section!, hold: !item.Moved && !item.Copied);
                }
            }
            finally
            {
                _renderer.Fresh = false;
                _renderer.EndCacheModel();
            }
        }

        /// <summary>Vùng trích rồi trích đoạn: nét chép lại từ mặt bằng nên vẽ sau cùng.</summary>
        public void DrawDetails(Action? step = null)
        {
            foreach (ViewFrameItem item in Kind(BimKinds.Callout, step))
            {
                _renderer.UpdateCallout(item.Reference, item.Callout!);
            }

            foreach (ViewFrameItem item in Kind(BimKinds.Detail, step))
            {
                _renderer.Fresh = item.Fresh;
                _renderer.UpdateDetail(item.Reference, item.Detail!, hold: !item.Moved && !item.Copied);
            }

            _renderer.Fresh = false;
        }

        /// <summary>Bản chép vẽ trước: nó còn dùng chung khối với bản gốc, tách ra trước thì bản gốc giữ nguyên khối của mình.</summary>
        private IEnumerable<ViewFrameItem> Kind(string kind, Action? step)
        {
            foreach (ViewFrameItem item in _items.Where(i => i.Kind == kind).OrderByDescending(i => i.Copied))
            {
                step?.Invoke();
                if (item.Redraw)
                {
                    yield return item;
                }
            }
        }

        private ViewFrameItem? SymbolOf(ViewFrameItem frame) => _symbols.TryGetValue(frame.Link, out ViewFrameItem? symbol) ? symbol : null;

        /// <summary>
        /// COPY, MIRROR để lại bản gốc, dán nhiều lần: các bản cùng mã → bản gốc giữ mã, bản chép có mã mới. Chép cả đường cắt lẫn khung → cặp mới; chép riêng khung → hình thứ hai của cùng
        /// đường cắt; chép riêng đường cắt → đường cắt mới, chưa có hình.
        /// </summary>
        private void SplitCopies()
        {
            List<ViewFrameItem> copies = _items.GroupBy(i => (i.Kind, i.Id)).Where(g => g.Count() > 1)
                .SelectMany(g => g.Where(i => i != (g.FirstOrDefault(o => o.Stamp?.Handle == o.Handle) ?? g.First()))).ToList();
            if (copies.Count == 0)
            {
                return;
            }

            Dictionary<long, long> pairs = ViewCopies.Pair(copies.Where(i => !i.IsFrame).Select(i => new ViewCopy(i.Handle, i.Id)),
                copies.Where(i => i.IsFrame).Select(i => new ViewCopy(i.Handle, i.Id, i.Link)));
            Dictionary<long, ViewFrameItem> made = copies.Where(i => !i.IsFrame).ToDictionary(i => i.Handle);
            foreach (ViewFrameItem symbol in made.Values)
            {
                symbol.Become(NewId());
            }

            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (ViewFrameItem frame in copies.Where(i => i.IsFrame))
            {
                if (pairs.TryGetValue(frame.Handle, out long symbol))
                {
                    string link = made[symbol].Id;
                    frame.Become(frame.Link == frame.Id && taken.Add(link) ? link : NewId(), link); // hình chính của đường cắt chép: cùng mã với đường cắt như bản gốc
                }
                else
                {
                    frame.Become(NewId(), frame.Link);
                }
            }
        }

        private static string NewId() => Guid.NewGuid().ToString("D");

        /// <summary>So với vân tay: người dùng vừa làm gì; nhận chữ, tham số họ sửa.</summary>
        private void Accept(ViewFrameItem item, ICollection<long> edited)
        {
            if (item.Stamp is null)
            {
                return; // bản vẽ cũ chưa có vân tay: ⟳ vẽ lại rồi ghi
            }

            List<FieldChange> changes = ChangeScanner.Diff(item.Stamp, Fingerprints.Capture(_tr, item.Reference, item.Stamp.BimId, item.Kind));
            List<FieldChange> typed = changes.Where(c => c.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
            bool company = item.Cut != null && _renderer.IsCustomCut(item.Reference);
            bool reshaped = company && changes.Any(c => c.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase));
            item.Moved = changes.Any(c => c.Field == ChangeFields.Position || c.Field == ChangeFields.Rotation || c.Field == ChangeFields.Mirror || c.Field == ChangeFields.Scale);
            if (typed.Count == 0 && !reshaped)
            {
                return;
            }

            if (!item.Copied && !edited.Contains(item.Handle))
            {
                item.Held = true;
                return;
            }

            item.Edited = true;
            SymbolSyncResult result =
                item.Cut != null ? SymbolObjects.ApplyCutName(item.Cut, company ? SectionCutBlocks.ToCutFields(_renderer.CutBlockMap, typed) : typed)
                : item.Section != null ? SymbolObjects.ApplySectionTitle(item.Section, typed, _renderer.SectionAutoTitle(item.Section))
                : item.Callout != null ? SymbolObjects.ApplyCalloutName(item.Callout, typed)
                : SymbolObjects.ApplyDetailTitle(item.Detail!, typed);
            if (reshaped)
            {
                _renderer.ReadCustomCut(item.Reference, item.Cut!); // kéo tay nắm / bấm lật khối động của công ty
            }

            foreach (string note in result.Notes)
            {
                _notes.Add(note);
            }
        }

        /// <summary>
        /// Kéo đầu, chỗ gãy của đường cắt, góc, cạnh vùng trích (tay nắm, STRETCH), sửa nét trong khối: đổi thành số liệu, ký hiệu về một cỡ hai chiều để chữ, mũi tên không méo.
        /// </summary>
        private void Reshape(ViewFrameItem item)
        {
            if (item.IsFrame || item.Held || !FrameShapes.IsOurs(_tr, item))
            {
                return;
            }

            BlockPose seen = item.After;
            ObjectId blockId = item.Reference.BlockTableRecord;
            bool pulled = EditSync.LastCommand(_db).EndsWith("STRETCH", StringComparison.OrdinalIgnoreCase); // STRETCH, GRIP_STRETCH
            if ((item.Cut != null ? CutShape.Take(item.Cut, seen, FrameShapes.Path(_tr, blockId))
                : CalloutShape.Take(item.Callout!, seen, item.Before, pulled, FrameShapes.Box(_tr, blockId))) is BlockPose pose)
            {
                FrameShapes.Settle(_tr, _db, _renderer.OwnSymbol(item), item.Cut != null ? FrameShapes.PathRole : FrameShapes.BoxRole, seen, pose);
                BlockStretch.SetPose(_tr.ForWriting(item.Reference), pose);
                item.Moved = true;
            }
        }

        /// <summary>MIRROR hay SCALE cả bản vẽ: hình vẽ lại theo ký hiệu đã lật, đã to theo rồi nên khung không lật, không to thêm lần nữa (<see cref="FrameFollow"/>).</summary>
        private void Straighten()
        {
            foreach (ViewFrameItem frame in _items.Where(i => i.IsFrame && i.Moved && i.Before != null))
            {
                if (SymbolOf(frame) is ViewFrameItem symbol && symbol.Moved && symbol.Before is BlockPose before
                    && FrameFollow.Settle(before, symbol.After, frame.Before!.Value, frame.After, _renderer.FrameMiddle(frame)) is BlockPose pose)
                {
                    _renderer.Place(frame.Reference, pose);
                }
            }
        }

        /// <summary>Dời hay chép cả mặt bằng cùng đường cắt: khung mặt bằng đã quét đi theo (<see cref="PlanScans.Follow"/>).</summary>
        private void FollowPlans()
        {
            List<(SectionView View, Func<Vector2, Vector2> Map)> moved = _items.Where(i => i.Section != null && i.Section.PlanIds.Count > 0)
                .Select(i => (i.Section!, Cut: SymbolOf(i))).Where(p => p.Cut != null && p.Cut.Moved && p.Cut.Before != null)
                .Select(p => (p.Item1, BlockPose.Map(p.Cut!.Before!.Value, p.Cut.After))).ToList();
            IReadOnlyCollection<long> touched = moved.Count == 0 ? Array.Empty<long>() : EditSync.Touched(_db);
            if (touched.Count == 0)
            {
                return;
            }

            var own = new HashSet<ObjectId>(_items.Select(i => i.Reference.ObjectId));
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            var parts = new List<(Vector2 At, bool Touched)>();
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead))
            {
                if (id.IsErased || own.Contains(id) || !(id.ObjectClass.IsDerivedFrom(referenceClass) || id.ObjectClass.IsDerivedFrom(curveClass)))
                {
                    continue;
                }

                try
                {
                    if (((Entity)_tr.GetObject(id, OpenMode.ForRead)).Bounds is Extents3d box)
                    {
                        parts.Add((new Vector2((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2), touched.Contains(id.Handle.Value)));
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // nét không có khung bao
                }
            }

            _renderer.FollowPlans(moved, parts);
        }
    }
}
