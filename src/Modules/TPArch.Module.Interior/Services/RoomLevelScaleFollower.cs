using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Tỷ lệ một tầng vừa đổi (B6c2) → tag phòng của tầng đó vẽ lại theo cỡ chữ của tỷ lệ tầng (dữ liệu phòng giữ nguyên, không tính lại biên). Phòng có sửa của đối tác
    /// chưa quét → giữ nguyên + báo. Đăng ký ở <see cref="InteriorModule"/>; module Công trình gọi trong giao dịch đổi tỷ lệ.
    /// </summary>
    internal sealed class RoomLevelScaleFollower : ILevelScaleFollower
    {
        public int Redraw(Transaction tr, Database db, ProjectSettings settings, string levelId, ICollection<string> warnings)
        {
            var renderer = new RoomRenderer(tr, db, settings);
            int count = 0;
            int pending = 0;
            foreach (RoomItem item in RoomReader.All(tr, db))
            {
                if (item.Room.LevelId != levelId)
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                if (ToolBlocks.HasPendingEdits(tr, reference))
                {
                    pending++;
                    continue;
                }

                renderer.Update(reference, item.Room);
                count++;
            }

            if (pending > 0)
            {
                warnings.Add($"{pending} phòng có sửa của đối tác chưa quét — giữ nguyên, quét ở tab Đối tác rồi bấm ⟳.");
            }

            return count;
        }
    }
}
