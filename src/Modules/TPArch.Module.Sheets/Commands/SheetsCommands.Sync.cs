using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Services;

namespace TPArch.Module.Sheets.Commands
{
    /// <summary>
    /// TPA_SHEET_SYNC — đưa dữ liệu khung bản vẽ theo khung tên người dùng sửa bằng lệnh AutoCAD (ADR-0011 I7): gõ tay = cả Model;
    /// TPA_SHEET_SYNC_AUTO = bộ theo dõi gửi, chỉ khung vừa sửa trong phiên.
    /// </summary>
    public sealed partial class SheetsCommands
    {
        [CommandMethod(SheetsCommandNames.Sync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncSheets() => RunSheetSync(null);

        [CommandMethod(SheetsCommandNames.SyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncSheetsAuto()
        {
            Database? db = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, SheetsCommandNames.SyncAuto);
            if (scope != null)
            {
                RunSheetSync(scope);
            }
        }

        private static void RunSheetSync(HashSet<long>? scope)
        {
            Run("đồng bộ khung tên", (doc, ed, service) =>
            {
                Database db = doc.Database;
                var messages = new List<string>();
                db.Run(tr =>
                {
                    (Dictionary<string, List<FieldChange>> edits, HashSet<long> handles) = SheetEditSync.Collect(tr, db, scope);
                    if (handles.Count == 0)
                    {
                        return;
                    }

                    Rewrite(tr, db, frames =>
                    {
                        messages.AddRange(SheetEditSync.Apply(frames, edits));
                        return SheetRules.Renumber(frames) + 1; // bản sao → đánh số lại
                    }, handles);
                });

                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }

                service.Refresh();
            });
        }
    }
}
