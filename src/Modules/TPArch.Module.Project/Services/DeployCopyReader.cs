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

        /// <summary>Nét triển khai (có thẻ, nằm thẳng trong Model / Layout) trong các đối tượng vừa thêm mà KHÔNG thuộc danh sách nét của bộ nào. Chỉ đọc.</summary>
        internal static List<ObjectId> FindDeployCopies(Transaction tr, Database db, IEnumerable<ObjectId> appended)
        {
            var found = new List<(ObjectId Id, string DeployId)>();
            if (!((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(DeployTag.App))
            {
                return new List<ObjectId>(); // bản vẽ chưa từng triển khai
            }

            foreach (ObjectId id in appended)
            {
                if (!id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && DeployRepresentation.Read(entity) is DeployTag tag
                    && tag.View != DeployMarkupRules.ViewKey && !entity.OwnerId.IsNull && tr.GetObject(entity.OwnerId, OpenMode.ForRead) is BlockTableRecord owner && owner.IsLayout)
                {
                    found.Add((id, tag.DeployId));
                }
            }

            if (found.Count == 0)
            {
                return new List<ObjectId>();
            }

            Dictionary<string, HashSet<long>> owned = ViewReader.All(tr, db).RoomDeploys.ToDictionary(d => d.Deploy.Id, d => new HashSet<long>(d.Deploy.Handles), StringComparer.Ordinal);
            return found.Where(f => owned.TryGetValue(f.DeployId, out HashSet<long>? handles) && !handles.Contains(f.Id.Handle.Value)).Select(f => f.Id).ToList();
        }

        /// <summary>Nhận các nét chép <paramref name="appended"/>; trả số cụm thành bộ riêng.</summary>
        internal int AdoptDeployCopies(IEnumerable<ObjectId> appended)
        {
            List<CopiedItem> items = Open(FindDeployCopies(_tr, _db, appended));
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
