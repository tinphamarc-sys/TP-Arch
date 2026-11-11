using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Module.Components.Services;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// Lanh tô + thống kê cấu kiện (R3d, spec docs/specs/components/lintels.md): bảng CAD STT | LOẠI | MÃ | KÍCH THƯỚC | SL | DÀI / DT | BT | VK.
    /// Mọi lệnh cấu kiện tự vẽ lại bảng (xem <c>Run</c>); sau lệnh tường / cửa, <see cref="ComponentScheduleWatcher"/> gọi
    /// TPA_COMPONENT_SCHEDULE_UPDATE.
    /// </summary>
    public sealed partial class ComponentCommands
    {
        [CommandMethod(ComponentCommandNames.Schedule)]
        public void PlaceSchedule()
        {
            Run("đặt bảng thống kê cấu kiện", (doc, ed, settings) =>
            {
                LevelSpan level = ComponentsRuntime.CurrentLevel();
                bool byLevel = false;
                Point3d? picked = null;
                while (picked is null)
                {
                    var options = new PromptPointOptions(byLevel
                        ? $"\nGóc trái trên bảng thống kê cấu kiện — chỉ \"{(level.Name.Length > 0 ? level.Name : "tầng đang vẽ")}\""
                        : "\nGóc trái trên bảng thống kê cấu kiện — mọi tầng")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.Add("Level", "Tang", "chỉ Tầng đang vẽ");
                    options.Keywords.Add("All", "Moi", "Mọi tầng");
                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        byLevel = result.StringResult == "Level" && level.Id.Length > 0;
                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    picked = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                }

                Database db = doc.Database;
                var schedule = new ComponentSchedule
                {
                    Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100,
                    LevelId = byLevel ? level.Id : string.Empty,
                    LevelName = byLevel ? level.Name : string.Empty,
                };
                int rows = 0;
                db.Run(tr => ComponentScheduleRenderer.Create(tr, db, settings, schedule, picked.Value, out rows));
                ed.WriteMessage($"\nTP-Arch: đã đặt bảng thống kê cấu kiện ({rows} dòng) — sửa cột / dầm / sàn / cửa là bảng tự cập nhật.");
            }, updateSchedules: false);
        }

        [CommandMethod(ComponentCommandNames.ScheduleUpdate, CommandFlags.UsePickSet | CommandFlags.Redraw)] // tự chạy sau lệnh tường: giữ lựa chọn (mini panel tường không tắt)
        public void UpdateSchedule()
        {
            Run("cập nhật bảng thống kê cấu kiện", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                int count = db.Run(tr => ComponentScheduleRenderer.UpdateAll(tr, db, settings));
                if (count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có bảng thống kê cấu kiện.");
                }
            }, updateSchedules: false);
        }

        [CommandMethod(ComponentCommandNames.LintelSettings)]
        public void LintelSettingsCommand()
        {
            Run("thiết lập lanh tô", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                LintelSettings current = db.Run(tr => ComponentScheduleRenderer.ReadLintelSettings(tr, db));
                var dialog = new LintelSettingsDialog(new LintelSettingsViewModel(current));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                LintelSettings result = dialog.Result;
                int lintels = 0;
                db.Run(tr =>
                {
                    ComponentScheduleRenderer.WriteLintelSettings(tr, db, result);
                    lintels = ComponentScheduleRenderer.Collect(tr, db).Lintels.Count;
                });
                ed.WriteMessage(result.Enabled
                    ? $"\nTP-Arch: lanh tô {result.Height:0} cao, gối {result.Bearing:0} — hiện có {lintels} lanh tô theo cửa."
                    : "\nTP-Arch: đã tắt tính lanh tô.");
            });
        }
    }
}
