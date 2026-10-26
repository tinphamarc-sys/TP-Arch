using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Partner.Commands.TableSyncCommands))]

namespace TPArch.Module.Partner.Commands
{
    /// <summary>
    /// TPA_TABLE_SYNC — đưa bảng thống kê / danh mục (AutoCAD Table, ADR-0011 I7d) về đúng dữ liệu sau khi người dùng sửa bằng lệnh AutoCAD: sửa
    /// tiêu đề → tiêu đề riêng; ô tên phòng / tên bản vẽ → mô hình; ô số liệu tool tự tính → vẽ lại theo mô hình + báo; dời / COPY → vân tay mới
    /// (bản sao = bảng mới). Gõ tay = mọi bảng; TPA_TABLE_SYNC_AUTO = bộ theo dõi gửi, chỉ bảng vừa sửa trong phiên. Mỗi bảng một giao dịch:
    /// lỗi (vd. tên để trống) → bảng đó về như cũ + báo.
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

            foreach (string message in messages.Distinct())
            {
                ed.WriteMessage("\nTP-Arch: bảng — " + message.TrimEnd('.') + ".");
            }
        }

        /// <summary>Một bảng, một giao dịch: áp sửa rồi vẽ lại; lỗi → hủy giao dịch, vẽ lại bảng theo dữ liệu (về như cũ).</summary>
        private static void SyncOne(Database db, ObjectId id, List<string> messages)
        {
            var notes = new List<string>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                try
                {
                    if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference table)
                    {
                        BimFingerprint? stored = Fingerprints.Read(tr, table);
                        List<FieldChange> fields = stored is null
                            ? new List<FieldChange>()
                            : ChangeScanner.Diff(stored, Fingerprints.Capture(tr, table, stored.BimId, stored.Kind));
                        ToolTables.ApplyEdits(tr, db, table, fields, stored?.Attributes, notes);
                    }

                    tr.Commit();
                    messages.AddRange(notes);
                    return;
                }
                catch (System.ArgumentException ex)
                {
                    tr.Abort();
                    messages.Add(ex.Message.TrimEnd('.') + " — trả về như cũ");
                }
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference table)
                {
                    ToolTables.SourceOf(tr, table)?.Redraw(tr, db, table);
                }

                tr.Commit();
            }
        }
    }
}
