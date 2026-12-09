using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sheets;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Người dùng COPY / dán cụm hình triển khai (02/12 — AGENTS.md mục 29 "Tự do tuyệt đối"): nét chép mang thẻ của bộ gốc nhưng không nằm trong danh sách nét của bộ → cụm có viền
    /// thành bộ RIÊNG (<see cref="DeployCopies"/>) với neo riêng; cắt + dán → nối lại vào bộ cũ. Không xóa, không dời nét nào. Chép lẻ vài nét, chép xoay / lật → để nguyên (nét tự do).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private sealed class CopiedItem
        {
            public ObjectId Id;
            public Entity Entity = null!;
            public DeployTag Tag = null!;
        }

        /// <summary>
        /// Trong các đối tượng vừa thêm (nằm thẳng trong Model / Layout): nét triển khai (có thẻ) KHÔNG thuộc danh sách nét của bộ nào + neo bộ vừa dán (Ctrl+V từ bản vẽ khác, cắt +
        /// dán cả bộ — 08/12) kèm MỌI nét dán cùng của bộ đó (cả ký hiệu mặt bằng gốc). Chỉ đọc.
        /// </summary>
        internal static List<ObjectId> FindDeployCopies(Transaction tr, Database db, IEnumerable<ObjectId> appended)
        {
            var found = new List<(ObjectId Id, string DeployId, bool Markup)>();
            var anchors = new HashSet<ObjectId>();
            var sheets = new List<ObjectId>();
            if (!((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(DeployTag.App))
            {
                return new List<ObjectId>(); // bản vẽ chưa từng triển khai
            }

            foreach (ObjectId id in appended.Distinct())
            {
                try
                {
                    // Ctrl+V: nét trong block tạm (đã xóa) của lần dán cũng có trong danh sách → chỉ nhận đối tượng nằm thẳng trong Model / Layout còn sống (DeployOwners).
                    if (id.IsNull || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity) || !DeployOwners.InLayout(tr, entity))
                    {
                        continue;
                    }

                    DataEnvelope? envelope = entity is BlockReference && !entity.ExtensionDictionary.IsNull ? EnvelopeStore.Read(tr, entity) : null;
                    if (RoomDeployStorage.IsDeploy(envelope))
                    {
                        anchors.Add(id);
                    }
                    else if (SheetStorage.IsSheet(envelope))
                    {
                        sheets.Add(id); // khung tên dán cùng bộ → AdoptPasted gắn lại khung của bộ (handle mới)
                    }
                    else if (DeployRepresentation.Read(entity) is DeployTag tag)
                    {
                        found.Add((id, tag.DeployId, tag.View == DeployMarkupRules.ViewKey));
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Một đối tượng không đọc được (lệnh khác vừa xóa / đang tạo) KHÔNG được làm hỏng cả lần nhận: bỏ qua đối tượng đó, nhận phần còn lại.
                }
            }

            if (found.Count == 0 && anchors.Count == 0)
            {
                return new List<ObjectId>();
            }

            List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.All(tr, db).RoomDeploys;
            var pasted = new HashSet<string>(deploys.Where(d => anchors.Contains(d.Id)).Select(d => d.Deploy.Id), StringComparer.Ordinal);
            Dictionary<string, HashSet<long>> owned = deploys.ToDictionary(d => d.Deploy.Id, d => new HashSet<long>(d.Deploy.Handles), StringComparer.Ordinal);
            return deploys.Where(d => anchors.Contains(d.Id)).Select(d => d.Id)
                .Concat(found.Where(f => pasted.Contains(f.DeployId) // bộ vừa dán: handle cũ trong dữ liệu là của bản vẽ khác → không so
                    || (!f.Markup && owned.TryGetValue(f.DeployId, out HashSet<long>? handles) && !handles.Contains(f.Id.Handle.Value))).Select(f => f.Id))
                .Concat(pasted.Count > 0 ? sheets : Enumerable.Empty<ObjectId>())
                .ToList();
        }

        /// <summary>Bộ vừa dán đã nhận tại chỗ dán (<see cref="AdoptPasted"/>) trong lần gọi <see cref="AdoptDeployCopies"/> gần nhất.</summary>
        internal int PastedSets { get; private set; }

        /// <summary>Nhận các nét chép <paramref name="appended"/>; trả số cụm thành bộ riêng. Bộ dán cả neo → nhận tại chỗ dán (<see cref="PastedSets"/>).</summary>
        internal int AdoptDeployCopies(IEnumerable<ObjectId> appended)
        {
            var batch = new HashSet<ObjectId>(appended.Where(id => !id.IsNull && !id.IsErased));
            PastedSets = 0;
            var taken = new HashSet<ObjectId>();
            foreach ((ObjectId anchorId, RoomDeploy pasted) in ViewReader.All(_tr, _db).RoomDeploys.Where(d => batch.Contains(d.Id)).ToList())
            {
                PastedSets += AdoptPasted(anchorId, pasted, batch, taken) ? 1 : 0;
            }

            List<CopiedItem> items = Open(FindDeployCopies(_tr, _db, batch.Where(id => !taken.Contains(id)))).Where(i => i.Tag.View != DeployMarkupRules.ViewKey).ToList();
            if (items.Count == 0)
            {
                return 0;
            }

            ViewSet set = ViewReader.All(_tr, _db);
            int made = 0;
            foreach (IGrouping<string, CopiedItem> group in items.GroupBy(i => i.Tag.DeployId, StringComparer.Ordinal))
            {
                (ObjectId anchorId, RoomDeploy owner) = set.RoomDeploys.First(d => d.Deploy.Id == group.Key);
                var originals = new Dictionary<string, CopiedItem>(StringComparer.Ordinal);
                foreach (CopiedItem original in Open(owner.Handles.Select(h => _db.TryGetObjectId(new Handle(h), out ObjectId id) ? id : ObjectId.Null))
                    .Where(i => i.Tag.DeployId == owner.Id && i.Tag.View != DeployMarkupRules.ViewKey && IsLoose(i.Entity)))
                {
                    originals[original.Tag.Key] = original;
                }

                List<CopiedItem> copies = Relink(anchorId, owner, group.ToList(), new HashSet<string>(originals.Values.Select(o => o.Tag.View), StringComparer.Ordinal));
                var placed = new List<(CopiedItem Item, Vector2 Delta)>();
                foreach (CopiedItem copy in copies)
                {
                    Vector2? from = originals.TryGetValue(copy.Tag.Key, out CopiedItem? original) ? RefPoint(original.Entity) : copy.Tag.Ref;
                    if (from is Vector2 a && RefPoint(copy.Entity) is Vector2 b)
                    {
                        placed.Add((copy, b - a));
                    }
                }

                foreach ((Vector2 delta, List<CopiedItem> members) in DeployCopies.Cluster(placed))
                {
                    made += AdoptCluster(set, anchorId, owner, originals, delta, members) ? 1 : 0;
                }
            }

            return made;
        }

        /// <summary>
        /// Neo của bộ nằm trong lần dán (Ctrl+V từ bản vẽ khác, cắt + dán cả bộ — 08/12: "các file làm từ tool ra có thể coppy qua các bản vẽ khác một cách tùy ý") và bộ không còn
        /// nét nào ngoài lần dán → nhận bộ ĐÚNG CHỖ DÁN, KHÔNG vẽ lại (AGENTS.md mục 29): dữ liệu dời theo độ dời của neo, danh sách nét = nét vừa dán, khung tên = khung dán theo
        /// (handle cũ là của bản vẽ khác — có thể trỏ nhầm khung của bản vẽ này), dấu nguồn = mô hình của bản vẽ này. Còn nét cũ (cắt + dán một phần) → false, đi cách cũ.
        /// </summary>
        private bool AdoptPasted(ObjectId anchorId, RoomDeploy deploy, HashSet<ObjectId> batch, HashSet<ObjectId> taken)
        {
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && !batch.Contains(id) && _tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId == deploy.Id && IsLoose(entity))
                {
                    return false;
                }
            }

            var anchor = (BlockReference)_tr.GetObject(anchorId, OpenMode.ForWrite);
            var delta = new Vector2(anchor.Position.X - deploy.AnchorX, anchor.Position.Y - deploy.AnchorY);
            List<CopiedItem> items = Open(batch).Where(i => i.Tag.DeployId == deploy.Id && IsLoose(i.Entity)).ToList();
            foreach (CopiedItem item in items)
            {
                // Vân tay tính ở chỗ cũ khớp thẻ = nét chưa sửa tay → đóng vân tay ở chỗ mới; nét đã sửa tay trước khi chép → giữ vân tay cũ (vẫn là nét sửa tay).
                string fingerprint = DeployRepresentation.Fingerprint(item.Entity, delta) == item.Tag.Fingerprint ? DeployRepresentation.Fingerprint(item.Entity) : item.Tag.Fingerprint;
                DeployRepresentation.Write((Entity)_tr.GetObject(item.Id, OpenMode.ForWrite, false, true), DeployCopies.Retag(item.Tag, deploy.Id, delta, fingerprint));
                taken.Add(item.Id);
            }

            DeployCopies.Rebase(deploy, delta, items.Select(i => i.Entity.Handle.Value), PastedSheets(deploy, batch, delta),
                items.Where(i => i.Tag.View != DeployMarkupRules.ViewKey).Select(i => i.Tag.View));
            if (!items.Any(i => i.Tag.View == DeployMarkupRules.ViewKey))
            {
                deploy.Markup.Enabled = false; // ký hiệu mặt bằng gốc không dán theo → không tự vẽ lên mặt bằng của bản vẽ này (như phần không chép của bộ chép)
            }

            // Block mặt cắt dán theo: vân tay leader mang handle block mũi tên (khác ở bản vẽ này) → băm nội dung đổi dù không ai sửa. Lúc chép, bản vẽ nguồn đã xét
            // mọi sửa (băm = ContentHash hoặc SeenHash) → đóng băm lại đúng trạng thái đó, không thành "sửa tay chưa xét" / giữ block khi mô hình đổi.
            foreach ((ObjectId blockId, GroupBlockData section) in GroupBlockSpaces.SectionDefinitions(_tr, _db).Where(d => d.Data.DeployId == deploy.Id))
            {
                string actual = SectionContentHash(blockId);
                if (string.Equals(actual, section.ContentHash, StringComparison.Ordinal) || string.Equals(actual, section.SeenHash, StringComparison.Ordinal))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(section.SeenHash))
                {
                    section.ContentHash = actual;
                }
                else
                {
                    section.SeenHash = actual;
                }

                GroupBlockSpaces.Write(_tr, blockId, section);
            }

            // Chép từ file cũ chưa nâng khung cắt (chưa ⟳ lần nào từ bản sửa 08/12): xref dán sang đã mất khung cắt → vẽ lại bộ NGAY tại chỗ dán (dữ liệu đã dời) để có lại khung.
            bool lostClip = items.Any(i => i.Entity is BlockReference reference && ClipFilters.IsLost(_tr, reference));
            int warnings = Warnings.Count;
            if (ReadDeploySource(deploy) is RoomDeploySource source)
            {
                deploy.SourceHash = lostClip ? string.Empty // khác dấu nguồn → lần xét ngay sau vẽ lại bộ
                    : SourceHash(source) + RoomDeployRules.CutKey(deploy); // hình vừa dán = đúng với mô hình bản vẽ này → không vẽ lại cho tới khi mô hình đổi
                deploy.Sources = SourceIds(source);
            }

            Warnings.RemoveRange(warnings, Warnings.Count - warnings);
            EnvelopeStore.Write(_tr, anchor, RoomDeployStorage.Serializer.Wrap(deploy));
            taken.Add(anchorId);
            return true;
        }

        /// <summary>
        /// Lớp chặn thứ hai cho bộ dán (09/12 — "yêu cầu coppy tự do, không lỗi"): lần dán KHÔNG được bộ theo dõi nhận (dán lúc tool chưa nạp, đối tác dán bằng AutoCAD thường,
        /// lỗi giữa chừng…) thì dữ liệu bộ còn toạ độ + handle của bản vẽ cũ — vẽ lại theo đó ra hình ở toạ độ cũ, nét dán thành nét thừa. Dấu hiệu: neo lệch dữ liệu VÀ không handle
        /// nào trong danh sách nét của bộ trỏ tới nét của bộ này (dời cả bộ bình thường thì nét vẫn còn). Khi đó: mọi nét mang thẻ bộ + khung tên đang có trong Model / Layout là
        /// "lần dán" → nhận đúng chỗ dán (<see cref="AdoptPasted"/>). true = đã nhận (dữ liệu bộ đã dời + ghi lại).
        /// </summary>
        internal bool AdoptMissedPaste(BlockReference anchor, RoomDeploy deploy)
        {
            if ((Math.Abs(anchor.Position.X - deploy.AnchorX) <= 0.5 && Math.Abs(anchor.Position.Y - deploy.AnchorY) <= 0.5) || deploy.Handles.Count == 0)
            {
                return false;
            }

            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId == deploy.Id && IsLoose(entity))
                {
                    return false; // nét của bộ còn đó → người dùng dời neo / dời cả bộ trong bản vẽ này — cách cũ
                }
            }

            var batch = new HashSet<ObjectId>();
            foreach (ObjectId spaceId in (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead))
            {
                if (!(_tr.GetObject(spaceId, OpenMode.ForRead) is BlockTableRecord space) || !space.IsLayout)
                {
                    continue;
                }

                foreach (ObjectId id in space)
                {
                    if (id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity))
                    {
                        continue;
                    }

                    if (DeployRepresentation.Read(entity) is DeployTag tag)
                    {
                        if (tag.DeployId == deploy.Id)
                        {
                            batch.Add(id);
                        }
                    }
                    else if (entity is BlockReference reference && !reference.ExtensionDictionary.IsNull && SheetStorage.IsSheet(EnvelopeStore.Read(_tr, reference)))
                    {
                        batch.Add(id); // khung tên: PastedSheets chỉ nhận khung khớp chỗ cũ + độ dời của bộ này
                    }
                }
            }

            return AdoptPasted(anchor.ObjectId, deploy, batch, new HashSet<ObjectId>());
        }

        /// <summary>
        /// Khung tên của bộ dán theo trong lần dán: handle cũ (<see cref="RoomDeploy.SheetLayout"/>) → khung vừa dán có chỗ tool đặt khớp (dữ liệu khung chưa dời theo lần dán) hoặc
        /// nằm đúng chỗ cũ + <paramref name="delta"/>. Ghi chỗ đặt mới vào khung (lần đồng bộ khung sau không dời lại). Khung không dán theo → không có trong kết quả.
        /// </summary>
        private Dictionary<long, long> PastedSheets(RoomDeploy deploy, HashSet<ObjectId> batch, Vector2 delta)
        {
            var frames = new List<(BlockReference Reference, SheetFrame Frame)>();
            foreach (ObjectId id in batch)
            {
                if (_tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference reference && !reference.ExtensionDictionary.IsNull
                    && EnvelopeStore.Read(_tr, reference) is DataEnvelope envelope && SheetStorage.IsSheet(envelope))
                {
                    frames.Add((reference, SheetStorage.Sheets.Unwrap(envelope)));
                }
            }

            var map = new Dictionary<long, long>();
            foreach (DeploySheetPlace place in deploy.SheetLayout.Where(p => p.Handle != 0))
            {
                int at = frames.FindIndex(f => f.Frame.Placed && Math.Abs(f.Frame.PlacedX - place.X) <= 0.5 && Math.Abs(f.Frame.PlacedY - place.Y) <= 0.5);
                if (at < 0)
                {
                    at = frames.FindIndex(f => Math.Abs(f.Reference.Position.X - delta.X - place.X) <= 0.5 && Math.Abs(f.Reference.Position.Y - delta.Y - place.Y) <= 0.5);
                }

                if (at < 0 || map.ContainsKey(place.Handle))
                {
                    continue;
                }

                (BlockReference reference, SheetFrame frame) = frames[at];
                frames.RemoveAt(at);
                map[place.Handle] = reference.Handle.Value;
                if (frame.Placed)
                {
                    frame.PlacedX += delta.X;
                    frame.PlacedY += delta.Y;
                    EnvelopeStore.Write(_tr, _tr.GetObject(reference.ObjectId, OpenMode.ForWrite), SheetStorage.Sheets.Wrap(frame));
                }
            }

            return map;
        }

        private List<CopiedItem> Open(IEnumerable<ObjectId> ids) =>
            ids.Where(id => !id.IsNull && !id.IsErased).Select(id => (Id: id, Entity: _tr.GetObject(id, OpenMode.ForRead, false, true) as Entity))
                .Where(x => x.Entity != null).Select(x => (x.Id, x.Entity, Tag: DeployRepresentation.Read(x.Entity!)))
                .Where(x => x.Tag != null).Select(x => new CopiedItem { Id = x.Id, Entity = x.Entity!, Tag = x.Tag! }).ToList();

        /// <summary>Cắt + dán: hình của bộ không còn nét nào sống mà có nét vừa dán → nối lại vào bộ (như dời — lần vẽ sau nhận ra chỗ mới). Trả nét còn lại (bản chép).</summary>
        private List<CopiedItem> Relink(ObjectId anchorId, RoomDeploy owner, List<CopiedItem> copies, HashSet<string> living)
        {
            List<CopiedItem> back = copies.Where(c => !living.Contains(c.Tag.View)).GroupBy(c => c.Tag.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
            if (back.Count == 0)
            {
                return copies;
            }

            owner.Handles.AddRange(back.Select(b => b.Entity.Handle.Value));
            EnvelopeStore.Write(_tr, _tr.GetObject(anchorId, OpenMode.ForWrite), RoomDeployStorage.Serializer.Wrap(owner));
            return copies.Where(c => living.Contains(c.Tag.View)).ToList(); // dán thêm lần nữa trong cùng lệnh: không có nét gốc để so → nét tự do
        }

        /// <summary>Một cụm nét dời cùng <paramref name="delta"/>: hình có viền (bộ đang không vẽ viền → ≥ nửa số nét) → bộ riêng. false = nét tự do, để nguyên.</summary>
        private bool AdoptCluster(ViewSet set, ObjectId anchorId, RoomDeploy owner, Dictionary<string, CopiedItem> originals, Vector2 delta, List<CopiedItem> members)
        {
            if (delta.Length < DeployViewShifts.SameMoveTolerance)
            {
                return false; // chép đè đúng chỗ cũ: chưa tách được (nét trùng)
            }

            var views = new List<string>();
            foreach (IGrouping<string, CopiedItem> view in members.GroupBy(m => m.Tag.View, StringComparer.Ordinal))
            {
                CopiedItem? border = view.FirstOrDefault(m => m.Tag.SourceKind == RoomDeployRules.BorderSourceKind);
                int total = originals.Values.Count(o => o.Tag.View == view.Key);
                bool bordered = originals.Values.Any(o => o.Tag.View == view.Key && o.Tag.SourceKind == RoomDeployRules.BorderSourceKind);
                if (border != null ? SameShape(border, originals, delta) : !bordered && view.Select(m => m.Tag.Key).Distinct().Count() * 2 >= total)
                {
                    views.Add(view.Key);
                }
            }

            if (views.Count == 0)
            {
                return false;
            }

            List<CopiedItem> kept = members.Where(m => views.Contains(m.Tag.View)).GroupBy(m => m.Tag.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
            Vector2 at = new Vector2(owner.AnchorX, owner.AnchorY) + delta;
            ObjectId copiedAnchor = !views.Contains(RoomDeployRules.PlanViewKey) ? ObjectId.Null : set.CopiedAnchors.Where(a => a.Deploy.Id == owner.Id)
                .Select(a => a.Id).FirstOrDefault(id => _tr.GetObject(id, OpenMode.ForRead) is BlockReference r && (new Vector2(r.Position.X, r.Position.Y) - at).Length <= 1);
            RoomDeploy copy = DeployCopies.Make(owner, views, delta, withTitle: !copiedAnchor.IsNull && !owner.AnchorHidden);
            foreach (string view in views)
            {
                DeployCopies.HideMissing(copy, view, originals.Values.Where(o => o.Tag.View == view).Select(o => DeployCopies.PartOf(o.Tag)), kept.Where(m => m.Tag.View == view).Select(m => DeployCopies.PartOf(m.Tag)));
            }

            foreach (CopiedItem item in kept)
            {
                // Nét gốc đã sửa tay → bản chép cũng là nét sửa tay (giữ vân tay cũ); còn lại đóng vân tay ở chỗ mới.
                bool edited = originals.TryGetValue(item.Tag.Key, out CopiedItem? original) && DeployRepresentation.Fingerprint(original.Entity) != original.Tag.Fingerprint;
                string fingerprint = edited ? item.Tag.Fingerprint : DeployRepresentation.Fingerprint(item.Entity);
                DeployRepresentation.Write((Entity)_tr.GetObject(item.Id, OpenMode.ForWrite, false, true), DeployCopies.Retag(item.Tag, copy.Id, delta, fingerprint));
                copy.Handles.Add(item.Entity.Handle.Value);
            }

            BlockReference reference = copiedAnchor.IsNull ? HiddenAnchor(copy, kept[0].Entity.OwnerId) : (BlockReference)_tr.GetObject(copiedAnchor, OpenMode.ForWrite);
            copy.AnchorX = reference.Position.X;
            copy.AnchorY = reference.Position.Y;
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(copy));
            set.CopiedAnchors.RemoveAll(a => a.Id == copiedAnchor);
            return true;
        }

        /// <summary>Viền chép chỉ bị dời (không xoay / lật / phóng).</summary>
        private static bool SameShape(CopiedItem border, Dictionary<string, CopiedItem> originals, Vector2 delta)
        {
            if (!originals.TryGetValue(border.Tag.Key, out CopiedItem? original) || !(original.Entity is Polyline a) || !(border.Entity is Polyline b) || a.NumberOfVertices != b.NumberOfVertices)
            {
                return false;
            }

            for (int i = 0; i < a.NumberOfVertices; i++)
            {
                Vector2d move = b.GetPoint2dAt(i) - a.GetPoint2dAt(i);
                if (Math.Abs(move.X - delta.X) > DeployViewShifts.SameMoveTolerance || Math.Abs(move.Y - delta.Y) > DeployViewShifts.SameMoveTolerance)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Neo ẩn (giữ dữ liệu bộ) của cụm chép không kèm tên mặt bằng.</summary>
        private BlockReference HiddenAnchor(RoomDeploy copy, ObjectId ownerId)
        {
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(RoomDeployStorage.BlockPrefix, copy.Id), DeployComment);
            FillHiddenAnchor((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), copy.Scale);
            var reference = new BlockReference(new Point3d(copy.AnchorX, copy.AnchorY, 0), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = DeployLayer(DeployLayers.Text);
            _tr.AppendTo((BlockTableRecord)_tr.GetObject(ownerId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            reference.Visible = false;
            return reference;
        }

        private void FillHiddenAnchor(BlockTableRecord block, double scale) =>
            Add(block, new Circle(Point3d.Origin, Vector3d.ZAxis, _settings.PaperTextHeightMm * scale * 0.3), DeployLayer(DeployLayers.Text));

        /// <summary>Cụm chép neo ẩn mà người dùng đã xóa hết nét → neo không còn việc gì (không vẽ lại thứ đã xóa).</summary>
        private bool IsEmptyCopy(RoomDeploy deploy) =>
            deploy.IsCopy && deploy.AnchorHidden && !deploy.Handles.Any(h => _db.TryGetObjectId(new Handle(h), out ObjectId id) && !id.IsErased
                && _tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && entity.Visible);
    }
}
