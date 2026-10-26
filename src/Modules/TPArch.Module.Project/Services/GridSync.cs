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
    /// lưới CHUNG, mọi block lưới + khung nhìn vẽ lại; dời / xoay block lưới → chỗ đặt mới (như trước); lật / co giãn → trả về (lưới luôn thuận,
    /// tỷ lệ 1 — chỉ giữ dời / xoay); COPY → chỗ đặt lưới mới (mã mới). Gọi từ <see cref="SymbolEditSync"/> và <see cref="GridPartnerApplier"/>.
    /// </summary>
    internal static class GridSync
    {
        /// <summary>Vẽ lại mọi block lưới theo lưới chung (giữ gốc + góc riêng của từng block) + nhớ lưới dùng lần cuối.</summary>
        public static void UpdateBlocks(Transaction tr, Database db, GridRenderer renderer, List<(ObjectId Id, AxisGrid Grid)> blocks, AxisGrid shared)
        {
            foreach ((ObjectId id, AxisGrid placed) in blocks)
            {
                AxisGrid grid = shared.Clone();
                grid.OriginX = placed.OriginX;
                grid.OriginY = placed.OriginY;
                grid.Angle = placed.Angle;
                renderer.Update((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), grid);
            }

            EnvelopeStore.WriteNamed(tr, db, GridStorage.LastGridKey, GridStorage.Serializer.Wrap(shared));
        }

        /// <summary>
        /// Đổi tên trục theo bóng đã sửa: lưới chung (khung công trình + bản nháp tab) → mọi block lưới → khung nhìn. Lỗi → không đổi gì, trả kết
        /// quả để báo. Gọi trong transaction.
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
            ProjectService.Write(tr, db, project);
            if (ProjectRuntime.Service?.Pending is ProjectModel pending)
            {
                GridObjects.ApplyBubbleNames(pending.Grid, edits); // phần đang gõ trên tab không mất, tên trục mới
            }

            UpdateBlocks(tr, db, new GridRenderer(tr, db, settings), GridReader.All(tr, db), shared);
            ViewUpdater.UpdateAll(tr, db, project, settings, warnings); // tên trục trên khung mặt bằng / mặt cắt / trích đoạn
            return result;
        }

        /// <summary>Đồng bộ một block lưới sửa trong phiên. Trả về true nếu khung công trình đổi (tab cần nạp lại).</summary>
        public static bool Sync(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, BlockReference reference, BimFingerprint stored,
            List<FieldChange> edits, List<string> messages)
        {
            var renderer = new GridRenderer(tr, db, settings);
            if (stored.Handle != reference.Handle.Value && ToolBlocks.IsCopy(tr, db, reference, o => GridReader.TryRead(tr, o) != null))
            {
                if (GridReader.TryRead(tr, reference) is AxisGrid copy)
                {
                    renderer.Update(reference, copy); // mã mới, block riêng
                    messages.Add("bản COPY lưới trục thành chỗ đặt lưới mới (dùng chung tên + nhịp với lưới chung)");
                }

                return false;
            }

            // Đưa về gốc toạ độ + vân tay mới trước (chữ bóng về theo dữ liệu); lật / co giãn → chỉ lấy dời / xoay.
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

            if (edits.Count == 0)
            {
                return false;
            }

            GridSyncResult result = Rename(tr, db, settings, project, edits, messages);
            if (!result.Ok)
            {
                messages.AddRange(result.Errors.Select(e => $"lưới trục: {e} — trả về như cũ"));
                return false;
            }

            if (!result.Changed)
            {
                return false;
            }

            messages.Add("đổi tên trục " + string.Join(", ", result.Renamed.Select(r => $"{r.Old} → {r.New}")));
            messages.AddRange(result.Notes);
            return true;
        }

        /// <summary>Lật / co giãn khác lúc tool ghi.</summary>
        public static bool Tilted(BimFingerprint before, BimFingerprint after) =>
            ChangeScanner.Diff(before, after).Any(f => f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale);
    }
}
