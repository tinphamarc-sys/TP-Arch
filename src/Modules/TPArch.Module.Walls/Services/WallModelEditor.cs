using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Đăng ký với <c>WallModelEditors</c>: sửa dữ liệu tường / cửa của một bản vẽ, chỉ vẽ lại tường đổi (ghi sửa cửa từ file tổng vào file xref, 02/12).</summary>
    internal static class WallModelEditor
    {
        public static int Apply(Database db, Func<Wall, bool> change, ICollection<string> warnings)
        {
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            int count = 0;
            var notes = new List<string>();

            // Block cửa tự vẽ của mẫu thư viện phải có trong bản vẽ trước khi vẽ lại (ngoài giao dịch) — như lệnh kiểu cửa.
            var styles = new List<OpeningStyle>();
            db.Run(tr =>
            {
                foreach (WallItem item in WallSelection.All(tr, db, new List<string>()))
                {
                    if (change(item.Wall))
                    {
                        styles.AddRange(item.Wall.Openings.Select(o => o.Style).Where(s => s != null && s.HasBlock));
                    }
                }
            });
            foreach (OpeningStyle style in styles.GroupBy(s => s.BlockName, StringComparer.OrdinalIgnoreCase).Select(g => g.First()))
            {
                DoorBlocks.EnsureFor(db, WallsRuntime.Library, style, notes);
            }

            db.Run(tr =>
            {
                var renderer = new WallRenderer(tr, db, settings);
                foreach (WallItem item in WallSelection.All(tr, db, notes))
                {
                    if (!change(item.Wall))
                    {
                        continue;
                    }

                    renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                    count++;
                }

                renderer.FlushRegions();
                foreach (KeyValuePair<long, long> moved in renderer.Replaced)
                {
                    WallsRuntime.Session.ReplaceHandle(moved.Key, moved.Value);
                }

                notes.AddRange(renderer.Warnings);
            });
            WallsRuntime.DoorTypes?.Refresh();
            foreach (string note in notes.Distinct())
            {
                warnings.Add(note);
            }

            return count;
        }
    }
}
