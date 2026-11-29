using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Interop;
using TPArch.Module.Partner.Services;
using TPArch.Module.Partner.ViewModels;
using TPArch.Module.Partner.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using TPArch.Cad.AutoCAD;

[assembly: CommandClass(typeof(TPArch.Module.Partner.Commands.PartnerCommands))]

namespace TPArch.Module.Partner.Commands
{
    /// <summary>
    /// TPA_PARTNER_SCAN — chọn file / thư mục đối tác gửi lại, quét (so 3 chiều) rồi mở bảng thay đổi; TPA_PARTNER_CHANGES — mở lại bảng của lần
    /// quét gần nhất; TPA_PARTNER_SCAN_SELF — quét chính file đang mở (file đối tác mở thẳng). Bảng đóng với hành động Áp / Zoom → lệnh làm rồi mở lại bảng (một lệnh = một bước UNDO). Spec docs/specs/interop/README.md.
    /// </summary>
    public sealed class PartnerCommands
    {
        [CommandMethod(PartnerCommandNames.Scan)]
        public void Scan()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            PartnerState? state = PartnerRuntime.State;
            if (doc is null || state is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                List<string>? files = PickFiles(ed);
                if (files is null)
                {
                    return;
                }

                state.Results.Clear();
                foreach (string file in files)
                {
                    if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(doc.Name), StringComparison.OrdinalIgnoreCase))
                    {
                        ed.WriteMessage($"\nTP-Arch: bỏ qua {Path.GetFileName(file)} — đây là file đang mở (muốn xem thay đổi trong chính file này: bấm \"Quét file đang mở\").");
                        continue;
                    }

                    PartnerScanResult result = PartnerScanner.Scan(file, doc.Database);
                    state.Results.Add(result);
                }

                ed.WriteMessage("\nTP-Arch: " + state.ScanSummary.Replace("\n", "\nTP-Arch: "));
                state.RaiseChanged();
                if (state.Results.Any(r => r.Changes.Count > 0))
                {
                    ShowChanges(doc, state);
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi quét file đối tác.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi quét file đối tác — {ex.Message}");
            }
        }

        [CommandMethod(PartnerCommandNames.ScanSelf)]
        public void ScanSelf()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            PartnerState? state = PartnerRuntime.State;
            if (doc is null || state is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                state.Results.Clear();
                PartnerScanResult result = PartnerScanner.ScanSelf(doc.Database, doc.Name);
                state.Results.Add(result);
                ed.WriteMessage("\nTP-Arch: " + state.ScanSummary.Replace("\n", "\nTP-Arch: "));
                if (!result.HasIndex)
                {
                    ed.WriteMessage("\nTP-Arch: file chưa có mục lục (chưa lưu bằng TP-Arch bản mới) — chỉ thấy thứ bị dời / sửa / chép, chưa thấy thứ bị xóa.");
                }

                state.RaiseChanged();
                if (result.Changes.Count > 0)
                {
                    ShowChanges(doc, state);
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi quét file đang mở.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi quét file đang mở — {ex.Message}");
            }
        }

        [CommandMethod(PartnerCommandNames.Changes)]
        public void Changes()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            PartnerState? state = PartnerRuntime.State;
            if (doc is null || state is null)
            {
                return;
            }

            if (!state.HasScan)
            {
                doc.Editor.WriteMessage("\nTP-Arch: chưa quét file đối tác nào — bấm \"Quét file đối tác…\" trước.");
                return;
            }

            try
            {
                ShowChanges(doc, state);
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi bảng thay đổi của đối tác.", ex);
                doc.Editor.WriteMessage($"\nTP-Arch: lỗi bảng thay đổi — {ex.Message}");
            }
        }

        /// <summary>Bảng thay đổi: lặp mở bảng → áp / zoom → mở lại, tới khi người dùng Đóng.</summary>
        private static void ShowChanges(Document doc, PartnerState state)
        {
            Editor ed = doc.Editor;
            while (true)
            {
                var viewModel = new PartnerChangesViewModel(state.Results.SelectMany(r => r.Changes), state.ScanSummary);
                AcApp.ShowModalWindow(new PartnerChangesDialog(viewModel));
                switch (viewModel.Action)
                {
                    case PartnerDialogAction.Apply:
                        PartnerApplyRunner.Apply(doc.Database, viewModel.Chosen, (message, ex) => PartnerRuntime.Logger?.Error(message, ex));
                        int done = viewModel.Chosen.Count(c => ApplyStatuses.IsDone(c.ApplyStatus));
                        int failed = viewModel.Chosen.Count - done;
                        ed.WriteMessage($"\nTP-Arch: đã áp {done} thay đổi" + (failed > 0 ? $", {failed} không áp được (xem cột Trạng thái / Ghi chú)." : "."));
                        if (failed > 0)
                        {
                            TPArch.UI.Feedback.Toasts.Warning($"Đã áp {done} thay đổi, {failed} không áp được");
                        }
                        else
                        {
                            TPArch.UI.Feedback.Toasts.Success($"Đã áp {done} thay đổi của đối tác");
                        }
                        state.RaiseChanged();
                        continue;
                    case PartnerDialogAction.Zoom:
                        if (!ZoomHelper.ZoomTo(ed, doc.Database, viewModel.ZoomHandle))
                        {
                            ed.WriteMessage("\nTP-Arch: không tìm thấy đối tượng này trong file của bạn.");
                        }

                        var back = new PromptKeywordOptions("\nEnter để mở lại bảng thay đổi") { AllowNone = true };
                        back.Keywords.AddKey("Back", "B", "Mở lại bảng");
                        PromptResult answer = ed.GetKeywords(back);
                        if (answer.Status == PromptStatus.Cancel)
                        {
                            return;
                        }

                        continue;
                    default:
                        return;
                }
            }
        }

        /// <summary>Chọn file đối tác; thư mục có nhiều DWG → hỏi quét cả thư mục. Hủy → null.</summary>
        private static List<string>? PickFiles(Editor ed)
        {
            var open = new PromptOpenFileOptions("\nChọn file đối tác gửi lại")
            {
                Filter = "Bản vẽ AutoCAD (*.dwg)|*.dwg",
                DialogCaption = "TP-Arch — chọn file đối tác gửi lại",
            };
            PromptFileNameResult picked = ed.GetFileNameForOpen(open);
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            var files = new List<string> { picked.StringResult };
            string folder = Path.GetDirectoryName(picked.StringResult) ?? string.Empty;
            string[] siblings = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.dwg") : Array.Empty<string>();
            if (siblings.Length <= 1)
            {
                return files;
            }

            var scope = new PromptKeywordOptions($"\nThư mục có {siblings.Length} file DWG — quét") { AppendKeywordsToMessage = true };
            scope.Keywords.AddKey("File", "F", "Chỉ file này");
            scope.Keywords.AddKey("Folder", "T", "Cả thư mục");
            scope.Keywords.Default = "File";
            PromptResult answer = ed.GetKeywords(scope);
            if (answer.Status != PromptStatus.OK)
            {
                return null;
            }

            return answer.StringResult == "Folder" ? siblings.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList() : files;
        }
    }
}
