using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Partner.Services
{
    /// <summary>Phần trạng thái tab Đối tác cần (không kiểu AutoCAD — rule wpf-mvvm 7).</summary>
    public interface IPartnerState
    {
        /// <summary>Có lần quét mới / vừa áp / đổi bản vẽ → tab nạp lại.</summary>
        event EventHandler? Changed;

        bool HasScan { get; }

        /// <summary>Tóm tắt lần quét gần nhất (nhiều dòng).</summary>
        string ScanSummary { get; }

        /// <summary>Các mục nhật ký mới nhất của bản vẽ đang mở (mới nhất trước).</summary>
        IReadOnlyList<ChangeLogEntry> RecentLog(int count);
    }

    /// <summary>Kết quả quét + nhật ký cho tab Đối tác. Đọc nhật ký bằng ReadOnly (gọi từ tab, ngoài lệnh — không khóa, không tạo bước UNDO).</summary>
    internal sealed class PartnerState : IPartnerState, IDisposable
    {
        public PartnerState()
        {
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
        }

        public event EventHandler? Changed;

        /// <summary>Kết quả lần quét gần nhất (mỗi file một mục); trạng thái áp ghi thẳng vào <see cref="PartnerChange"/>.</summary>
        public List<PartnerScanResult> Results { get; } = new List<PartnerScanResult>();

        public bool HasScan => Results.Count > 0;

        public string ScanSummary
        {
            get
            {
                if (Results.Count == 0)
                {
                    return "Chưa quét file đối tác nào. Bấm \"Quét file đối tác…\" rồi chọn file (hoặc thư mục) đối tác gửi lại.";
                }

                return string.Join("\n", Results.Select(r =>
                {
                    string name = Path.GetFileName(r.File) + (r.IsSelf ? " (file đang mở)" : string.Empty);
                    if (r.Error.Length > 0)
                    {
                        return $"{name}: không đọc được — {r.Error}";
                    }

                    int done = r.Changes.Count(c => ApplyStatuses.IsDone(c.ApplyStatus));
                    return $"{name}: {r.Changes.Count} thay đổi — {r.Applicable} áp được, {r.Conflicts} xung đột, {done} đã áp"
                        + (r.HasIndex ? string.Empty : " (file không có mục lục: chưa biết thứ bị xóa)");
                }));
            }
        }

        public IReadOnlyList<ChangeLogEntry> RecentLog(int count)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return Array.Empty<ChangeLogEntry>();
            }

            try
            {
                ChangeLog? log = doc.ReadOnly(tr => ReadLog(tr, doc.Database));
                return log is null
                    ? (IReadOnlyList<ChangeLogEntry>)Array.Empty<ChangeLogEntry>()
                    : log.Entries.AsEnumerable().Reverse().Take(Math.Max(count, 0)).ToList();
            }
            catch (System.Exception)
            {
                return Array.Empty<ChangeLogEntry>();
            }
        }

        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            try
            {
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        internal static ChangeLog? ReadLog(Autodesk.AutoCAD.DatabaseServices.Transaction tr, Autodesk.AutoCAD.DatabaseServices.Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ChangeLogStorage.Key);
            if (!ChangeLogStorage.IsChangeLog(envelope))
            {
                return null;
            }

            try
            {
                return ChangeLogStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e) => RaiseChanged();
    }
}
