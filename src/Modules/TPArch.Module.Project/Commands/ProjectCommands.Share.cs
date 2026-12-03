using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Bộ dữ liệu chung file tổng + xref (spec <c>docs/specs/project/project-share.md</c>): <c>TPA_SHARE_ASSIGN</c> gán / lập bộ (câu 4), <c>TPA_SHARE_APPLY</c> áp thay đổi đang chờ
    /// khi người dùng bấm icon (câu 2a), <c>TPA_SHARE_SYNC</c> lấy ngầm thiết lập chưa đụng bản vẽ (câu 2b). Mỗi lệnh một bước UNDO; vẽ lại đi qua lệnh có sẵn (⟳, áp kiểu).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.ShareSync, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void ShareSyncCommand()
        {
            Run("đồng bộ thiết lập dự án", (doc, ed, service) =>
            {
                (ShareFile self, _, SharePlan plan) = ProjectShareStore.Evaluate(doc);
                if (self.Share is null || plan.Quiet.Count == 0)
                {
                    return;
                }

                Database db = doc.Database;
                List<string> written = db.Run(tr => ProjectShareStore.Write(tr, db, self, plan.Quiet, null));
                AfterShareWritten(service);
                string from = string.Join(", ", plan.Quiet.Select(t => t.From.Name).Distinct());
                TPArch.UI.Feedback.Toasts.Info("Đã đồng bộ " + string.Join(", ", written) + " từ " + from, "share");
            });
        }

        [CommandMethod(ProjectCommandNames.ShareApply, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ShareApplyCommand()
        {
            Run("cập nhật theo bộ dữ liệu dự án", (doc, ed, service) =>
            {
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return;
                }

                (ShareFile self, _, SharePlan plan) = ProjectShareStore.Evaluate(doc);
                if (self.Share is null || plan.Empty)
                {
                    TPArch.UI.Feedback.Toasts.Info("Bản vẽ đã cùng bộ dữ liệu dự án", "share");
                    return;
                }

                List<ShareTake> takes = plan.Pending.Concat(plan.Quiet).ToList();
                Database db = doc.Database;
                db.Run(tr => ProjectShareStore.Write(tr, db, self, takes, null));
                AfterShareWritten(service);
                foreach (string line in takes.SelectMany(t => t.Lines).Distinct())
                {
                    ed.WriteMessage("\n  - " + line);
                }

                ed.WriteMessage($"\nTP-Arch: đã cập nhật theo bộ dữ liệu dự án ({string.Join(", ", takes.Select(t => t.From.Name).Distinct())}).");
                Redraw(doc, takes.Select(t => t.Section), everything: false);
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

                // Câu 4: chép NGUYÊN bộ của file đã chọn (người dùng vừa bấm chọn = đồng ý đổi bản vẽ theo bộ).
                List<ShareTake> takes = ProjectShareStore.AllFrom(self, source);
                ProjectShare joined = ProjectShareStore.JoinFrom(self.Path, source);
                db.Run(tr => ProjectShareStore.Write(tr, db, self, takes, joined));
                AfterShareWritten(service);
                ed.WriteMessage($"\nTP-Arch: đã nhận bộ dữ liệu dự án của {source.Share.MainName} ({takes.Count} mục).");
                TPArch.UI.Feedback.Toasts.Success("Đã nhận bộ dữ liệu dự án của " + (source.Share.MainName.Length > 0 ? source.Share.MainName : source.Name), "share");
                Redraw(doc, takes.Select(t => t.Section), everything: takes.Count > 0);
            });
        }

        /// <summary>Palette, kho kiểu, tầng đang vẽ nạp lại theo dữ liệu vừa ghi (như nạp hồ sơ dự án).</summary>
        private static void AfterShareWritten(ProjectService service)
        {
            service.RaiseChanged();
            ProjectRuntime.Settings?.RaiseChanged();
        }

        /// <summary>
        /// Vẽ lại phần đổi bằng lệnh có sẵn, gửi nối tiếp (Ctrl+Z một lần lùi cả): kiểu tường / cửa → áp kiểu cho tường; tầng, lưới, mã dự án, kiểu cột / dầm / sàn → ⟳ Cập nhật tất
        /// cả. Chỉ thiết lập ngầm → không vẽ lại.
        /// </summary>
        private static void Redraw(Document doc, IEnumerable<string> sections, bool everything)
        {
            var set = new HashSet<string>(sections, StringComparer.Ordinal);
            if (set.Contains(WallTypeStorage.Key) || set.Contains(DoorTypeStorage.Key))
            {
                EditSync.SendFollowUp(doc, TpaCommandNames.WallTypesSync);
            }

            bool model = everything || set.Contains(ProjectShareRules.Levels) || set.Contains(ProjectShareRules.Grid) || set.Contains(ProjectShareRules.Info)
                || set.Contains(ColumnTypeStorage.Key) || set.Contains(BeamTypeStorage.Key) || set.Contains(SlabTypeStorage.Key);
            if (model)
            {
                foreach (string command in TpaCommandNames.RefreshAll)
                {
                    EditSync.SendFollowUp(doc, command);
                }
            }
        }
    }
}
