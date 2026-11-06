using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Selection;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đếm gần đúng đối tượng trong Model cho khối "Quy trình" của tab Dự án (Quy chuẩn UI v2 — F3). Nhẹ theo quy tắc 20: CHỈ ĐỌC (OpenCloseTransaction),
    /// chỉ khi tab Dự án đang hiện, chỉ khi có block thêm / xóa hoặc sau lệnh TPA_* / đổi bản vẽ (không đếm lại sau mỗi LINE / MOVE), lúc rảnh, tối đa 2 giây
    /// một lần, bỏ qua khi đang có lệnh; lỗi chỉ ghi log.
    /// </summary>
    internal sealed class WorkflowWatcher : IDisposable
    {
        /// <summary>Bản vẽ rất lớn: đếm tới đây thì dừng (số chỉ để định hướng).</summary>
        private const int MaxEntities = 40000;

        private static readonly TimeSpan MinGap = TimeSpan.FromSeconds(2);

        private readonly ProjectService _service;
        private readonly WorkflowViewModel _viewModel;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private DateTime _last = DateTime.MinValue;
        private bool _queued;
        private bool _dirty = true;

        public WorkflowWatcher(ProjectService service, WorkflowViewModel viewModel)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _viewModel.ShownChanged += (sender, args) => Queue();
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDestroyed;
            AcApp.DocumentManager.DocumentActivated += OnActivated;
        }

        public void Dispose()
        {
            try
            {
                AcApp.DocumentManager.DocumentCreated -= OnCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnActivated;
                foreach (Document doc in _attached)
                {
                    Detach(doc);
                }

                if (_queued)
                {
                    AcApp.Idle -= OnIdle;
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
                doc.Database.ObjectAppended += OnObjectChanged;
                doc.Database.ObjectErased += OnObjectErased;
            }
        }

        private void Detach(Document doc)
        {
            doc.CommandEnded -= OnCommandEnded;
            doc.Database.ObjectAppended -= OnObjectChanged;
            doc.Database.ObjectErased -= OnObjectErased;
        }

        private void OnCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }
        }

        private void OnActivated(object sender, DocumentCollectionEventArgs e)
        {
            _dirty = true;
            Queue();
        }

        // Chỉ đánh dấu (rất nhẹ): đối tượng tool đều là block reference.
        private void OnObjectChanged(object sender, ObjectEventArgs e)
        {
            if (e.DBObject is BlockReference)
            {
                _dirty = true;
            }
        }

        private void OnObjectErased(object sender, ObjectErasedEventArgs e)
        {
            if (e.DBObject is BlockReference)
            {
                _dirty = true;
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (e.GlobalCommandName.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase))
            {
                _dirty = true; // thông tin dự án / tầng đổi qua lệnh TP-Arch
            }

            Queue();
        }

        private void Queue()
        {
            if (!_viewModel.IsShown || _queued || !_dirty)
            {
                return;
            }

            _queued = true;
            AcApp.Idle += OnIdle;
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || !_viewModel.IsShown)
            {
                AcApp.Idle -= OnIdle;
                _queued = false;
                return;
            }

            if (!string.IsNullOrEmpty(doc.CommandInProgress) || DateTime.UtcNow - _last < MinGap)
            {
                return; // còn lệnh / vừa đếm xong: đợi lần rảnh sau
            }

            AcApp.Idle -= OnIdle;
            _queued = false;
            _last = DateTime.UtcNow;
            _dirty = false;
            try
            {
                _viewModel.Update(Count(doc));
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Không đếm được quy trình dự án: " + ex.Message);
            }
        }

        private WorkflowFacts Count(Document doc)
        {
            ProjectModel project = _service.GetCurrent();
            var facts = new WorkflowFacts
            {
                HasProjectInfo = !string.IsNullOrWhiteSpace(project.Info?.Name),
                Levels = project.Levels?.Count ?? 0,
            };

            RXClass reference = RXObject.GetClass(typeof(BlockReference));
            doc.ReadOnly(tr =>
            {
                var space = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead);
                int seen = 0;
                foreach (ObjectId id in space)
                {
                    if (++seen > MaxEntities)
                    {
                        break;
                    }

                    if (!id.ObjectClass.IsDerivedFrom(reference))
                    {
                        continue;
                    }

                    Tally(facts, SelectionCensus.TypeOf(tr, id));
                }

                return 0;
            });

            return facts;
        }

        private static void Tally(WorkflowFacts facts, string? type)
        {
            switch (type)
            {
                case "tpa.gridaxis":
                    facts.GridAxes++;
                    break;
                case "tpa.wall":
                    facts.Walls++;
                    break;
                case "tpa.opening":
                    facts.Doors++;
                    break;
                case "tpa.column":
                    facts.Columns++;
                    break;
                case "tpa.beam":
                    facts.Beams++;
                    break;
                case "tpa.slab":
                    facts.Slabs++;
                    break;
                case "tpa.room":
                    facts.Rooms++;
                    break;
                case "tpa.furniture":
                    facts.Furniture++;
                    break;
                case "tpa.planview":
                case "tpa.sectionview":
                case "tpa.detailview":
                case "tpa.scenarioview":
                case "tpa.roomdeploy":
                case "tpa.model3d":
                    facts.Views++;
                    break;
                case "tpa.dimset":
                case "tpa.tagset":
                case "tpa.levelmark":
                    facts.Annotations++;
                    break;
                case "tpa.sheet":
                    facts.Sheets++;
                    break;
            }
        }
    }
}
