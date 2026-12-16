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

        /// <summary>Vẽ lại MỘT bảng theo mô hình hiện tại (gọi <see cref="ToolTables.Render"/>). <paramref name="table"/> mở để đọc.</summary>
        void Redraw(Transaction tr, Database db, BlockReference table);

        /// <summary>
        /// Áp các ô dữ liệu người dùng / đối tác sửa (đã bỏ tiêu đề, đầu cột) vào mô hình; ô tool tự tính → <paramref name="notes"/>
        /// (<see cref="TableObjects.ComputedNote"/>). Lỗi (vd. tên không hợp lệ) → ném <see cref="ArgumentException"/> (bộ áp hoàn tác mục đó).
        /// Trả số ô đã áp vào mô hình.
        /// </summary>
        int ApplyCells(Transaction tr, Database db, BlockReference table, IReadOnlyList<TableCellEdit> cells, ICollection<string> notes);
    }

    /// <summary>
    /// Bảng của tool = đối tượng AutoCAD <see cref="Table"/> (ADR-0011 I7d, spec interop "Ghi chú I7d"): đối tác bấm đúp sửa ô được; dữ liệu bảng
    /// (TPA_DATA) + tiêu đề riêng (<see cref="TableObjects.OverrideKey"/>) + vân tay (mỗi ô là một "thuộc tính", <see cref="Fingerprints.Capture"/>)
    /// nằm trên chính Table. Bảng vẽ trước I7d (block ẩn danh *U) được thay bằng Table cùng chỗ ở lần vẽ lại đầu tiên.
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
            Fill(tr, db, table, spec);
            table.RecomputeTableBlock(true); // bảng mới chưa có block hình (BlockTableRecord rỗng) tới lúc vẽ màn hình → vân tay đọc tên block ném eNullObjectId: bảng thống kê không tạo được trên bản vẽ mới (16/12)
            Fingerprints.Stamp(tr, table, NewBimId(), kind);
            return id;
        }

        /// <summary>
        /// Vẽ lại nội dung bảng theo <paramref name="spec"/> (giữ chỗ, layer người dùng đặt; tiêu đề riêng nếu có), đóng vân tay mới. Bảng cũ (block
        /// *U) → thay bằng Table cùng chỗ, chép dữ liệu. Bản COPY của AutoCAD → mã mới. Trả id của Table.
        /// </summary>
        public static ObjectId Render(Transaction tr, Database db, BlockReference existing, TableSpec spec, ObjectId layerId, string kind)
        {
            if (existing is null)
            {
                throw new ArgumentNullException(nameof(existing));
            }

            if (spec is null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            Table table;
            if (existing is Table current)
            {
                table = current.IsWriteEnabled ? current : (Table)tr.GetObject(current.ObjectId, OpenMode.ForWrite, false, true);
            }
            else
            {
                table = Upgrade(tr, db, existing, layerId);
            }

            string bimId = BimIdOf(tr, db, table);
            TableOverride custom = ReadOverride(tr, table);
            if (custom.Title.Length > 0 && TableObjects.SetTitle(custom, custom.Title, spec.Title))
            {
                WriteOverride(tr, table, custom); // tiêu đề riêng trùng tiêu đề tự đặt → bỏ
            }

            Fill(tr, db, table, spec.WithTitle(custom.Title));
            Fingerprints.Stamp(tr, table, bimId, kind);
            return table.ObjectId;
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

            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc != null && doc.Database == db)
            {
                doc.Editor.WriteMessage($"\nTP-Arch: giữ nguyên {count} bảng có ô sửa tay chưa quét — tab Đối tác › Quét file đang mở rồi áp (hoặc gõ "
                    + "TPA_TABLE_SYNC), sau đó bảng tự cập nhật.");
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
                        || ToolBlocks.RelevantChanges(stored, Fingerprints.Capture(tr, table, stored.BimId, stored.Kind)).Count > 0;
                    result.Add((table, changed));
                }
            }

            return result;
        }

        /// <summary>
        /// Áp sửa tay của một bảng (đồng bộ trong phiên / bộ áp đối tác): tiêu đề → tiêu đề riêng; đầu cột → ghi chú (cố định); ô dữ liệu → nguồn
        /// của bảng (<see cref="IToolTableSource.ApplyCells"/>). Rồi vẽ lại bảng theo mô hình (ô tool tự tính về đúng số liệu) + vân tay mới.
        /// <paramref name="baseValues"/> = thuộc tính vân tay lúc tool ghi (biết ô nào thuộc dòng nào). Trả số sửa đã áp (tiêu đề + ô vào mô
        /// hình); -1 nếu không phải bảng của tool.
        /// </summary>
        public static int ApplyEdits(Transaction tr, Database db, BlockReference table, IEnumerable<FieldChange> fields,
            IReadOnlyDictionary<string, string>? baseValues, ICollection<string> notes)
        {
            IToolTableSource? source = SourceOf(tr, table);
            if (source is null)
            {
                return -1;
            }

            int applied = 0;
            TableEdits edits = TableObjects.Classify(fields, baseValues);
            if (edits.Title != null)
            {
                TableOverride custom = ReadOverride(tr, table);
                if (TableObjects.SetTitle(custom, edits.Title, string.Empty))
                {
                    WriteOverride(tr, table, custom);
                }

                applied++;
            }

            foreach (string head in edits.Heads)
            {
                notes.Add($"đầu cột \"{head}\" của bảng là cố định — vẽ lại như cũ");
            }

            if (edits.Cells.Count > 0)
            {
                applied += source.ApplyCells(tr, db, table, edits.Cells, notes);
            }

            if (!table.IsErased)
            {
                source.Redraw(tr, db, table);
            }

            return applied;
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

        public static void WriteOverride(Transaction tr, DBObject table, TableOverride custom) =>
            EnvelopeStore.WriteKey(tr, table, TableObjects.OverrideKey, TableObjects.Overrides.Wrap(custom ?? new TableOverride()));

        /// <summary>Nội dung ô (bỏ định dạng MText người dùng thêm khi sửa trong ô).</summary>
        public static string CellText(Table table, int row, int column)
        {
            try
            {
                return table.Cells[row, column].GetTextString(FormatOption.IgnoreMtextFormat) ?? string.Empty;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>Hàng 0 = tiêu đề; hàng 1 = đầu cột; còn lại = dòng (cho <see cref="TableObjects.Values(string, IReadOnlyList{IReadOnlyList{string}})"/>).</summary>
        internal static Dictionary<string, string> CaptureValues(Table table)
        {
            int rows = table.Rows.Count;
            int columns = table.Columns.Count;
            string title = rows > 0 && columns > 0 ? CellText(table, 0, 0) : string.Empty;
            var grid = new List<IReadOnlyList<string>>();
            for (int r = 1; r < rows; r++)
            {
                var cells = new string[columns];
                for (int c = 0; c < columns; c++)
                {
                    cells[c] = CellText(table, r, c);
                }

                grid.Add(cells);
            }

            return TableObjects.Values(title, grid);
        }

        private static List<FieldChange> CellChanges(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual).Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

        private static string NewBimId() => "table:" + Guid.NewGuid().ToString("D");

        /// <summary>Mã BIM giữ qua các lần vẽ lại; bản COPY của AutoCAD (bản gốc còn sống) → mã mới.</summary>
        private static string BimIdOf(Transaction tr, Database db, Table table)
        {
            BimFingerprint? stored = Fingerprints.Read(tr, table);
            return stored != null && stored.BimId.Length > 0 && !ToolBlocks.IsCopy(tr, db, table, o => o is Table)
                ? stored.BimId
                : NewBimId();
        }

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
        private static Table Upgrade(Transaction tr, Database db, BlockReference old, ObjectId layerId)
        {
            Table table = NewTable(db, old.Position, old.LayerId.IsNull ? layerId : old.LayerId);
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

            return table;
        }

        /// <summary>
        /// Đổ nội dung: hàng tiêu đề gộp ô (chữ 3,5 mm giấy, không viền), đầu cột + dòng (chữ 2,5 mm, căn giữa / trái theo cột), cao hàng 7 mm,
        /// rộng cột theo spec; viền mảnh 0,18, khung ngoài + dưới đầu cột + trên dòng tổng đậm 0,50 (như bảng nét cũ).
        /// </summary>
        private static void Fill(Transaction tr, Database db, Table table, TableSpec spec)
        {
            int rows = spec.RowCount;
            int columns = spec.ColumnCount;
            if (table.Rows.Count > 0 && table.Columns.Count > 0)
            {
                try
                {
                    table.UnmergeCells(CellRange.Create(table, 0, 0, table.Rows.Count - 1, table.Columns.Count - 1)); // số cột có thể đổi
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không có ô gộp nào.
                }
            }

            table.SetSize(rows, columns);
            for (int c = 0; c < columns; c++)
            {
                table.Columns[c].Width = spec.ColumnWidth(c);
            }

            List<IReadOnlyList<string>> grid = spec.Grid();
            ObjectId textStyle = SymbolTables.ReadableTextStyle(tr, db); // file đối tác: kiểu chữ hiện hành không có chữ Việt (27/11)
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    Cell cell = table.Cells[r, c];
                    cell.TextStyleId = textStyle;
                    cell.TextHeight = r == 0 ? spec.TitleHeight : spec.TextHeight;
                    cell.Alignment = r >= 2 && spec.LeftColumns.Contains(c) ? CellAlignment.MiddleLeft : CellAlignment.MiddleCenter;
                    cell.TextString = r == 0 ? (c == 0 ? spec.Title : string.Empty) : grid[r - 1][c];
                }
            }

            if (columns > 1)
            {
                table.MergeCells(CellRange.Create(table, 0, 0, 0, columns - 1));
            }

            for (int r = 0; r < rows; r++)
            {
                table.Rows[r].Height = spec.RowHeight;
            }

            Borders(table, spec);
            table.GenerateLayout();
        }

        private static void Borders(Table table, TableSpec spec)
        {
            int rows = spec.RowCount;
            int columns = spec.ColumnCount;
            CellRange title = CellRange.Create(table, 0, 0, 0, columns - 1);
            title.Borders.Top.IsVisible = false;
            title.Borders.Left.IsVisible = false;
            title.Borders.Right.IsVisible = false;

            CellRange body = CellRange.Create(table, 1, 0, rows - 1, columns - 1);
            Line(body.Borders.Horizontal, LineWeight.LineWeight018);
            Line(body.Borders.Vertical, LineWeight.LineWeight018);
            Line(body.Borders.Top, LineWeight.LineWeight050);
            Line(body.Borders.Bottom, LineWeight.LineWeight050);
            Line(body.Borders.Left, LineWeight.LineWeight050);
            Line(body.Borders.Right, LineWeight.LineWeight050);
            Line(CellRange.Create(table, 1, 0, 1, columns - 1).Borders.Bottom, LineWeight.LineWeight050);
            if (spec.Totals != null)
            {
                Line(CellRange.Create(table, rows - 1, 0, rows - 1, columns - 1).Borders.Top, LineWeight.LineWeight050);
            }
        }

        private static void Line(CellBorder border, LineWeight weight)
        {
            border.IsVisible = true;
            border.LineWeight = weight;
        }
    }
}
