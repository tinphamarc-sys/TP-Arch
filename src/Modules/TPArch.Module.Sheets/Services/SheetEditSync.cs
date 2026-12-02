using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Đồng bộ khung tên sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I7): EATTEDIT sửa TEN_BAN_VE / NGAY → dữ liệu khung; số hiệu / tỷ lệ /
    /// thông tin dự án → về như cũ + báo (sửa ở tool); dời / COPY khung → vân tay mới (bản sao = khung mới, đánh số lại). Bộ theo dõi dùng chung:
    /// <see cref="EditSync"/> → <c>TPA_SHEET_SYNC_AUTO</c>.
    /// </summary>
    internal static class SheetEditSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            foreach (BlockReference reference in Sheets(tr, db, scope))
            {
                if (Fingerprints.Read(tr, reference) is BimFingerprint stored
                    && (stored.Handle != reference.Handle.Value
                        || ToolBlocks.RelevantChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0
                        || ScaleEdit(tr, reference, stored) != null))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Khung người dùng đổi Scale bằng lệnh AutoCAD (Properties Scale X, SCALE) — 23/11: Scale = tỷ lệ khung → tỷ lệ mới (đổi qua đúng đường của bảng nhỏ: hình bên trong vẽ lại
        /// theo). Trả (handle, khổ, hướng, tỷ lệ mới) từng khung.
        /// </summary>
        public static List<(long Handle, string Id, string Paper, bool Landscape, double Scale)> ScaleEdits(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<(long, string, string, bool, double)>();
            foreach (BlockReference reference in Sheets(tr, db, scope))
            {
                if (Fingerprints.Read(tr, reference) is BimFingerprint stored && ScaleEdit(tr, reference, stored) is (string id, string paper, bool landscape, double scale))
                {
                    result.Add((reference.Handle.Value, id, paper, landscape, scale));
                }
            }

            return result;
        }

        /// <summary>Khung có Scale sửa tay chưa đồng bộ (= tỷ lệ mới) — vẽ lại hàng loạt không được đặt Scale về cũ im lặng (ADR-0011 nguyên tắc 4).</summary>
        public static bool HasScaleEdit(Transaction tr, BlockReference reference) =>
            Fingerprints.Read(tr, reference) is BimFingerprint stored && ScaleEdit(tr, reference, stored) != null;

        private static (string Id, string Paper, bool Landscape, double Scale)? ScaleEdit(Transaction tr, BlockReference reference, BimFingerprint stored)
        {
            if (stored.Handle != reference.Handle.Value
                || !ChangeScanner.Diff(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Any(f => f.Field == ChangeFields.Scale)
                || !(EnvelopeStore.Read(tr, reference) is DataEnvelope envelope) || !SheetStorage.IsSheet(envelope))
            {
                return null;
            }

            SheetFrame frame = SheetStorage.Sheets.Unwrap(envelope);
            string blockName = ((BlockTableRecord)tr.GetObject(TPArch.Cad.AutoCAD.Interop.ToolBlocks.DefinitionOf(reference), OpenMode.ForRead)).Name;
            double scale = SheetObjects.ScaleFromInsert(blockName, frame.Scale, reference.ScaleFactors.X);
            return scale > 0 && Math.Abs(scale - frame.Scale) > 1e-6 ? (frame.Id, frame.Paper, frame.Landscape, scale) : ((string, string, bool, double)?)null;
        }

        /// <summary>Sửa của các khung trong phạm vi: mã khung → trường đã đổi; handle các khung đã xét.</summary>
        public static (Dictionary<string, List<FieldChange>> Edits, HashSet<long> Handles) Collect(Transaction tr, Database db, ICollection<long>? scope)
        {
            var edits = new Dictionary<string, List<FieldChange>>(StringComparer.Ordinal);
            var handles = new HashSet<long>();
            foreach (BlockReference reference in Sheets(tr, db, scope))
            {
                if (!(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue;
                }

                List<FieldChange> fields = ToolBlocks.RelevantChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind));
                if (stored.Handle == reference.Handle.Value && fields.Count == 0)
                {
                    continue;
                }

                handles.Add(reference.Handle.Value);
                if (stored.Handle == reference.Handle.Value && EnvelopeStore.Read(tr, reference) is DataEnvelope envelope && SheetStorage.IsSheet(envelope))
                {
                    edits[SheetStorage.Sheets.Unwrap(envelope).Id] = fields;
                }
            }

            return (edits, handles);
        }

        /// <summary>Áp các sửa vào danh sách khung (gọi trong SheetsCommands.Rewrite); trả thông báo.</summary>
        public static List<string> Apply(List<SheetFrame> frames, Dictionary<string, List<FieldChange>> edits)
        {
            var messages = new List<string>();
            foreach (SheetFrame frame in frames)
            {
                if (!edits.TryGetValue(frame.Id, out List<FieldChange>? fields))
                {
                    continue;
                }

                SheetFrame work = JsonCodec.Deserialize<SheetFrame>(JsonCodec.Serialize(frame));
                SheetSyncResult result = SheetObjects.Apply(work, fields);
                if (!result.Ok)
                {
                    messages.AddRange(result.Errors.Select(e => $"khung {frame.Number}: {e} — trả về như cũ"));
                    continue;
                }

                frame.Name = work.Name;
                frame.Date = work.Date;
                if (result.Changed)
                {
                    messages.Add($"cập nhật khung {frame.Number}");
                }

                messages.AddRange(result.Notes);
            }

            return messages;
        }

        private static IEnumerable<BlockReference> Sheets(Transaction tr, Database db, ICollection<long>? scope)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass) || (scope != null && !scope.Contains(id.Handle.Value)))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!reference.ExtensionDictionary.IsNull && SheetStorage.IsSheet(EnvelopeStore.Read(tr, reference)))
                {
                    yield return reference;
                }
            }
        }
    }
}
