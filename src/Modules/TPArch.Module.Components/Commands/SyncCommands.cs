using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Module.Components.Services;

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// TPA_COMPONENT_SYNC — đưa dữ liệu cột / dầm / sàn theo block người dùng sửa bằng lệnh AutoCAD (ADR-0011 I5): gõ tay = cả không gian hiện
    /// tại; TPA_COMPONENT_SYNC_AUTO = bộ theo dõi gửi, chỉ đối tượng vừa sửa trong phiên (không còn phạm vi → bỏ qua).
    /// </summary>
    public sealed partial class ComponentCommands
    {
        [CommandMethod(ComponentCommandNames.Sync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncComponents() => RunSync(null);

        [CommandMethod(ComponentCommandNames.SyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncComponentsAuto()
        {
            Database? db = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, ComponentCommandNames.SyncAuto);
            if (scope != null)
            {
                RunSync(scope);
            }
        }

        private static void RunSync(HashSet<long>? scope)
        {
            Run("đồng bộ cấu kiện", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<string> messages = db.Run(tr => ComponentEditSync.Sync(tr, db, settings, scope));
                if (ComponentEditSync.TypesChanged)
                {
                    ComponentsRuntime.ColumnTypes?.Refresh();
                }

                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }
            });
        }
    }
}
