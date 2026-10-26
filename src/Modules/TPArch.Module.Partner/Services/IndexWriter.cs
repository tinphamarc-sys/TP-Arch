using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Partner.Services
{
    /// <summary>
    /// Ghi mục lục <see cref="InteropStorage.IndexKey"/> (mọi đối tượng có vân tay, chỉ bản gốc) vào NOD ngay trước mỗi lần LƯU file.
    /// File đối tác lưu bằng AutoCAD thường không có module này → mục lục trong file đối tác = danh sách lúc gửi → quét biết thứ bị xóa.
    /// Lỗi ở đây chỉ ghi log — không bao giờ làm hỏng lệnh lưu.
    /// </summary>
    internal sealed class IndexWriter : IDisposable
    {
        private readonly ITpaLogger _logger;
        private readonly HashSet<Database> _attached = new HashSet<Database>();
        private bool _disposed;

        public IndexWriter(ITpaLogger logger)
        {
            _logger = logger;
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
                foreach (Database db in _attached.ToList())
                {
                    db.BeginSave -= OnBeginSave;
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
            Database? db = doc?.Database;
            if (db != null && _attached.Add(db))
            {
                db.BeginSave += OnBeginSave;
            }
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            Database? db = e.Document?.Database;
            if (db != null && _attached.Remove(db))
            {
                db.BeginSave -= OnBeginSave;
            }
        }

        private void OnBeginSave(object sender, DatabaseIOEventArgs e)
        {
            if (!(sender is Database db))
            {
                return;
            }

            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    List<ScannedObject> objects = Fingerprints.ScanModel(tr, db);
                    bool hadIndex = EnvelopeStore.ReadNamed(tr, db, InteropStorage.IndexKey) != null;
                    if (objects.Count > 0 || hadIndex)
                    {
                        BimIndex index = InteropStorage.BuildIndex(objects, DateTime.UtcNow);
                        EnvelopeStore.WriteNamed(tr, db, InteropStorage.IndexKey, InteropStorage.Index.Wrap(index));
                    }

                    tr.Commit();
                }
            }
            catch (System.Exception ex)
            {
                _logger.Error("Không ghi được mục lục đối tượng (TPA_INDEX) khi lưu — quét file đối tác sẽ không biết thứ bị xóa.", ex);
            }
        }
    }
}
