using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Tỷ lệ một tầng vừa đổi (B6c2) → dựng lại vùng gộp tường của tầng đó (hatch vật liệu theo tỷ lệ tầng). Nét tường / cửa không theo tỷ lệ nên không vẽ lại.
    /// Đăng ký ở <see cref="WallsModule"/>; module Công trình gọi trong giao dịch đổi tỷ lệ.
    /// </summary>
    internal sealed class WallLevelScaleFollower : ILevelScaleFollower
    {
        public int Redraw(Transaction tr, Database db, ProjectSettings settings, string levelId, ICollection<string> warnings)
        {
            var spaces = new HashSet<ObjectId>();
            int count = 0;
            foreach (WallItem item in WallSelection.All(tr, db, new List<string>()))
            {
                if ((item.Wall.LevelId ?? string.Empty) == levelId)
                {
                    spaces.Add(tr.GetObject(item.Id, OpenMode.ForRead).OwnerId);
                    count++;
                }
            }

            if (count == 0)
            {
                return 0;
            }

            // Vùng gộp người dùng / đối tác đã sửa chưa đồng bộ → giữ hình (ADR-0011 nguyên tắc 4); đồng bộ / ⟳ sau vẽ lại theo tỷ lệ mới.
            int kept = 0;
            foreach (RegionState region in WallRegionScanner.Find(tr, db, null))
            {
                if (region.Level == levelId && region.Changed && spaces.Remove(region.Space))
                {
                    kept++;
                }
            }

            if (kept > 0)
            {
                warnings.Add("Vùng tường có sửa chưa đồng bộ — giữ hatch cũ, đồng bộ rồi bấm ⟳.");
            }

            var renderer = new WallRenderer(tr, db, settings);
            foreach (ObjectId space in spaces)
            {
                renderer.TouchLevel(space, levelId);
            }

            renderer.FlushRegions();
            foreach (string warning in renderer.Warnings)
            {
                warnings.Add(warning);
            }

            return count;
        }
    }
}
