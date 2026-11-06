using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Abstractions;
using TPArch.Core.Shortcuts;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Palette;
using TPArch.Plugin.Updates;
using TPArch.Core.Updates;
using TPArch.UI.Shortcuts;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin
{
    /// <summary>Lệnh chung của Host. Lệnh nghiệp vụ nằm trong từng module.</summary>
    public sealed class HostCommands
    {
        /// <summary>
        /// Kiểm tra / tải bản mới (ADR-0014): có bản mới → bảng có gì mới + Cập nhật (tải, chuẩn bị); đã mới nhất / bản thử nhánh → một dòng lệnh.
        /// Tool không tự đóng AutoCAD — gói mới cài khi người dùng tắt AutoCAD.
        /// </summary>
        [CommandMethod(TpaCommandNames.Update)]
        public void Update()
        {
            UpdateService? service = UpdateService.Instance;
            if (service is null)
            {
                return;
            }

            try
            {
                if (service.BundleRoot is null)
                {
                    PluginApp.WriteToCommandLine("\nTP-Arch đang chạy bằng NETLOAD (không phải gói cài) — không tự cập nhật được.");
                    return;
                }

                if (!service.IsRelease)
                {
                    PluginApp.WriteToCommandLine("\nTP-Arch: đây là bản thử nhánh — cập nhật bằng THU-NHANH.bat hoặc cài bản phát hành.");
                    return;
                }

                UpdateInfo? info = service.Available;
                if (info is null)
                {
                    PluginApp.WriteToCommandLine("\nTP-Arch: đang kiểm tra bản mới…");
                    info = service.CheckNow(TimeSpan.FromSeconds(20));
                }

                if (info is null)
                {
                    PluginApp.WriteToCommandLine($"\nTP-Arch {service.Current} là bản mới nhất.");
                    return;
                }

                AcApp.ShowModalWindow(new UpdateDialog(new UpdateDialogViewModel(service, info)));
                if (service.IsStaged(info.Version))
                {
                    PluginApp.WriteToCommandLine($"\nTP-Arch: bản {info.Version} đã sẵn sàng — tắt AutoCAD rồi mở lại để dùng.");
                }
            }
            catch (System.Exception ex)
            {
                PluginApp.Host?.Logger.Error("Lỗi khi kiểm tra bản cập nhật.", ex);
                PluginApp.WriteToCommandLine("\nTP-Arch: chưa kiểm tra được bản mới (mạng?) — thử lại sau.");
            }
        }

        /// <summary>Cuối chuỗi ⟳ "Cập nhật tất cả": một thông báo nhỏ thay cho 5 dòng lệnh rời (Quy chuẩn UI v2). Không tạo bước UNDO, không vào lệnh lặp lại.</summary>
        [CommandMethod(TpaCommandNames.RefreshDone, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void RefreshDone() => TPArch.UI.Feedback.Toasts.Success("Đã cập nhật tất cả", "refresh");

        /// <summary>
        /// Chip "Chỉ chọn" trên mini panel (Quy chuẩn UI v2 — E1): giữ trong vùng chọn sẵn chỉ đối tượng của loại vừa bấm → panel của loại đó hiện.
        /// Chỉ đổi vùng chọn, không sửa bản vẽ, không tạo bước UNDO.
        /// </summary>
        [CommandMethod(TpaCommandNames.SelectOnly, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void SelectOnly()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            string? type = Selection.MixedSelectionWatcher.TakePending();
            if (doc is null || type is null)
            {
                return;
            }

            try
            {
                if (type.Length == 0)
                {
                    doc.Editor.SetImpliedSelection(Array.Empty<ObjectId>()); // × trên khung chip = bỏ chọn
                    return;
                }

                ObjectId[] ids = TPArch.Cad.AutoCAD.Selection.SelectionCensus.Implied(doc);
                ObjectId[] keep = TPArch.Cad.AutoCAD.Selection.SelectionCensus.Filter(doc, ids, type);
                if (ids.Length == 0 || keep.Length == 0)
                {
                    return; // vùng chọn đã đổi (bản vẽ khác / lệnh trước xóa chọn): không xóa vùng chọn của người dùng
                }

                doc.Editor.SetImpliedSelection(keep);
            }
            catch (System.Exception ex)
            {
                PluginApp.Host?.Logger.Error("Lỗi lọc vùng chọn.", ex);
                doc.Editor.WriteMessage($"\nTP-Arch: không lọc được vùng chọn — {ex.Message}");
            }
        }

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

        /// <summary>
        /// Bảng Phím tắt (spec docs/specs/ui/shortcuts.md): gõ tắt cho mọi lệnh có nút ribbon + phím trong lúc vẽ → shortcuts.json + acad.pgp.
        /// </summary>
        [CommandMethod(TpaCommandNames.Shortcuts)]
        public void Shortcuts()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            TpaHost? host = PluginApp.Host;
            if (doc is null || host is null)
            {
                return;
            }

            try
            {
                IEnumerable<(string Group, string Label, string Command)> catalog = host.RibbonButtons
                    .Select(b => (b.Panel, b.Text, b.CommandName));
                var vm = new ShortcutsViewModel(catalog, ToolShortcuts.Current.Clone(), ToolShortcuts.AcadAliases());
                var dialog = new ShortcutsDialog(vm);
                if (AcApp.ShowModalWindow(dialog) != true)
                {
                    return;
                }

                string problem = ToolShortcuts.Save(vm.Build());
                doc.Editor.WriteMessage(problem.Length == 0
                    ? "\nTP-Arch: đã lưu phím tắt."
                    : "\nTP-Arch: đã lưu phím trong lúc vẽ; gõ tắt chưa dùng được — " + problem);
            }
            catch (System.Exception ex)
            {
                host.Logger.Error("Lỗi bảng phím tắt.", ex);
                doc.Editor.WriteMessage($"\nTP-Arch: lỗi bảng phím tắt — {ex.Message}");
            }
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
