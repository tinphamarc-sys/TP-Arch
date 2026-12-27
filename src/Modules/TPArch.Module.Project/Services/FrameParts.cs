using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Vẽ lại khối của đường cắt, khung mặt cắt, vùng trích, trích đoạn mà giữ mọi thứ người dùng đã sửa khi mở khối (BEDIT, REFEDIT): vẽ hình mới vào khối, so từng nét với nét đang có
    /// (Core <see cref="ViewParts"/>), nét còn đúng để yên, nét đã khác thì thay, nét người dùng thêm / sửa / xóa giữ như họ để (AGENTS mục 29, 37).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private static readonly (string Prefix, string Comment)[] FrameBlocks =
        {
            (SymbolObjects.SectionCutPrefix, CutComment), (SymbolObjects.SectionPrefix, SectionComment), (SymbolObjects.CalloutPrefix, CalloutComment), (SymbolObjects.DetailPrefix, DetailComment),
        };

        /// <summary>Khối tool tạo cho đường cắt, khung mặt cắt, vùng trích, trích đoạn, kể cả khi người dùng đã đổi tên khối.</summary>
        internal static bool IsFrameBlock(BlockTableRecord record) =>
            FrameBlocks.Any(b => ToolBlocks.Is(record.Name, b.Prefix) || string.Equals(record.Comments, b.Comment, StringComparison.Ordinal));

        private const string AxisRole = "truc/", BubbleRole = "bong/", CopiedRole = "noidung";

        /// <summary>Đang ghi lại nét vẽ vào khối (<see cref="Redraw"/>); null = không ghi.</summary>
        private List<(Entity Entity, string Role)>? _parts;

        /// <summary>Vai trò của nét sắp vẽ (rỗng = nhận ra theo hình).</summary>
        private string _role = string.Empty;

        /// <summary>Nét vẽ trong khối using mang vai trò này: dời đi, đổi số vẫn là nó (trục 1, vạch cos Tầng 2, nét cắt…).</summary>
        private IDisposable As(string role)
        {
            var restore = new RoleRestore(this, _role);
            _role = role;
            return restore;
        }

        private sealed class RoleRestore : IDisposable
        {
            private readonly ViewRenderer _owner;
            private readonly string _saved;

            public RoleRestore(ViewRenderer owner, string saved)
            {
                _owner = owner;
                _saved = saved;
            }

            public void Dispose() => _owner._role = _saved;
        }

        /// <summary>Ký hiệu của khung vừa đổi ra sao so với lần vẽ trước (<see cref="FrameSlide"/>).</summary>
        private readonly struct FrameChange
        {
            public FrameChange(Vector2 slide, bool sure, bool hold, bool sameView, string? house)
            {
                Slide = slide;
                Sure = sure;
                Hold = hold;
                SameView = sameView;
                House = house;
            }

            /// <summary>Nhà đứng yên thì nét của nó trượt chừng này trong khối.</summary>
            public Vector2 Slide { get; }

            /// <summary>Chắc chắn nhà đứng yên; false → xem nét vẽ ra khớp nét cũ theo cách nào (dời cả mặt bằng cùng đường cắt thì không trượt).</summary>
            public bool Sure { get; }

            /// <summary>Khung không bị người dùng dời trong lệnh này: lùi bản chèn để hình đứng yên trên giấy.</summary>
            public bool Hold { get; }

            /// <summary>Vẫn nhìn đúng chỗ cũ.</summary>
            public bool SameView { get; }

            /// <summary>Vai trò của nét nhà trong khung (rỗng = nét không mang vai trò); null = khung không vẽ nhà.</summary>
            public string? House { get; }
        }

        /// <summary>Khung đang vẽ bỏ hết nét, chỗ chữ người dùng đã sửa trong khối (nút "Vẽ lại từ đầu"). Chỗ này không còn gì của nhà thì hình cũ vẫn ở lại.</summary>
        internal bool Fresh { get; set; }

        /// <param name="fill">Vẽ cả hình vào khối, trả chữ của các thuộc tính.</param>
        /// <param name="follow">Nét trên layer 0 lấy màu theo bản chèn: đổi màu ký hiệu là thấy ngay.</param>
        /// <returns>False = chỗ này không còn gì của nhà để vẽ: hình đang có ở lại y nguyên, chỉ chữ đổi theo.</returns>
        private bool Redraw(BlockReference reference, string name, string prefix, string comment, Func<BlockTableRecord, Dictionary<string, string>> fill, bool follow = false,
            FrameChange change = default)
        {
            AttributeEdits? edits = ToolBlocks.MovedAttributes(_tr, reference); // đọc TRƯỚC khi vẽ lại khối
            ObjectId blockId = ToolBlocks.Own(_tr, _db, reference, name, prefix, comment, ignoreNestedCopies: true, keepName: true);
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite, false, true);
            PartBook? book = PartLooks.ReadBook(_tr, reference);
            List<Entity> seen = Contents(block).ToList();
            var known = new HashSet<ObjectId>(seen.Select(e => e.ObjectId));
            Dictionary<string, string> texts = Draw(block, fill, follow, known, out List<(Entity Entity, string Role)> made);
            if (change.House is string house && !made.Any(m => m.Role == house) && ShowsHouse(seen, made, book, house))
            {
                made.ForEach(m => _tr.ForWriting(m.Entity).Erase());
                texts.Remove(SymbolAttributeTags.Scale); // hình đang có theo tỷ lệ cũ
                ToolBlocks.SetTexts(_tr, reference, texts);
                return false;
            }

            Vector2 shift = book?.Shift ?? Vector2.Zero;
            bool slid = change.Slide.Length > 0 && (change.Sure || HouseStoodStill(seen, made, shift, change.Slide));
            Vector2 next = slid ? shift - change.Slide : shift;
            if (Fresh)
            {
                (book, edits, next) = (null, null, Vector2.Zero); // như khối vẽ lần đầu: mọi nét đang có bị thay
            }

            List<(PartMark? Mark, PartLook Look)> before = seen.Select(e => (Mark: PartLooks.ReadMark(e), Look: PartLooks.Read(_tr, e, shift)))
                .Select((p, i) => p.Mark != null && PartLooks.IsCopiedContent(_tr, seen[i]) ? (p.Mark, new PartLook(p.Look.Shape, p.Look.Dress, p.Mark.Written.Text)) : p).ToList();
            List<(string Role, PartLook Look)> after = made.Select(m => (m.Role, PartLooks.Read(_tr, m.Entity, next)))
                .Select((p, j) => PartLooks.IsCopiedContent(_tr, made[j].Entity) // nét chép của trích đoạn: khối mới mỗi lần, luôn thay khối cũ
                    ? (p.Role, new PartLook(p.Item2.Shape, p.Item2.Dress, ViewParts.Short(((BlockReference)made[j].Entity).BlockTableRecord.Handle.ToString()))) : p).ToList();
            PartPlan plan = ViewParts.Plan(before, after, book, change.SameView);
            plan.Book.Shift = next;
            bool changed = Apply(block, seen, made, plan, out bool attributes);
            if (slid)
            {
                changed = attributes = true; // chữ dưới khung dựng lại theo chỗ mới của khối
                Slide(reference, seen, change);
            }

            if (attributes)
            {
                ToolBlocks.SetAttributes(_tr, _tr.ForWriting(reference), texts, edits);
            }
            else
            {
                ToolBlocks.SetTexts(_tr, reference, texts);
            }

            PartLooks.WriteBook(_tr, reference, book, plan.Book);
            if (changed)
            {
                _tr.ForWriting(reference).RecordGraphicsModified(true);
            }

            return true;
        }

        private bool ShowsHouse(IReadOnlyCollection<Entity> seen, IReadOnlyCollection<(Entity Entity, string Role)> made, PartBook? book, string role) => book is null
            ? seen.Count > made.Count // khối vẽ từ trước khi có thẻ
            : ViewParts.Any(seen.Select(PartLooks.ReadMark).Where(m => m != null).Select(m => m!), role);

        /// <summary>Nét của tường, sàn, trục khớp nét cũ hơn khi coi nhà đứng yên. Không đếm nét đi theo khung (vạch cos, dim cao tầng, chỗ gãy, tên bản vẽ): nhà nhỏ thì chúng nhiều hơn nét tường.</summary>
        private bool HouseStoodStill(IEnumerable<Entity> seen, IEnumerable<(Entity Entity, string Role)> made, Vector2 shift, Vector2 slide)
        {
            List<Entity> house = made.Where(m => m.Role.Length == 0 || m.Role.StartsWith(AxisRole, StringComparison.Ordinal) || m.Role.StartsWith(BubbleRole, StringComparison.Ordinal))
                .Select(m => m.Entity).ToList();
            IEnumerable<string> Shapes(Vector2 by) => house.Select(e => PartLooks.Read(_tr, e, by).Shape);
            return ViewParts.Slid(seen.Select(e => PartLooks.ReadMark(e)?.Written.Shape ?? PartLooks.Read(_tr, e, shift).Shape), Shapes(shift), Shapes(shift - slide));
        }

        /// <summary>Phần đang giữ trong khối đi theo nhà; bản chèn lùi lại đúng chừng ấy nên trên giấy không nét nào nhúc nhích.</summary>
        private void Slide(BlockReference reference, IEnumerable<Entity> seen, FrameChange change)
        {
            Matrix3d inside = Matrix3d.Displacement(new Vector3d(change.Slide.X, change.Slide.Y, 0));
            foreach (Entity entity in seen.Where(e => !e.IsErased))
            {
                _tr.ForWriting(entity).TransformBy(inside);
            }

            if (change.Hold)
            {
                BlockPose pose = reference.ToPose();
                _tr.ForWriting(reference).TransformBy(Matrix3d.Displacement(Axis((pose.X * -change.Slide.X) - (pose.Y * change.Slide.Y))));
            }
        }

        /// <summary>Khối của riêng ký hiệu này (đang dùng chung với bản khác thì tách ra), nội dung giữ nguyên: sửa nét trong khối trước khi vẽ lại.</summary>
        internal ObjectId OwnSymbol(ViewFrameItem item) => item.Cut != null
            ? ToolBlocks.Own(_tr, _db, item.Reference, SymbolObjects.BlockName(SymbolObjects.SectionCutPrefix, item.Id), SymbolObjects.SectionCutPrefix, CutComment, ignoreNestedCopies: true, keepName: true)
            : ToolBlocks.Own(_tr, _db, item.Reference, SymbolObjects.BlockName(SymbolObjects.CalloutPrefix, item.Id), SymbolObjects.CalloutPrefix, CalloutComment, ignoreNestedCopies: true, keepName: true);

        private IEnumerable<Entity> Contents(BlockTableRecord block) =>
            block.Cast<ObjectId>().Where(id => !id.IsErased).ToList().Select(id => _tr.GetObject(id, OpenMode.ForRead, false, true)).OfType<Entity>();

        /// <summary>Vẽ cả hình vào khối (thêm vào bên cạnh nét đang có), ghi lại từng nét kèm vai trò.</summary>
        private Dictionary<string, string> Draw(BlockTableRecord block, Func<BlockTableRecord, Dictionary<string, string>> fill, bool follow, ICollection<ObjectId> known,
            out List<(Entity Entity, string Role)> made)
        {
            List<(Entity Entity, string Role)>? outer = _parts;
            var parts = new List<(Entity Entity, string Role)>();
            _parts = parts;
            Dictionary<string, string> texts;
            try
            {
                texts = fill(block);
            }
            finally
            {
                _parts = outer;
            }

            parts.RemoveAll(p => p.Entity.IsErased);
            var listed = new HashSet<ObjectId>(parts.Select(p => p.Entity.ObjectId));
            parts.AddRange(Contents(block).Where(e => !known.Contains(e.ObjectId) && !listed.Contains(e.ObjectId)).Select(e => (e, string.Empty))); // tô, khối lồng: vẽ thẳng vào khối
            if (follow)
            {
                foreach ((Entity entity, string _) in parts.Where(p => p.Entity.LayerId == _db.LayerZero && p.Entity.Color.IsByLayer))
                {
                    _tr.ForWriting(entity).SetByBlock();
                }
            }

            made = parts;
            return texts;
        }

        /// <param name="attributes">Định nghĩa thuộc tính đã đổi → dựng lại chữ trên bản chèn.</param>
        private bool Apply(BlockTableRecord block, IReadOnlyList<Entity> seen, IReadOnlyList<(Entity Entity, string Role)> made, PartPlan plan, out bool attributes)
        {
            attributes = plan.Made.Where((use, j) => use && made[j].Entity is AttributeDefinition).Any() || plan.Seen.Where((f, i) => f == PartFate.Erase && seen[i] is AttributeDefinition).Any();
            foreach (PartTransfer move in plan.Transfers)
            {
                Entity from = move.ToSeen ? made[move.Made].Entity : seen[move.Seen], to = _tr.ForWriting(move.ToSeen ? seen[move.Seen] : made[move.Made].Entity);
                attributes |= to is AttributeDefinition;
                if (move.Dress)
                {
                    PartLooks.CopyDress(from, to);
                }

                if (move.Text)
                {
                    PartLooks.CopyText(_tr, from, to);
                }
            }

            var contents = new HashSet<ObjectId>();
            void Drop(Entity entity)
            {
                if (entity is BlockReference nested)
                {
                    contents.Add(nested.BlockTableRecord);
                }

                _tr.ForWriting(entity).Erase();
            }

            for (int i = 0; i < seen.Count; i++)
            {
                if (plan.Seen[i] == PartFate.Erase)
                {
                    Drop(seen[i]);
                }
                else if (plan.Seen[i] == PartFate.Release)
                {
                    PartLooks.WriteMark(_tr, _db, seen[i], null);
                }
                else if (plan.Remarks.TryGetValue(i, out PartMark? mark))
                {
                    PartLooks.WriteMark(_tr, _db, seen[i], mark);
                }
            }

            var back = new ObjectIdCollection();
            for (int j = 0; j < made.Count; j++)
            {
                if (!plan.Made[j])
                {
                    Drop(made[j].Entity);
                    continue;
                }

                PartLooks.WriteMark(_tr, _db, made[j].Entity, plan.Marks[j]);
                if (made[j].Entity is Hatch || PartLooks.IsCopiedContent(_tr, made[j].Entity))
                {
                    back.Add(made[j].Entity.ObjectId);
                }
            }

            foreach (ObjectId content in contents)
            {
                EraseAnonymous(content); // khối ẩn danh chứa nét chép cũ
            }

            if (back.Count > 0 && plan.Seen.Any(f => f != PartFate.Erase))
            {
                ((DrawOrderTable)_tr.GetObject(block.DrawOrderTableId, OpenMode.ForWrite, false, true)).MoveToBottom(back); // tô mới không che nét đang giữ
            }

            return plan.Transfers.Count > 0 || plan.Made.Contains(true) || plan.Seen.Any(f => f == PartFate.Erase);
        }

        /// <summary>Ghi dữ liệu + vân tay của đối tượng người dùng vừa sửa, chưa vẽ lại gì.</summary>
        internal void Keep(ViewFrameItem item) => Save(item.Reference, item.Wrap(), item.Stamp, item.BimId, item.Kind);

        /// <summary>Đưa khung về tư thế <paramref name="pose"/>; chữ dưới khung đi theo, lật lại thì dựng lại cho đọc xuôi.</summary>
        internal void Place(BlockReference reference, BlockPose pose)
        {
            BlockPose now = reference.ToPose();
            AttributeEdits? edits = now.Mirrored == pose.Mirrored ? null : ToolBlocks.MovedAttributes(_tr, reference);
            BlockReference writing = _tr.ForWriting(reference);
            writing.TransformBy(Matrix3d.AlignCoordinateSystem(now.At.ToPoint3d(), Axis(now.X), Axis(now.Y), Vector3d.ZAxis,
                pose.At.ToPoint3d(), Axis(pose.X), Axis(pose.Y), Vector3d.ZAxis * (pose.Size / now.Size)));
            if (edits != null)
            {
                ToolBlocks.SetAttributes(_tr, writing, new Dictionary<string, string>(), edits); // chữ giữ nguyên, chỉ đặt lại theo khối
            }
        }

        private static Vector3d Axis(Vector2 v) => new Vector3d(v.X, v.Y, 0);

        /// <summary>
        /// Tâm hình trong khối: giữa đường cắt (mặt cắt), gốc khối (trích đoạn). Lật khung quanh đây thì nhà đứng đúng chỗ đang thấy, ký hiệu cos một bên không kéo lệch.
        /// </summary>
        internal Vector2 FrameMiddle(ViewFrameItem frame)
        {
            if (frame.Detail != null)
            {
                return Vector2.Zero;
            }

            var box = new Extents3d();
            bool any = false;
            foreach (Entity entity in Contents((BlockTableRecord)_tr.GetObject(frame.Reference.BlockTableRecord, OpenMode.ForRead)))
            {
                try
                {
                    if (entity.Visible && entity.Bounds is Extents3d bounds)
                    {
                        box.AddExtents(bounds);
                        any = true;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // nét không có khung bao
                }
            }

            Vector2 middle = any ? new Vector2((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2) : Vector2.Zero;
            return frame.Section is SectionView view && view.Length > 0 ? new Vector2(view.Length / 2, middle.Y) : middle;
        }
    }
}
