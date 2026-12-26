using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Module.Interior.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.SkirtingDoorCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// Len đi theo cửa (spec <c>docs/specs/interior/skirting.md</c> "Len theo cửa"): cửa đi vừa dời / xóa / đổi rộng / thêm → chỗ cửa cũ len nối liền, chỗ cửa mới cắt ra
    /// (Core <see cref="SkirtingDoors"/>). <see cref="SkirtingDoorWatcher"/> tự gửi lệnh này ngay sau lệnh đổi cửa.
    /// </summary>
    public sealed class SkirtingDoorCommands
    {
        [CommandMethod(InteriorCommandNames.SkirtingDoorsAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void Follow()
        {
            EditSync.KeepFollowUp(AcApp.DocumentManager.MdiActiveDocument);
            Database? current = AcApp.DocumentManager.MdiActiveDocument?.Database;
            if (current is null || !(SkirtingDoorWatcher.Take(current) is { } doors))
            {
                return; // lệnh gửi trùng / người dùng tự gõ
            }

            RoomCommands.RunShared("cho len theo cửa", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var timer = new SyncTimer();
                int changed = 0;
                db.Run(tr => changed = Apply(tr, db, settings, doors.Before, doors.After));
                timer.Step(changed + "-khuc");
                if (changed > 0)
                {
                    db.Run(tr => MoldingScheduleRenderer.UpdateAll(tr, db)); // dài trong bảng len
                    timer.Step("bang");
                    MoldingCommands.RefreshPanels(doc); // panel len đang mở: số mới; khúc đã nhập vào khúc khác rời khỏi nhóm
                }

                timer.Log("Len theo cửa");
            }, updateSchedules: false);
        }

        /// <summary>Có khúc len nào phải đổi theo cửa không (chỉ đọc).</summary>
        internal static bool Affected(Transaction tr, Database db, IReadOnlyCollection<SkirtingSpot> before, IReadOnlyCollection<SkirtingSpot> after) =>
            SkirtingDoors.Follow(Runs(tr, db).Select(r => r.Run).ToList(), before, after).Count > 0;

        /// <summary>Len mặt bằng đang gạt Cắt cửa (len gạt Liền chạy qua cửa — không đụng).</summary>
        private static List<(ObjectId Id, SkirtingRun Run)> Runs(Transaction tr, Database db) =>
            MoldingEntities.Carriers(tr, db).Where(c => c.Molding.IsFloor && c.Molding.IsPlan && !c.Molding.Continuous).Select(c =>
            {
                var polyline = (Polyline)tr.GetObject(c.Id, OpenMode.ForRead);
                return (c.Id, new SkirtingRun(c.Molding, MoldingEntities.Points(polyline), polyline.Closed));
            }).ToList();

        private static int Apply(Transaction tr, Database db, ProjectSettings settings, IReadOnlyCollection<SkirtingSpot> before, IReadOnlyCollection<SkirtingSpot> after)
        {
            List<(ObjectId Id, SkirtingRun Run)> runs = Runs(tr, db);
            List<SkirtingChange> changes = SkirtingDoors.Follow(runs.Select(r => r.Run).ToList(), before, after);
            foreach (SkirtingChange change in changes.OrderByDescending(c => c.Added)) // khúc mới chép từ khúc cũ → làm trước khi khúc cũ đổi / xóa
            {
                (ObjectId id, SkirtingRun run) = runs[change.Run];
                var carrier = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (change.Added)
                {
                    MoldingWriter.Split(tr, db, settings, carrier, run.Molding, change.Piece!);
                }
                else if (change.Piece is null)
                {
                    carrier.Erase();
                    MoldingWriter.Erased(tr, db, carrier);
                }
                else
                {
                    MoldingWriter.SetSmooth(carrier, change.Piece.Points, change.Piece.Closed);
                    MoldingWriter.Write(tr, db, carrier, run.Molding);
                }
            }

            return changes.Count;
        }
    }
}
