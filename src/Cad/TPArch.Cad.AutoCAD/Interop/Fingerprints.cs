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
        public static void Stamp(Transaction tr, BlockReference reference, string bimId, string kind) =>
            Write(tr, reference, bimId, kind, ToolLayerOf(Read(tr, reference), reference));

        /// <summary>
        /// Đặt layer rồi đóng vân tay cho block tool vừa vẽ / vẽ lại: còn ở layer tool đặt lần trước → về <paramref name="standard"/> (⚙ Tiêu chuẩn có thể vừa đổi); người dùng đã chuyển sang layer
        /// khác → để yên, vân tay nhớ layer tool để lần sau vẫn nhận ra (AGENTS mục 29, 37).
        /// </summary>
        /// <param name="before">Vân tay của bản chèn cũ mà block này thay thế; null = vân tay đang có trên chính nó.</param>
        public static void StampOnLayer(Transaction tr, BlockReference reference, string bimId, string kind, ObjectId standard, BimFingerprint? before = null)
        {
            string? toolLayer = ToolLayerOf(before ?? Read(tr, reference), reference);
            if (toolLayer is null && reference.LayerId != standard)
            {
                reference.LayerId = standard;
            }

            Write(tr, reference, bimId, kind, toolLayer);
        }

        /// <summary>Bản chèn đang ở đúng layer: <paramref name="standard"/>, hoặc layer người dùng đã tự chuyển sang (để yên) — bộ vẽ xét trước khi vẽ lại, không khác gì thì không đụng tới.</summary>
        public static bool OnLayer(Transaction tr, BlockReference reference, ObjectId standard) =>
            reference.LayerId == standard || ToolLayerOf(Read(tr, reference), reference) != null;

        /// <summary>Layer tool đã đặt, khi người dùng đã chuyển đối tượng khỏi đó; null = còn ở layer tool đặt.</summary>
        private static string? ToolLayerOf(BimFingerprint? before, BlockReference reference) =>
            before?.MovedLayer(reference.Layer) == true ? (string.IsNullOrEmpty(before.ToolLayer) ? before.Layer : before.ToolLayer) : null;

        private static void Write(Transaction tr, BlockReference reference, string bimId, string kind, string? toolLayer)
        {
            if (string.IsNullOrEmpty(bimId))
            {
                throw new ArgumentException("Thiếu mã BIM của đối tượng.", nameof(bimId));
            }

            BimFingerprint fingerprint = Capture(tr, reference, bimId, kind);
            fingerprint.ToolLayer = toolLayer;
            fingerprint.WrittenAt = InteropStorage.Stamp(DateTime.UtcNow);
            EnvelopeStore.WriteKey(tr, reference, InteropStorage.FingerprintKey, InteropStorage.Fingerprints.Wrap(fingerprint));
        }

        /// <summary>
        /// Đóng vân tay cho đối tượng không phải block (nét tim tường — ADR-0021): mã + loại + handle + layer + điểm đầu. Đủ để nhận ra bản COPY (handle khác); quét đối tác
        /// cho tường nét rời làm ở W4.
        /// </summary>
        public static void Stamp(Transaction tr, Entity entity, string bimId, string kind) => Stamp(tr, entity, bimId, kind, null);

        /// <param name="geometry">Chuỗi hình lúc tool vẽ (nét trục Polyline — <see cref="CaptureAxisCarrier"/> so chuỗi này, tab Thay đổi hiện "Hình").</param>
        public static void Stamp(Transaction tr, Entity entity, string bimId, string kind, string? geometry)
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
                Geometry = geometry ?? string.Empty,
            };
            if (entity is Curve curve)
            {
                fingerprint.X = curve.StartPoint.X;
                fingerprint.Y = curve.StartPoint.Y;
            }

            EnvelopeStore.WriteKey(tr, entity, InteropStorage.FingerprintKey, InteropStorage.Fingerprints.Wrap(fingerprint));
        }

        /// <summary>
        /// Hiện trạng nét tim tường nét rời (ADR-0021, W4b): vị trí / góc / lật suy từ mốc XData 1010 / 1011 (<see cref="Walls.WallEntities.CarrierMap"/>) — ảnh của điểm
        /// đầu lúc tool ghi + hướng trục X. MOVE / ROTATE / MIRROR nét tim → đổi vị trí / góc / lật như block; sửa đỉnh nét tim (PEDIT, grip) chưa đọc (W5).
        /// </summary>
        public static BimFingerprint CaptureCarrier(Transaction tr, Curve carrier, BimFingerprint stored)
        {
            if (carrier is null)
            {
                throw new ArgumentNullException(nameof(carrier));
            }

            if (stored is null)
            {
                throw new ArgumentNullException(nameof(stored));
            }

            BimFingerprint actual = stored.Clone();
            actual.Handle = carrier.Handle.Value;
            actual.Layer = carrier.Layer;
            actual.Rotation = 0;
            actual.ScaleX = 1;
            actual.ScaleY = 1;
            // Nét tim bị sửa đỉnh / SCALE (W5a): tư thế mốc không còn ý nghĩa (dòng tường riêng của nguồn vùng gộp lo) — không báo dời.
            if (Walls.WallEntities.CarrierMap(carrier) is { } map && Walls.WallEntities.VertexEdit(tr, carrier) is null)
            {
                var origin = new TPArch.Core.Geometry.Vector2(stored.X, stored.Y);
                TPArch.Core.Geometry.Vector2 moved = map.Map(origin);
                TPArch.Core.Geometry.Vector2 axis = map.Map(origin + new TPArch.Core.Geometry.Vector2(1000, 0)) - moved;
                double angle = Math.Atan2(axis.Y, axis.X);
                actual.X = moved.X;
                actual.Y = moved.Y;
                actual.Rotation = angle < 0 ? angle + (2 * Math.PI) : angle;
                actual.ScaleY = map.Mirrored ? -1 : 1;
            }

            return actual;
        }

        /// <summary>
        /// Hiện trạng nét trục Polyline (người dùng 27/11, spec grid-v2 "Trục = Polyline"): handle + layer + chuỗi hình hiện tại; vị trí giữ như lúc ghi (dời / kéo đầu đọc từ
        /// hình — đồng bộ <c>GridAxisEditSync</c>), nên tab Thay đổi chỉ hiện "Hình" khi nét bị sửa.
        /// </summary>
        public static BimFingerprint CaptureAxisCarrier(Transaction tr, Polyline carrier, BimFingerprint stored)
        {
            BimFingerprint actual = stored.Clone();
            actual.Handle = carrier.Handle.Value;
            actual.Layer = carrier.Layer;
            if (!Grids.GridAxisReader.DrawsWhole(tr, carrier)) // khoét giữa để chừa chỗ cho chữ: vẫn là trục đó
            {
                actual.Geometry = TPArch.Core.Grids.GridAxisPolyline.Describe(Grids.GridAxisCarrier.Read(carrier, out bool closed), closed);
            }

            return actual;
        }

        /// <summary>Vân tay đã lưu trên đối tượng; null nếu không có / hỏng / bản mới hơn.</summary>
        public static BimFingerprint? Read(Transaction tr, DBObject owner) => Decode(EnvelopeStore.ReadKey(tr, owner, InteropStorage.FingerprintKey));

        /// <summary>Như <see cref="Read"/>, đọc được cả đối tượng vừa bị xóa (mở openErased).</summary>
        public static BimFingerprint? ReadAny(Transaction tr, DBObject owner) =>
            owner.IsErased ? Decode(EnvelopeStore.ReadErased(tr, owner, InteropStorage.FingerprintKey)) : Read(tr, owner);

        private static BimFingerprint? Decode(DataEnvelope? envelope)
        {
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

        /// <summary>Handle ghi trong vân tay đổi theo <paramref name="moved"/>; mọi số khác giữ nguyên (đối tượng vừa sang handle khác vẫn là nó, chỗ đứng cũ còn để so).</summary>
        public static void Relink(Transaction tr, Entity entity, HandleMap moved)
        {
            if (Read(tr, entity) is BimFingerprint stored && moved.Has(stored.Handle))
            {
                stored.Handle = moved.Of(stored.Handle);
                EnvelopeStore.WriteKey(tr, entity, InteropStorage.FingerprintKey, InteropStorage.Fingerprints.Wrap(stored));
            }
        }

        /// <summary>
        /// Mọi block reference cấp ngoài cùng trong Model có vân tay (và nét tim tường nét rời — <see cref="CaptureCarrier"/>), kèm hiện trạng. Block không có vân
        /// tay mà <paramref name="kindOfUnstamped"/> trả về loại (vd. tên bắt đầu "TPA_" — đối tác chèn thêm / dán từ file khác) → <see cref="ScannedObject.Stored"/> = null.
        /// </summary>
        public static List<ScannedObject> ScanModel(Transaction tr, Database db, Func<Transaction, BlockReference, string?>? kindOfUnstamped = null)
        {
            var result = new List<ScannedObject>();
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(tr, db)) // + nội dung block nhóm (ADR-0022): đối tác sửa trong block vẫn quét được
            {
                if (id.IsErased)
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (obj is Curve carrier && !carrier.ExtensionDictionary.IsNull)
                {
                    // Nét tim tường nét rời (ADR-0021) mang vân tay riêng — quét như block để biết MOVE / COPY / ERASE tường (W4b).
                    if (Read(tr, carrier) is BimFingerprint carried && carried.Kind == BimKinds.Wall)
                    {
                        result.Add(new ScannedObject(CaptureCarrier(tr, carrier, carried), carried));
                    }
                    else if (carrier is Polyline axisLine && Read(tr, carrier) is BimFingerprint axisStamp && axisStamp.Kind == BimKinds.GridAxis)
                    {
                        result.Add(new ScannedObject(CaptureAxisCarrier(tr, axisLine, axisStamp), axisStamp)); // nét trục Polyline (27/11)
                    }

                    continue;
                }

                if (!(obj is BlockReference reference))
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
            if (id.IsNull || id.IsErased)
            {
                return string.Empty; // Table mới chưa dựng block / block vừa xóa (16/12) — không ném eNullObjectId / eWasErased
            }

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
