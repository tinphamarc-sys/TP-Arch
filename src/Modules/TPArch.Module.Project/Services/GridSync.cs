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
        /// Vẽ lại mọi block lưới theo lưới chung (giữ gốc + góc riêng của từng block) + nhớ lưới dùng lần cuối. Block có chữ bóng sửa chưa quét
        /// (file đối tác) hoặc bản COPY chưa đồng bộ → giữ nguyên + báo (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static void UpdateBlocks(Transaction tr, Database db, GridRenderer renderer, List<(ObjectId Id, AxisGrid Grid)> blocks, AxisGrid shared,
            ICollection<string> warnings)
        {
            int kept = 0;
            foreach ((ObjectId id, AxisGrid placed) in blocks)
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (ViewUpdater.HasPendingText(tr, reference) || ToolBlocks.IsCopy(tr, db, reference, o => GridReader.TryRead(tr, o) != null))
                {
                    kept++;
                    continue;
                }

                renderer.Update(reference, Placed(shared, placed));
            }

            EnvelopeStore.WriteNamed(tr, db, GridStorage.LastGridKey, GridStorage.Serializer.Wrap(shared));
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
            AxisGrid shared = project.Grid.Clone();
            GridSyncResult result = GridObjects.ApplyBubbleNames(shared, edits);
            if (!result.Ok || !result.Changed)
            {
                return result;
            }

            shared.OriginX = 0;
            shared.OriginY = 0;
            shared.Angle = 0;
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
                if (GridReader.TryRead(tr, reference) is AxisGrid copy)
                {
                    renderer.Update(reference, Placed(project.Grid, copy)); // mã mới, block riêng, tên + nhịp theo lưới chung
                    messages.Add("bản COPY lưới trục thành chỗ đặt lưới mới (dùng chung tên + nhịp với lưới chung)");
                    if (edits.Count > 0)
                    {
                        messages.Add("bỏ qua sửa tên trục trên bản COPY — sửa ở lưới gốc");
                    }
                }

                return;
            }

            BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
            AxisGrid? grid = GridReader.TryRead(tr, reference);
            if (Tilted(stored, actual) && GridStorage.IsGrid(EnvelopeStore.Read(tr, reference)))
            {
                grid = GridObjects.Transform(GridStorage.Serializer.Unwrap(EnvelopeStore.Read(tr, reference)!), BimPose.Map(stored, actual));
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

        /// <summary>Lưới chung đặt theo gốc + góc của một chỗ đặt.</summary>
        public static AxisGrid Placed(AxisGrid shared, AxisGrid placement)
        {
            AxisGrid grid = shared.Clone();
            grid.OriginX = placement.OriginX;
            grid.OriginY = placement.OriginY;
            grid.Angle = placement.Angle;
            return grid;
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
