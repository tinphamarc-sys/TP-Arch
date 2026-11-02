using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Core.Persistence;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bộ kiểu sàn của bản vẽ đang mở (R3c, NOD <see cref="SlabTypeStorage.Key"/>). Bản vẽ chưa lưu → bộ mặc định
    /// (<see cref="SlabRules.Defaults"/>, Id cố định). Đọc lại khi đổi bản vẽ, sau UNDO / REDO và sau lệnh kiểu sàn.
    /// Ghi CHỈ trong lệnh TPA_SLAB_TYPES (rule: nút chỉ gửi lệnh).
    /// </summary>
    internal sealed class SlabTypeStore : IDisposable
    {
        private static readonly HashSet<string> RereadCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "UNDO", "U", "REDO", "MREDO", ComponentCommandNames.SlabTypes,
        };

        private readonly ITpaLogger _logger;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private List<SlabType> _types = SlabRules.Defaults();
        private string _currentId = TPArch.UI.State.ToolState.GetString("slabs.type");
        private bool _listening;

        public SlabTypeStore(ITpaLogger logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>Danh sách vừa đọc lại.</summary>
        public event EventHandler? Changed;

        /// <summary>Kiểu đang chọn để vẽ đổi (tab Cấu kiện hoặc mini panel).</summary>
        public event EventHandler? CurrentChanged;

        public IReadOnlyList<SlabType> Types => _types;

        /// <summary>Kiểu đang chọn để tạo sàn.</summary>
        public string CurrentId
        {
            get => _currentId;
            set
            {
                string id = value ?? string.Empty;
                if (!string.Equals(_currentId, id, StringComparison.Ordinal))
                {
                    _currentId = id;
                    TPArch.UI.State.ToolState.SetString("slabs.type", id);
                    CurrentChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>Tab yêu cầu mở bảng kiểu sàn ở kiểu này (nhấp đúp một kiểu).</summary>
        public string PendingSelect { get; set; } = string.Empty;

        public SlabType? Current => SlabRules.Find(_types, CurrentId) ?? _types.FirstOrDefault();

        public void StartListening()
        {
            if (_listening)
            {
                return;
            }

            _listening = true;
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

        public void Refresh()
        {
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                _types = doc is null ? SlabRules.Defaults() : doc.ReadOnly(tr => Read(tr, doc.Database, out _));
            }
            catch (System.Exception ex)
            {
                _logger.Error("Không đọc được kiểu sàn trong bản vẽ — dùng bộ mặc định.", ex);
                _types = SlabRules.Defaults();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Kiểu sàn lưu trong bản vẽ; chưa có / hỏng → bộ mặc định (<paramref name="stored"/> = false).</summary>
        public static List<SlabType> Read(Transaction tr, Database db, out bool stored)
        {
            stored = false;
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, SlabTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, SlabTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<SlabType> types = SlabTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        stored = true;
                        return types;
                    }
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / bản mới hơn: dùng mặc định, lệnh lưu sẽ ghi đè.
                }
            }

            return SlabRules.Defaults();
        }

        public static void Write(Transaction tr, Database db, IEnumerable<SlabType> types) =>
            EnvelopeStore.WriteNamed(tr, db, SlabTypeStorage.Key, SlabTypeStorage.Serializer.Wrap(new SlabTypeSet { Types = types.ToList() }));

        public void Dispose()
        {
            if (!_listening)
            {
                return;
            }

            _listening = false;
            try
            {
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                foreach (Document doc in _attached.ToList())
                {
                    doc.CommandEnded -= OnCommandEnded;
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            _attached.Clear();
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.CommandEnded += OnCommandEnded;
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                e.Document.CommandEnded -= OnCommandEnded;
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => Refresh();

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (sender is Document doc && ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument)
                && RereadCommands.Contains(e.GlobalCommandName ?? string.Empty))
            {
                Refresh();
            }
        }
    }
}
