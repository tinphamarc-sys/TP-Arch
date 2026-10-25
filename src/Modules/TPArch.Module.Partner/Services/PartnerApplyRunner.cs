using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;

namespace TPArch.Module.Partner.Services
{
    /// <summary>
    /// Áp các thay đổi đã chọn vào bản vẽ đang mở — khung an toàn (spec interop "Tab Đối tác", Q2):
    /// <list type="number">
    /// <item>xung đột → không áp (ghi lý do);</item>
    /// <item>mỗi mục một giao dịch CON: bộ áp lỗi / ném lỗi / không hỗ trợ → hoàn tác riêng mục đó, các mục khác vẫn áp;</item>
    /// <item>bộ áp tự kiểm tra trước / sau (đối tượng còn đọc được dữ liệu BIM);</item>
    /// <item>ghi nhật ký <see cref="ChangeLogStorage.Key"/> trong cùng giao dịch ngoài.</item>
    /// </list>
    /// Gọi TRONG lệnh (document đã khóa). Kết quả ghi vào <see cref="PartnerChange.ApplyStatus"/> / <see cref="PartnerChange.ApplyMessage"/>.
    /// </summary>
    internal static class PartnerApplyRunner
    {
        public static void Apply(Database db, IReadOnlyList<PartnerChange> changes, Action<string, Exception>? logError = null)
        {
            var entries = new List<ChangeLogEntry>();
            foreach (IGrouping<string, PartnerChange> kind in changes.Where(c => !c.Conflict).GroupBy(c => c.Kind))
            {
                if (PartnerAppliers.Find(kind.Key) is IPartnerApplierPreparation preparation)
                {
                    try
                    {
                        preparation.Prepare(db, kind.ToList(), new List<string>());
                    }
                    catch (System.Exception ex)
                    {
                        logError?.Invoke("Lỗi khi chuẩn bị áp thay đổi của đối tác.", ex);
                    }
                }
            }

            db.Run(outer =>
            {
                foreach (PartnerChange change in changes)
                {
                    if (ApplyStatuses.IsDone(change.ApplyStatus))
                    {
                        continue;
                    }

                    ApplyOne(db, change, logError);
                    entries.Add(ChangeLog.EntryFor(change, DateTime.UtcNow));
                }

                if (entries.Count > 0)
                {
                    ChangeLog log = PartnerState.ReadLog(outer, db) ?? new ChangeLog();
                    log.Append(entries);
                    EnvelopeStore.WriteNamed(outer, db, ChangeLogStorage.Key, ChangeLogStorage.Serializer.Wrap(log));
                }
            });
        }

        private static void ApplyOne(Database db, PartnerChange change, Action<string, Exception>? logError)
        {
            if (change.Conflict)
            {
                Set(change, ApplyStatuses.Skipped, change.ConflictReason);
                return;
            }

            IPartnerApplier? applier = PartnerAppliers.Find(change.Kind);
            if (applier is null)
            {
                Set(change, ApplyStatuses.Unsupported, $"Chưa có bộ áp cho loại \"{BimKinds.DisplayName(change.Kind)}\" (sẽ có ở các bước I7b–I8).");
                return;
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                try
                {
                    PartnerApplyResult result = applier.Apply(tr, db, change);
                    if (result.Error.Length > 0)
                    {
                        tr.Abort();
                        Set(change, ApplyStatuses.Error, result.Error);
                    }
                    else if (!result.Supported)
                    {
                        tr.Abort();
                        Set(change, ApplyStatuses.Unsupported, string.Join(" ", result.Warnings));
                    }
                    else
                    {
                        EraseLeftoverCopy(tr, db, change);
                        tr.Commit();
                        Set(change, result.Warnings.Count > 0 ? ApplyStatuses.Partial : ApplyStatuses.Applied, string.Join(" ", result.Warnings));
                    }
                }
                catch (System.Exception ex)
                {
                    tr.Abort();
                    Set(change, ApplyStatuses.Error, ex.Message);
                    logError?.Invoke("Lỗi khi áp thay đổi của đối tác: " + change.Summary, ex);
                }
            }
        }

        /// <summary>
        /// "Quét file đang mở": bản sao / bản thay chỗ của đối tác nằm ngay trong file này — bộ áp đã vẽ lại đối tượng chuẩn nên xóa bản đó
        /// (chỉ khi nó vẫn là bản chưa đồng bộ: vân tay ghi handle khác).
        /// </summary>
        private static void EraseLeftoverCopy(Transaction tr, Database db, PartnerChange change)
        {
            if (!change.InOpenFile || change.TheirHandle == 0 || change.TheirHandle == change.MyHandle
                || !db.TryGetObjectId(new Handle(change.TheirHandle), out ObjectId id) || id.IsErased)
            {
                return;
            }

            DBObject leftover = tr.GetObject(id, OpenMode.ForRead);
            if (Fingerprints.Read(tr, leftover) is BimFingerprint stored && stored.Handle != change.TheirHandle)
            {
                leftover.UpgradeOpen();
                leftover.Erase();
            }
        }

        private static void Set(PartnerChange change, string status, string message)
        {
            change.ApplyStatus = status;
            change.ApplyMessage = message ?? string.Empty;
        }
    }
}
