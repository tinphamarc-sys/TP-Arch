using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_SYMBOL_SYNC — đưa dữ liệu ký hiệu cos / tên bản vẽ theo block người dùng sửa bằng lệnh AutoCAD (ADR-0011 I7): gõ tay = cả Model;
    /// TPA_SYMBOL_SYNC_AUTO = bộ theo dõi gửi, chỉ đối tượng vừa sửa trong phiên.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.SymbolSync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncSymbols() => RunSymbolSync(null);

        [CommandMethod(ProjectCommandNames.SymbolSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncSymbolsAuto()
        {
            Database? db = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, ProjectCommandNames.SymbolSyncAuto);
            if (scope != null)
            {
                RunSymbolSync(scope);
            }
        }

        private static void RunSymbolSync(HashSet<long>? scope)
        {
            Run("đồng bộ ký hiệu", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                List<string> messages = db.Run(tr => SymbolEditSync.Sync(tr, db, settings, project, scope));
                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }
            });
        }
    }
}
