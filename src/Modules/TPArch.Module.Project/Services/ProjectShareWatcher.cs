using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Theo dõi bộ dữ liệu chung (spec project-share): đổi / mở bản vẽ, sau lệnh TP-Arch, lưu, gắn / tải lại xref → lúc rảnh so bộ (chỉ đọc) → icon Đồng bộ báo cập nhật. KHÔNG tự
    /// ghi, không gửi lệnh (người dùng 03/12: báo → bấm cập nhật mới ghi thông tin). Giờ sửa từng mục ghi cùng lệnh làm đổi (<c>EnvelopeStore.WriteNamed</c>) — không ghi lúc lưu. Sự kiện chỉ ghi nhớ, xét MỘT lần lúc rảnh
    /// (mục 33). Lỗi chỉ ghi log.
    /// </summary>
    internal sealed class ProjectShareWatcher : IDisposable
    {
        private static readonly string[] OtherCommands = { "QSAVE", "SAVE", "SAVEAS", "XATTACH", "XREF", "-XREF", "XRELOAD", "XLOAD", "OPEN", "CLOSE", "U", "UNDO", "REDO", "MREDO" };

        /// <summary>
        /// Lệnh tool TỰ gửi ngay sau thao tác người dùng (dời tag phòng, dời chữ, sửa ký hiệu, dim, bảng, khung…) — chỉ vẽ lại / đọc lại đối tượng vừa sửa, không đổi dữ liệu chung
        /// (thông tin dự án, tầng, thiết lập, kiểu) → không so bộ (13/12: mỗi lần dời tên phòng thêm ~70 ms so bộ thừa).
        /// </summary>
        private static readonly HashSet<string> FollowUps = new HashSet<string>(StringComparer.Ordinal)
        {
            ProjectCommandNames.RoomDeploySync, ProjectCommandNames.RoomDeployCeilingEdge, ProjectCommandNames.DimSyncAuto, ProjectCommandNames.SymbolSyncAuto,
            ProjectCommandNames.GroupMoveAuto, ProjectCommandNames.ViewFollowAuto,
            "TPA_INTERIOR_SYNC_AUTO", "TPA_SHEET_SYNC_AUTO", "TPA_TABLE_SYNC_AUTO", "TPA_CEILING_MOLDING_SYNC_AUTO", "TPA_SKIRTING_DOORS_AUTO", "TPA_ROOM_WALLS_AUTO",
        };

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private Document? _pending;
        private bool _idleHooked;
        private bool _disposed;

        public ProjectShareWatcher()
        {
            DocumentCollection docs = AcApp.DocumentManager;
            foreach (Document doc in docs)
            {
                Attach(doc);
            }

            docs.DocumentCreated += OnCreated;
            docs.DocumentActivated += OnActivated;
            docs.DocumentToBeDestroyed += OnDestroyed;
            Request(docs.MdiActiveDocument);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                DocumentCollection docs = AcApp.DocumentManager;
                docs.DocumentCreated -= OnCreated;
                docs.DocumentActivated -= OnActivated;
                docs.DocumentToBeDestroyed -= OnDestroyed;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }

                if (_idleHooked)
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

        /// <summary>Xét lại ngay lúc rảnh (sau lệnh gán / áp).</summary>
        public void Request(Document? doc)
        {
            if (doc is null || _disposed)
            {
                return;
            }

            _pending = doc;
            if (!_idleHooked)
            {
                _idleHooked = true;
                AcApp.Idle += OnIdle;
            }
        }

        private void Attach(Document doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.CommandEnded += OnCommandEnded;
            }
        }

        private void Detach(Document doc)
        {
            try
            {
                doc.CommandEnded -= OnCommandEnded;
            }
            catch (System.Exception)
            {
                // Bản vẽ đang đóng.
            }
        }


        private void OnCreated(object sender, DocumentCollectionEventArgs e)
        {
            Attach(e.Document);
            Request(AcApp.DocumentManager.MdiActiveDocument); // tab mới mở có bộ → tab đang xem có ứng viên
        }

        private void OnActivated(object sender, DocumentCollectionEventArgs e) => Request(e.Document);

        private void OnDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }

            if (e.Document != null)
            {
                ProjectShareStore.Forget(e.Document);
            }

            if (ReferenceEquals(_pending, e.Document))
            {
                _pending = null;
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            string name = (e.GlobalCommandName ?? string.Empty).TrimStart('_', '.', '-').ToUpperInvariant();
            // Lệnh tool tự gửi sau MỌI lần sửa (dời chữ, dời hình, dời tag phòng…) không đổi dữ liệu chung → không so bộ (13/12: bớt việc thừa sau mỗi thao tác).
            if (sender is Document doc && !FollowUps.Contains(name) && (name.StartsWith("TPA_", StringComparison.Ordinal) || OtherCommands.Contains(name)))
            {
                Request(AcApp.DocumentManager.MdiActiveDocument ?? doc);
            }
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;
            _idleHooked = false;
            Document? doc = _pending;
            _pending = null;
            if (doc is null || doc.IsDisposed || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            if (!string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Request(doc); // đang có lệnh: xét sau
                return;
            }

            try
            {
                Evaluate(doc);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi so bộ dữ liệu chung.", ex);
            }
        }

        private void Evaluate(Document doc)
        {
            var timer = new RedrawTimer();
            (ShareFile self, List<ShareFile> open, SharePlan plan) = ProjectShareStore.Evaluate(doc);
            timer.Step("so");
            timer.Log("Bộ dữ liệu chung: so bộ");

            // Ứng viên gán / đổi bộ: tab đang mở có bộ khác bộ của file này (câu 4) — bộ giống nhau gộp một dòng.
            var candidates = new List<ShareCandidate>();
            foreach (IGrouping<string, ShareFile> group in open.Where(o => o.Share != null && o.Share.Id != self.Share?.Id).GroupBy(ProjectShareRules.GroupKey))
            {
                ShareFile first = group.First();
                string files = string.Join(", ", group.Select(g => g.Name).Distinct().Take(4));
                string main = first.Share!.MainName.Length > 0 ? first.Share.MainName : first.Name;
                candidates.Add(new ShareCandidate(group.Key, string.Equals(files, main, StringComparison.OrdinalIgnoreCase) ? main : $"{main} ({files})"));
            }

            // Mọi cập nhật (kể cả thiết lập chưa đụng bản vẽ) chỉ BÁO; người dùng bấm icon mới ghi (03/12).
            List<ShareTake> takes = plan.Pending.Concat(plan.Quiet).ToList();
            List<string> lines = takes.SelectMany(t => t.Lines).Distinct().ToList();
            string from = string.Join(", ", takes.Select(t => t.From.Name).Distinct());
            ShareUiState.Set(self.Share != null, self.Share?.MainName ?? string.Empty, lines, from, candidates);
        }
    }
}
