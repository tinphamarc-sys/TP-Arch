using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Commands;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Nguồn bảng DANH MỤC BẢN VẼ (ADR-0011 I7d) cho đồng bộ trong phiên + bộ áp đối tác dùng chung (<see cref="ToolTables"/>): sửa ô TÊN BẢN VẼ →
    /// đổi tên khung của dòng đó (khung tên, mọi danh mục vẽ lại theo); STT / số hiệu (tool tự đánh), khổ, tỷ lệ: bảng giữ chữ người dùng gõ.
    /// </summary>
    internal sealed class SheetIndexTableSource : IToolTableSource
    {
        public string Kind => BimKinds.SheetIndex;

        public bool Handles(DataEnvelope? envelope) => SheetStorage.IsIndex(envelope);

        public TableSpec? Content(Transaction tr, Database db, BlockReference table)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(tr, table);
            return Handles(envelope) ? SheetRules.IndexTable(SheetsCommands.Collect(tr, db).Sheets.Select(s => s.Frame), SheetStorage.Indexes.Unwrap(envelope!).Scale) : null;
        }

        public IReadOnlyList<TableCellEdit> ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes)
        {
            var taken = new List<TableCellEdit>();
            List<TableCellEdit> names = cells.Where(c => string.Equals(c.ColumnKey, SheetRules.IndexNameColumn, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (TableCellEdit empty in names.Where(c => c.After.Trim().Length == 0))
            {
                notes.Add($"khung {empty.Value(SheetRules.IndexNumberColumn)} vẫn tên \"{empty.Before}\" (tên bản vẽ không được để trống)");
            }

            names.RemoveAll(c => c.After.Trim().Length == 0);
            if (names.Count == 0)
            {
                return taken;
            }

            SheetsCommands.Rewrite(tr, db, frames =>
            {
                bool changed = false;
                foreach (TableCellEdit cell in names)
                {
                    if (!(Find(frames, cell) is SheetFrame frame))
                    {
                        notes.Add($"không còn khung số hiệu {cell.Value(SheetRules.IndexNumberColumn)} — sửa tên ở khung tên");
                        continue;
                    }

                    taken.Add(cell);
                    changed |= frame.Name != cell.After.Trim();
                    frame.Name = cell.After.Trim();
                }

                return changed ? 0 : -1;
            }, new HashSet<long> { table.Handle.Value });
            return taken;
        }

        /// <summary>Khung của dòng: theo khóa dòng; sửa đọc từ file đối tác không có khóa → theo số hiệu cùng dòng.</summary>
        private static SheetFrame? Find(IReadOnlyList<SheetFrame> frames, TableCellEdit cell)
        {
            string number = cell.Value(SheetRules.IndexNumberColumn);
            return cell.RowKey.Length > 0 ? frames.FirstOrDefault(f => SheetRules.IndexKey(f) == cell.RowKey)
                : number.Length > 0 ? frames.FirstOrDefault(f => string.Equals(f.Number, number, StringComparison.OrdinalIgnoreCase))
                : null;
        }
    }
}
