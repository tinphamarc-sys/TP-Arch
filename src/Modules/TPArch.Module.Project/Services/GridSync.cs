using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Lưới trục sửa bằng lệnh AutoCAD / file đối tác (ADR-0011 I7c): sửa tên ở bóng trục (thuộc tính TRUC_D… / TRUC_N…) → đổi tên trục trong
    /// lưới CHUNG, mọi block lưới + khung nhìn vẽ lại; dời / xoay block lưới → chỗ đặt mới (như trước); lật / co giãn → chỉ giữ dời / xoay (lưới
    /// luôn thuận, tỷ lệ 1); COPY → chỗ đặt lưới mới (mã mới, theo lưới chung). Gọi từ <see cref="SymbolEditSync"/> và <see cref="GridPartnerApplier"/>.
    /// Hai bước: từng block lưới chỉ đưa về gốc + gom sửa bóng (<see cref="Sync"/>), đổi tên MỘT lần sau cùng (<see cref="Rename"/>) — để vẽ lại
    /// hàng loạt không ghi đè sửa của block chưa tới lượt.
    /// </summary>
    internal static class GridSync
    {
        /// <summary>
        /// Chữ TY_LE trên tên mặt bằng tầng vừa sửa (bấm đúp / file đối tác) → đó là tỷ lệ của TẦNG (B6c): ghi vào khung công trình để chú thích của tầng vẽ lại theo, không
        /// bị tên bản vẽ ghi đè im lặng. Trả true nếu tầng đổi tỷ lệ (người gọi vẽ lại khung nhìn). Gọi trong transaction, sau <c>SymbolObjects.ApplyPlanTitle</c>.
        /// </summary>
        public static bool AdoptPlanScale(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, PlanView view, double scaleBefore)
        {
            double was = LevelScales.Plan(project, settings, view.LevelId, scaleBefore);
            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == view.LevelId);
            if (level is null || !(view.Scale > 0) || Math.Abs(view.Scale - was) < 1e-9)
            {
                return false;
            }

            level.Scale = view.Scale;
            ProjectService.Write(tr, db, project);
            return true;
        }

        /// <summary>
        /// Gộp các chỗ đặt lưới nằm CHỒNG đúng chỗ nhau (ảnh 23/11: chọn một trục ra "Block Reference (16)"). Mỗi cụm giữ MỘT chỗ đặt (khung mặt bằng trỏ tới → bộ dim /
        /// tag / block nhóm trỏ tới → cũ nhất), trỏ khung mặt bằng / bộ dim / bộ tag / block nhóm đang dùng chỗ đặt bị bỏ sang chỗ giữ lại (bộ dim / tag thừa thì bỏ), xóa
        /// neo + trục + bóng thừa rồi vẽ lại chỗ giữ lại (dọn block trục / bóng thừa cùng mã). Cụm có chữ bóng sửa chưa quét → giữ nguyên + báo. Gọi đầu ⟳, trong
        /// transaction. Trả số chỗ đặt đã bỏ.
        /// </summary>
        public static int RemoveStacked(Transaction tr, Database db, ProjectModel project, ProjectSettings settings, ViewSet set, ViewRenderer views,
            ICollection<string> warnings)
        {
            List<(ObjectId Id, PlacedGrid Grid)> grids = GridReader.InModel(tr, db);
            if (grids.Count < 2)
            {
                return 0;
            }

            var planRefs = new HashSet<long>(set.Plans.Select(p => p.View.GridHandle));
            List<(ObjectId Id, GroupBlockData Data)> groups = GroupBlockSpaces.Definitions(tr, db);
            var otherRefs = new HashSet<long>(set.DimSets.Select(d => d.Set.GridHandle).Concat(set.TagSets.Select(t => t.Set.GridHandle))
                .Concat(groups.Select(g => g.Data.GridHandle)));
            GridRenderer? renderer = null;
            int removed = 0;
            int pending = 0;
            foreach (IGrouping<ObjectId, (ObjectId Id, PlacedGrid Grid)> space in grids.GroupBy(g => tr.GetObject(g.Id, OpenMode.ForRead).OwnerId))
            {
                List<(ObjectId Id, PlacedGrid Grid)> list = space.ToList();
                foreach (List<int> cluster in GridStacking.Clusters(list.Select(g => g.Grid).ToList()))
                {
                    if (cluster.Any(i => ViewUpdater.HasPendingText(tr, (BlockReference)tr.GetObject(list[i].Id, OpenMode.ForRead))
                        || GridAxisEditSync.HasPendingAxisText(tr, db, (BlockReference)tr.GetObject(list[i].Id, OpenMode.ForRead))))
                    {
                        pending++;
                        continue;
                    }

                    List<long> handles = cluster.Select(i => list[i].Id.Handle.Value).ToList();
                    int keepAt = GridStacking.Keeper(handles, planRefs, otherRefs);
                    long keep = handles[keepAt];
                    renderer ??= new GridRenderer(tr, db, settings);
                    var keeper = (BlockReference)tr.GetObject(list[cluster[keepAt]].Id, OpenMode.ForWrite, false, true);
                    HashSet<long> held = renderer.HeldHandles(keeper);
                    for (int k = 0; k < cluster.Count; k++)
                    {
                        if (k == keepAt)
                        {
                            continue;
                        }

                        long dup = handles[k];
                        Repoint(tr, db, set, groups, views, dup, keep);
                        renderer.EraseStacked((BlockReference)tr.GetObject(list[cluster[k]].Id, OpenMode.ForWrite, false, true), held);
                        removed++;
                    }

                    renderer.Update(keeper, list[cluster[keepAt]].Grid.Follow(project.Grid)); // dọn block trục / bóng thừa cùng mã (bản COPY neo); lưới riêng giữ lưới của nó
                }
            }

            if (removed > 0)
            {
                warnings.Add($"Đã gộp {removed} lưới trục nằm chồng đúng chỗ lưới khác (giữ lưới khung mặt bằng đang dùng).");
            }

            if (pending > 0)
            {
                warnings.Add($"{pending} chỗ lưới trục chồng nhau có tên trục sửa chưa quét — chưa gộp; tab Đối tác › Quét file đang mở rồi áp, sau đó ⟳.");
            }

            return removed;
        }

        /// <summary>
        /// Neo lưới được thay bằng neo khác (MIRROR bỏ gốc, cắt rồi dán): khung mặt bằng / bộ dim / bộ tag / block nhóm đang trỏ neo cũ (<c>From</c>) → trỏ neo mới. 0 = neo cũ còn nguyên.
        /// </summary>
        public static void Relink(Transaction tr, Database db, ViewRenderer views, IEnumerable<(long From, long To)> moves)
        {
            List<(long From, long To)> list = moves.Where(m => m.From != 0 && m.From != m.To).ToList();
            if (list.Count == 0)
            {
                return;
            }

            ViewSet set = ViewReader.All(tr, db);
            List<(ObjectId Id, GroupBlockData Data)> groups = GroupBlockSpaces.Definitions(tr, db);
            foreach ((long from, long to) in list)
            {
                Repoint(tr, db, set, groups, views, from, to);
            }
        }

        /// <summary>Khung mặt bằng / bộ dim / bộ tag / block nhóm đang trỏ chỗ đặt <paramref name="from"/> → trỏ <paramref name="to"/> (bộ dim / tag trùng loại thì bỏ).</summary>
        private static void Repoint(Transaction tr, Database db, ViewSet set, List<(ObjectId Id, GroupBlockData Data)> groups, ViewRenderer views, long from, long to)
        {
            foreach ((ObjectId id, PlanView view) in set.Plans.Where(p => p.View.GridHandle == from))
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (EnvelopeStore.Read(tr, reference) is DataEnvelope envelope && ViewStorage.IsPlanView(envelope))
                {
                    PlanView raw = ViewStorage.PlanViews.Unwrap(envelope);
                    raw.GridHandle = to;
                    EnvelopeStore.Write(tr, reference, ViewStorage.PlanViews.Wrap(raw));
                }

                view.GridHandle = to;
            }

            RepointSets(tr, set.DimSets, views, from, to, dims: true);
            RepointSets(tr, set.TagSets, views, from, to, dims: false);

            foreach ((ObjectId id, GroupBlockData data) in groups.Where(g => g.Data.GridHandle == from))
            {
                data.GridHandle = to;
                GroupBlockSpaces.Write(tr, id, data);
            }
        }

        private static void RepointSets(Transaction tr, List<(ObjectId Id, AnnotationSet Set)> sets, ViewRenderer views, long from, long to, bool dims)
        {
            bool keeperHasOne = sets.Any(s => s.Set.GridHandle == to);
            foreach ((ObjectId id, AnnotationSet annotation) in sets.Where(s => s.Set.GridHandle == from).ToList())
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (keeperHasOne)
                {
                    views.DropAnnotation(reference, annotation, dims); // lưới giữ lại đã có bộ cùng loại → bộ thứ hai sẽ vẽ chồng
                    sets.RemoveAll(s => s.Id == id);
                    continue;
                }

                annotation.GridHandle = to;
                EnvelopeStore.Write(tr, reference, (dims ? AnnotationStorage.DimSets : AnnotationStorage.TagSets).Wrap(annotation));
                keeperHasOne = true;
            }
        }

        /// <summary>
        /// Lưới của mỗi mặt bằng tầng mang tỷ lệ của tầng (B6c — bóng trục, dim / tag bám lưới vẽ theo đó): lệch → vẽ lại lưới đó. Lưới có chữ bóng sửa chưa quét / bản
        /// COPY → giữ + báo. Trả số lưới đã vẽ lại. Gọi trong transaction, TRƯỚC khi vẽ lại khung nhìn / bộ chú thích.
        /// </summary>
        public static int FollowLevelScales(Transaction tr, Database db, ProjectModel project, ViewSet set, ProjectSettings settings, ICollection<string> warnings)
        {
            GridRenderer? renderer = null;
            int count = 0;
            var done = new HashSet<long>();
            foreach ((ObjectId _, PlanView view) in set.Plans)
            {
                if (view.GridHandle == 0 || !done.Add(view.GridHandle) || !db.TryGetObjectId(new Handle(view.GridHandle), out ObjectId gridId) || gridId.IsErased
                    || !(tr.GetObject(gridId, OpenMode.ForRead) is BlockReference reference) || !(GridReader.TryRead(tr, reference) is PlacedGrid placed))
                {
                    continue;
                }

                double want = LevelScales.PlanGrid(project, view.LevelId, view.Scale);
                if (Math.Abs(placed.Scale - want) < 1e-9)
                {
                    continue;
                }

                if (ViewUpdater.HasPendingText(tr, reference) || GridAxisEditSync.HasPendingAxisText(tr, db, reference)
                    || ToolBlocks.IsCopy(tr, db, reference, o => GridReader.TryRead(tr, o) != null))
                {
                    warnings.Add("Lưới trục của một mặt bằng có tên trục sửa chưa quét — chưa đổi theo tỷ lệ tầng; tab Đối tác › Quét file đang mở rồi áp.");
                    continue;
                }

                placed.Scale = want;
                renderer ??= new GridRenderer(tr, db, settings);
                renderer.Update(tr.ForWriting(reference), placed);
                count++;
            }

            foreach (string error in renderer?.Warnings.Distinct() ?? Enumerable.Empty<string>())
            {
                warnings.Add(error);
            }

            return count;
        }

        /// <summary>
        /// Vẽ lại mọi block lưới ĐỒNG BỘ theo lưới chung (giữ gốc + góc riêng của từng block) + nhớ lưới dùng lần cuối. Lưới Riêng (V4-1) không đụng. Block có chữ bóng sửa
        /// chưa quét (file đối tác) hoặc bản COPY chưa đồng bộ → giữ nguyên + báo (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static void UpdateBlocks(Transaction tr, Database db, GridRenderer renderer, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem shared,
            ICollection<string> warnings)
        {
            int kept = 0;
            foreach ((ObjectId id, PlacedGrid placed) in blocks)
            {
                if (placed.Own)
                {
                    continue; // lưới riêng: sửa lưới chung không đổi nó (V4-1)
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (ViewUpdater.HasPendingText(tr, reference) || GridAxisEditSync.HasPendingAxisText(tr, db, reference)
                    || ToolBlocks.IsCopy(tr, db, reference, o => GridReader.TryRead(tr, o) != null))
                {
                    kept++;
                    continue;
                }

                renderer.Update(reference, placed.With(shared));
            }

            EnvelopeStore.WriteNamed(tr, db, GridStorage.LastGridKey, PlacedGridStorage.Serializer.Wrap(new PlacedGrid(shared.Clone(), 0, 0, 0)));
            foreach (string error in renderer.Warnings.Distinct())
            {
                warnings.Add(error); // lỗi dựng lưới (G1b: GridLayout)
            }

            if (kept > 0)
            {
                warnings.Add($"{kept} lưới trục có tên trục sửa chưa quét / bản COPY chưa đồng bộ — giữ nguyên; tab Đối tác › Quét file đang mở rồi áp.");
            }
        }

        /// <summary>
        /// Đổi tên trục theo các bóng đã sửa (gom từ mọi block lưới): lưới chung (khung công trình đã lưu) → mọi block lưới → khung nhìn. Lỗi →
        /// không đổi gì, trả kết quả để báo. Bản nháp tab: người gọi áp <see cref="GridSyncResult.Renamed"/> SAU khi giao dịch xong
        /// (<see cref="GridRenames"/>). Gọi trong transaction.
        /// </summary>
        public static GridSyncResult Rename(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, IReadOnlyList<FieldChange> edits,
            ICollection<string> warnings)
        {
            GridSystem shared = project.Grid.Clone();
            GridSyncResult result = GridObjects.ApplyBubbleNames(shared, edits);
            if (!result.Ok || !result.Changed)
            {
                return result;
            }

            project.Grid = shared.Clone();

            // Chỉ thay lưới trong khung ĐÃ LƯU (không kéo theo tầng đang vẽ / khung tạm); bản vẽ chưa lưu khung → lưới dùng lần cuối (UpdateBlocks).
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ProjectStorage.Key);
            if (ProjectStorage.IsProject(envelope))
            {
                ProjectModel stored = ProjectStorage.Serializer.Unwrap(envelope!);
                stored.Grid = shared.Clone();
                ProjectService.Write(tr, db, stored);
            }

            UpdateBlocks(tr, db, new GridRenderer(tr, db, settings), GridReader.InModel(tr, db), shared, warnings);
            ViewUpdater.UpdateAll(tr, db, project, settings, warnings); // tên trục trên khung mặt bằng / mặt cắt / trích đoạn
            return result;
        }

        /// <summary>
        /// Bước 1 cho một block lưới sửa trong phiên: đưa về gốc toạ độ + vân tay mới (chữ bóng về theo dữ liệu), sửa bóng gom vào
        /// <paramref name="pending"/> để đổi tên một lần sau cùng.
        /// </summary>
        public static void Sync(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, BlockReference reference, BimFingerprint stored,
            List<FieldChange> edits, List<string> messages, List<FieldChange> pending)
        {
            var renderer = new GridRenderer(tr, db, settings);
            if (stored.Handle != reference.Handle.Value && ToolBlocks.IsCopy(tr, db, reference, o => GridReader.TryRead(tr, o) != null))
            {
                if (GridReader.TryRead(tr, reference) is PlacedGrid copy)
                {
                    renderer.Update(reference, copy.Follow(project.Grid)); // mã mới, block riêng; Đồng bộ → tên + nhịp theo lưới chung, Riêng → giữ lưới của bản gốc
                    messages.Add(copy.Own ? "bản COPY lưới trục thành lưới riêng mới" : "bản COPY lưới trục thành chỗ đặt lưới mới (dùng chung tên + nhịp với lưới chung)");
                    if (edits.Count > 0)
                    {
                        messages.Add("bỏ qua sửa tên trục trên bản COPY — sửa ở lưới gốc");
                    }
                }

                return;
            }

            BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
            PlacedGrid? grid = GridReader.TryRead(tr, reference);
            if (Tilted(stored, actual) && GridStorage.IsGrid(EnvelopeStore.Read(tr, reference)))
            {
                grid = PlacedGridStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!).Transform(BimPose.Map(stored, actual));
                messages.Add("lưới trục không lật / co giãn được — chỉ giữ dời / xoay");
            }

            if (grid != null && grid.Own && edits.Count > 0)
            {
                // Lưới riêng (V4-1): sửa tên ở bóng đổi lưới của RIÊNG nó, không qua lưới chung.
                GridSystem own = grid.System.Clone();
                GridSyncResult renamed = GridObjects.ApplyBubbleNames(own, edits);
                if (!renamed.Ok)
                {
                    messages.AddRange(renamed.Errors.Select(e => $"lưới trục: {e} — trả về như cũ"));
                }
                else if (renamed.Changed)
                {
                    grid = grid.With(own);
                    messages.Add("đổi tên trục " + string.Join(", ", renamed.Renamed.Select(r => $"{r.Old} → {r.New}")));
                }

                renderer.Update(reference, grid);
                return;
            }

            if (grid != null)
            {
                renderer.Update(reference, grid);
            }

            pending.AddRange(edits);
        }

        /// <summary>Bước 2: đổi tên theo mọi sửa bóng đã gom. Trả về kết quả (Renamed để áp vào bản nháp tab sau giao dịch).</summary>
        public static GridSyncResult Finish(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, List<FieldChange> pending,
            List<string> messages)
        {
            if (pending.Count == 0)
            {
                return new GridSyncResult();
            }

            GridSyncResult result = Rename(tr, db, settings, project, pending, messages);
            if (!result.Ok)
            {
                messages.AddRange(result.Errors.Select(e => $"lưới trục: {e} — trả về như cũ"));
                return result;
            }

            if (result.Changed)
            {
                messages.Add("đổi tên trục " + string.Join(", ", result.Renamed.Select(r => $"{r.Old} → {r.New}")));
            }

            messages.AddRange(result.Notes);
            return result;
        }

        /// <summary>Áp danh sách đổi tên vào bản nháp tab (gọi SAU khi giao dịch xong — giao dịch hoàn tác thì bản nháp không đổi).</summary>
        public static void RenamePending(IEnumerable<(string Old, string New)> renames)
        {
            if (ProjectRuntime.Service?.Pending is ProjectModel draft)
            {
                GridRenames.Apply(draft.Grid, renames);
            }
        }

        /// <summary>Lật / co giãn khác lúc tool ghi.</summary>
        public static bool Tilted(BimFingerprint before, BimFingerprint after) =>
            ChangeScanner.Diff(before, after).Any(f => f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale);
    }
}
