using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    public sealed partial class WallCommands
    {
        /// <summary>Cửa đứng riêng nằm trên tường mà không đủ chỗ đã báo rồi (handle) — không nhắc lại mỗi lần sửa tường.</summary>
        private static readonly HashSet<string> NoRoomReported = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Tường TP-Arch đi qua cửa đặt bằng Đặt cửa (đứng riêng / trên nét CAD) → cửa thành ô cửa của tường đó (spec door-free-place phần 3, Core <see cref="StandingDoors"/>): giữ mã ô
        /// cửa, kiểu / Riêng, bản lề, phía mở; block cửa tự do bỏ, nét CAD đã cắt trả lại. Không đủ chỗ → giữ đứng riêng, báo một lần. Cửa kéo từ ô mẫu / chuẩn hóa từ đối tác không có
        /// dấu → không đụng. Trả số cửa đã gắn. Bản vẽ chưa từng có cửa loại này → không đọc gì (chỉ tra tên ứng dụng XData).
        /// </summary>
        private static int AttachStandingDoors(Editor ed, Database db, ProjectSettings settings)
        {
            var messages = new List<string>();
            var hosts = new Dictionary<ObjectId, Wall>();
            var attached = new List<ObjectId>();
            db.Run(tr =>
            {
                if (!((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(RawDoorCutter.App))
                {
                    return;
                }

                var doors = FreeDoorEntities.All(tr, db)
                    .Where(d => FreeDoors.IsPlan(d.Door))
                    .Select(d => (d.Id, d.Door, Reference: (BlockReference)tr.GetObject(d.Id, OpenMode.ForRead)))
                    .Where(d => RawDoorCutter.Read(d.Reference) != null)
                    .ToList();
                if (doors.Count == 0)
                {
                    return;
                }

                List<(WallItem Item, ObjectId Owner)> walls = WallSelection.All(tr, db, new List<string>())
                    .Select(w => (w, tr.GetObject(w.Id, OpenMode.ForRead).OwnerId)).ToList();
                foreach ((ObjectId id, FreeDoor door, BlockReference reference) in doors)
                {
                    List<WallItem> near = walls.Where(w => w.Owner == reference.OwnerId).Select(w => w.Item).ToList();
                    string name = door.Opening.Name.Length > 0 ? door.Opening.Name : "cửa";
                    string key = db.FingerprintGuid + ":" + id.Handle.Value.ToString("X", System.Globalization.CultureInfo.InvariantCulture);
                    switch (StandingDoors.Attach(near.Select(w => w.Wall).ToList(), door, FreeDoorEntities.PlacedWall(reference, door), out int host))
                    {
                        case StandingAttach.Attached:
                            hosts[near[host].Id] = near[host].Wall;
                            attached.Add(id);
                            NoRoomReported.Remove(key);
                            messages.Add($"đã gắn {name} vào tường {near[host].Wall.Name}".TrimEnd());
                            break;
                        case StandingAttach.NoRoom when NoRoomReported.Add(key):
                            messages.Add($"{name} nằm trên tường nhưng không đủ chỗ — vẫn đứng riêng");
                            break;
                    }
                }
            });

            if (attached.Count > 0)
            {
                int kept = 0;
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    foreach (ObjectId id in attached)
                    {
                        kept += RawDoorCutter.BeforeErase(tr, db, id); // cửa đang trên nét CAD → nét liền lại
                        tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                    }

                    foreach (KeyValuePair<ObjectId, Wall> host in hosts)
                    {
                        r.Update((Entity)tr.GetObject(host.Key, OpenMode.ForWrite, false, true), host.Value);
                    }
                });
                PrintWarnings(ed, renderer.Warnings);
                if (kept > 0)
                {
                    messages.Add($"giữ {kept} nét tường bạn đã sửa (không nối lại)");
                }
            }

            foreach (string message in messages.Distinct())
            {
                ed.WriteMessage("\nTP-Arch: " + message + ".");
            }

            return attached.Count;
        }
    }
}
