using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using TPArch.Cad.AutoCAD.Interop;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Lanh tô tính theo cửa (R3d) → sau lệnh tường / cửa của module Tường (TPA_WALL_*, TPA_OPENING_*, TPA_DOOR*), nếu bản vẽ có bảng thống
    /// kê cấu kiện thì gửi TPA_COMPONENT_SCHEDULE_UPDATE (không hiện lệnh) để bảng khớp. Module Tường không cần biết module Cấu kiện.
    /// </summary>
    internal sealed class ComponentScheduleWatcher : IDisposable
    {
        private static readonly string[] Prefixes = { "TPA_WALL", "TPA_OPENING", "TPA_DOOR" };

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public ComponentScheduleWatcher()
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
            if (!(sender is Document doc) || !Prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                || name.IndexOf("SCHEDULE", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            try
            {
                bool any;
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    any = ComponentScheduleRenderer.Any(tr, doc.Database);
                    tr.Commit();
                }

                if (any)
                {
                    EditSync.SendFollowUp(doc, ComponentCommandNames.ScheduleUpdate, false);
                }
            }
            catch (System.Exception ex)
            {
                ComponentsRuntime.Logger?.Error("Không cập nhật được bảng thống kê cấu kiện sau lệnh tường / cửa.", ex);
            }
        }
    }
}
