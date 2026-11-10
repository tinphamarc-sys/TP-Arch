using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Dấu vân tay trên block reference (ADR-0011, spec docs/specs/interop/README.md): đọc hiện trạng (vị trí, góc, tỷ lệ, layer, thuộc tính,
    /// tham số động, tên block thật của block động) và lưu vào Extension Dictionary khóa <see cref="InteropStorage.FingerprintKey"/>.
    /// Mọi đối tượng tool vẽ phải gọi <see cref="Stamp"/> ngay sau khi vẽ / vẽ lại (AGENTS.md nguyên tắc tương thích đối tác 7).
    /// Chạy được trên bản vẽ phụ (file đối tác đọc bằng ReadDwgFile, không có Document).
    /// </summary>
    public static class Fingerprints
    {
        /// <summary>Hiện trạng của <paramref name="reference"/> (gán sẵn mã + loại nếu biết).</summary>
        public static BimFingerprint Capture(Transaction tr, BlockReference reference, string bimId = "", string kind = "")
        {
            if (tr is null)
            {
                throw new ArgumentNullException(nameof(tr));
            }

            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            var fingerprint = new BimFingerprint
            {
                BimId = bimId ?? string.Empty,
                Kind = kind ?? string.Empty,
                Handle = reference.Handle.Value,
                Block = EffectiveName(tr, reference),
                X = reference.Position.X,
                Y = reference.Position.Y,
                Rotation = reference.Rotation,
                ScaleX = reference.ScaleFactors.X,
                ScaleY = reference.ScaleFactors.Y,
                Layer = reference.Layer,
            };

            if (reference is Table table)
            {
                // Bảng của tool (I7d): mỗi ô là một "thuộc tính" — block *T của Table đổi theo file nên không so tên block.
                fingerprint.Block = TableObjects.BlockName;
                foreach (KeyValuePair<string, string> cell in ToolTables.CaptureValues(table))
                {
                    fingerprint.Attributes[cell.Key] = cell.Value;
                }

                return fingerprint;
            }

            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute))
                {
                    continue;
                }

                string text = attribute.IsMTextAttribute ? attribute.MTextAttribute.Contents : attribute.TextString;
                fingerprint.Attributes[attribute.Tag.ToUpperInvariant()] = text ?? string.Empty;
            }

            if (reference.IsDynamicBlock)
            {
                foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
                {
                    if (string.Equals(property.PropertyName, "Origin", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    fingerprint.Dynamic[property.PropertyName] = Format(property.Value);
                }
            }

            return fingerprint;
        }

        /// <summary>Đóng vân tay: lưu hiện trạng làm GỐC (gọi trong cùng transaction, sau khi đã thêm thuộc tính / đặt tham số động).</summary>
        public static void Stamp(Transaction tr, BlockReference reference, string bimId, string kind)
        {
            if (string.IsNullOrEmpty(bimId))
            {
                throw new ArgumentException("Thiếu mã BIM của đối tượng.", nameof(bimId));
            }

            BimFingerprint fingerprint = Capture(tr, reference, bimId, kind);
            fingerprint.WrittenAt = InteropStorage.Stamp(DateTime.UtcNow);
            EnvelopeStore.WriteKey(tr, reference, InteropStorage.FingerprintKey, InteropStorage.Fingerprints.Wrap(fingerprint));
        }

        /// <summary>
        /// Đóng vân tay cho đối tượng không phải block (nét tim tường — ADR-0021): mã + loại + handle + layer + điểm đầu. Đủ để nhận ra bản COPY (handle khác); quét đối tác
        /// cho tường nét rời làm ở W4.
        /// </summary>
        public static void Stamp(Transaction tr, Entity entity, string bimId, string kind)
        {
            if (entity is BlockReference reference)
            {
                Stamp(tr, reference, bimId, kind);
                return;
            }

            if (string.IsNullOrEmpty(bimId))
            {
                throw new ArgumentException("Thiếu mã BIM của đối tượng.", nameof(bimId));
            }

            var fingerprint = new BimFingerprint
            {
                BimId = bimId,
                Kind = kind ?? string.Empty,
                Handle = entity.Handle.Value,
                Layer = entity.Layer,
                WrittenAt = InteropStorage.Stamp(DateTime.UtcNow),
            };
            if (entity is Curve curve)
            {
                fingerprint.X = curve.StartPoint.X;
                fingerprint.Y = curve.StartPoint.Y;
            }

            EnvelopeStore.WriteKey(tr, entity, InteropStorage.FingerprintKey, InteropStorage.Fingerprints.Wrap(fingerprint));
        }

        /// <summary>Vân tay đã lưu trên đối tượng; null nếu không có / hỏng / bản mới hơn.</summary>
        public static BimFingerprint? Read(Transaction tr, DBObject owner)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadKey(tr, owner, InteropStorage.FingerprintKey);
            if (!InteropStorage.IsFingerprint(envelope))
            {
                return null;
            }

            try
            {
                return InteropStorage.Fingerprints.Unwrap(envelope!);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Mọi block reference cấp ngoài cùng trong Model có vân tay, kèm hiện trạng. Block không có vân
        /// tay mà <paramref name="kindOfUnstamped"/> trả về loại (vd. tên bắt đầu "TPA_" — đối tác chèn thêm / dán từ file khác) → <see cref="ScannedObject.Stored"/> = null.
        /// </summary>
        public static List<ScannedObject> ScanModel(Transaction tr, Database db, Func<Transaction, BlockReference, string?>? kindOfUnstamped = null)
        {
            var result = new List<ScannedObject>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference))
                {
                    continue;
                }

                BimFingerprint? stored = Read(tr, reference);
                if (stored != null)
                {
                    result.Add(new ScannedObject(Capture(tr, reference, stored.BimId, stored.Kind), stored));
                    continue;
                }

                if (IsDeployRepresentation(reference))
                {
                    continue; // block đồ nội thất chép vào bộ triển khai phòng (TK6, ADR-0016) — không phải đối tượng để nhận nuôi
                }

                string? kind = kindOfUnstamped?.Invoke(tr, reference);
                if (kind != null)
                {
                    result.Add(new ScannedObject(Capture(tr, reference, string.Empty, kind), null));
                }
            }

            return result;
        }

        /// <summary>Đối tượng rời của bộ triển khai phòng (XData <see cref="TPArch.Core.Project.DeployTag.App"/>) — bộ quét / nhận nuôi bỏ qua.</summary>
        public static bool IsDeployRepresentation(DBObject obj)
        {
            using (ResultBuffer? data = obj.GetXDataForApplication(TPArch.Core.Project.DeployTag.App))
            {
                return data != null;
            }
        }

        /// <summary>Tên block thật: block động → tên block gốc (reference đã đổi tham số trỏ tới block ẩn danh *U).</summary>
        public static string EffectiveName(Transaction tr, BlockReference reference)
        {
            ObjectId id = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
            return tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record ? record.Name : reference.Name;
        }

        private static string Format(object? value)
        {
            switch (value)
            {
                case null:
                    return string.Empty;
                case double d:
                    return d.ToString("0.####", CultureInfo.InvariantCulture);
                case float f:
                    return ((double)f).ToString("0.####", CultureInfo.InvariantCulture);
                default:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
        }
    }
}
