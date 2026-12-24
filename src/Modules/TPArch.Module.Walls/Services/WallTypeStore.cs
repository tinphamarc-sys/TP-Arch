using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Bộ kiểu tường của bản vẽ đang mở (R2a, NOD <see cref="WallTypeStorage.Key"/>). Bản vẽ chưa lưu → bộ mặc định
    /// (<see cref="WallTypeRules.Defaults"/>, Id cố định). Đọc lại khi đổi bản vẽ, sau UNDO / REDO và sau lệnh kiểu tường.
    /// Ghi CHỈ trong lệnh TPA_WALLTYPES (rule: nút chỉ gửi lệnh).
    /// </summary>
    internal sealed class WallTypeStore : IDisposable
    {
        private static readonly HashSet<string> RereadCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "UNDO", "U", "REDO", "MREDO", WallCommandNames.Types,
        };

        private readonly ISettingsService _settings;
        private readonly ITpaLogger _logger;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private List<WallType> _types = new List<WallType>();
        private bool _listening;

        public WallTypeStore(ISettingsService settings, ITpaLogger logger)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _types = WallTypeRules.Defaults(SafeSettings());
        }

        /// <summary>Danh sách vừa đọc lại.</summary>
        public event EventHandler? Changed;

        /// <summary>Kiểu của bản vẽ đang mở (bản sao chỉ để đọc).</summary>
        public IReadOnlyList<WallType> Types => _types;

        private string _currentId = TPArch.UI.State.ToolState.GetString("walls.type");

        /// <summary>Kiểu đang chọn để vẽ đổi (tab Tường hoặc mini panel vẽ).</summary>
        public event EventHandler? CurrentChanged;

        /// <summary>Kiểu đang chọn để vẽ (tab Tường / mini panel vẽ gán).</summary>
        public string CurrentId
        {
            get => _currentId;
            set
            {
                string id = value ?? string.Empty;
                if (!string.Equals(_currentId, id, StringComparison.Ordinal))
                {
                    _currentId = id;
                    TPArch.UI.State.ToolState.SetString("walls.type", id);
                    WallsRuntime.TouchWallType(id);
                    CurrentChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>Tab yêu cầu mở bảng kiểu tường ở kiểu này (nhấp đúp một kiểu).</summary>
        public string PendingSelect { get; set; } = string.Empty;

        public WallType? Current => WallTypeRules.Find(_types, CurrentId) ?? _types.FirstOrDefault();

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
            _settings.Changed += OnSettingsChanged;
            Refresh();
        }

        public void Refresh()
        {
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                ProjectSettings settings = SafeSettings();
                _types = doc is null
                    ? WallTypeRules.Defaults(settings)
                    : doc.ReadOnly(tr => Read(tr, doc.Database, settings, out _));
            }
            catch (System.Exception ex)
            {
                _logger.Error("Không đọc được kiểu tường trong bản vẽ — dùng bộ mặc định.", ex);
                _types = WallTypeRules.Defaults(SafeSettings());
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Kiểu tường lưu trong bản vẽ; chưa có / hỏng → bộ mặc định (<paramref name="stored"/> = false).</summary>
        public static List<WallType> Read(Transaction tr, Database db, ProjectSettings settings, out bool stored)
        {
            stored = false;
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, WallTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, WallTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<WallType> types = WallTypeStorage.Serializer.Unwrap(envelope).Types;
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

            return WallTypeRules.Defaults(settings);
        }

        public static void Write(Transaction tr, Database db, IEnumerable<WallType> types) =>
            EnvelopeStore.WriteNamed(tr, db, WallTypeStorage.Key, WallTypeStorage.Serializer.Wrap(new WallTypeSet { Types = types.ToList() }));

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
                _settings.Changed -= OnSettingsChanged;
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

        private ProjectSettings SafeSettings()
        {
            try
            {
                return _settings.GetCurrent();
            }
            catch (System.Exception)
            {
                return new ProjectSettings();
            }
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

        private void OnSettingsChanged(object sender, EventArgs e) => Refresh();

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
