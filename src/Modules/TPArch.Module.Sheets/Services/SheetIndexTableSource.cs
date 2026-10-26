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
    /// đổi tên khung có số hiệu ở cùng dòng (khung tên, mọi danh mục vẽ lại theo); STT / số hiệu (tool tự đánh), khổ, tỷ lệ → ghi chú.
    /// </summary>
    internal sealed class SheetIndexTableSource : IToolTableSource
    {
        public string Kind => BimKinds.SheetIndex;

        public bool Handles(DataEnvelope? envelope) => SheetStorage.IsIndex(envelope);

        public void Redraw(Transaction tr, Database db, BlockReference table)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(tr, table);
            if (!Handles(envelope))
            {
                return;
            }

            List<SheetFrame> frames = SheetsCommands.Collect(tr, db).Sheets.Select(s => s.Frame).ToList();
            SheetsCommands.Renderer(tr, db).UpdateIndex(table, SheetRules.Ordered(frames), SheetStorage.Indexes.Unwrap(envelope!));
        }

        public int ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes)
        {
            var renames = new Dictionary<string, string>(StringComparer.Ordinal); // số hiệu → tên mới
            foreach (TableCellEdit cell in cells)
            {
                if (!string.Equals(cell.ColumnKey, SheetRules.IndexNameColumn, StringComparison.OrdinalIgnoreCase))
                {
                    notes.Add($"ô {cell.ColumnKey} dòng {cell.Row} (\"{cell.Before}\" → \"{cell.After}\"): số hiệu, khổ, tỷ lệ do khung bản vẽ quyết định — "
                        + "đổi ở khung (tab Xuất bản)");
                    continue;
                }

                string name = cell.After.Trim();
                if (name.Length == 0)
                {
                    throw new ArgumentException($"Tên bản vẽ dòng {cell.Row} không được để trống.");
                }

                string number = cell.Value(SheetRules.IndexNumberColumn);
                if (number.Length == 0)
                {
                    notes.Add($"ô tên bản vẽ dòng {cell.Row}: không có số hiệu để tìm khung — sửa tên ở khung tên");
                    continue;
                }

                renames[number] = name;
            }

            if (renames.Count == 0)
            {
                return 0;
            }

            int applied = 0;
            SheetsCommands.Rewrite(tr, db, frames =>
            {
                foreach (KeyValuePair<string, string> rename in renames)
                {
                    SheetFrame? frame = frames.FirstOrDefault(f => string.Equals(f.Number, rename.Key, StringComparison.OrdinalIgnoreCase));
                    if (frame is null)
                    {
                        notes.Add($"không còn khung số hiệu {rename.Key} — sửa tên ở khung tên");
                    }
                    else if (!string.Equals(frame.Name, rename.Value, StringComparison.Ordinal))
                    {
                        frame.Name = rename.Value;
                        applied++;
                    }
                }

                return applied > 0 ? 0 : -1;
            }, new HashSet<long> { table.Handle.Value });
            return applied;
        }
    }
}
