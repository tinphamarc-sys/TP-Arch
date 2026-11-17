using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Settings;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Tỷ lệ một tầng vừa đổi (B6c2) → vẽ lại cột (hatch), dầm (nét đứt), sàn (chữ) của tầng đó theo dữ liệu đang có (không áp lại kiểu / cao độ). Cấu kiện có sửa
    /// của đối tác chưa quét → giữ nguyên + báo. Đăng ký ở <see cref="ComponentsModule"/>; module Công trình gọi trong giao dịch đổi tỷ lệ.
    /// </summary>
    internal sealed class ComponentLevelScaleFollower : ILevelScaleFollower
    {
        public int Redraw(Transaction tr, Database db, ProjectSettings settings, string levelId, ICollection<string> warnings)
        {
            int count = 0;
            int pending = 0;

            var columns = new ColumnRenderer(tr, db, settings);
            foreach (ColumnItem item in ColumnReader.All(tr, db))
            {
                if (item.Column.LevelId != levelId)
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                if (ComponentBlocks.HasPendingEdits(tr, reference) || columns.HasUnsyncedMove(reference, item.Column))
                {
                    pending++; // sửa chưa quét / dời chưa đồng bộ: vẽ lại sẽ kéo theo tường — để lần đồng bộ / ⟳ sau
                    continue;
                }

                columns.Update(reference, item.Column);
                count++;
            }

            foreach (string warning in columns.Warnings)
            {
                warnings.Add(warning);
            }

            count += new BeamRenderer(tr, db, settings).RetrimAll(null, levelId, () => pending++);

            List<SlabType> types = SlabTypeStore.Read(tr, db, out _);
            var slabs = new SlabRenderer(tr, db, settings, types);
            foreach (SlabItem item in SlabReader.All(tr, db))
            {
                if (item.Slab.LevelId != levelId)
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                if (ComponentBlocks.HasPendingEdits(tr, reference))
                {
                    pending++;
                    continue;
                }

                slabs.Update(reference, item.Slab);
                count++;
            }

            if (pending > 0)
            {
                warnings.Add($"{pending} cấu kiện có sửa chưa đồng bộ — giữ nguyên, đồng bộ rồi bấm ⟳.");
            }

            return count;
        }
    }
}
