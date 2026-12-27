using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using SectionType = TPArch.Core.Sections.SectionType;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Ghi mẫu một mặt cho CỬA TOOL VẼ theo mã cửa (DV4 — module Công trình đọc ngược block cửa bị sửa bằng BEDIT, đăng ký qua <c>DoorSampleWriters</c>): block mẫu
    /// <c>…_CUA_&lt;mã&gt;_MD/MC</c>, và từ 14/12 block ký hiệu mặt bằng <c>…_CUA_&lt;mã&gt;_&lt;băm&gt;</c> của cửa trên tường / cửa tự do / cửa kéo ra từ ô mẫu. Cùng luật với ô mẫu trên
    /// mini panel (<c>TPA_OPENING_SAMPLE</c>) — cửa theo kiểu → kiểu + mọi cửa cùng kiểu (trên tường + tự do, Đồng bộ), cửa thông số riêng → chỉ cửa đó. Mã không phải cửa tool vẽ
    /// → null. Gọi trong lệnh (document đã khóa); một giao dịch. Cửa nguồn ghi trong block đã bị xóa → lấy cửa khác đang dùng chính block <paramref name="block"/> (14/12), kể cả cửa vẽ trên mặt
    /// cắt / mặt đứng (25/12). Mẫu của kiểu đổi thì cửa cùng mã trên các hình cũng đổi thân theo.
    /// </summary>
    internal static class OpeningSampleWriter
    {
        public static string? Write(Database db, string openingId, string view, DoorSample sample, ObjectId block)
        {
            if (db is null || sample is null || (string.IsNullOrEmpty(openingId) && block.IsNull))
            {
                return null;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            string? label = null;
            db.Run(tr =>
            {
                var warnings = new List<string>();
                List<WallItem> walls = WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)).ToList(); // + block thường (14/12: cùng mã = một block)
                List<(ObjectId Id, FreeDoor Door)> frees = FreeDoorEntities.All(tr, db).Concat(NestedDoors.BlockFreeDoors(tr, db)).ToList();
                WallOpening? Find(string id) =>
                    string.IsNullOrEmpty(id) ? null
                    : walls.SelectMany(i => i.Wall.Openings).FirstOrDefault(o => o.Id == id) ?? frees.FirstOrDefault(f => f.Door.Opening.Id == id).Door?.Opening;
                WallOpening? opening = Find(openingId) ?? (block.IsNull ? null : Find(openingId = SourceOf(tr, block, frees, warnings)));
                SectionPart? drawn = opening is null ? SectionDoors.UsingBlock(tr, block) : null;
                if (opening is null && drawn is null)
                {
                    return;
                }

                List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
                string typeId = opening?.TypeId ?? drawn!.TypeId, model = drawn?.Hole?.SampleCode ?? string.Empty;
                DoorType? type = typeId.Length > 0 ? DoorTypeRules.Find(types, typeId) : types.FirstOrDefault(t => model.Length > 0 && t.Code == model);
                int place = type is null ? 0 : SectionType.Of(type, null).Place;
                void Apply(OpeningStyle style)
                {
                    style.SetSample(view, sample);
                    style.Normalize();
                }

                bool Hit(WallOpening o) => type != null ? o.TypeId == type.Id : opening != null && o.Id == openingId;
                if (type != null)
                {
                    Apply(type.Style);
                    DoorTypeStore.Write(tr, db, types);
                }

                var renderer = new WallRenderer(tr, db, settings);
                foreach (WallItem each in walls)
                {
                    List<WallOpening> hits = each.Wall.Openings.Where(Hit).ToList();
                    if (hits.Count == 0)
                    {
                        continue;
                    }

                    foreach (WallOpening o in hits)
                    {
                        o.Style ??= new OpeningStyle();
                        Apply(o.Style);
                    }

                    renderer.Update((Entity)tr.GetObject(each.Id, OpenMode.ForWrite, false, true), each.Wall);
                }

                foreach ((ObjectId id, FreeDoor door) in frees.Where(f => Hit(f.Door.Opening)))
                {
                    // Cửa tự do / cửa kéo ra từ ô mẫu cùng mã (14/12): hình trong block theo mẫu mới, chỗ / góc / lật người dùng đặt giữ nguyên.
                    door.Opening.Style ??= new OpeningStyle();
                    Apply(door.Opening.Style);
                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    renderer.RenderFreeDoor(reference.OwnerId, door, reference, TPArch.Core.Geometry.Vector2.Zero, 0);
                }

                renderer.FlushRegions();
                foreach (KeyValuePair<long, long> moved in renderer.Replaced)
                {
                    WallsRuntime.Session.ReplaceHandle(moved.Key, moved.Value);
                }

                if (type != null)
                {
                    SectionDoors.UseSample(tr, db, settings, type, place, warnings);
                }
                else if (opening is null)
                {
                    SectionDoors.UseSample(tr, db, settings, model, view, sample, warnings);
                }

                warnings.AddRange(renderer.Warnings);
                string name = opening?.Name ?? model;
                label = type?.Code ?? (name.Length > 0 ? name : "cửa");
            });
            WallsRuntime.DoorTypes?.Refresh();
            return label;
        }

        /// <summary>Mã ô cửa của một bản chèn còn dùng định nghĩa block <paramref name="block"/> (cửa tự do / cửa trên tường); không có → rỗng.</summary>
        private static string SourceOf(Transaction tr, ObjectId block, List<(ObjectId Id, FreeDoor Door)> frees, List<string> warnings)
        {
            if (!(tr.GetObject(block, OpenMode.ForRead) is BlockTableRecord record))
            {
                return string.Empty;
            }

            foreach (ObjectId id in record.GetBlockReferenceIds(true, false))
            {
                (ObjectId Id, FreeDoor Door) free = frees.FirstOrDefault(f => f.Id == id);
                if (free.Door != null)
                {
                    return free.Door.Opening.Id;
                }

                if (WallSelection.TryReadOpening(tr, id, warnings) is (WallItem _, string openingId))
                {
                    return openingId;
                }
            }

            return string.Empty;
        }
    }
}
