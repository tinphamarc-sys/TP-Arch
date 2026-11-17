using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.UI.Shell;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Tầng đang vẽ đi theo khung mặt bằng đang xem (người dùng yêu cầu 27/10, spec docs/specs/project/working-level.md): lúc rảnh, tâm màn hình
    /// (VIEWCTR) đổi chỗ và bước vào khung mặt bằng của tầng khác → đổi tầng đang vẽ (Core <see cref="LevelFollow"/>). Chỉ đọc bản vẽ.
    /// Danh sách khung nhớ tạm theo bản vẽ, đọc lại sau mỗi lệnh. Tắt được (ô tầng › Theo khung đang xem, nhớ ở ui.json).
    /// </summary>
    internal sealed class LevelViewFollower : ILevelFollowOption, IDisposable
    {
        private const int IntervalMs = 350;

        private readonly ProjectService _service;
        private readonly Dictionary<Document, LevelFollow> _follow = new Dictionary<Document, LevelFollow>();
        private readonly Dictionary<Document, List<(string LevelId, Vector2 Origin, double Angle)>> _frames =
            new Dictionary<Document, List<(string LevelId, Vector2 Origin, double Angle)>>();
        private Document? _lastDoc;
        private Point3d _lastCenter;
        private int _lastTick;
        private bool _subscribed;

        public LevelViewFollower(ProjectService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            AcApp.Idle += OnIdle;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            foreach (Document doc in AcApp.DocumentManager)
            {
                doc.CommandEnded += OnCommandEnded;
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            _subscribed = true;
        }

        /// <summary>Bật / tắt chế độ tự theo khung (đổi trên ô tầng hoặc thanh trạng thái).</summary>
        public event EventHandler? FollowChanged;

        public bool FollowView
        {
            get => !ShellPreferences.Current.ManualLevel;
            set
            {
                if (FollowView == value)
                {
                    return;
                }

                ShellPreferences.Current.ManualLevel = !value;
                ShellPreferences.Current.Save();
                foreach (LevelFollow follow in _follow.Values)
                {
                    follow.Reset();
                }

                _lastDoc = null; // lần rảnh sau tính lại ngay
                FollowChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Dispose()
        {
            if (!_subscribed)
            {
                return;
            }

            _subscribed = false;
            try
            {
                AcApp.Idle -= OnIdle;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                foreach (Document doc in AcApp.DocumentManager)
                {
                    doc.CommandEnded -= OnCommandEnded;
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng: bỏ qua.
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null)
            {
                e.Document.CommandEnded += OnCommandEnded;
            }
        }

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document is null)
            {
                return;
            }

            e.Document.CommandEnded -= OnCommandEnded;
            _follow.Remove(e.Document);
            _frames.Remove(e.Document);
            if (ReferenceEquals(_lastDoc, e.Document))
            {
                _lastDoc = null;
            }
        }

        /// <summary>Lệnh xong (vẽ / xóa / dời khung, lưu lưới…) → đọc lại khung lần sau.</summary>
        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                _frames.Remove(doc);
                if (ReferenceEquals(_lastDoc, doc))
                {
                    _lastDoc = null;
                }
            }
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            if (!FollowView || unchecked(Environment.TickCount - _lastTick) < IntervalMs)
            {
                return;
            }

            _lastTick = Environment.TickCount;
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress)
                    || !Equals(Convert.ToInt32(AcApp.GetSystemVariable("TILEMODE")), 1))
                {
                    return;
                }

                var center = (Point3d)AcApp.GetSystemVariable("VIEWCTR");
                if (ReferenceEquals(doc, _lastDoc) && center.DistanceTo(_lastCenter) < TPArch.Core.Geometry.Tolerance.Length)
                {
                    return;
                }

                _lastDoc = doc;
                _lastCenter = center;
                Point3d world = center.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                Check(doc, new Vector2(world.X, world.Y));
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi dò khung mặt bằng đang xem.", ex);
            }
        }

        private void Check(Document doc, Vector2 point)
        {
            ProjectModel project = _service.GetCurrent();
            if (project.Levels.Count < 2)
            {
                return;
            }

            if (!_frames.TryGetValue(doc, out List<(string LevelId, Vector2 Origin, double Angle)>? frames))
            {
                frames = new List<(string LevelId, Vector2 Origin, double Angle)>();
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var entry in ViewReader.All(tr, doc.Database).Plans)
                    {
                        frames.Add((entry.View.LevelId, new Vector2(entry.View.OriginX, entry.View.OriginY), entry.View.Angle));
                    }

                    tr.Commit();
                }

                _frames[doc] = frames;
            }

            string? frameLevel = null;
            if (frames.Count > 0)
            {
                ProjectSettings? settings = ProjectRuntime.Settings?.GetCurrent();
                foreach (var frame in frames)
                {
                    double radius = settings is null ? 0 : GridBubble.Reach(LevelScales.Of(project, settings, frame.LevelId)); // khung bao theo tỷ lệ tầng (B6c)
                    if (ViewRules.Contains(project.Grid, radius, frame.Origin, frame.Angle, point))
                    {
                        frameLevel = frame.LevelId;
                        break;
                    }
                }
            }

            if (!_follow.TryGetValue(doc, out LevelFollow? follow))
            {
                _follow[doc] = follow = new LevelFollow();
            }

            string? next = follow.Update(frameLevel, project.CurrentLevelId);
            BuildingLevel? level = next is null ? null : project.Levels.Find(l => l.Id == next);
            if (level is null)
            {
                return;
            }

            _service.SetWorkingLevel(level.Id);
            doc.Editor.WriteMessage($"\nTP-Arch: tầng đang vẽ → {level.Name} ({ProjectRules.FormatCos(level.Elevation)}), theo khung đang xem.\n");
        }
    }
}
