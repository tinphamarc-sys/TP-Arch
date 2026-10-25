using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Interop;
using TPArch.Module.Partner.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Partner.Commands.PartnerCommands))]

namespace TPArch.Module.Partner.Commands
{
    /// <summary>TPA_PARTNER_SCAN — quét file đối tác gửi lại (spec docs/specs/interop/README.md, Q4). I1: in kết quả ra dòng lệnh.</summary>
    public sealed class PartnerCommands
    {
        /// <summary>Số dòng thay đổi in ra mỗi file (nhiều hơn → tab I2).</summary>
        private const int MaxLines = 40;

        [CommandMethod(PartnerCommandNames.Scan)]
        public void Scan()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                var open = new PromptOpenFileOptions("\nChọn file đối tác gửi lại")
                {
                    Filter = "Bản vẽ AutoCAD (*.dwg)|*.dwg",
                    DialogCaption = "TP-Arch — chọn file đối tác gửi lại",
                };
                PromptFileNameResult picked = ed.GetFileNameForOpen(open);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                List<string> files = new List<string> { picked.StringResult };
                string folder = Path.GetDirectoryName(picked.StringResult) ?? string.Empty;
                string[] siblings = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.dwg") : Array.Empty<string>();
                if (siblings.Length > 1)
                {
                    var scope = new PromptKeywordOptions($"\nThư mục có {siblings.Length} file DWG — quét")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    scope.Keywords.Add("File", "File", "chỉ File này");
                    scope.Keywords.Add("Folder", "Thumuc", "cả Thư mục");
                    scope.Keywords.Default = "File";
                    PromptResult answer = ed.GetKeywords(scope);
                    if (answer.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    if (answer.StringResult == "Folder")
                    {
                        files = siblings.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
                    }
                }

                PartnerRuntime.LastScan.Clear();
                foreach (string file in files)
                {
                    if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(doc.Name), StringComparison.OrdinalIgnoreCase))
                    {
                        ed.WriteMessage($"\nTP-Arch: bỏ qua {Path.GetFileName(file)} — đây là file đang mở (chọn file đối tác gửi lại).");
                        continue;
                    }

                    PartnerScanResult result = PartnerScanner.Scan(file, doc.Database);
                    PartnerRuntime.LastScan.Add(result);
                    Print(ed, result);
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi quét file đối tác.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi quét file đối tác — {ex.Message}");
            }
        }

        private static void Print(Editor ed, PartnerScanResult result)
        {
            string name = Path.GetFileName(result.File);
            if (result.Error.Length > 0)
            {
                ed.WriteMessage($"\nTP-Arch: không đọc được {name} — {result.Error}");
                return;
            }

            if (result.Changes.Count == 0)
            {
                ed.WriteMessage($"\nTP-Arch: {name} — không thấy thay đổi nào so với file đang mở.");
            }
            else
            {
                ed.WriteMessage($"\nTP-Arch: {name} — {result.Changes.Count} thay đổi ({result.Applicable} áp được, {result.Conflicts} xung đột):");
                foreach (PartnerChange change in result.Changes.Take(MaxLines))
                {
                    ed.WriteMessage("\n  " + (change.Conflict ? "⚠ " : "• ") + change.Summary
                        + (change.Conflict ? "  → " + change.ConflictReason : string.Empty));
                }

                if (result.Changes.Count > MaxLines)
                {
                    ed.WriteMessage($"\n  … và {result.Changes.Count - MaxLines} thay đổi khác.");
                }
            }

            ed.WriteMessage(result.HasIndex
                ? $"\n  (Mục lục lúc gửi: {result.IndexSavedAt}.)"
                : "\n  (File không có mục lục — lưu lần cuối bằng tool chưa có module Đối tác: chưa phát hiện được đối tượng bị xóa.)");
        }
    }
}
