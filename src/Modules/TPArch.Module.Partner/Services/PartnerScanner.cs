using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Interior;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Project;
using TPArch.Core.Walls;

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

        /// <summary>Quét chính file đang mở (đối tác sửa rồi bạn mở thẳng file đó) — gốc = vân tay / mục lục trong file.</summary>
        public bool IsSelf { get; set; }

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
                List<(IPartnerChangeSource Source, List<PartnerChange> Changes)> extra;
                AdoptionCatalog catalog = mine.Run(tr => Adopters.Catalog(tr, mine));
                using (var side = new Database(false, true))
                {
                    side.ReadDwgFile(file, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    side.CloseInput(true);
                    using (Transaction tr = side.TransactionManager.StartTransaction())
                    {
                        theirs = Fingerprints.ScanModel(tr, side, (t, r) => KindOfUnstamped(t, r, catalog));
                        theirs.AddRange(Adopters.ScanCurves(tr, side, catalog)); // nét trên layer tim tường (I8b)
                        index = ReadIndex(tr, side);
                        extra = ScanSources(tr, side, inOpenFile: false); // vùng gộp tường bị sửa (W4b)
                        tr.Commit();
                    }
                }

                List<ScannedObject> ours = mine.Run(tr => Fingerprints.ScanModel(tr, mine));
                result.HasIndex = index != null;
                result.IndexSavedAt = index?.SavedAt ?? string.Empty;
                result.Changes.AddRange(ChangeScanner.Compare(theirs, index?.Items ?? new List<BimFingerprint>(), ours));
                mine.Run(tr => result.Changes.RemoveAll(c => AlreadyMine(tr, mine, c, catalog)));
                mine.Run(tr => ResolveSources(tr, mine, extra));
                result.Changes.AddRange(extra.SelectMany(e => e.Changes));
                // ADR-0020: bóng trục chỉ mang nghĩa BIM khi sửa chữ (= đổi tên trục) — dời / xóa / chép bóng đi cùng thao tác trên trục, không thành dòng riêng.
                result.Changes.RemoveAll(c => c.Kind == BimKinds.GridBubble
                    && !(c.ChangeType == ChangeTypes.Modified && c.Field(ChangeFields.AttributePrefix + GridAxisObjects.NameTag) != null));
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

        /// <summary>
        /// "Quét file đang mở": file đối tác gửi lại được mở thẳng (không có bản của bạn để so) → so hiện trạng với vân tay + mục lục lưu trong
        /// chính file (lúc tool ghi / lưu lần cuối). Phía "của bạn" = trạng thái gốc → không có xung đột. Phải quét TRƯỚC khi lưu file bằng
        /// TP-Arch (lưu là ghi mục lục mới → mất dấu thứ đối tác xóa).
        /// </summary>
        public static PartnerScanResult ScanSelf(Database db, string name)
        {
            var result = new PartnerScanResult { File = name, IsSelf = true };
            List<(IPartnerChangeSource Source, List<PartnerChange> Changes)> extra = new List<(IPartnerChangeSource, List<PartnerChange>)>();
            (List<ScannedObject> actual, BimIndex? index) = db.Run(tr =>
            {
                AdoptionCatalog catalog = Adopters.Catalog(tr, db);
                List<ScannedObject> scanned = Fingerprints.ScanModel(tr, db, (t, r) => KindOfUnstamped(t, r, catalog));
                scanned.AddRange(Adopters.ScanCurves(tr, db, catalog)); // nét trên layer tim tường chưa thành tường (I8b)
                extra = ScanSources(tr, db, inOpenFile: true); // vùng gộp tường bị sửa ngay trong file (W4b)
                ResolveSources(tr, db, extra);
                return (scanned, ReadIndex(tr, db));
            });
            List<BimFingerprint> baseline = index?.Items ?? new List<BimFingerprint>();

            // Gốc của từng đối tượng: mục lục (kể cả thứ đã bị xóa) + vân tay trên đối tượng đóng sau lần lưu cuối.
            var mine = new Dictionary<string, ScannedObject>(StringComparer.Ordinal);
            foreach (BimFingerprint item in baseline.Where(i => i != null && !string.IsNullOrEmpty(i.BimId)))
            {
                mine[item.BimId] = new ScannedObject(item, item);
            }

            foreach (ScannedObject o in actual.Where(o => o.IsOriginal && !mine.ContainsKey(o.BimId)))
            {
                mine[o.BimId] = new ScannedObject(o.Stored!, o.Stored);
            }

            result.HasIndex = index != null;
            result.IndexSavedAt = index?.SavedAt ?? string.Empty;
            result.Changes.AddRange(ChangeScanner.Compare(actual, baseline, mine.Values, detectPartnerTool: false));
            result.Changes.AddRange(extra.SelectMany(e => e.Changes));
            foreach (PartnerChange change in result.Changes)
            {
                change.SourceFile = name;
                change.InOpenFile = true;
            }

            return result;
        }

        /// <summary>Nguồn thay đổi thêm của các module (vùng gộp tường — W4b); lỗi một nguồn chỉ ghi log, không hỏng cả lần quét.</summary>
        private static List<(IPartnerChangeSource Source, List<PartnerChange> Changes)> ScanSources(Transaction tr, Database db, bool inOpenFile)
        {
            var found = new List<(IPartnerChangeSource, List<PartnerChange>)>();
            foreach (IPartnerChangeSource source in PartnerChangeSources.All)
            {
                try
                {
                    found.Add((source, source.Scan(tr, db, inOpenFile).ToList()));
                }
                catch (System.Exception ex)
                {
                    PartnerRuntime.Logger?.Error("Lỗi khi quét thay đổi thêm của đối tác (" + source.GetType().Name + ").", ex);
                }
            }

            return found;
        }

        private static void ResolveSources(Transaction tr, Database mine, List<(IPartnerChangeSource Source, List<PartnerChange> Changes)> found)
        {
            foreach ((IPartnerChangeSource source, List<PartnerChange> changes) in found)
            {
                try
                {
                    source.Resolve(tr, mine, changes);
                }
                catch (System.Exception ex)
                {
                    changes.Clear();
                    PartnerRuntime.Logger?.Error("Lỗi khi ghép thay đổi thêm của đối tác với file đang mở (" + source.GetType().Name + ").", ex);
                }
            }
        }

        /// <summary>
        /// "Thêm mới" bên đối tác mà file của bạn cũng có y hệt (cùng handle, chưa có dữ liệu tool, cùng block / cùng đường) = thứ có từ trước khi gửi
        /// (vd. nét tim tường, block thư viện bạn chưa nhận nuôi) — không phải đối tác thêm → bỏ khỏi bảng.
        /// </summary>
        private static bool AlreadyMine(Transaction tr, Database mine, PartnerChange change, AdoptionCatalog catalog)
        {
            if (change.ChangeType != ChangeTypes.Added || change.Theirs is null || change.TheirHandle == 0
                || !mine.TryGetObjectId(new Handle(change.TheirHandle), out ObjectId id) || id.IsErased
                || !(Adopters.Capture(tr, tr.GetObject(id, OpenMode.ForRead), catalog) is BimFingerprint own))
            {
                return false;
            }

            return change.Kind == BimKinds.WallLine
                ? CurvePath.Same(own, change.Theirs)
                : ToolBlockNames.Same(own.Block, change.Theirs.Block) // tên khác mã dự án (27/11) vẫn là cùng block
                    && ChangeScanner.Diff(own, change.Theirs).Count == 0;
        }

        /// <summary>
        /// Block không có vân tay nhưng do tool đặt tên (TPA_…) hoặc là block thư viện bộ nhận nuôi biết (cửa / nội thất — I8b) — đối tác chèn thêm /
        /// dán từ file khác → "thêm mới".
        /// </summary>
        private static string? KindOfUnstamped(Transaction tr, BlockReference reference, AdoptionCatalog catalog)
        {
            if (!reference.ExtensionDictionary.IsNull && EnvelopeStore.Read(tr, reference) != null)
            {
                return null; // đối tượng tool vẽ trước khi có vân tay (bản cũ) — không phải đối tác chèn thêm
            }

            if (TPArch.Cad.AutoCAD.Sections.SectionEntities.IsBody(reference))
            {
                return null; // thân của cửa vẽ trên mặt cắt / mặt đứng: đi theo nét bao của nó
            }

            string name = ToolBlockNames.Canonical(Fingerprints.EffectiveName(tr, reference)); // tên theo mã dự án bất kỳ (27/11) → tên gốc TPA_…
            if (name.StartsWith(TagSymbolRules.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Tag;
            }

            if (name.StartsWith(OpeningObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Door;
            }

            if (name.StartsWith(WallObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Wall;
            }

            if (name.StartsWith(ComponentObjects.ColumnPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Column;
            }

            if (name.StartsWith(ComponentObjects.BeamPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Beam;
            }

            if (name.StartsWith(ComponentObjects.SlabPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Slab;
            }

            if (name.StartsWith(SymbolObjects.LevelMarkPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.LevelMark;
            }

            if (name.StartsWith(SymbolObjects.PlanTitlePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.PlanTitle;
            }

            if (name.StartsWith(GridBubble.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.GridBubble; // ADR-0020: mỗi bóng trục một block
            }

            if (name.StartsWith(GridAxisObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.GridAxis; // I9: mỗi trục một block
            }

            if (name.StartsWith(GridObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Grid;
            }

            if (name.StartsWith(SymbolObjects.SectionCutPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.SectionCut;
            }

            if (name.StartsWith(SymbolObjects.SectionPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Section;
            }

            if (name.StartsWith(SymbolObjects.CalloutPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Callout;
            }

            if (name.StartsWith(SymbolObjects.DetailPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Detail;
            }

            if (name.StartsWith(SheetObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Sheet;
            }

            if (name.StartsWith(InteriorObjects.RoomPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Room;
            }

            if (name.StartsWith(InteriorObjects.FurniturePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BimKinds.Furniture;
            }

            return catalog.KindOfBlock(name) ?? (name.StartsWith("TPA_", StringComparison.OrdinalIgnoreCase) ? BimKinds.Symbol : null);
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
