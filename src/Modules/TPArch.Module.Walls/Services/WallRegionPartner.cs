using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vùng gộp tường nét rời (ADR-0021) bị sửa trong file đối tác / file đang mở (W4b, spec walls/wall-loose.md "Ghi chú W4b"): không có vân tay → đọc bằng dữ liệu vùng.
    /// Vùng hiểu được → MỖI TƯỜNG MỘT DÒNG (người dùng chốt 11/11) loại <see cref="BimKinds.Wall"/>, <see cref="PartnerChange.Payload"/> = tường trước / sau
    /// (<see cref="WallRegionPatch"/>, bộ áp <see cref="WallPartnerApplier"/>); không hiểu / vùng bị xóa / bị chép → dòng <see cref="BimKinds.WallRegion"/>
    /// (<see cref="WallRegionPartnerApplier"/>). Tường có nét tim cũng dời / chép → bỏ (dòng nét tim lo). Chỉ đọc.
    /// </summary>
    internal sealed class WallRegionPartnerSource : IPartnerChangeSource
    {
        public IEnumerable<PartnerChange> Scan(Transaction tr, Database db, bool inOpenFile)
        {
            var changes = new List<PartnerChange>();
            List<RegionState> regions = WallRegionScanner.Find(tr, db, null);
            var spaces = new Dictionary<ObjectId, List<Carrier>>();
            List<Carrier> CarriersIn(ObjectId space)
            {
                if (!spaces.TryGetValue(space, out List<Carrier>? list))
                {
                    spaces[space] = list = Carriers(tr, space);
                }

                return list;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            List<WallType> types = WallTypeStore.Read(tr, db, settings, out _);
            var edited = new HashSet<long>(regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && r.Changed).Select(r => r.Outer));
            var blocked = new HashSet<string>(StringComparer.Ordinal);
            var reported = new HashSet<(ObjectId, string)>(); // tầng đã có dòng xóa / chép — dòng "vùng bị xóa" bên dưới không lặp lại

            // W5a: nét tim bị sửa đỉnh (grip / PEDIT / Properties) — nét tim mới = đường vẽ, cửa giữ chỗ (người dùng chốt 11/11). Đọc TRƯỚC vùng: tường đã có dòng
            // nét tim thì bỏ dòng vùng của nó (áp xong vùng vẽ lại theo tường).
            CarriersIn(SymbolUtilityServices.GetBlockModelSpaceId(db));
            foreach (ObjectId space in regions.Select(r => r.Space).Distinct())
            {
                CarriersIn(space);
            }

            foreach (Carrier carrier in spaces.Values.SelectMany(c => c).Where(c => c.Edit != null))
            {
                CarrierVertexEdit vertexEdit = carrier.Edit!;
                WallAxisEditResult edit;
                if (vertexEdit.Scale is double scale)
                {
                    edit = new WallAxisEditResult { Reason = $"Tường không co giãn được (SCALE {scale:0.###}) — chỉ dời / xoay / lật." };
                }
                else
                {
                    try
                    {
                        edit = WallAxisEdits.Apply(vertexEdit.Raw, vertexEdit.Vertices, vertexEdit.Closed); // nền = dữ liệu gốc (cửa ở chỗ cũ)
                    }
                    catch (ArgumentException)
                    {
                        continue; // dữ liệu tường không hợp lệ
                    }
                }

                if (edit.Unchanged)
                {
                    continue;
                }

                blocked.Add(carrier.Wall.Id);
                var change = new PartnerChange
                {
                    BimId = carrier.Wall.Id,
                    Kind = BimKinds.Wall,
                    ChangeType = ChangeTypes.Modified,
                    Block = carrier.Wall.Name ?? string.Empty,
                    TheirHandle = carrier.Handle,
                    InOpenFile = inOpenFile,
                    Payload = new WallRegionPatch { Before = vertexEdit.Raw, After = edit.Updated ?? vertexEdit.Raw }.ToJson(),
                };
                if (edit.Failed)
                {
                    change.Fields.Add(new FieldChange { Field = WallRegionChanges.Region, Label = "Chưa hiểu", Before = "nét tim tool vẽ", After = edit.Reason.TrimEnd('.') });
                    change.Note = inOpenFile
                        ? "Áp = trả nét tim về như cũ (vẽ lại theo dữ liệu); không áp = giữ nét tim đã sửa."
                        : "Tường của bạn giữ nguyên — đối tác sửa nét tim kiểu tool chưa hiểu.";
                }
                else
                {
                    change.Fields.AddRange(WallRegionChanges.Describe(vertexEdit.Raw, edit.Updated!, types));
                    change.Note = string.Join("; ", edit.Notes);
                }

                changes.Add(change);
            }

            foreach (RegionState region in regions.Where(r => r.Change != RegionChange.Edited))
            {
                if (inOpenFile && reported.Add((region.Space, region.Level)))
                {
                    // File đối tác: tường của bạn không đổi → không có dòng. File đang mở: Áp = vẽ lại vùng (bỏ bản chép).
                    changes.Add(RegionRow(region.Outer, region.Change == RegionChange.Copy ? ChangeTypes.Copied : ChangeTypes.Deleted, string.Empty,
                        new List<string>(), "Tường không đổi — áp = vẽ lại vùng theo tường."));
                }
            }

            // Lượt 1: vùng LÕI; lượt 2: vùng TRÁT (W5b — kéo mặt trát = đổi bề dày trát), bỏ vùng trát có tường đã đổi lõi (vẽ lại theo dữ liệu).
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (bool finishPass in new[] { false, true })
            {
                var results = new List<(RegionState Region, List<Carrier> Owners, WallRegionApplyResult Result)>();
                foreach (RegionState region in regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && edited.Contains(r.Outer)
                    && WallRegions.IsFinishKey(r.Data!.Key) == finishPass))
                {
                    var ids = new HashSet<string>(region.Data!.WallIds, StringComparer.Ordinal);
                    List<Carrier> owners = CarriersIn(region.Space).Where(c => ids.Contains(c.Wall.Id) && (c.Wall.LevelId ?? string.Empty) == region.Level).ToList();
                    if (owners.Any(c => c.Moved || blocked.Contains(c.Wall.Id)))
                    {
                        blocked.UnionWith(ids); // nét tim dời / chép / sửa đỉnh cùng lúc → dòng nét tim (tường theo nét tim, vùng vẽ lại)
                        continue;
                    }

                    var shared = new HashSet<string>(region.Neighbours.Where(n => !edited.Contains(n.Key)).SelectMany(n => n.Value), StringComparer.Ordinal);
                    Dictionary<string, Wall> byId = owners.GroupBy(c => c.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Wall, StringComparer.Ordinal);
                    List<string> changedCore = region.Data.WallIds.Where(seen.Contains).ToList();
                    results.Add((region, owners, finishPass
                        ? WallRegionApply.ApplyFinish(region.Data, region.Current, byId, types, shared, changedCore)
                        : WallRegionApply.Apply(region.Data, region.Current, byId, types, shared)));
                }

                string?[] reasons = WallRegionBatch.Decide(results.Select(r => r.Result).ToList(),
                    results.Select(r => (IReadOnlyCollection<string>)r.Region.Data!.WallIds).ToList(), blocked);
                for (int i = 0; i < results.Count; i++)
                {
                    (RegionState region, List<Carrier> owners, WallRegionApplyResult result) = results[i];
                    if (reasons[i] is string reason)
                    {
                        blocked.UnionWith(region.Data!.WallIds);
                        changes.Add(RegionRow(region.Outer, ChangeTypes.Modified, reason, region.Data!.WallIds.ToList(), inOpenFile
                            ? "Áp = vẽ lại vùng theo tường (bỏ hình đã sửa); không áp = giữ hình tới lần tường tầng này được vẽ lại (áp dòng khác cùng tầng cũng vẽ lại)."
                            : "Tường của bạn giữ nguyên — đối tác sửa vùng kiểu tool chưa hiểu (xem file đối tác, sửa bằng tool nếu cần).", owners));
                        continue;
                    }

                    foreach (KeyValuePair<string, Wall> updated in result.Updated)
                    {
                        if (!seen.Add(updated.Key) || !(owners.FirstOrDefault(c => c.Wall.Id == updated.Key) is Carrier owner))
                        {
                            continue;
                        }

                        var change = new PartnerChange
                        {
                            BimId = updated.Key,
                            Kind = BimKinds.Wall,
                            ChangeType = ChangeTypes.Modified,
                            Block = owner.Wall.Name ?? string.Empty,
                            TheirHandle = owner.Handle,
                            InOpenFile = inOpenFile,
                            Payload = new WallRegionPatch { Before = owner.Wall, After = updated.Value }.ToJson(),
                        };
                        change.Fields.AddRange(WallRegionChanges.Describe(owner.Wall, updated.Value, types));
                        changes.Add(change);
                    }
                }
            }

            if (inOpenFile)
            {
                // File đã lưu không còn vòng bị ERASE: tường (nét tim không dời) không thuộc vùng nào của tầng → vùng đã bị xóa (một dòng mỗi tầng).
                CarriersIn(SymbolUtilityServices.GetBlockModelSpaceId(db));
                foreach (KeyValuePair<ObjectId, List<Carrier>> space in spaces.ToList())
                {
                    Dictionary<string, HashSet<string>> covered = WallRegionScanner.WallIdsByLevel(tr, space.Key);
                    bool Covered(Carrier c)
                    {
                        if (!covered.TryGetValue(c.Wall.LevelId ?? string.Empty, out HashSet<string>? ids) || !ids.Contains(c.Wall.Id))
                        {
                            return false; // vùng lõi bị xóa
                        }

                        // Vùng trát bị xóa (W5b): mặt có trát không thuộc vùng trát nào (tường bo góc đặc vẽ trát nét rời — bỏ qua).
                        bool fills = c.Wall.CornerFills != null && c.Wall.CornerFills.Count > 0;
                        return fills
                            || ((!c.Wall.Finishes.Left.IsApplied || ids.Contains(WallRegionRoles.Source(c.Wall.Id, WallRegionRoles.Left)))
                                && (!c.Wall.Finishes.Right.IsApplied || ids.Contains(WallRegionRoles.Source(c.Wall.Id, WallRegionRoles.Right))));
                    }

                    IEnumerable<IGrouping<string, Carrier>> missing = space.Value
                        .Where(c => !c.Moved && !Covered(c))
                        .GroupBy(c => c.Wall.LevelId ?? string.Empty, StringComparer.Ordinal);
                    foreach (IGrouping<string, Carrier> level in missing.Where(g => !reported.Contains((space.Key, g.Key))))
                    {
                        List<Carrier> walls = level.ToList();
                        changes.Add(RegionRow(walls[0].Handle, ChangeTypes.Deleted, string.Empty, walls.Select(c => c.Wall.Id).ToList(),
                            "Tường không đổi — áp = vẽ lại vùng theo tường.", walls));
                    }
                }
            }

            return changes;
        }

        public void Resolve(Transaction tr, Database mine, IReadOnlyList<PartnerChange> changes)
        {
            Dictionary<string, WallItem>? walls = null;
            foreach (PartnerChange change in changes)
            {
                if (change.InOpenFile)
                {
                    change.MyHandle = change.TheirHandle; // cùng file
                    continue;
                }

                walls ??= WallSelection.All(tr, mine, new List<string>()).GroupBy(w => w.Wall.Id, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.OrderBy(w => w.Id.Handle.Value).First(), StringComparer.Ordinal);
                WallRegionPatch? patch = WallRegionPatch.FromJson(change.Payload);
                if (change.Kind == BimKinds.WallRegion)
                {
                    string? first = patch?.WallIds?.FirstOrDefault(walls.ContainsKey);
                    change.MyHandle = first != null ? walls[first].Id.Handle.Value : 0;
                    continue;
                }

                if (patch?.Before is null || !walls.TryGetValue(change.BimId, out WallItem? item))
                {
                    change.Conflict = true;
                    change.ConflictReason = "Không còn tường này trong file của bạn.";
                    continue;
                }

                change.MyHandle = item.Id.Handle.Value;
                if (!WallRegionChanges.SameShape(item.Wall, patch.Before))
                {
                    change.Conflict = true;
                    change.ConflictReason = "Bạn cũng đã sửa tường này sau khi gửi — không tự áp; sửa bằng tool nếu cần.";
                }
            }
        }

        /// <summary>Dòng "Vùng tường" — chưa hiểu (lý do), bị xóa, bị chép.</summary>
        private static PartnerChange RegionRow(long handle, string changeType, string reason, List<string> wallIds, string note, List<Carrier>? owners = null)
        {
            var change = new PartnerChange
            {
                BimId = "region:" + handle.ToString("X", CultureInfo.InvariantCulture),
                Kind = BimKinds.WallRegion,
                ChangeType = changeType,
                Block = owners is null ? string.Empty : string.Join(", ", owners.Select(o => o.Wall.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(4)),
                TheirHandle = handle,
                Note = note,
                Payload = new WallRegionPatch { WallIds = wallIds }.ToJson(),
            };
            if (reason.Length > 0)
            {
                change.Fields.Add(new FieldChange { Field = WallRegionChanges.Region, Label = "Chưa hiểu", Before = "hình tool vẽ", After = reason.TrimEnd('.') });
            }

            return change;
        }

        /// <summary>Nét tim tường nét rời trong không gian (block tường cũ không có vùng — bỏ). Moved = nét tim đã dời / xoay (mốc XData) hoặc là bản COPY.</summary>
        private static List<Carrier> Carriers(Transaction tr, ObjectId spaceId)
        {
            var list = new List<Carrier>();
            foreach ((ObjectId id, Wall wall) in WallEntities.InSpace(tr, spaceId))
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Curve curve))
                {
                    continue;
                }

                bool copy = IsCopy(tr, curve);
                CarrierVertexEdit? edit = copy ? null : WallEntities.VertexEdit(tr, curve); // sửa đỉnh / SCALE (W5a) — MOVE / ROTATE / MIRROR không tính
                list.Add(new Carrier(curve.Handle.Value, wall, copy || edit != null || WallEntities.CarrierMap(curve) != null, edit));
            }

            return list;
        }

        /// <summary>
        /// Bản COPY chưa đồng bộ: vân tay ghi handle khác VÀ bản gốc còn trong bản vẽ, cùng mã BIM (dán cả bản vẽ sang file mới làm đổi handle mọi thứ — không phải bản sao).
        /// </summary>
        private static bool IsCopy(Transaction tr, Curve curve)
        {
            if (!(Fingerprints.Read(tr, curve) is BimFingerprint stamped) || stamped.Handle == curve.Handle.Value
                || !curve.Database.TryGetObjectId(new Handle(stamped.Handle), out ObjectId original) || original.IsErased)
            {
                return false;
            }

            return Fingerprints.Read(tr, tr.GetObject(original, OpenMode.ForRead)) is BimFingerprint source && source.BimId == stamped.BimId;
        }

        private sealed class Carrier
        {
            public Carrier(long handle, Wall wall, bool moved, CarrierVertexEdit? edit)
            {
                Handle = handle;
                Wall = wall;
                Moved = moved;
                Edit = edit;
            }

            public long Handle { get; }

            public Wall Wall { get; }

            public bool Moved { get; }

            /// <summary>Nét tim bị sửa đỉnh / SCALE (null = không).</summary>
            public CarrierVertexEdit? Edit { get; }
        }
    }

    /// <summary>
    /// Bộ áp dòng "Vùng tường" (W4b): file đang mở → vẽ lại vùng của tầng theo tường (bỏ hình đã sửa / bản chép, vẽ lại vùng bị xóa); file đối tác → tường của bạn giữ
    /// nguyên (không có gì để áp — người dùng chốt 11/11: Áp hết gồm cả dòng này).
    /// </summary>
    internal sealed class WallRegionPartnerApplier : IPartnerApplier
    {
        public string Kind => BimKinds.WallRegion;

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (!change.InOpenFile)
            {
                return new PartnerApplyResult(); // tường của bạn vốn vẽ theo dữ liệu — giữ nguyên
            }

            if (change.TheirHandle == 0 || !db.TryGetObjectId(new Handle(change.TheirHandle), out ObjectId id))
            {
                return PartnerApplyResult.Failed("Không còn vùng / tường này trong file — quét lại.");
            }

            DBObject obj = tr.GetObject(id, OpenMode.ForRead, true);
            string? level = WallEntities.RegionTag(obj)?.Level;
            if (level is null)
            {
                try
                {
                    level = WallEntities.TryRead(tr, obj, out Wall wall) ? wall.LevelId ?? string.Empty : null;
                }
                catch (System.IO.InvalidDataException)
                {
                    level = null;
                }
            }

            if (level is null)
            {
                return PartnerApplyResult.Failed("Không đọc được tầng của vùng tường này.");
            }

            var renderer = new WallRenderer(tr, db, WallsRuntime.Settings.GetCurrent()) { OverwriteEdits = true }; // người dùng chọn Áp = bỏ hình đã sửa
            renderer.TouchLevel(obj.OwnerId, level);
            renderer.FlushRegions();
            var result = new PartnerApplyResult();
            result.Warnings.AddRange(renderer.Warnings);
            return result;
        }
    }
}
