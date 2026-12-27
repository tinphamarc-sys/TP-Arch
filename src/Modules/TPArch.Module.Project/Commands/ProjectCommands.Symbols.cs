using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_SYMBOL_SYNC — đưa dữ liệu ký hiệu cos / tên bản vẽ / khung nhìn / lưới trục theo block người dùng sửa bằng lệnh AutoCAD (ADR-0011 I7): gõ tay = cả Model;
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

        /// <summary>
        /// TPA_VIEW_FOLLOW_AUTO — tool tự gửi sau mọi lệnh đồng bộ khi người dùng vừa sửa đường cắt, vùng trích, khung hình (<see cref="EditSync.RegisterLast"/>): chỉ vẽ lại đúng hình của
        /// nó, không phải ⟳ cả bản vẽ.
        /// </summary>
        [CommandMethod(ProjectCommandNames.ViewFollowAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void FollowViewSymbols()
        {
            Run("vẽ lại mặt cắt, trích đoạn", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                ViewFollowBook book = ViewFrameSync.Notes(db);
                var messages = new List<string>();
                try
                {
                    ViewUpdater.Prepare(db, project, messages);
                    db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        ViewFrameSync.Run(tr, db, renderer, book.Handles.ToList(), book.All, messages);
                        messages.AddRange(renderer.Warnings);
                    });
                }
                finally
                {
                    book.Clear(); // lỗi thì bấm ⟳, không tự gửi lại mãi
                }

                foreach (string message in messages.Distinct().Where(book.Told.Add))
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }
            });
        }

        private static void RunSymbolSync(HashSet<long>? scope)
        {
            Run("đồng bộ ký hiệu", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                var prepare = new List<string>();
                ViewUpdater.Prepare(db, project, prepare); // đổi tên trục → khung nhìn vẽ lại (block cos tự vẽ cần có sẵn)
                var renames = new List<(string Old, string New)>();
                GridAxisApplyOutcome? axes = null;
                List<string> messages = db.Run(tr =>
                {
                    List<string> result = SymbolEditSync.Sync(tr, db, settings, project, scope, out List<(string Old, string New)> renamed,
                        out GridAxisApplyOutcome axisOutcome);
                    renames.AddRange(renamed);
                    axes = axisOutcome;
                    return result;
                });
                DeploySheetSync.Sync(db); // đổi lưới → bộ triển khai vẽ lại → khung tên đi theo (B6)
                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }

                if (axes?.Shared is GridSystem shared)
                {
                    if (axes.Follow)
                    {
                        FollowAxisEdits(doc, ed, axes.Before, shared); // dời từng trục = đổi nhịp → cấu kiện đi theo (G6); lật / phóng cả lưới: cấu kiện đứng yên (26/11)
                    }

                    if (service.Pending != null)
                    {
                        service.Pending.Grid = shared.Clone();
                    }
                }

                if (renames.Count > 0)
                {
                    GridSync.RenamePending(renames); // giao dịch đã xong → bản nháp tab nhận tên trục mới
                }

                if (renames.Count > 0 || axes?.Any == true)
                {
                    service.RaiseChanged();
                }
            });
        }

        /// <summary>
        /// Sửa block trục bằng lệnh AutoCAD (MOVE / ERASE / COPY) đổi lưới chung → cấu kiện gắn lưới đi theo NGAY (không hỏi: lệnh đồng bộ chạy tự động sau
        /// lệnh AutoCAD, UNDO lùi được cả hai). Lưới tắt "cấu kiện đi theo" → bỏ qua.
        /// </summary>
        private static void FollowAxisEdits(Document doc, Editor ed, List<PlacedGrid> before, GridSystem shared)
        {
            if (!shared.FollowComponents || before.Count == 0 || GridFollowers.All.Count == 0)
            {
                return;
            }

            var context = new GridFollowContext(before, shared);
            var warnings = new List<string>();
            var moved = new List<GridFollowCount>();
            foreach (IGridFollower follower in GridFollowers.All)
            {
                moved.AddRange(follower.Apply(doc, context, warnings));
            }

            string summary = GridFollowers.Summary(moved);
            if (summary.Length > 0)
            {
                ed.WriteMessage($"\nTP-Arch: cấu kiện đi theo lưới — {summary}.");
            }

            PrintWarnings(ed, warnings);
        }
    }
}
