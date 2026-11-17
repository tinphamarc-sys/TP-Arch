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
                reference.UpgradeOpen();
                renderer ??= new GridRenderer(tr, db, settings);
                renderer.Update(reference, placed);
                count++;
            }

            foreach (string error in renderer?.Warnings.Distinct() ?? Enumerable.Empty<string>())
            {
                warnings.Add(error);
            }

            return count;
        }

        /// <summary>
        /// Vẽ lại mọi block lưới theo lưới chung (giữ gốc + góc riêng của từng block) + nhớ lưới dùng lần cuối. Block có chữ bóng sửa chưa quét
        /// (file đối tác) hoặc bản COPY chưa đồng bộ → giữ nguyên + báo (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static void UpdateBlocks(Transaction tr, Database db, GridRenderer renderer, List<(ObjectId Id, PlacedGrid Grid)> blocks, GridSystem shared,
            ICollection<string> warnings)
        {
            int kept = 0;
            foreach ((ObjectId id, PlacedGrid placed) in blocks)
            {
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
                    renderer.Update(reference, copy.With(project.Grid)); // mã mới, block riêng, tên + nhịp theo lưới chung
                    messages.Add("bản COPY lưới trục thành chỗ đặt lưới mới (dùng chung tên + nhịp với lưới chung)");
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
