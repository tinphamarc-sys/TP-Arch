using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Bộ dữ liệu chung file tổng + xref (spec <c>docs/specs/project/project-share.md</c>): <c>TPA_SHARE_ASSIGN</c> gán / lập bộ (câu 4), <c>TPA_SHARE_APPLY</c> ghi các cập nhật đang
    /// báo khi người dùng bấm icon Đồng bộ. Người dùng 03/12: đồng bộ CHỈ ghi thông số vào tool — tuyệt đối không vẽ lại, không chặn, không hoàn tác thao tác của người dùng; muốn
    /// bản vẽ theo thông số mới thì người dùng tự bấm ⟳. Mỗi lệnh một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.ShareApply, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ShareApplyCommand()
        {
            Run("cập nhật thông tin dự án", (doc, ed, service) =>
            {
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return;
                }

                (ShareFile self, _, SharePlan plan) = ProjectShareStore.Evaluate(doc);
                List<ShareTake> takes = plan.Pending.Concat(plan.Quiet).ToList();
                if (takes.Count == 0)
                {
                    TPArch.UI.Feedback.Toasts.Info("Thông tin dự án đã cập nhật", "share");
                    return;
                }

                Database db = doc.Database;
                db.Run(tr => ProjectShareStore.Write(tr, db, self, takes, null, DateTime.UtcNow));
                ProjectShareStore.Forget(doc);
                AfterShareWritten(service);
                foreach (string line in takes.SelectMany(t => t.Lines).Distinct())
                {
                    ed.WriteMessage("\n  - " + line);
                }

                string from = string.Join(", ", takes.Select(t => t.From.Name).Distinct());
                ed.WriteMessage($"\nTP-Arch: đã ghi thông tin dự án từ {from} — bản vẽ giữ nguyên (muốn vẽ lại theo thông tin mới: bấm ⟳).");
                TPArch.UI.Feedback.Toasts.Success("Đã cập nhật thông tin dự án — bản vẽ giữ nguyên", "share");
            });
        }

        [CommandMethod(ProjectCommandNames.ShareAssign, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ShareAssignCommand()
        {
            Run("gán bộ dữ liệu dự án", (doc, ed, service) =>
            {
                string choice = ShareUiState.Choice;
                ShareUiState.Choice = string.Empty;
                if (choice.Length == 0)
                {
                    return;
                }

                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return;
                }

                Database db = doc.Database;
                ShareFile self = ProjectShareStore.ReadDocument(doc);
                if (choice == ShareUiState.NewSet)
                {
                    db.Run(tr => EnvelopeStore.WriteNamed(tr, db, ProjectShareStorage.Key,
                        ProjectShareStorage.Serializer.Wrap(ProjectShareRules.Create(self.Name, self.Records, DateTime.UtcNow))));
                    ProjectShareStore.Forget(doc);
                    ed.WriteMessage($"\nTP-Arch: đã lập bộ dữ liệu dự án từ {self.Name} — mở xref / file khác cạnh file này rồi bấm icon Đồng bộ ở file đó để nhận bộ.");
                    TPArch.UI.Feedback.Toasts.Success("Đã lập bộ dữ liệu dự án từ " + self.Name, "share");
                    return;
                }

                ShareFile? source = ProjectShareStore.OpenDocuments(doc).FirstOrDefault(o => o.Share != null && ProjectShareRules.GroupKey(o) == choice);
                if (source?.Share is null)
                {
                    ed.WriteMessage("\nTP-Arch: tab có bộ đó đã đóng hoặc bộ vừa đổi — bấm lại icon Đồng bộ rồi chọn.");
                    return;
                }

                // Câu 4 + người dùng 03/12: nhận mục file này CHƯA CÓ (+ kiểu gộp theo mã); mục đã có giữ nguyên — khác nhau thì icon báo ở bên cũ hơn, bấm mới ghi. Không vẽ lại.
                List<ShareTake> takes = ProjectShareRules.JoinTakes(self, source);
                ProjectShare joined = ProjectShareStore.JoinFrom(self.Path, source);
                db.Run(tr => ProjectShareStore.Write(tr, db, self, takes, joined, self.ChangedUtc));
                ProjectShareStore.Forget(doc);
                AfterShareWritten(service);
                string main = source.Share.MainName.Length > 0 ? source.Share.MainName : source.Name;
                ed.WriteMessage($"\nTP-Arch: đã vào bộ dữ liệu dự án của {main} ({takes.Count} mục mới) — bản vẽ giữ nguyên.");
                TPArch.UI.Feedback.Toasts.Success("Đã vào bộ dữ liệu dự án của " + main, "share");
            });
        }

        /// <summary>Palette, kho kiểu, tầng đang vẽ nạp lại theo dữ liệu vừa ghi (như nạp hồ sơ dự án).</summary>
        private static void AfterShareWritten(ProjectService service)
        {
            service.RaiseChanged();
            ProjectRuntime.Settings?.RaiseChanged();
        }
    }
}
