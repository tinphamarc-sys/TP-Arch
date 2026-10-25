using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Module.Interior.Services;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.InteriorSyncCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// TPA_INTERIOR_SYNC — đưa dữ liệu phòng / đồ nội thất theo block người dùng sửa bằng lệnh AutoCAD (ADR-0011 I6): gõ tay = cả không gian
    /// hiện tại; TPA_INTERIOR_SYNC_AUTO = bộ theo dõi gửi, chỉ đối tượng vừa sửa trong phiên (không còn phạm vi → bỏ qua).
    /// </summary>
    public sealed class InteriorSyncCommands
    {
        [CommandMethod(InteriorCommandNames.Sync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncInterior() => RunSync(null);

        [CommandMethod(InteriorCommandNames.SyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncInteriorAuto()
        {
            Database? db = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, InteriorCommandNames.SyncAuto);
            if (scope != null)
            {
                RunSync(scope);
            }
        }

        private static void RunSync(HashSet<long>? scope)
        {
            RoomCommands.RunShared("đồng bộ phòng / nội thất", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<string> messages = db.Run(tr => InteriorEditSync.Sync(tr, db, settings, scope));
                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }
            }, updateSchedules: false);
        }
    }
}
