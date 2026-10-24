using System;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Ribbon;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(TPArch.Plugin.PluginApp))]
[assembly: CommandClass(typeof(TPArch.Plugin.HostCommands))]

namespace TPArch.Plugin
{
    /// <summary>
    /// AutoCAD gọi <see cref="Initialize"/> đúng một lần khi nạp TPArch.Plugin.dll.
    /// Giữ Initialize nhẹ và KHÔNG để ném lỗi ra ngoài (lỗi ở đây làm AutoCAD báo nạp thất bại).
    /// </summary>
    public sealed class PluginApp : IExtensionApplication
    {
        internal static TpaHost? Host { get; private set; }

        public void Initialize()
        {
            string pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";

            try
            {
                AssemblyResolver.Register(pluginDirectory);
                var logger = SerilogLogger.Create();
                var host = new TpaHost(pluginDirectory, logger);
                Host = host;

                logger.Info($"TP-Arch {host.Version} khởi động trong AutoCAD {AcApp.Version}.");

                ModuleLoader.LoadAll(host);
                RibbonBuilder.ScheduleBuild(host);

                WriteToCommandLine($"\nTP-Arch {host.Version} đã nạp {host.Modules.Count} module. Gõ TPA_PALETTE để mở bảng công cụ.");
            }
            catch (System.Exception ex)
            {
                Host?.Logger.Error("Lỗi khi khởi động TP-Arch.", ex);
                WriteToCommandLine($"\nTP-Arch: lỗi khi khởi động — {ex.Message}. Gõ TPA_DIAG để xem chi tiết.");
            }
        }

        public void Terminate()
        {
            // AutoCAD đang đóng: chỉ dọn dẹp, không truy cập Editor/Document.
            Host?.TerminateModules();
            SerilogLogger.Shutdown();
        }

        internal static void WriteToCommandLine(string message)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            doc?.Editor.WriteMessage(message);
        }
    }
}
