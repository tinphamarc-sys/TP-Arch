using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Ghi mẫu một mặt cho CỬA TOOL VẼ theo mã cửa (DV4 — module Công trình đọc ngược block <c>…_CUA_&lt;mã&gt;_MD/MC</c> bị sửa bằng BEDIT, đăng ký qua
    /// <c>DoorSampleWriters</c>): cùng luật với ô mẫu trên mini panel (<c>TPA_OPENING_SAMPLE</c>) — cửa theo kiểu → kiểu + mọi cửa cùng kiểu (Đồng bộ), cửa thông số riêng → chỉ cửa đó.
    /// Mã không phải cửa tool vẽ → null. Gọi trong lệnh (document đã khóa); một giao dịch.
    /// </summary>
    internal static class OpeningSampleWriter
    {
        public static string? Write(Database db, string openingId, string view, DoorSample sample)
        {
            if (db is null || string.IsNullOrEmpty(openingId) || sample is null)
            {
                return null;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            string? label = null;
            db.Run(tr =>
            {
                var warnings = new List<string>();
                List<WallItem> walls = WallSelection.All(tr, db, warnings).ToList();
                WallItem? item = walls.FirstOrDefault(i => i.Wall.Openings.Any(o => o.Id == openingId));
                WallOpening? opening = item?.Wall.Openings.First(o => o.Id == openingId);
                if (item is null || opening is null)
                {
                    return;
                }

                List<DoorType> types = DoorTypeStore.Read(tr, db, settings, out _);
                DoorType? type = opening.TypeId.Length > 0 ? DoorTypeRules.Find(types, opening.TypeId) : null;
                void Apply(OpeningStyle style)
                {
                    style.SetSample(view, sample);
                    style.Normalize();
                }

                if (type != null)
                {
                    Apply(type.Style);
                    DoorTypeStore.Write(tr, db, types);
                }

                var renderer = new WallRenderer(tr, db, settings);
                foreach (WallItem each in walls)
                {
                    List<WallOpening> hits = each.Wall.Openings.Where(o => type != null ? o.TypeId == type.Id : each == item && o.Id == openingId).ToList();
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

                renderer.FlushRegions();
                foreach (KeyValuePair<long, long> moved in renderer.Replaced)
                {
                    WallsRuntime.Session.ReplaceHandle(moved.Key, moved.Value);
                }

                label = type?.Code ?? (opening.Name.Length > 0 ? opening.Name : "cửa");
            });
            WallsRuntime.DoorTypes?.Refresh();
            return label;
        }
    }
}
