using System;
using System.Collections.Generic;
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
                Set(change, ApplyStatuses.Unsupported, $"Chưa có bộ áp cho loại \"{BimKinds.DisplayName(change.Kind)}\" (sẽ có ở các bước I3–I8).");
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

        private static void Set(PartnerChange change, string status, string message)
        {
            change.ApplyStatus = status;
            change.ApplyMessage = message ?? string.Empty;
        }
    }
}
