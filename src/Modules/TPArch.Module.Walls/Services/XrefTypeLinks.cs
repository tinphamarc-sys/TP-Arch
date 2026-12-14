using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Chiều file tổng → xref của nối mã hai chiều (14/12 — spec walls/door-views.md "Kéo cửa từ mọi nơi", Core <see cref="XrefDoorLinks"/>): bộ kiểu cửa của file tổng vừa ghi có kiểu đổi
    /// mà xref có cửa cùng kiểu → ghi chờ Đồng bộ trong thiết lập xref của file tổng (cùng chỗ sửa cửa xref từ panel — bộ đọc xref áp ngay, Cập nhật xref ghi vào file xref).
    /// </summary>
    internal static class XrefTypeLinks
    {
        /// <summary>Bộ kiểu cửa đang lưu trong bản vẽ (trước khi ghi); không có / hỏng → null.</summary>
        public static List<DoorType>? Stored(Transaction tr, Database db)
        {
            try
            {
                return EnvelopeStore.ReadNamed(tr, db, DoorTypeStorage.Key) is DataEnvelope envelope && envelope.Type == DoorTypeStorage.DataType
                    ? DoorTypeStorage.Serializer.Unwrap(envelope).Types
                    : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Ghi chờ cho xref các kiểu đổi từ <paramref name="before"/> sang <paramref name="after"/>. Trả số sửa chờ đã ghi (0 = không xref nào dùng kiểu đổi).</summary>
        public static int Record(Transaction tr, Database db, IReadOnlyCollection<DoorType> before, IReadOnlyCollection<DoorType> after)
        {
            if (before.Count == 0 || !XrefModels.HasXref(tr, db))
            {
                return 0;
            }

            // Chỉ đọc xref khi thật có kiểu đổi (đọc xref tốn — mục 33).
            var changed = new HashSet<string>(after.Where(t => DoorTypeRules.Find(before, t.Id) is DoorType old
                && !string.Equals(JsonCodec.Serialize(old), JsonCodec.Serialize(t), StringComparison.Ordinal)).Select(t => t.Id), StringComparer.Ordinal);
            if (changed.Count == 0)
            {
                return 0;
            }

            List<(string Name, string Path, ICollection<string> TypeIds)> xrefs = XrefModels.ReadShared(tr, db) // chỉ đọc mã kiểu — bản nhớ, không đọc lại mọi xref mỗi lần lưu kiểu
                .GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.First().Name, g.First().Path, (ICollection<string>)new HashSet<string>(
                    g.SelectMany(m => m.DoorWalls).SelectMany(w => w.Openings).Select(o => o.TypeId).Where(changed.Contains), StringComparer.Ordinal)))
                .Where(x => x.Item3.Count > 0)
                .ToList();
            if (xrefs.Count == 0)
            {
                return 0;
            }

            XrefNormalizeSettings normalize = EnvelopeStore.ReadNamed(tr, db, XrefNormalize.Key) is DataEnvelope envelope
                ? XrefNormalize.Serializer.Unwrap(envelope)
                : new XrefNormalizeSettings();
            int recorded = XrefDoorLinks.RecordTypeChanges(normalize, xrefs, before, after);
            if (recorded > 0)
            {
                EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize));
            }

            return recorded;
        }
    }
}
