using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Khung công trình của bản vẽ đang mở (ADR-0006). Đọc mỗi lần gọi (dữ liệu nhỏ) để luôn đúng sau UNDO / đổi bản vẽ.
    /// Ghi chỉ trong lệnh (TPA_PROJECT_SAVE / TPA_GRID_FORM) qua <see cref="Write"/>.
    /// </summary>
    internal sealed class ProjectService : IProjectService, IProjectDraft, IDisposable
    {
        private readonly ISettingsService _settings;
        private readonly ITpaLogger _logger;
        private readonly Dictionary<Document, string> _workingLevel = new Dictionary<Document, string>();
        private bool _subscribed;

        public ProjectService(ISettingsService settings, ITpaLogger logger)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public event EventHandler? Changed;

        /// <summary>Bản nháp từ tab Công trình chờ lệnh TPA_PROJECT_SAVE ghi vào bản vẽ.</summary>
        public ProjectModel? Pending { get; set; }

        /// <summary>Yêu cầu tạo bản vẽ theo kịch bản từ tab, chờ lệnh TPA_SCENARIO_VIEW (R5a).</summary>
        public ScenarioRequest? PendingScenario { get; set; }

        /// <summary>Kịch bản bản vẽ id tab mở bảng kịch bản ở đó (R5a).</summary>
        public string PendingTemplate { get; set; } = string.Empty;

        /// <summary>Bộ kịch bản của bản vẽ đang mở (đọc mỗi lần gọi).</summary>
        public IReadOnlyList<ViewTemplate> LoadTemplates() => ViewTemplateStore.Load(AcApp.DocumentManager.MdiActiveDocument);

        public bool CurrentDrawingHasProject
        {
            get
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                return doc != null && ReadStored(doc) != null;
            }
        }

        public void StartListening()
        {
            if (_subscribed)
            {
                return;
            }

            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            _settings.Changed += OnSettingsChanged;
            _subscribed = true;
        }

        public ProjectModel GetCurrent()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            ProjectModel? stored = doc is null ? null : ReadStored(doc);
            ProjectModel project = stored ?? ProjectRules.FromLegacy(_settings.GetCurrent().Levels);
            if (stored is null && doc != null && ReadLastGrid(doc) is GridSystem last)
            {
                // Bản vẽ cũ (trước P2c) đã vẽ lưới bằng form → lấy lưới đó làm lưới chung.
                project.Grid = last;
            }

            if (doc != null && _workingLevel.TryGetValue(doc, out string? levelId) && project.Levels.Exists(l => l.Id == levelId))
            {
                project.CurrentLevelId = levelId;
            }

            return project;
        }

        /// <summary>Bản đang sửa trên tab (nếu có), không thì bản trong bản vẽ.</summary>
        public ProjectModel GetEffective() => Pending?.Clone() ?? GetCurrent();

        public void SetWorkingLevel(string levelId)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || string.IsNullOrEmpty(levelId))
            {
                return;
            }

            _workingLevel[doc] = levelId;
            if (Pending != null)
            {
                Pending.CurrentLevelId = levelId;
            }

            RaiseChanged();
        }

        /// <summary>
        /// Ghi khung công trình vào bản vẽ (gọi trong transaction của lệnh). Mã dự án đổi → mọi block tool đổi tên theo mã mới ngay trong giao dịch này (người dùng 27/11:
        /// "các block đổi tên TPA thành mã kí hiệu dự án", tự đổi hết khi đổi Mã dự án).
        /// </summary>
        public static void Write(Transaction tr, Database db, ProjectModel project)
        {
            ProjectInfo? old = TPArch.Cad.AutoCAD.LevelAnnotationScale.Read(tr, db)?.Info;
            string before = ToolBlockNames.CodeOf(old);
            bool changed = project?.Info != null && !string.Equals(before, ToolBlockNames.CodeOf(project.Info), StringComparison.Ordinal);
            if (changed)
            {
                // Nhớ mã cũ trong bản vẽ: block mang mã cũ (bản chép, file đối tác) vẫn được nhận ra, block người dùng thì không.
                project!.Info.PastCodes = ToolBlockNames.KnownCodes(old).Where(c => !string.Equals(c, ToolBlockNames.CodeOf(project.Info), StringComparison.OrdinalIgnoreCase)).ToList();
            }

            EnvelopeStore.WriteNamed(tr, db, ProjectStorage.Key, ProjectStorage.Serializer.Wrap(project));
            if (changed)
            {
                ToolBlocks.RenameAll(tr, db);
            }

            string groupBefore = GroupBlockNames.ProjectCode(old);
            if (project?.Info != null && !string.Equals(groupBefore, GroupBlockNames.ProjectCode(project.Info), StringComparison.Ordinal))
            {
                GroupBlockSpaces.RenameCode(tr, db, groupBefore, GroupBlockNames.ProjectCode(project.Info)); // block nhóm {DA}-{VITRI}-{NHOM} theo mã mới (27/11)
            }
        }

        /// <summary>
        /// Chỉ ghi thông số khung công trình (bộ dữ liệu chung — người dùng 03/12: không vẽ lại, không đổi bản vẽ): mã dự án đổi → nhớ mã cũ để block mang mã cũ vẫn được nhận ra,
        /// KHÔNG đổi tên block như <see cref="Write"/>.
        /// </summary>
        public static void WriteData(Transaction tr, Database db, ProjectModel project)
        {
            ProjectInfo? old = TPArch.Cad.AutoCAD.LevelAnnotationScale.Read(tr, db)?.Info;
            if (project?.Info != null && !string.Equals(ToolBlockNames.CodeOf(old), ToolBlockNames.CodeOf(project.Info), StringComparison.Ordinal))
            {
                project.Info.PastCodes = ToolBlockNames.KnownCodes(old).Concat(project.Info.PastCodes ?? new List<string>())
                    .Where(c => !string.Equals(c, ToolBlockNames.CodeOf(project.Info), StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }

            EnvelopeStore.WriteNamed(tr, db, ProjectStorage.Key, ProjectStorage.Serializer.Wrap(project!));
        }

        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            if (!_subscribed)
            {
                return;
            }

            try
            {
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                _settings.Changed -= OnSettingsChanged;
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng: bỏ qua.
            }

            _subscribed = false;
        }

        private ProjectModel? ReadStored(Document doc)
        {
            try
            {
                DataEnvelope? envelope = doc.ReadOnly(tr => EnvelopeStore.ReadNamed(tr, doc.Database, ProjectStorage.Key));
                ProjectModel? stored = ProjectStorage.IsProject(envelope) ? ProjectStorage.Serializer.Unwrap(envelope!) : null;
                ToolBlockNames.Remember(ToolBlockNames.KnownCodes(stored?.Info)); // tên block theo mã dự án (27/11)
                return stored;
            }
            catch (InvalidDataException ex)
            {
                _logger.Warn("Khung công trình trong bản vẽ không đọc được, dùng cao độ ở Cài đặt: " + ex.Message);
                return null;
            }
            catch (System.Exception ex)
            {
                _logger.Error("Không đọc được khung công trình trong bản vẽ.", ex);
                return null;
            }
        }

        /// <summary>Lưới dùng lần cuối (<c>TPA_GRID_LAST</c>; bản cũ v1 đọc qua migration) — lưới chung, gốc 0.</summary>
        private static GridSystem? ReadLastGrid(Document doc)
        {
            try
            {
                DataEnvelope? envelope = doc.ReadOnly(tr => EnvelopeStore.ReadNamed(tr, doc.Database, GridStorage.LastGridKey));
                return GridStorage.IsGrid(envelope) ? PlacedGridStorage.Serializer.Unwrap(envelope!).System : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                ReadStored(e.Document); // nhớ mã dự án của bản vẽ (nhận ra block tool theo mã — 27/11)
            }

            Pending = null;
            RaiseChanged();
        }

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                _workingLevel.Remove(e.Document);
            }
        }

        private void OnSettingsChanged(object? sender, EventArgs e)
        {
            // Bản vẽ chưa có khung riêng → khung tạm lấy từ cao độ ở Cài đặt → báo giao diện nạp lại.
            if (!CurrentDrawingHasProject)
            {
                RaiseChanged();
            }
        }
    }
}
