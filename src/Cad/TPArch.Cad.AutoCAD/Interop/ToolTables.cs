using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Nguồn của một loại bảng (thống kê tường / cửa, cấu kiện, phòng, nội thất, danh mục bản vẽ): module vẽ loại bảng đó cài và đăng ký ở
    /// <c>Initialize</c> (<see cref="ToolTables.Register"/>). Đồng bộ trong phiên + bộ áp đối tác (dùng chung, lớp Cad) gọi qua đây.
    /// </summary>
    public interface IToolTableSource
    {
        /// <summary><see cref="BimKinds.Schedule"/> hoặc <see cref="BimKinds.SheetIndex"/>.</summary>
        string Kind { get; }

        /// <summary>Dữ liệu (TPA_DATA) này là bảng của nguồn này.</summary>
        bool Handles(DataEnvelope? envelope);

        /// <summary>Nội dung của bảng theo mô hình lúc này (chưa kể chữ người dùng gõ). null = không đọc được dữ liệu của bảng.</summary>
        TableSpec? Content(Transaction tr, Database db, BlockReference table);

        /// <summary>
        /// Người dùng / đối tác gõ vào các ô dữ liệu này (đã bỏ tiêu đề, đầu cột, dòng tổng): ô nào mô hình hiểu được (tên phòng, tên bản vẽ…) thì đổi mô hình và trả ô đó
        /// về; ô còn lại bảng tự giữ chữ. Chữ mô hình không nhận (vd. tên để trống) → nói lý do vào <paramref name="notes"/>, không ném lỗi. Không vẽ lại
        /// <paramref name="table"/> ở đây: nơi gọi vẽ sau.
        /// </summary>
        IReadOnlyList<TableCellEdit> ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes);
    }

    /// <summary>
    /// Bảng của tool = đối tượng AutoCAD <see cref="Table"/> (ADR-0011 I7d, spec interop "Ghi chú I7d"): đối tác bấm đúp sửa ô được; dữ liệu bảng
    /// (TPA_DATA) + sổ những gì tool đã ghi (<see cref="TableObjects.OverrideKey"/>, <see cref="TableMemory"/>) + vân tay (mỗi ô là một "thuộc tính",
    /// <see cref="Fingerprints.Capture"/>) nằm trên chính Table. Vẽ lại = chỉ sửa hàng, cột, ô thật sự đổi; thứ người dùng sửa tay để nguyên. Bảng vẽ trước I7d
    /// (block ẩn danh *U) được thay bằng Table cùng chỗ ở lần vẽ lại đầu tiên.
    /// </summary>
    public static class ToolTables
    {
        private static readonly List<IToolTableSource> Sources = new List<IToolTableSource>();

        public static void Register(IToolTableSource source)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            lock (Sources)
            {
                Sources.RemoveAll(s => s.GetType() == source.GetType());
                Sources.Add(source);
            }
        }

        /// <summary>Nguồn của bảng <paramref name="obj"/> (theo TPA_DATA); null = không phải bảng của tool.</summary>
        public static IToolTableSource? SourceOf(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference) || obj.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, obj);
            if (envelope is null)
            {
                return null;
            }

            lock (Sources)
            {
                return Sources.FirstOrDefault(s => s.Handles(envelope));
            }
        }

        /// <summary>
        /// Bảng mới (AutoCAD Table) góc trái trên tại <paramref name="topLeft"/>, trong <paramref name="spaceId"/> (null = không gian đang vẽ); dữ
        /// liệu + vân tay.
        /// </summary>
        public static ObjectId Create(Transaction tr, Database db, TableSpec spec, Point3d topLeft, ObjectId layerId, DataEnvelope data, string kind,
            ObjectId spaceId = default)
        {
            if (spec is null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            Table table = NewTable(db, topLeft, layerId);
            ObjectId id;
            if (spaceId.IsNull)
            {
                id = tr.AppendToCurrentSpace(db, table);
            }
            else
            {
                id = ((BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForWrite)).AppendEntity(table);
                tr.AddNewlyCreatedDBObject(table, true);
            }

            EnvelopeStore.Write(tr, table, data ?? throw new ArgumentNullException(nameof(data)));
            ToolTableGrid.Fill(tr, db, table, spec);
            table.RecomputeTableBlock(true); // bảng mới chưa có block hình (BlockTableRecord rỗng) tới lúc vẽ màn hình → vân tay đọc tên block ném eNullObjectId: bảng thống kê không tạo được trên bản vẽ mới (16/12)
            WriteOverride(tr, table, new TableOverride { Memory = TableKeeper.Fresh(spec) });
            Fingerprints.Stamp(tr, table, NewBimId(), kind);
            return id;
        }

        /// <summary>Vẽ lại hàng loạt theo mô hình (bảng nào đang có ô sửa chưa quét thì nơi gọi bỏ qua trước). Bảng cũ (block *U) → Table cùng chỗ. Trả id của Table.</summary>
        public static ObjectId Render(Transaction tr, Database db, BlockReference existing, TableSpec spec, string kind)
        {
            if (existing is null)
            {
                throw new ArgumentNullException(nameof(existing));
            }

            if (spec is null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            if (!(existing is Table table))
            {
                return Upgrade(tr, db, existing, spec, kind);
            }

            TableOverride custom = ReadOverride(tr, table);
            TableGrid now = ToolTableGrid.Read(table);
            if (Draw(tr, db, table, spec, kind, custom, now, MemoryOf(tr, table, custom, now, spec)) is string failed)
            {
                Say(db, failed);
            }

            return table.ObjectId;
        }

        /// <summary>
        /// Người dùng vừa sửa bảng bằng lệnh AutoCAD: chữ gõ vào ô mô hình hiểu được (tên phòng, tên bản vẽ…) thì đổi mô hình; mọi thứ khác bảng giữ đúng như người dùng
        /// để (AGENTS mục 29, 37), tool chỉ cập nhật những ô còn lại. Trả số ô mô hình đã nhận; -1 = không phải bảng của tool.
        /// </summary>
        public static int Sync(Transaction tr, Database db, BlockReference table, ICollection<string> notes)
        {
            if (!(table is Table current) || !(SourceOf(tr, table) is IToolTableSource source))
            {
                return -1;
            }

            TableOverride custom = ReadOverride(tr, current);
            TableGrid now = ToolTableGrid.Read(current);
            BimFingerprint? stored = Fingerprints.Read(tr, current);
            if (!custom.Memory.IsEmpty && stored != null && CellChanges(stored, Fingerprints.Capture(tr, current)).Count == 0 && !NeedsCare(tr, current, now, custom))
            {
                Restamp(tr, db, current, source.Kind); // chỉ dời, xoay, chép: chữ trên bảng không đổi
                return 0;
            }

            if (!(source.Content(tr, db, current) is TableSpec spec))
            {
                return 0;
            }

            TableMemory memory = MemoryOf(tr, current, custom, now, spec);
            List<TableCellEdit> edits = TableKeeper.NewEdits(now, memory);
            IReadOnlyList<TableCellEdit> taken = edits.Count > 0 ? source.ApplyCells(tr, db, current, edits, notes) : Array.Empty<TableCellEdit>();
            if (taken.Count > 0)
            {
                foreach (TableCellEdit cell in taken)
                {
                    memory.Accept(cell.RowKey, cell.ColumnKey, cell.After);
                }

                spec = source.Content(tr, db, current) ?? spec;
            }

            if (TableObjects.KeptNote(edits.Except(taken).ToList(), spec) is string kept)
            {
                notes.Add(kept);
            }

            if (Draw(tr, db, current, spec, source.Kind, custom, now, memory) is string failed)
            {
                notes.Add(failed);
            }

            return taken.Count;
        }

        /// <summary>Chữ trên bảng không đổi mà tool vẫn có việc: ô gộp vừa tách ra, ô trống mất cỡ chữ, nét quanh ô gộp AutoCAD đã quên.</summary>
        private static bool NeedsCare(Transaction tr, Table table, TableGrid now, TableOverride custom) =>
            !custom.Memory.IsEmpty && (TableKeeper.HasUncovered(now, custom.Memory) || ToolTableEditor.NeedsCare(tr, table, now));

        /// <summary>Hình thu nhỏ của bảng cho bảng nhỏ; null = không phải bảng của tool, hoặc bảng cũ chưa vẽ lại lần nào.</summary>
        public static TableSketch? Sketch(Transaction tr, Database db, BlockReference table)
        {
            if (!(table is Table current) || !(SourceOf(tr, table)?.Content(tr, db, current) is TableSpec spec))
            {
                return null;
            }

            TableOverride custom = ReadOverride(tr, current);
            TableGrid now = ToolTableGrid.Read(current);
            return TableSketch.Of(now, MemoryOf(tr, current, custom, now, spec), spec);
        }

        /// <summary>Làm việc người dùng vừa bấm ở bảng nhỏ. false = không phải bảng của tool.</summary>
        public static bool Change(Transaction tr, Database db, BlockReference table, TableChange change, ICollection<string> notes)
        {
            if (!(table is Table current) || !(SourceOf(tr, table) is IToolTableSource source))
            {
                return false;
            }

            Sync(tr, db, current, notes); // chữ vừa gõ mà chưa kịp xét thì xét trước
            foreach (TableChange? step in new[] { null, change }) // cho sổ khớp mô hình lúc này (đúng khóa hàng) rồi mới đổi
            {
                if (!(source.Content(tr, db, current) is TableSpec spec))
                {
                    return false;
                }

                TableOverride custom = ReadOverride(tr, current);
                TableGrid now = ToolTableGrid.Read(current);
                if (Draw(tr, db, current, spec, source.Kind, custom, now, MemoryOf(tr, current, custom, now, spec), step) is string failed)
                {
                    notes.Add(failed);
                    break;
                }
            }

            return true;
        }

        /// <summary>
        /// Đưa bảng về đúng mô hình mà giữ mọi thứ người dùng đã sửa (<see cref="TableKeeper"/>); không có gì đổi thì không mở bảng ra ghi. Trả câu báo khi AutoCAD không
        /// cho sửa bảng này; null = xong.
        /// </summary>
        private static string? Draw(Transaction tr, Database db, Table table, TableSpec spec, string kind, TableOverride custom, TableGrid now, TableMemory memory, TableChange? change = null)
        {
            TablePlan plan = TableKeeper.Plan(now, memory, spec, change);
            bool straighten = custom.Memory.IsEmpty && !plan.Rebuild && ToolTableEditor.IsAllThick(table, plan.Was);
            if (plan.Rebuild || straighten || plan.Steps.Count > 0 || plan.Writes.Count > 0 || plan.RowLines.Count > 0 || plan.ColumnLines.Count > 0
                || ToolTableGrid.NeedsMarks(now, plan) || ToolTableEditor.NeedsCare(tr, table, now))
            {
                try
                {
                    using (Transaction part = db.TransactionManager.StartTransaction()) // AutoCAD từ chối giữa chừng (ô khóa, nối Excel) → bảng còn nguyên, không dở dang
                    {
                        var writable = (Table)part.GetObject(table.ObjectId, OpenMode.ForWrite, false, true);
                        if (plan.Rebuild)
                        {
                            ToolTableGrid.Fill(part, db, writable, spec);
                        }
                        else
                        {
                            ToolTableEditor.Apply(part, db, writable, now, plan, spec, straighten);
                        }

                        part.Commit();
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    return $"AutoCAD không cho sửa một bảng (đang khóa hoặc nối Excel: {ex.Message}), tool giữ nguyên bảng đó";
                }
            }

            custom.Memory = plan.Memory;
            custom.Title = plan.Memory.Typed.Find(t => t.Row == TableKeys.Title)?.Text ?? string.Empty; // bản tool cũ mở lại vẫn thấy tiêu đề riêng
            WriteOverride(tr, table, custom);
            Restamp(tr, db, table, kind);
            return null;
        }

        /// <summary>Sổ của bảng; bảng do bản cũ vẽ chưa có sổ → dựng lại từ vân tay (đủ chữ tool đã ghi vào từng ô).</summary>
        private static TableMemory MemoryOf(Transaction tr, Table table, TableOverride custom, TableGrid now, TableSpec spec)
        {
            if (!custom.Memory.IsEmpty)
            {
                return custom.Memory;
            }

            IReadOnlyList<IReadOnlyList<string>> wrote = TableObjects.Grid(Fingerprints.Read(tr, table)?.Attributes)
                ?? now.Cells.Select(row => (IReadOnlyList<string>)row.Select(cell => cell.Text).ToList()).ToList();
            return TableKeeper.FromOld(wrote, spec, custom.Title.Length > 0) ?? new TableMemory();
        }

        /// <summary>Đóng lại vân tay khi khác hiện trạng (không khác thì không ghi gì).</summary>
        private static void Restamp(Transaction tr, Database db, Table table, string kind)
        {
            BimFingerprint? stored = Fingerprints.Read(tr, table);
            string bimId = stored != null && stored.BimId.Length > 0 && !ToolBlocks.IsCopy(tr, db, table, o => o is Table) ? stored.BimId : NewBimId(); // bản COPY → mã mới
            if (stored is null || stored.Handle != table.Handle.Value || stored.BimId != bimId || stored.Kind != kind
                || ChangeScanner.Diff(stored, Fingerprints.Capture(tr, table, bimId, kind)).Count > 0)
            {
                Fingerprints.Stamp(tr, table, bimId, kind);
            }
        }

        /// <summary>
        /// Ô bảng sửa tay chưa đồng bộ (vân tay ≠ hiện trạng, cùng handle) — vd. file đối tác mở thẳng chưa quét. Lệnh vẽ lại hàng loạt bỏ qua
        /// bảng này (không ghi đè im lặng, ADR-0011 nguyên tắc 4). Dời / xoay bảng không tính (bảng vẽ lại giữ chỗ đặt).
        /// </summary>
        public static bool HasPendingEdits(Transaction tr, BlockReference table)
        {
            if (!(table is Table) || !(Fingerprints.Read(tr, table) is BimFingerprint stored) || stored.Handle != table.Handle.Value)
            {
                return false;
            }

            return CellChanges(stored, Fingerprints.Capture(tr, table, stored.BimId, stored.Kind)).Count > 0;
        }

        /// <summary>Báo bảng bị bỏ qua vì có ô sửa tay chưa quét (dòng lệnh của bản vẽ đang mở).</summary>
        public static void ReportSkipped(Database db, int count)
        {
            if (count <= 0)
            {
                return;
            }

            Say(db, $"giữ nguyên {count} bảng có ô sửa tay chưa quét — tab Đối tác › Quét file đang mở rồi áp (hoặc gõ TPA_TABLE_SYNC), sau đó bảng tự cập nhật");
        }

        /// <summary>Báo ở dòng lệnh của bản vẽ đang mở.</summary>
        private static void Say(Database db, string text)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc != null && doc.Database == db)
            {
                doc.Editor.WriteMessage("\nTP-Arch: " + text + ".");
            }
        }

        /// <summary>
        /// Trong phạm vi (handle vừa sửa) có bảng cần đồng bộ: COPY (vân tay ghi handle khác), sửa ô, dời / xoay (đóng lại vân tay để lệnh vẽ lại
        /// sau không coi là "sửa chưa quét").
        /// </summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope) => Tables(tr, db, scope).Any(t => t.Changed);

        /// <summary>Bảng của tool trong Model (+ các layout) — <paramref name="scope"/> null = tất cả; Changed = khác vân tay.</summary>
        public static List<(BlockReference Table, bool Changed)> Tables(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<(BlockReference, bool)>();
            var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId spaceId in blocks)
            {
                var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
                if (!space.IsLayout)
                {
                    continue;
                }

                foreach (ObjectId id in space)
                {
                    if (id.IsErased || (scope != null && !scope.Contains(id.Handle.Value)) || !(tr.GetObject(id, OpenMode.ForRead) is Table table)
                        || SourceOf(tr, table) is null)
                    {
                        continue;
                    }

                    BimFingerprint? stored = Fingerprints.Read(tr, table);
                    bool changed = stored is null || stored.Handle != table.Handle.Value
                        || ToolBlocks.RelevantChanges(stored, Fingerprints.Capture(tr, table, stored.BimId, stored.Kind)).Count > 0
                        || (scope != null && NeedsCare(tr, table, ToolTableGrid.Read(table), ReadOverride(tr, table)));
                    result.Add((table, changed));
                }
            }

            return result;
        }

        /// <summary>
        /// Áp vào bảng này những ô đối tác sửa ở FILE KHÁC (<paramref name="baseValues"/> = thuộc tính vân tay lúc tool ghi, để biết ô nào thuộc dòng nào): tiêu đề, đầu
        /// cột → chữ gõ tay trên bảng; ô dữ liệu → mô hình nếu nguồn của bảng hiểu được, không thì ghi chú. Rồi vẽ lại bảng. Trả số sửa đã áp; -1 = không phải bảng của tool.
        /// </summary>
        public static int ApplyEdits(Transaction tr, Database db, BlockReference table, IEnumerable<FieldChange> fields,
            IReadOnlyDictionary<string, string>? baseValues, ICollection<string> notes)
        {
            if (!(SourceOf(tr, table) is IToolTableSource source))
            {
                return -1;
            }

            TableEdits edits = TableObjects.Classify(fields, baseValues);
            IReadOnlyList<TableCellEdit> taken = edits.Cells.Count > 0 ? source.ApplyCells(tr, db, table, edits.Cells, notes) : Array.Empty<TableCellEdit>();
            foreach (TableCellEdit cell in edits.Cells.Except(taken))
            {
                notes.Add(TableObjects.ComputedNote(cell));
            }

            int typed = table is Table current ? Type(tr, current, edits, notes) : 0;
            if (source.Content(tr, db, table) is TableSpec spec)
            {
                Render(tr, db, table, spec, source.Kind);
            }

            return taken.Count + typed;
        }

        /// <summary>Tiêu đề, đầu cột đối tác đổi: ghi vào bảng như người dùng gõ (lần vẽ lại sau vẫn giữ).</summary>
        private static int Type(Transaction tr, Table table, TableEdits edits, ICollection<string> notes)
        {
            TableGrid now = ToolTableGrid.Read(table);
            List<string?> rows = now.Rows.ToList();
            List<string?> columns = now.Columns.ToList();
            bool marked = rows.Any(k => k != null);
            int title = marked ? rows.IndexOf(TableKeys.Title) : 0;
            int heads = marked ? rows.IndexOf(TableKeys.Heads) : 1;
            int typed = 0;
            void Put(int row, int column, string text, string what)
            {
                if (row < 0 || row >= rows.Count || column < 0 || column >= columns.Count)
                {
                    notes.Add(what + ": bảng của bạn không còn chỗ này");
                    return;
                }

                tr.ForWriting(table).Cells[row, column].TextString = TableText.Escape(text);
                typed++;
            }

            if (edits.Title != null)
            {
                Put(title, title >= 0 ? now.TitleAt(title) : -1, edits.Title, "tiêu đề \"" + edits.Title + "\"");
            }

            foreach (TableCellEdit head in edits.Heads)
            {
                Put(heads, marked ? columns.IndexOf(head.ColumnKey) : head.Column, head.After, $"đầu cột \"{head.Before}\" → \"{head.After}\"");
            }

            return typed;
        }

        public static TableOverride ReadOverride(Transaction tr, DBObject table)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadKey(tr, table, TableObjects.OverrideKey);
            if (TableObjects.IsOverride(envelope))
            {
                try
                {
                    return TableObjects.Overrides.Unwrap(envelope!);
                }
                catch (Exception)
                {
                    // Hỏng / bản mới hơn: như chưa có.
                }
            }

            return new TableOverride();
        }

        private static void WriteOverride(Transaction tr, DBObject table, TableOverride custom)
        {
            DataEnvelope envelope = TableObjects.Overrides.Wrap(custom);
            DataEnvelope? before = EnvelopeStore.ReadKey(tr, table, TableObjects.OverrideKey);
            if (before is null || before.SchemaVersion != envelope.SchemaVersion || before.Payload != envelope.Payload)
            {
                EnvelopeStore.WriteKey(tr, table, TableObjects.OverrideKey, envelope);
            }
        }

        /// <summary>Hàng 0 = tiêu đề; hàng 1 = đầu cột; còn lại = dòng (cho <see cref="TableObjects.Values(string, IReadOnlyList{IReadOnlyList{string}})"/>).</summary>
        internal static Dictionary<string, string> CaptureValues(Table table)
        {
            int rows = table.Rows.Count;
            int columns = table.Columns.Count;
            string title = rows > 0 && columns > 0 ? ToolTableGrid.Text(table, 0, 0) : string.Empty;
            var grid = new List<IReadOnlyList<string>>();
            for (int r = 1; r < rows; r++)
            {
                var cells = new string[columns];
                for (int c = 0; c < columns; c++)
                {
                    cells[c] = ToolTableGrid.Text(table, r, c);
                }

                grid.Add(cells);
            }

            return TableObjects.Values(title, grid);
        }

        private static List<FieldChange> CellChanges(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual).Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

        private static string NewBimId() => "table:" + Guid.NewGuid().ToString("D");

        private static Table NewTable(Database db, Point3d topLeft, ObjectId layerId)
        {
            var table = new Table();
            table.SetDatabaseDefaults(db);
            table.TableStyle = db.Tablestyle;
            table.Position = topLeft;
            if (!layerId.IsNull)
            {
                table.LayerId = layerId;
            }

            return table;
        }

        /// <summary>Bảng vẽ trước I7d (BlockReference + block *U) → Table cùng không gian, cùng góc trái trên, cùng layer; chép dữ liệu; xóa bản cũ.</summary>
        private static ObjectId Upgrade(Transaction tr, Database db, BlockReference old, TableSpec spec, string kind)
        {
            Table table = NewTable(db, old.Position, old.LayerId);
            var owner = (BlockTableRecord)tr.GetObject(old.OwnerId, OpenMode.ForWrite);
            owner.AppendEntity(table);
            tr.AddNewlyCreatedDBObject(table, true);
            DataEnvelope? data = EnvelopeStore.Read(tr, old);
            if (data != null)
            {
                EnvelopeStore.Write(tr, table, data);
            }

            ObjectId oldBlock = old.BlockTableRecord;
            BlockReference writable = old.IsWriteEnabled ? old : (BlockReference)tr.GetObject(old.ObjectId, OpenMode.ForWrite, false, true);
            writable.Erase();
            if (tr.GetObject(oldBlock, OpenMode.ForRead) is BlockTableRecord block && block.IsAnonymous && !block.IsLayout
                && ToolBlocks.CountLiveReferences(block) == 0)
            {
                block.UpgradeOpen();
                block.Erase();
            }

            ToolTableGrid.Fill(tr, db, table, spec);
            table.RecomputeTableBlock(true);
            WriteOverride(tr, table, new TableOverride { Memory = TableKeeper.Fresh(spec) });
            Fingerprints.Stamp(tr, table, NewBimId(), kind);
            return table.ObjectId;
        }
    }
}
