using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Độ giãn nét theo layer (người dùng chốt 17/12, spec settings/system-layers.md "Độ giãn nét"): layer AutoCAD không có độ giãn nét riêng → hệ số của bảng ⚙ Tiêu chuẩn
    /// (<see cref="LayerDefinition.LinetypeScale"/>) ghi vào XData <see cref="App"/> của layer lúc tạo / Áp chuẩn. Nét TOOL vẽ lên layer có độ giãn = độ giãn tool tự tính
    /// theo tỷ lệ × hệ số (<see cref="ApplyNew"/> trong <c>AppendTo</c> / <c>AppendToCurrentSpace</c>; chỗ tự đặt độ giãn dùng <see cref="Set"/>). Áp chuẩn đổi hệ số → nét
    /// tool đã vẽ đổi theo (<see cref="RescaleTool"/>); nét người dùng tự vẽ (LINE, PLINE…) giữ nguyên.
    /// </summary>
    public static class LayerLinetypeScales
    {
        /// <summary>RegApp của XData trên layer: (1001 App)(1040 hệ số). Không có = hệ số 1.</summary>
        public const string App = "TPA_LTF";

        private static readonly ConditionalWeakTable<Transaction, Dictionary<ObjectId, double>> Cache =
            new ConditionalWeakTable<Transaction, Dictionary<ObjectId, double>>();

        /// <summary>Hệ số đã áp lên layer trong bản vẽ (1 nếu chưa đặt / layer rỗng). Nhớ theo giao dịch — vẽ nghìn nét chỉ đọc layer một lần.</summary>
        public static double Read(Transaction tr, ObjectId layerId)
        {
            if (tr is null || layerId.IsNull || layerId.IsErased)
            {
                return 1;
            }

            Dictionary<ObjectId, double> known = Cache.GetOrCreateValue(tr);
            if (known.TryGetValue(layerId, out double cached))
            {
                return cached;
            }

            double factor = 1;
            if (tr.GetObject(layerId, OpenMode.ForRead) is LayerTableRecord layer)
            {
                using (ResultBuffer? data = layer.GetXDataForApplication(App))
                {
                    if (data != null)
                    {
                        foreach (TypedValue value in data)
                        {
                            if (value.TypeCode == (short)DxfCode.ExtendedDataReal && value.Value is double d)
                            {
                                factor = LayerStyles.LinetypeFactor(d);
                                break;
                            }
                        }
                    }
                }
            }

            known[layerId] = factor;
            return factor;
        }

        /// <summary>Hệ số của layer theo tên (chưa có layer → 1).</summary>
        public static double Read(Transaction tr, Database db, string? layerName)
        {
            if (string.IsNullOrWhiteSpace(layerName))
            {
                return 1;
            }

            var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            return table.Has(layerName) ? Read(tr, table[layerName]) : 1;
        }

        /// <summary>Ghi hệ số lên layer (đã mở ghi); 1 → bỏ XData. Gọi từ <see cref="SymbolTables.EnsureLayer(Transaction, Database, LayerDefinition, bool)"/>.</summary>
        public static void Write(Transaction tr, Database db, LayerTableRecord layer, double factor)
        {
            factor = LayerStyles.LinetypeFactor(factor);
            SymbolTables.EnsureRegApp(tr, db, App);
            layer.XData = Math.Abs(factor - 1) < 1e-9
                ? new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App))
                : new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App), new TypedValue((int)DxfCode.ExtendedDataReal, factor));
            if (Cache.TryGetValue(tr, out Dictionary<ObjectId, double>? known))
            {
                known[layer.ObjectId] = factor;
            }
        }

        /// <summary>Có giãn nét theo layer không: nét (Curve) — chữ, hatch, block, dim giữ nguyên.</summary>
        public static bool Applies(Entity entity) => entity is Curve;

        /// <summary>Nét MỚI của tool vừa thêm vào bản vẽ: nhân hệ số layer vào độ giãn đang có (mặc định 1). Gọi một lần lúc thêm.</summary>
        public static void ApplyNew(Transaction tr, Entity entity)
        {
            if (!Applies(entity))
            {
                return;
            }

            double factor = Read(tr, entity.LayerId);
            if (Math.Abs(factor - 1) > 1e-9)
            {
                entity.LinetypeScale = (entity.LinetypeScale > 0 ? entity.LinetypeScale : 1) * factor;
            }
        }

        /// <summary>Tool chuyển nét đang có (đang mở ghi) sang layer khác: độ giãn nét đổi theo hệ số của layer mới, phần người dùng tự chỉnh thêm giữ nguyên.</summary>
        public static void SetLayer(Transaction tr, Entity entity, ObjectId layerId)
        {
            double before = Applies(entity) ? Read(tr, entity.LayerId) : 1;
            double after = Applies(entity) ? Read(tr, layerId) : 1;
            entity.LayerId = layerId;
            if (before > 0 && Math.Abs(before - after) > 1e-9)
            {
                entity.LinetypeScale = entity.LinetypeScale / before * after;
            }
        }

        /// <summary>Đặt độ giãn tool tự tính (<paramref name="baseScale"/> theo tỷ lệ bản vẽ) × hệ số layer của nét. Chỉ mở ghi khi khác (mục 33) — nét phải đang mở ghi nếu khác.</summary>
        public static void Set(Transaction tr, Entity entity, double baseScale) =>
            SetValue(entity, (baseScale > 0 ? baseScale : 1) * (Applies(entity) ? Read(tr, entity.LayerId) : 1));

        /// <summary>Như <see cref="Set"/> nhưng lấy hệ số của layer <paramref name="layerName"/> (nét nằm trong block trên layer 0 mà theo kiểu nét của layer đó).</summary>
        public static void Set(Transaction tr, Database db, Entity entity, double baseScale, string? layerName) =>
            SetValue(entity, (baseScale > 0 ? baseScale : 1) * Read(tr, db, layerName));

        private static void SetValue(Entity entity, double value)
        {
            if (Math.Abs(entity.LinetypeScale - value) > 1e-9)
            {
                if (!entity.ObjectId.IsNull && !entity.IsWriteEnabled) // nét mới chưa vào bản vẽ: gán thẳng
                {
                    entity.UpgradeOpen();
                }

                entity.LinetypeScale = value;
            }
        }

        /// <summary>
        /// Áp chuẩn đổi hệ số của các layer trong <paramref name="changes"/> (cũ → mới): nét TOOL đã vẽ trên các layer đó đổi độ giãn theo tỷ lệ mới / cũ — nét trong Model /
        /// Layout mang XData của tool (TPA…), và nét trong block của tool (tên theo <see cref="ToolBlockNames"/>). Nét người dùng tự vẽ giữ nguyên. Trả số nét đã đổi.
        /// </summary>
        public static int RescaleTool(Transaction tr, Database db, IReadOnlyDictionary<ObjectId, (double Old, double New)> changes)
        {
            if (changes.Count == 0)
            {
                return 0;
            }

            int count = 0;
            var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in blocks)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (block.IsFromExternalReference || block.IsDependent)
                {
                    continue;
                }

                bool toolBlock = !block.IsLayout && ToolBlockNames.IsTool(block.Name);
                ObjectId? shownOn = null;
                foreach (ObjectId id in block)
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !Applies(entity))
                    {
                        continue;
                    }

                    // Nét dầm nằm trên layer 0 trong khối, hiện theo layer của bản chèn → hệ số cũng theo layer đó.
                    ObjectId layerId = toolBlock && entity.LayerId == db.LayerZero && BlockParts.Is(entity) ? shownOn ??= InsertLayer(tr, block) : entity.LayerId;
                    if (!changes.TryGetValue(layerId, out (double Old, double New) change))
                    {
                        continue;
                    }

                    if (!toolBlock && !HasToolData(entity))
                    {
                        continue;
                    }

                    var write = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true); // layer đang khóa vẫn đổi được (không mở khóa layer của người dùng)
                    write.LinetypeScale = LayerStyles.RescaleLinetype(write.LinetypeScale, change.Old, change.New);
                    count++;
                }
            }

            return count;
        }

        /// <summary>Layer của bản chèn đầu tiên còn sống; chưa chèn → layer rỗng (không khớp layer nào).</summary>
        private static ObjectId InsertLayer(Transaction tr, BlockTableRecord block)
        {
            foreach (ObjectId id in block.GetBlockReferenceIds(true, false))
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                {
                    return reference.LayerId;
                }
            }

            return ObjectId.Null;
        }

        /// <summary>
        /// Đối tượng tool vẽ: có XData của một RegApp TP-Arch (TPA, TPA_TRUC, TPA_REPR…). Dấu <see cref="BlockParts.App"/>, <see cref="TPArch.Core.Project.PartMark.App"/> không tính: chỉ có nghĩa trong khối, còn nét rời mang nó là nét của người
        /// dùng (dầm đã EXPLODE).
        /// </summary>
        public static bool HasToolData(DBObject obj)
        {
            using (ResultBuffer? data = obj.XData)
            {
                if (data is null)
                {
                    return false;
                }

                foreach (TypedValue value in data)
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataRegAppName && value.Value is string app
                        && app.StartsWith(SymbolTables.RegAppName, StringComparison.OrdinalIgnoreCase) && !string.Equals(app, BlockParts.App, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(app, TPArch.Core.Project.PartMark.App, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
