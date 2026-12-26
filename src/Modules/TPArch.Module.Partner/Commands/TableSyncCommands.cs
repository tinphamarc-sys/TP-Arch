using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Sheets;
using TPArch.Module.Partner.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Partner.Commands.TableSyncCommands))]

namespace TPArch.Module.Partner.Commands
{
    /// <summary>
    /// TPA_TABLE_SYNC — sau khi người dùng sửa bảng thống kê / danh mục (AutoCAD Table, ADR-0011 I7d) bằng lệnh AutoCAD: ô tên phòng / tên bản vẽ → đổi mô hình; mọi
    /// chữ khác, hàng, cột thêm bớt → bảng giữ đúng như vậy (AGENTS mục 37), các ô còn lại vẫn theo mô hình; dời / COPY → vân tay mới (bản sao = bảng mới). Gõ
    /// tay = mọi bảng; TPA_TABLE_SYNC_AUTO = bộ theo dõi gửi, chỉ bảng vừa sửa trong phiên. Mỗi bảng một giao dịch.
    /// </summary>
    public sealed class TableSyncCommands
    {
        [CommandMethod(PartnerCommandNames.TableSync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncTables() => Run(null);

        [CommandMethod(PartnerCommandNames.TableSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncTablesAuto()
        {
            Database? db = AcApp.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, PartnerCommandNames.TableSyncAuto);
            if (scope != null)
            {
                Run(scope);
            }
        }

        /// <summary>Người dùng bấm ở mini panel của bảng: ẩn / hiện hàng, cột, lấy lại chữ của tool.</summary>
        [CommandMethod(PartnerCommandNames.TableQuickEdit, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void QuickEdit()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            TablePanelHost? panel = PartnerRuntime.TablePanel;
            long handle = panel?.Handle ?? 0;
            if (doc is null || !(panel?.TakePending(doc) is TableChange change) || !doc.Database.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return;
            }

            var notes = new List<string>();
            try
            {
                doc.Database.Run(tr =>
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is BlockReference table)
                    {
                        ToolTables.Change(tr, doc.Database, table, change, notes);
                    }
                });
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi sửa bảng từ mini panel.", ex);
                notes.Add($"không sửa được bảng ({ex.Message})");
            }

            Print(doc.Editor, notes);
        }

        private static void Run(HashSet<long>? scope)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            Database db = doc.Database;
            var messages = new List<string>();
            try
            {
                List<ObjectId> tables;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    tables = ToolTables.Tables(tr, db, scope).Where(t => t.Changed).Select(t => t.Table.ObjectId).ToList();
                    tr.Commit();
                }

                foreach (ObjectId id in tables)
                {
                    SyncOne(db, id, messages);
                }

                if (scope is null)
                {
                    ed.WriteMessage(tables.Count == 0 ? "\nTP-Arch: không có bảng nào cần đồng bộ." : $"\nTP-Arch: đã đồng bộ {tables.Count} bảng.");
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi đồng bộ bảng thống kê / danh mục.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi đồng bộ bảng — {ex.Message}");
            }

            Print(ed, messages);
        }

        private static void Print(Editor ed, IEnumerable<string> messages)
        {
            foreach (string message in messages.Distinct())
            {
                ed.WriteMessage("\nTP-Arch: bảng — " + message.TrimEnd('.') + ".");
            }
        }

        /// <summary>Một bảng, một giao dịch: lỗi ở bảng này thì nó còn nguyên như người dùng để, các bảng khác vẫn chạy tiếp.</summary>
        private static void SyncOne(Database db, ObjectId id, List<string> messages)
        {
            var notes = new List<string>();
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference table)
                    {
                        ToolTables.Sync(tr, db, table, notes);
                    }

                    tr.Commit();
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi đồng bộ một bảng thống kê / danh mục.", ex);
                notes.Add($"lỗi khi cập nhật một bảng ({ex.Message}), tool giữ nguyên bảng đó");
            }

            messages.AddRange(notes);
        }
    }
}
