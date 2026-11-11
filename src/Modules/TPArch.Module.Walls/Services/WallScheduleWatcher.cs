using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using TPArch.Cad.AutoCAD.Interop;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// R6a: sau lệnh cửa (TPA_OPENING_*), kiểu / thư viện cửa (TPA_DOOR*) và thiết lập lanh tô (TPA_LINTEL*, module Cấu kiện), nếu bản vẽ có
    /// bảng thống kê tường / cửa thì gửi TPA_WALL_SCHEDULE_UPDATE (không hiện lệnh). Lệnh tường (TPA_WALL_*) tự cập nhật qua AutoJoin.
    /// </summary>
    internal sealed class WallScheduleWatcher : IDisposable
    {
        private static readonly string[] Prefixes = { "TPA_OPENING", "TPA_DOOR", "TPA_LINTEL" };

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public WallScheduleWatcher()
        {
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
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
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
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

        private static void OnCommandEnded(object sender, CommandEventArgs e)
        {
            string name = e.GlobalCommandName ?? string.Empty;
            // TPA_OPENING_QUICKEDIT tự cập nhật bảng trong lệnh (một bước UNDO, giữ lựa chọn cửa — 28/10).
            if (!(sender is Document doc) || !Prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                || name.IndexOf("SCHEDULE", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(name, WallCommandNames.OpeningQuickEdit, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                bool any;
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    any = WallScheduleRenderer.Any(tr, doc.Database);
                    tr.Commit();
                }

                if (any)
                {
                    EditSync.SendFollowUp(doc, WallCommandNames.ScheduleUpdate, false);
                }
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không cập nhật được bảng thống kê tường / cửa sau lệnh cửa.", ex);
            }
        }
    }
}
