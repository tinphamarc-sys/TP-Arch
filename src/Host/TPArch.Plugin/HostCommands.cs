using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Palette;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin
{
    /// <summary>Lệnh chung của Host. Lệnh nghiệp vụ nằm trong từng module.</summary>
    public sealed class HostCommands
    {
        /// <summary>Mở / hiện bảng công cụ TP-Arch.</summary>
        [CommandMethod("TPA_PALETTE")]
        public void ShowPalette()
        {
            TpaHost? host = PluginApp.Host;
            if (host is null)
            {
                PluginApp.WriteToCommandLine("\nTP-Arch chưa khởi động xong. Gõ TPA_DIAG để kiểm tra.");
                return;
            }

            PaletteHost.Show(host);
        }

        /// <summary>In thông tin môi trường — người dùng gửi kèm khi báo lỗi.</summary>
        [CommandMethod("TPA_DIAG")]
        public void Diagnostics()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            ed.WriteMessage("\n--- TP-Arch TPA_DIAG ---");
            foreach (string line in AcadEnvironment.Describe(Assembly.GetExecutingAssembly()))
            {
                ed.WriteMessage("\n" + line);
            }

            TpaHost? host = PluginApp.Host;
            if (host is null)
            {
                ed.WriteMessage("\nHost: CHƯA khởi động (xem file log).");
            }
            else
            {
                ed.WriteMessage($"\nModule đã nạp: {host.Modules.Count}");
                foreach (string module in host.DescribeModules())
                {
                    ed.WriteMessage("\n  - " + module);
                }

                foreach (string failure in host.ModuleFailures)
                {
                    ed.WriteMessage("\n  ! " + failure);
                }
            }

            ed.WriteMessage($"\nFile log: {SerilogLogger.LogDirectory}");
            ed.WriteMessage("\n--- hết ---\n");
        }
    }
}
