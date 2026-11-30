using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// <see cref="IRoomBuilder"/> cho bảng Triển khai phòng (TK3, module Công trình gọi trong lệnh TPA_ROOM_DEPLOY): tạo phòng biên cố định / ghi lại thông số
    /// phòng + vẽ lại tag + bảng thống kê phòng. Mỗi lần gọi một transaction (cùng lệnh → một bước UNDO).
    /// </summary>
    internal sealed class RoomBuilderService : IRoomBuilder
    {
        public bool CreateRoom(Room room, out string error)
        {
            error = string.Empty;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || room is null || room.Boundary is null || room.Boundary.Count < 3)
            {
                error = "Biên phòng không hợp lệ.";
                return false;
            }

            Database db = doc.Database;
            ProjectSettings settings = InteriorRuntime.CurrentSettings();
            string message = string.Empty;
            bool ok = db.Run(tr =>
            {
                var existing = RoomReader.All(tr, db).Select(r => r.Room).ToList();
                Room? covering = existing.FirstOrDefault(r => r.LevelId == room.LevelId && RoomRules.Covers(r, room.Label));
                if (covering != null)
                {
                    message = $"chỗ này đã có phòng {covering.Number} {covering.Name}.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(room.Number))
                {
                    room.Number = RoomRules.NextNumber(existing.Select(r => r.Number));
                }

                // Biên cố định do bên gọi đặt: polyline (TK1) = cố định; bấm điểm (workflow v2) = theo tường như Đặt phòng.
                new RoomRenderer(tr, db, settings).Create(room);
                RoomScheduleRenderer.UpdateAll(tr, db, settings);
                return true;
            });

            error = message;
            return ok;
        }

        public bool SaveRoom(Room room, out string error)
        {
            error = string.Empty;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || room is null)
            {
                error = "Không có bản vẽ đang mở.";
                return false;
            }

            Database db = doc.Database;
            ProjectSettings settings = InteriorRuntime.CurrentSettings();
            bool ok = db.Run(tr =>
            {
                RoomItem? item = RoomReader.All(tr, db).FirstOrDefault(r => r.Room.Id == room.Id);
                if (item is null)
                {
                    return false;
                }

                Room target = item.Room;
                target.Number = room.Number ?? target.Number;
                target.Name = room.Name ?? target.Name;
                target.CeilingHeight = room.CeilingHeight;
                target.FloorOffset = room.FloorOffset;
                target.FloorFinishThickness = room.FloorFinishThickness;
                target.CeilingThickness = room.CeilingThickness;
                // Cấu tạo + len / phào (28/11 — ảnh thử "đổi số chưa được": trước đây không chép → mini panel Sàn / Trần / Lớp sàn và bảng triển khai đổi lớp không lưu).
                target.SlabThickness = room.SlabThickness;
                target.SkirtingHeight = room.SkirtingHeight;
                target.NoCeiling = room.NoCeiling;
                target.SkirtingRuns = room.SkirtingRuns?.Select(r => new TPArch.Core.Project.RoomRun(r.A, r.B)).ToList(); // đoạn len / phào sửa trên mặt bằng (28/11)
                target.CorniceRuns = room.CorniceRuns?.Select(r => new TPArch.Core.Project.RoomRun(r.A, r.B)).ToList();
                target.CorniceHeight = room.CorniceHeight;
                // Trần nâng cao (29/11 — spec deploy-components "Trần nâng cao"): giật cấp, khe rèm, khe LED + cỡ.
                target.CeilingZones = room.CeilingZones?.Select(z => z.Map(p => p)).ToList();
                target.CurtainRuns = room.CurtainRuns?.Select(r => new TPArch.Core.Project.RoomRun(r.A, r.B)).ToList();
                target.LedLines = room.LedLines?.Select(l => l.Map(p => p)).ToList();
                target.CurtainSlots = room.CurtainSlots?.Select(s => s.Map(p => p)).ToList();
                target.CoveWidth = room.CoveWidth;
                target.CoveLip = room.CoveLip;
                target.CurtainWidth = room.CurtainWidth;
                target.CurtainDepth = room.CurtainDepth;
                target.LedWidth = room.LedWidth;
                target.LedDepth = room.LedDepth;
                target.FloorLayers = (room.FloorLayers ?? new List<ConstructionLayer>()).Select(l => l.Clone()).ToList();
                target.CeilingLayers = (room.CeilingLayers ?? new List<ConstructionLayer>()).Select(l => l.Clone()).ToList();
                target.FloorFinish = room.FloorFinish ?? target.FloorFinish;
                target.WallFinish = room.WallFinish ?? target.WallFinish;
                target.CeilingFinish = room.CeilingFinish ?? target.CeilingFinish;
                new RoomRenderer(tr, db, settings).Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite), target);
                RoomScheduleRenderer.UpdateAll(tr, db, settings);
                return true;
            });

            if (!ok)
            {
                error = "không thấy phòng trong không gian đang mở.";
            }

            return ok;
        }

        public IReadOnlyList<Vector2>? FindBoundary(Vector2 point, string levelId, out string error)
        {
            error = string.Empty;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                error = "Không có bản vẽ đang mở.";
                return null;
            }

            Database db = doc.Database;
            (List<Segment2> lines, double extend) = db.Run(tr => RoomRenderer.FaceLines(tr, db, levelId ?? string.Empty));
            if (lines.Count == 0)
            {
                error = "tầng đang vẽ chưa có tường — vẽ tường khép kín, hoặc gõ C để chọn polyline kín.";
                return null;
            }

            List<Vector2>? boundary = RoomRules.FindBoundary(lines, extend, point);
            if (boundary is null)
            {
                error = "không thấy vùng kín quanh điểm này — tường cùng tầng chưa khép kín (gõ C để chọn polyline kín).";
            }

            return boundary;
        }
    }
}
