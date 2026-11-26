using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Danh sách khung bản vẽ của bản vẽ đang mở (quét Model). Quét lại khi đổi bản vẽ và sau các lệnh có thể thêm / xóa / dời
    /// khung (ERASE, COPY, MOVE, UNDO, TPA_SHEET_*…). Bấm chọn khung trên bản vẽ → <see cref="Highlighted"/>.
    /// Tab gửi yêu cầu qua Pending* rồi gửi lệnh (nút chỉ gửi lệnh — rule wpf-mvvm).
    /// </summary>
    internal sealed class SheetService : ISheetBoard, IDisposable
    {
        private static readonly HashSet<string> RescanCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ERASE", "COPY", "MOVE", "UNDO", "U", "REDO", "MREDO", "OOPS", "PASTECLIP", "PASTEORIG", "MIRROR", "ROTATE",
            "SCALE", "STRETCH", "CUTCLIP", "EXPLODE", "INSERT", "PURGE", "AUDIT", "-INSERT", "GRIP_STRETCH", "GRIP_MOVE",
        };

        private readonly ITpaLogger _logger;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private List<SheetItem> _items = new List<SheetItem>();
        private bool _disposed;

        public SheetService(ITpaLogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>Danh sách vừa quét lại.</summary>
        public event EventHandler? Changed;

        /// <summary>Người dùng bấm chọn một khung trên bản vẽ (handle).</summary>
        public event EventHandler<long>? Highlighted;

        /// <summary>Vùng chọn (ngoài lệnh) không còn khung bản vẽ nào — mini panel khung tên ẩn (B6b).</summary>
        public event EventHandler? SelectionLeft;

        /// <summary>Vùng chọn chỉ có MỘT khung (mini panel khung tên — B6b); <see cref="Highlighted"/> vẫn phát khi khung lẫn đối tượng khác (palette).</summary>
        public event EventHandler<long>? SheetSelected;

        public IReadOnlyList<SheetItem> Items => _items;

        /// <summary>Mini panel khung tên đang mở do bấm VIỀN một hình (không phải khung) — đổi xong lệnh chọn lại khung để panel không đóng (viền cũ bị xóa khi vẽ lại).</summary>
        public bool PickedBorder { get; private set; }

        /// <summary>
        /// Lệnh vừa chọn lại KHUNG thay cho viền đã vẽ lại → lần xét vùng chọn kế tiếp vẫn coi là bấm viền (panel viền không nhảy sang panel khung — 25/11).
        /// </summary>
        public void HoldBorder() => _holdBorder = PickedBorder;

        private bool _holdBorder;

        /// <summary>Khung đang xem (vừa zoom tới).</summary>
        public long CurrentHandle { get; set; }

        public long PendingGoto { get; set; }

        public long PendingEdit { get; set; }

        public (long Handle, int Direction) PendingMove { get; set; }

        public void StartListening()
        {
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += OnDocumentCreated;
            documents.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            documents.DocumentActivated += OnDocumentActivated;
            Refresh();
        }

        /// <summary>Quét lại Model của bản vẽ đang mở (chỉ đọc).</summary>
        public void Refresh()
        {
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                _items = doc is null ? new List<SheetItem>() : Scan(doc.Database);
                _stale = false;
            }
            catch (System.Exception ex)
            {
                _logger.Error("Không đọc được danh sách khung bản vẽ.", ex);
                _items = new List<SheetItem>();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Mọi khung bản vẽ trong Model (đọc bằng transaction mở-đóng, không cần khóa).</summary>
        public static List<SheetItem> Scan(Database db)
        {
            var result = new List<SheetItem>();
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in model)
                {
                    if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                    {
                        continue;
                    }

                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                    if (!SheetStorage.IsSheet(envelope))
                    {
                        continue;
                    }

                    SheetFrame frame = SheetStorage.Sheets.Unwrap(envelope!);
                    (double w, double h) = SheetRules.Size(frame);
                    var origin = new Vector2(reference.Position.X, reference.Position.Y);
                    Vector2 min = origin;
                    Vector2 max = origin + new Vector2(w, h);
                    try
                    {
                        Extents3d? bounds = reference.Bounds;
                        if (bounds.HasValue)
                        {
                            min = new Vector2(bounds.Value.MinPoint.X, bounds.Value.MinPoint.Y);
                            max = new Vector2(bounds.Value.MaxPoint.X, bounds.Value.MaxPoint.Y);
                        }
                    }
                    catch (System.Exception)
                    {
                        // Không lấy được khung bao: dùng khổ giấy.
                    }

                    result.Add(new SheetItem(id.Handle.Value, frame, min, max));
                }

                tr.Commit();
            }

            return result;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_idleHooked)
            {
                AcApp.Idle -= OnIdle;
                _idleHooked = false;
            }

            try
            {
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
            }
        }

        private void Detach(Document doc)
        {
            if (_attached.Remove(doc))
            {
                doc.CommandEnded -= OnCommandEnded;
                doc.CommandCancelled -= OnCommandEnded;
                doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                Detach(e.Document);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            CurrentHandle = 0;
            Refresh();
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (!(sender is Document doc) || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            string name = e.GlobalCommandName ?? string.Empty;
            if (RescanCommands.Contains(name) || name.StartsWith("TPA_SHEET", StringComparison.OrdinalIgnoreCase))
            {
                Refresh();
            }
            else if (name.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase))
            {
                _stale = true; // lệnh module khác có thể đặt / dời khung (ISheetPlacer) — quét lại khi cần, không quét mỗi cú click
            }
        }

        private bool _idleHooked;

        /// <summary>Danh sách khung có thể cũ (lệnh TPA_ module khác vừa chạy) — <see cref="Evaluate"/> quét lại một lần.</summary>
        private bool _stale;

        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            if (!(sender is Document doc) || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            if (!string.IsNullOrEmpty(doc.CommandInProgress))
            {
                // Chọn trong lúc lệnh / LISP chạy (sssetfirst, lệnh tool chọn lại) → xét lại khi AutoCAD rảnh (mini panel khung tên — B6b).
                if (!_idleHooked)
                {
                    _idleHooked = true;
                    AcApp.Idle += OnIdle;
                }

                return;
            }

            Evaluate(doc);
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _idleHooked = false;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc != null && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc);
            }
        }

        /// <summary>Đối tượng là viền hình của module khác (<see cref="ISheetContent.IsViewBorder"/>) nằm trong một khung → handle khung; không → null. Chỉ đọc.</summary>
        private long? BorderFrame(Document doc, ObjectId id)
        {
            if (_items.Count == 0 || id.IsErased || !(SheetsRuntime.Host?.GetService<ISheetContent>() is ISheetContent content) || !content.IsViewBorder(id.Handle.Value))
            {
                return null;
            }

            Vector2? center = doc.ReadOnly(tr =>
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(entity.Bounds is Autodesk.AutoCAD.DatabaseServices.Extents3d box))
                {
                    return (Vector2?)null;
                }

                return new Vector2((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2);
            });
            return center is Vector2 c ? _items.FirstOrDefault(i => i.Contains(c))?.Handle : null;
        }

        private void Evaluate(Document doc)
        {
            if (_stale)
            {
                Refresh(); // module khác vừa đặt / đổi khung — mini panel khung tên cần danh sách mới
            }

            try
            {
                PromptSelectionResult selection = doc.Editor.SelectImplied();
                if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0 || selection.Value.Count > 50)
                {
                    _holdBorder = false;
                    SelectionLeft?.Invoke(this, EventArgs.Empty);
                    return;
                }

                foreach (ObjectId id in selection.Value.GetObjectIds())
                {
                    long handle = id.Handle.Value;
                    if (_items.Any(i => i.Handle == handle))
                    {
                        PickedBorder = _holdBorder && selection.Value.Count == 1;
                        _holdBorder = false;
                        Highlighted?.Invoke(this, handle);
                        if (selection.Value.Count == 1)
                        {
                            SheetSelected?.Invoke(this, handle);
                        }
                        else
                        {
                            SelectionLeft?.Invoke(this, EventArgs.Empty); // quét cả tờ để MOVE… → không hiện mini panel
                        }

                        return;
                    }
                }

                // Bấm viền một hình (viền trích đoạn mặt bằng triển khai — 24/11) → mini panel khổ / tỷ lệ của khung chứa hình.
                if (selection.Value.Count == 1 && BorderFrame(doc, selection.Value.GetObjectIds()[0]) is long frame)
                {
                    PickedBorder = true;
                    _holdBorder = false;
                    SheetSelected?.Invoke(this, frame);
                    return;
                }

                SelectionLeft?.Invoke(this, EventArgs.Empty);
            }
            catch (System.Exception ex)
            {
                _logger.Error("Lỗi khi đọc khung bản vẽ đang chọn.", ex);
            }
        }
    }
}
