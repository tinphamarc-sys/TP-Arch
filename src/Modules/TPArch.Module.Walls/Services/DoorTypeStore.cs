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
    /// Bộ kiểu cửa của bản vẽ đang mở (R2c, NOD <see cref="DoorTypeStorage.Key"/>). Bản vẽ chưa lưu → bộ mặc định
    /// (<see cref="DoorTypeRules.Defaults"/>, Id cố định). Đọc lại khi đổi bản vẽ, sau UNDO / REDO và sau lệnh kiểu cửa.
    /// Ghi CHỈ trong lệnh TPA_DOORTYPES. (Cùng khuôn với <see cref="WallTypeStore"/>.)
    /// </summary>
    internal sealed class DoorTypeStore : IDisposable
    {
        private static readonly HashSet<string> RereadCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "UNDO", "U", "REDO", "MREDO", WallCommandNames.DoorTypes,
        };

        private readonly ISettingsService _settings;
        private readonly ITpaLogger _logger;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private List<DoorType> _types = new List<DoorType>();
        private bool _listening;

        public DoorTypeStore(ISettingsService settings, ITpaLogger logger)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _types = DoorTypeRules.Defaults(SafeSettings());
        }

        /// <summary>Danh sách vừa đọc lại.</summary>
        public event EventHandler? Changed;

        /// <summary>Kiểu của bản vẽ đang mở (bản sao chỉ để đọc).</summary>
        public IReadOnlyList<DoorType> Types => _types;

        private string _currentId = TPArch.UI.State.ToolState.GetString("doors.type");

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
                    TPArch.UI.State.ToolState.SetString("doors.type", id);
                    CurrentChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>Tab yêu cầu mở bảng kiểu cửa ở kiểu này (nhấp đúp một kiểu).</summary>
        public string PendingSelect { get; set; } = string.Empty;

        public DoorType? Current => DoorTypeRules.Find(_types, CurrentId) ?? _types.FirstOrDefault();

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
                    ? DoorTypeRules.Defaults(settings)
                    : doc.ReadOnly(tr => Read(tr, doc.Database, settings, out _));
            }
            catch (System.Exception ex)
            {
                _logger.Error("Không đọc được kiểu cửa trong bản vẽ — dùng bộ mặc định.", ex);
                _types = DoorTypeRules.Defaults(SafeSettings());
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Kiểu cửa lưu trong bản vẽ; chưa có / hỏng → bộ mặc định (<paramref name="stored"/> = false).</summary>
        public static List<DoorType> Read(Transaction tr, Database db, ProjectSettings settings, out bool stored)
        {
            stored = false;
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, DoorTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, DoorTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<DoorType> types = DoorTypeStorage.Serializer.Unwrap(envelope).Types;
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

            return DoorTypeRules.Defaults(settings);
        }

        /// <summary>
        /// Ghi bộ kiểu cửa. <paramref name="linkXref"/> (mặc định): kiểu đổi mà xref có cửa cùng kiểu → ghi chờ Đồng bộ cho xref (nối mã hai chiều — 14/12, <see cref="XrefTypeLinks"/>);
        /// false khi kiểu vừa lấy THEO xref. Có ghi chờ → gợi ý Cập nhật xref.
        /// </summary>
        public static void Write(Transaction tr, Database db, IEnumerable<DoorType> types, bool linkXref = true)
        {
            List<DoorType> list = types.ToList();
            List<DoorType>? before = linkXref ? XrefTypeLinks.Stored(tr, db) : null;
            EnvelopeStore.WriteNamed(tr, db, DoorTypeStorage.Key, DoorTypeStorage.Serializer.Wrap(new DoorTypeSet { Types = list }));
            if (before is null)
            {
                return;
            }

            try
            {
                if (XrefTypeLinks.Record(tr, db, before, list) > 0)
                {
                    TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, "Cửa cùng mã trong xref đổi theo — bấm Cập nhật xref để ghi vào file xref", "xref.link",
                        "Cập nhật xref", TpaCommandNames.XrefUpdate);
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Ghi chờ sửa kiểu cửa cho xref.", ex); // không chặn việc sửa kiểu ở file tổng
            }
        }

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
