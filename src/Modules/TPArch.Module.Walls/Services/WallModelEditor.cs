using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Đăng ký với <c>WallModelEditors</c>: sửa dữ liệu tường / cửa của một bản vẽ, chỉ vẽ lại tường đổi (ghi sửa cửa từ file tổng vào file xref, 02/12) — kể cả cửa tự do
    /// (10/12: sửa qua tường mang ảo, cùng mã cửa như file tổng đọc).
    /// </summary>
    internal static class WallModelEditor
    {
        public static int Apply(Database db, Func<Wall, bool> change, ICollection<string> warnings)
        {
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            int count = 0;
            var notes = new List<string>();

            // Block cửa tự vẽ của mẫu thư viện phải có trong bản vẽ trước khi vẽ lại (ngoài giao dịch) — như lệnh kiểu cửa.
            var styles = new List<OpeningStyle>();
            var freeChanges = new List<(ObjectId Id, WallOpening Opening)>();
            db.Run(tr =>
            {
                foreach (WallItem item in WallSelection.All(tr, db, new List<string>()).Concat(NestedDoors.BlockWalls(tr, db, new List<string>()))) // + block thường (14/12)
                {
                    if (change(item.Wall))
                    {
                        styles.AddRange(item.Wall.Openings.Select(o => o.Style).Where(s => s != null && s.HasBlock));
                    }
                }

                foreach ((ObjectId id, FreeDoor door) in FreeDoorEntities.All(tr, db).Concat(NestedDoors.BlockFreeDoors(tr, db)))
                {
                    if (Changed(tr, id, door) is WallOpening opening)
                    {
                        freeChanges.Add((id, opening)); // một lượt dựng tường mang ảo; lượt vẽ dùng lại (change phải thuần)
                        if (opening.Style != null && opening.Style.HasBlock)
                        {
                            styles.Add(opening.Style);
                        }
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
                foreach (WallItem item in WallSelection.All(tr, db, notes).Concat(NestedDoors.BlockWalls(tr, db, notes)))
                {
                    if (!change(item.Wall))
                    {
                        continue;
                    }

                    renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                    count++;
                }

                foreach ((ObjectId id, WallOpening opening) in freeChanges)
                {
                    // Cửa tự do (10/12): sửa theo tường mang ảo (cùng mã như file tổng đọc), ghi lại dữ liệu cửa, giữ chỗ / lật của bản chèn.
                    if (id.IsErased || !(FreeDoorEntities.Read(tr, id) is FreeDoor door))
                    {
                        continue;
                    }

                    door.Opening = opening;
                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    renderer.RenderFreeDoor(reference.OwnerId, door, reference, TPArch.Core.Geometry.Vector2.Zero, 0);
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

            // Thông số cửa tự do sau khi sửa qua tường mang ảo (mã, chỗ, bản lề, phía mở giữ như dữ liệu cửa); không đổi → null.
            WallOpening? Changed(Transaction tr, ObjectId id, FreeDoor door)
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                Wall carrier = FreeDoorEntities.PlacedWall(reference, door);
                if (carrier.Openings.Count != 1 || !change(carrier))
                {
                    return null;
                }

                WallOpening opening = carrier.Openings[0];
                opening.Id = door.Opening.Id;
                opening.Station = door.Opening.Station;
                opening.Hinge = door.Opening.Hinge;
                opening.Swing = door.Opening.Swing;
                return opening;
            }
        }
    }
}
