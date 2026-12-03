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
    /// Theo dõi bộ dữ liệu chung (spec project-share): đổi / mở bản vẽ, sau lệnh TP-Arch, lưu, gắn / tải lại xref → lúc rảnh so bộ (chỉ đọc) → icon Đồng bộ; có mục ngầm (không đổi
    /// bản vẽ) → gửi lệnh đồng bộ ngầm. KHÔNG bao giờ tự sửa bản vẽ (câu 6). Sự kiện chỉ ghi nhớ, xét MỘT lần lúc rảnh (mục 33). Lỗi chỉ ghi log.
    /// </summary>
    internal sealed class ProjectShareWatcher : IDisposable
    {
        private static readonly string[] OtherCommands = { "QSAVE", "SAVE", "SAVEAS", "XATTACH", "XREF", "-XREF", "XRELOAD", "XLOAD", "OPEN", "CLOSE", "U", "UNDO", "REDO", "MREDO" };

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private Document? _pending;
        private bool _idleHooked;
        private bool _disposed;

        /// <summary>Lần đồng bộ ngầm đã gửi (bản vẽ + dấu các mục) — không gửi lặp khi lệnh lỗi.</summary>
        private (Document Doc, string Key)? _sent;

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
                    doc.CommandEnded -= OnCommandEnded;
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
                e.Document.CommandEnded -= OnCommandEnded;
            }

            if (ReferenceEquals(_pending, e.Document))
            {
                _pending = null;
            }

            if (_sent.HasValue && ReferenceEquals(_sent.Value.Doc, e.Document))
            {
                _sent = null;
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            string name = (e.GlobalCommandName ?? string.Empty).TrimStart('_', '.', '-').ToUpperInvariant();
            if (sender is Document doc && (name.StartsWith("TPA_", StringComparison.Ordinal) || OtherCommands.Contains(name)))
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

            List<string> lines = plan.Pending.SelectMany(t => t.Lines).Distinct().ToList();
            string from = string.Join(", ", plan.Pending.Select(t => t.From.Name).Distinct());
            ShareUiState.Set(self.Share != null, self.Share?.MainName ?? string.Empty, lines, from, candidates);

            if (plan.Quiet.Count == 0)
            {
                _sent = null;
                return;
            }

            string key = string.Join("|", plan.Quiet.Select(t => t.Section + "=" + t.Hash));
            if (_sent.HasValue && ReferenceEquals(_sent.Value.Doc, doc) && _sent.Value.Key == key)
            {
                return; // đã gửi mà vẫn còn (lệnh lỗi / bị hủy) → không gửi lặp
            }

            if (BlockEditState.IsEditing())
            {
                return;
            }

            _sent = (doc, key);
            EditSync.SendFollowUp(doc, ProjectCommandNames.ShareSync, activate: false); // thiết lập chưa đụng bản vẽ: ngầm (câu 2b)
        }
    }
}
