using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Thống kê tường theo kiểu (R2d, spec docs/specs/walls/wall-schedule.md): bảng CAD STT | KIỂU | MÔ TẢ | SL | DÀI | XÂY | TRÁT + TỔNG.
    /// Tự vẽ lại sau mọi lệnh sửa tường (qua <see cref="AutoJoin"/>), sau bảng kiểu tường và khi bấm ⟳.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.Schedule)]
        public void ScheduleCommand()
        {
            Run("đặt bảng thống kê tường", (doc, ed, settings) =>
            {
                string levelId = settings.Levels.LevelId ?? string.Empty;
                string levelName = WallsRuntime.Settings is LevelAwareSettings levels ? levels.CurrentLevelName : string.Empty;
                if (!(PickTableCorner(ed, "tường", levelId, levelName, out bool byLevel) is Point3d picked))
                {
                    return;
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                var schedule = new WallSchedule
                {
                    Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100,
                    LevelId = byLevel ? levelId : string.Empty,
                    LevelName = byLevel ? levelName : string.Empty,
                };
                IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)System.Array.Empty<WallType>();
                int rows = 0;
                db.Run(tr =>
                {
                    List<Wall> walls = WallSelection.All(tr, db, warnings).Select(i => i.Wall).ToList();
                    List<WallScheduleRow> data = WallScheduleRules.Rows(walls, types, schedule.LevelId, WallScheduleRenderer.ReadLintelSettings(tr, db));
                    rows = data.Count;
                    WallScheduleRenderer.Create(tr, db, settings, schedule, WallScheduleRules.Table(data, schedule), picked);
                });

                PrintWarnings(ed, warnings);
                ed.WriteMessage($"\nTP-Arch: đã đặt bảng thống kê tường ({rows} kiểu) — sửa tường / kiểu tường là bảng tự cập nhật.");
            });
        }

        /// <summary>Bảng thống kê cửa theo kiểu (R6a, spec docs/specs/walls/door-schedule.md): KÝ HIỆU | LOẠI | MÔ TẢ | B×H | BẬU | SL | DT.</summary>
        [CommandMethod(WallCommandNames.DoorSchedule)]
        public void DoorScheduleCommand()
        {
            Run("đặt bảng thống kê cửa", (doc, ed, settings) =>
            {
                string levelId = settings.Levels.LevelId ?? string.Empty;
                string levelName = WallsRuntime.Settings is LevelAwareSettings levels ? levels.CurrentLevelName : string.Empty;
                if (!(PickTableCorner(ed, "cửa", levelId, levelName, out bool byLevel) is Point3d picked))
                {
                    return;
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                var schedule = new DoorSchedule
                {
                    Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100,
                    LevelId = byLevel ? levelId : string.Empty,
                    LevelName = byLevel ? levelName : string.Empty,
                };
                IReadOnlyList<DoorType> types = WallsRuntime.DoorTypes?.Types ?? (IReadOnlyList<DoorType>)System.Array.Empty<DoorType>();
                int rows = 0;
                int doors = 0;
                db.Run(tr =>
                {
                    List<Wall> walls = WallSelection.All(tr, db, warnings).Select(i => i.Wall).ToList();
                    List<DoorScheduleRow> data = DoorScheduleRules.Rows(WallScheduleRenderer.WithFreeDoors(tr, db, walls), types, DoorScheduleRules.CategoryNames(settings), schedule.LevelId);
                    rows = data.Count;
                    doors = data.Sum(r => r.Count);
                    WallScheduleRenderer.CreateDoors(tr, db, settings, schedule, DoorScheduleRules.Table(data, schedule), picked);
                });

                PrintWarnings(ed, warnings);
                ed.WriteMessage($"\nTP-Arch: đã đặt bảng thống kê cửa ({doors} cửa, {rows} dòng) — đặt / sửa / xóa cửa, sửa kiểu cửa là bảng tự cập nhật.");
            });
        }

        /// <summary>Hỏi góc trái trên bảng; T = chỉ tầng đang vẽ, M = mọi tầng. Hủy → null.</summary>
        private static Point3d? PickTableCorner(Editor ed, string what, string levelId, string levelName, out bool byLevel)
        {
            byLevel = false;
            while (true)
            {
                var options = new PromptPointOptions(byLevel && levelName.Length > 0
                    ? $"\nGóc trái trên bảng thống kê {what} — chỉ \"{levelName}\""
                    : $"\nGóc trái trên bảng thống kê {what} — mọi tầng")
                {
                    AppendKeywordsToMessage = true,
                };
                options.Keywords.AddKey("Level", "T", "Tầng đang vẽ");
                options.Keywords.AddKey("All", "M", "Mọi tầng");
                PromptPointResult result = ed.GetPoint(options);
                if (result.Status == PromptStatus.Keyword)
                {
                    byLevel = result.StringResult == "Level" && levelId.Length > 0;
                    continue;
                }

                if (result.Status != PromptStatus.OK)
                {
                    return null;
                }

                return result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            }
        }

        // UsePickSet | Redraw: lệnh này hay được tự gửi ngay sau lệnh cửa — giữ nguyên đối tượng đang chọn (mini panel cửa không tắt — 28/10).
        [CommandMethod(WallCommandNames.ScheduleUpdate, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ScheduleUpdateCommand()
        {
            Run("cập nhật bảng thống kê tường", (doc, ed, settings) =>
            {
                int count = UpdateSchedules(doc.Database, settings);
                ed.WriteMessage(count == 0 ? "\nTP-Arch: chưa có bảng thống kê tường / cửa." : $"\nTP-Arch: đã cập nhật {count} bảng thống kê tường / cửa.");
            });
        }

        /// <summary>Vẽ lại mọi bảng thống kê tường + cửa (không có bảng → không làm gì). Trả về số bảng.</summary>
        /// <param name="types">Bộ kiểu vừa lưu (lệnh kiểu tường — kho kiểu chưa đọc lại); null = kiểu của bản vẽ đang mở.</param>
        private static int UpdateSchedules(Database db, ProjectSettings settings, IReadOnlyList<WallType>? types = null)
        {
            types ??= WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)System.Array.Empty<WallType>();
            var warnings = new List<string>();
            return db.Run(tr =>
            {
                if (!WallScheduleRenderer.Any(tr, db))
                {
                    return 0;
                }

                List<Wall> walls = WallSelection.All(tr, db, warnings).Select(i => i.Wall).ToList();
                return WallScheduleRenderer.UpdateAll(tr, db, settings, walls, types, WallsRuntime.DoorTypes?.Types);
            });
        }
    }
}
