using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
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
        /// cửa, kiểu / Riêng, bản lề, phía mở, chính block đó; nét CAD đã cắt trả lại. Không đủ chỗ → giữ đứng riêng, báo một lần. Cửa kéo từ ô mẫu / chuẩn hóa từ đối tác không có
        /// dấu → không đụng. Trả số cửa đã gắn. Bản vẽ chưa từng có cửa loại này → không đọc gì (chỉ tra tên ứng dụng XData).
        /// <paramref name="moved"/> = cửa người dùng vừa dời / chép: đặt lên tường vuông góc thì quay theo tường; tường vẽ ngang qua cửa đứng yên thì không.
        /// </summary>
        private static int AttachStandingDoors(Editor ed, Database db, ProjectSettings settings, ICollection<ObjectId>? moved = null)
        {
            var messages = new List<string>();
            var hosts = new Dictionary<ObjectId, Wall>();
            var attached = new List<(ObjectId Id, string OpeningId)>();
            db.Run(tr =>
            {
                if (!((RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead)).Has(RawDoorCutter.App))
                {
                    return;
                }

                var doors = FreeDoorEntities.All(tr, db)
                    .Where(d => FreeDoors.IsPlan(d.Door))
                    .Select(d => (d.Id, d.Door, Reference: (BlockReference)tr.GetObject(d.Id, OpenMode.ForRead)))
                    .Select(d => (d.Id, d.Door, d.Reference, Mark: RawDoorCutter.Read(d.Reference)))
                    .Where(d => d.Mark != null)
                    .ToList();
                if (doors.Count == 0)
                {
                    return;
                }

                List<(WallItem Item, ObjectId Owner)> walls = WallSelection.All(tr, db, new List<string>())
                    .Select(w => (w, tr.GetObject(w.Id, OpenMode.ForRead).OwnerId)).ToList();
                foreach ((ObjectId id, FreeDoor door, BlockReference reference, RawDoorMark? mark) in doors)
                {
                    List<WallItem> near = walls.Where(w => w.Owner == reference.OwnerId).Select(w => w.Item).ToList();
                    string name = door.Opening.Name.Length > 0 ? door.Opening.Name : "cửa";
                    string key = NoRoomKey(db, id);
                    switch (StandingDoors.Attach(near.Select(w => w.Wall).ToList(), door, FreeDoorEntities.PlacedWall(reference, door), out int host,
                        turn: moved?.Contains(id) == true, inside: mark!.Pulled))
                    {
                        case StandingAttach.Attached:
                            hosts[near[host].Id] = near[host].Wall;
                            attached.Add((id, door.Opening.Id));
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
                    foreach ((ObjectId id, string openingId) in attached)
                    {
                        kept += RawDoorCutter.BeforeErase(tr, db, id); // cửa đang trên nét CAD → nét liền lại
                        r.Spare((BlockReference)tr.GetObject(id, OpenMode.ForRead), openingId);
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

        private static string NoRoomKey(Database db, ObjectId id) => db.FingerprintGuid + ":" + id.Handle.Value.ToString("X", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Block cửa của tường, người dùng đặt ở chỗ tường không chứa được → CỬA TỰ DO đúng chỗ đó, giữ mã, kiểu, mẫu, mini panel. Dùng lại chính block (còn được chọn sau khi kéo grip); cửa
        /// block động → block mới, lấy lại màu, layer của block cũ. Mang dấu của Đặt cửa: có chỗ trên tường là tự gắn (<see cref="AttachStandingDoors"/>), nằm trên nét CAD thì cắt nét; <paramref name="pulled"/> =
        /// kéo hẳn ra khỏi tường: đứng sát tường thì để yên, kéo lại vào trong tường mới gắn. Trả block cửa tự do; Null = không dựng được (giữ nguyên block cũ).
        /// </summary>
        /// <param name="released">Tường của cửa vừa bị tách thành nét người dùng (EXPLODE…): chỗ trống có sẵn, không cắt nét.</param>
        private static ObjectId MakeStanding(Transaction tr, Database db, WallRenderer renderer, DoorRefState door, LooseDoor loose, bool pulled, bool released = false)
        {
            var old = (BlockReference)tr.GetObject(door.Id, OpenMode.ForRead, false, true);
            bool still = Math.Abs(Math.Abs(old.ScaleFactors.X) - 1) < 1e-6 && Math.Abs(Math.Abs(old.ScaleFactors.Y) - 1) < 1e-6
                && new Vector2(old.Position.X, old.Position.Y).IsEqualTo(loose.At, 0.01);
            bool reuse = !loose.Door.Opening.Style.IsDynamic && (still || !old.IsDynamicBlock);
            if (renderer.FreeDoorBlock(loose.Door).IsNull)
            {
                return ObjectId.Null;
            }

            ObjectId id = renderer.RenderFreeDoor(old.OwnerId, loose.Door, reuse ? old : null, loose.At, loose.Angle, loose.Mirrored, place: !still, like: reuse ? null : old);
            if (!id.IsNull)
            {
                if (id != door.Id)
                {
                    renderer.Remove(old);
                }

                if (released)
                {
                    RawDoorCutter.Stand(tr, id);
                }
                else
                {
                    RawDoorCutter.Adopt(tr, db, renderer, id, pulled);
                }

                NoRoomReported.Add(NoRoomKey(db, id)); // vừa báo rồi
            }

            return id;
        }
    }
}
