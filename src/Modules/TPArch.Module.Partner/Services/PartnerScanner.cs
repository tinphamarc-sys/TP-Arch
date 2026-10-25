using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Module.Partner.Services
{
    /// <summary>Kết quả quét MỘT file đối tác.</summary>
    internal sealed class PartnerScanResult
    {
        public string File { get; set; } = string.Empty;

        public List<PartnerChange> Changes { get; } = new List<PartnerChange>();

        /// <summary>File có mục lục (lưu bằng tool có module Đối tác) → biết được thứ bị xóa.</summary>
        public bool HasIndex { get; set; }

        /// <summary>Lúc tool lưu mục lục (≈ lúc gửi).</summary>
        public string IndexSavedAt { get; set; } = string.Empty;

        public string Error { get; set; } = string.Empty;

        public int Applicable => Changes.Count(c => c.CanApply);

        public int Conflicts => Changes.Count(c => c.Conflict);
    }

    /// <summary>
    /// Quét file đối tác (spec interop, Q4): đọc ngầm bằng ReadDwgFile (không mở lên màn hình, không sửa file đó), lấy hiện trạng + vân tay +
    /// mục lục, so 3 chiều với bản vẽ đang mở bằng <see cref="ChangeScanner"/>. Chỉ đọc — áp thay đổi: <see cref="PartnerApplyRunner"/>.
    /// </summary>
    internal static class PartnerScanner
    {
        public static PartnerScanResult Scan(string file, Database mine)
        {
            var result = new PartnerScanResult { File = file };
            try
            {
                List<ScannedObject> theirs;
                BimIndex? index;
                using (var side = new Database(false, true))
                {
                    side.ReadDwgFile(file, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    side.CloseInput(true);
                    using (Transaction tr = side.TransactionManager.StartTransaction())
                    {
                        theirs = Fingerprints.ScanModel(tr, side, KindOfUnstamped);
                        index = ReadIndex(tr, side);
                        tr.Commit();
                    }
                }

                List<ScannedObject> ours = mine.Run(tr => Fingerprints.ScanModel(tr, mine));
                result.HasIndex = index != null;
                result.IndexSavedAt = index?.SavedAt ?? string.Empty;
                result.Changes.AddRange(ChangeScanner.Compare(theirs, index?.Items ?? new List<BimFingerprint>(), ours));
                foreach (PartnerChange change in result.Changes)
                {
                    change.SourceFile = file;
                }
            }
            catch (System.Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                result.Error = ex.Message;
            }

            return result;
        }

        /// <summary>Block không có vân tay nhưng do tool đặt tên (TPA_…) — đối tác chèn thêm / dán từ file khác → "thêm mới".</summary>
        private static string? KindOfUnstamped(Transaction tr, BlockReference reference)
        {
            string name = Fingerprints.EffectiveName(tr, reference);
            if (name.StartsWith(TagSymbolRules.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Tag;
            }

            return name.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase) ? BimKinds.Symbol : null;
        }

        private static BimIndex? ReadIndex(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, InteropStorage.IndexKey);
            if (!InteropStorage.IsIndex(envelope))
            {
                return null;
            }

            try
            {
                return InteropStorage.Index.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
