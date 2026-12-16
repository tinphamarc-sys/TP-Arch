using System;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Ribbon;
using TPArch.Plugin.Updates;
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
                var updates = new UpdateService(host);
                UpdateService.Instance = updates;
                host.AddPaletteHeaderItem(() => new UpdateChip(updates));
                RibbonBuilder.ScheduleBuild(host);
                Selection.MixedSelectionWatcher.Start(host);
                Palette.RunningCommandWatcher.Start(); // nút lệnh sáng cam khi lệnh của nó đang chạy (15/12)
                // Nét sáng cam khi chọn: BỎ (người dùng 30/11 — gây lag) — SelectionGlow.Enabled = false, không khởi động PanelGlowWatcher.
                Selection.PanelEscWatcher.Start(host); // Esc trong bản vẽ đóng mini panel đang giữ sau khi sửa (28/11)
                AcApp.Idle += SyncShortcutsOnce;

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

        /// <summary>Lúc rảnh đầu tiên: ghi gõ tắt TP-Arch vào acad.pgp nếu máy chưa có / khác (máy mới, vừa nạp hồ sơ dự án).</summary>
        private static void SyncShortcutsOnce(object? sender, EventArgs e)
        {
            AcApp.Idle -= SyncShortcutsOnce;
            try
            {
                if (TPArch.Cad.AutoCAD.Shortcuts.ToolShortcuts.SyncOnStartup(out string message))
                {
                    WriteToCommandLine("\nTP-Arch: đã cài gõ tắt (TT vẽ tường, CC cửa… — đổi ở ⌨ Phím tắt trên palette).");
                }
                else if (message.Length > 0)
                {
                    Host?.Logger.Warn("Gõ tắt TP-Arch: " + message);
                }
            }
            catch (System.Exception ex)
            {
                Host?.Logger.Error("Lỗi khi cài gõ tắt.", ex);
            }

            try
            {
                // Báo kết quả lần cập nhật trước + hỏi GitHub có bản mới (luồng nền, ADR-0014).
                string message = UpdateService.Instance?.OnStartup() ?? string.Empty;
                if (message.Length > 0)
                {
                    WriteToCommandLine(message);
                }

                ShowWhatsNewOnce();
            }
            catch (System.Exception ex)
            {
                Host?.Logger.Error("Lỗi khi kiểm tra bản cập nhật.", ex);
            }

            if (!TPArch.Core.Persistence.TpaFolder.IsAvailable)
            {
                // Ổ Google Drive chưa chạy / USB rút (ADR-0031): tool vẫn chạy với tiêu chuẩn gốc — báo một lần, không tự tạo thư mục ở chỗ khác.
                Host?.Logger.Warn("Không mở được thư mục TP Arch: " + TPArch.Core.Persistence.TpaFolder.Root);
                TPArch.UI.Feedback.Toasts.Warning("Không mở được thư mục TP Arch — xem tab Thiết lập");
                WriteToCommandLine("\nTP-Arch: không mở được thư mục TP Arch (" + TPArch.Core.Persistence.TpaFolder.Root + ") — đang dùng tiêu chuẩn gốc. Đổi ở tab Thiết lập.");
            }
        }

        /// <summary>Vừa cài bản mới: bảng "Có gì mới" một lần, không chặn (Quy chuẩn UI v2 — F2). Đang có lệnh thì để lần mở sau.</summary>
        private static void ShowWhatsNewOnce()
        {
            UpdateService? updates = UpdateService.Instance;
            if (updates is null || !updates.ShouldShowWhatsNew
                || !Equals(Convert.ToInt32(TPArch.Cad.AutoCAD.AcadEnvironment.SafeGetSystemVariable("CMDACTIVE") ?? 0), 0))
            {
                return;
            }

            var items = TPArch.Core.Updates.ReleaseNotesGate.Bullets(updates.InstalledNotes);
            if (items.Count == 0)
            {
                return;
            }

            AcApp.ShowModelessWindow(new WhatsNewDialog(updates.Current.ToString(), items));
            updates.MarkWhatsNewSeen();
        }

        internal static void WriteToCommandLine(string message)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            doc?.Editor.WriteMessage(message);
        }
    }
}
