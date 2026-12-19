using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Standards
{
    /// <summary>
    /// Phần tiêu chuẩn nằm TRONG bản vẽ. Từ 16/12 (ADR-0031) tiêu chuẩn là bộ chung trong thư mục TP Arch — bản vẽ chỉ còn: layer + chữ dim đã áp và dấu bộ đã áp
    /// (<see cref="StampKey"/>). NOD "TPA_SETTINGS" cũ (ADR-0005) không đọc nữa; <see cref="Read"/> còn cho gói dự án / đối tác. Gọi bên trong transaction của người gọi.
    /// </summary>
    public static class DrawingSettingsStore
    {
        /// <summary>NOD: dấu bộ tiêu chuẩn đã áp lên bản vẽ (tên + dấu nội dung) — khác bộ đang dùng → nút Áp chuẩn vẽ lại đối tượng (ADR-0031).</summary>
        public const string StampKey = "TPA_STANDARDS_STAMP";

        private const string StampType = "tpa.standards.stamp";

        /// <summary>Bản ghi cũ trong bản vẽ (null nếu không có) — chỉ còn để đọc gói dự án / file cũ, KHÔNG dùng làm tiêu chuẩn.</summary>
        public static ProjectSettings? Read(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, SettingsStorage.DictionaryKey);
            return envelope is null ? null : SettingsStorage.Serializer.Unwrap(envelope);
        }

        /// <summary>Dấu bộ đã áp lên bản vẽ; chưa áp lần nào → rỗng.</summary>
        public static string ReadStamp(Transaction tr, Database db)
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, StampKey);
            return envelope != null && envelope.Type == StampType ? envelope.Payload ?? string.Empty : string.Empty;
        }

        /// <summary>
        /// Áp bộ tiêu chuẩn lên bản vẽ: tạo / cập nhật màu mọi layer, đổi chữ của các kiểu dim mẫu đã có, ghi dấu bộ đã áp. Một giao dịch = một bước UNDO của người gọi.
        /// </summary>
        public static void Apply(Transaction tr, Database db, ProjectSettings settings, string? stamp)
        {
            ApplyLayers(tr, db, settings);
            if (settings.Dim.Style.TextHeight > 0)
            {
                UpdateDimText(tr, db, settings.Dim.Style);
            }

            if (!string.IsNullOrEmpty(stamp) && ReadStamp(tr, db) != stamp)
            {
                EnvelopeStore.WriteNamed(tr, db, StampKey, new DataEnvelope(StampType, 1, stamp!));
            }
        }

        /// <summary>
        /// Tạo / cập nhật layer thường; layer HỆ THỐNG (<see cref="LayerIds.SystemIds"/>) chỉ cập nhật khi bản vẽ đã có — không tạo (người dùng chốt 17/12,
        /// spec settings/system-layers.md; tool tự tạo khi vẽ đối tượng cần).
        /// </summary>
        public static void ApplyLayers(Transaction tr, Database db, ProjectSettings settings)
        {
            var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            var rescale = new Dictionary<ObjectId, (double Old, double New)>();
            foreach (LayerDefinition layer in settings.Layers)
            {
                bool existed = !string.IsNullOrWhiteSpace(layer.Layer) && table.Has(layer.Layer);
                if (!LayerGroups.ShouldApply(layer, existed))
                {
                    continue;
                }

                double old = existed ? LayerLinetypeScales.Read(tr, table[layer.Layer]) : 1;
                ObjectId id = SymbolTables.EnsureLayer(tr, db, layer, apply: true);
                double now = LayerStyles.LinetypeFactor(layer);
                if (existed)
                {
                    // Độ giãn nét đổi (17/12): nét tool đã vẽ trên layer đổi theo; nhiều loại đối tượng chung một layer → giữ hệ số cũ đầu tiên, lấy hệ số mới cuối cùng.
                    rescale[id] = (rescale.TryGetValue(id, out (double Old, double New) seen) ? seen.Old : old, now);
                }
            }

            foreach (ObjectId id in new List<ObjectId>(rescale.Keys))
            {
                if (System.Math.Abs(rescale[id].Old - rescale[id].New) < 1e-9)
                {
                    rescale.Remove(id);
                }
            }

            LayerLinetypeScales.RescaleTool(tr, db, rescale);
        }

        /// <summary>
        /// Mục KIỂU DIM (người dùng chốt 19/12, spec settings/dim-style.md): tạo / GHI ĐÈ kiểu <c>&lt;tên&gt;_1.&lt;tỷ lệ&gt;</c> cho mỗi tỷ lệ "Tạo cho" + tỷ lệ bản vẽ, đặt kiểu
        /// theo tỷ lệ bản vẽ làm hiện hành, tính lại dim đang dùng kiểu bị ghi đè (thiết lập riêng trên từng dim giữ nguyên). Trả số kiểu đã tạo / ghi đè.
        /// </summary>
        public static int ApplyDimStyles(Transaction tr, Database db, ProjectSettings settings)
        {
            DimStyleSpec spec = settings.Dim.Style;
            double drawingScale = settings.DrawingScale > 0 ? settings.DrawingScale : 100;
            var overwritten = new HashSet<ObjectId>();
            ObjectId current = ObjectId.Null;
            int count = 0;
            foreach (double scale in DimStyleRules.ScalesToApply(spec, drawingScale))
            {
                ObjectId id = DimStyles.Write(tr, db, spec, scale, out bool changed);
                count++;
                if (changed)
                {
                    overwritten.Add(id);
                }

                if (System.Math.Abs(scale - drawingScale) < 1e-6)
                {
                    current = id;
                }
            }

            DimStyles.MakeCurrent(tr, db, current);
            RecomputeDims(tr, db, overwritten);
            return count;
        }

        /// <summary>Dim dùng kiểu vừa ghi đè → tính lại hình (không tính thì giữ hình cũ tới khi REGEN / sửa). Dim trên layer khóa / lỗi → bỏ qua.</summary>
        private static void RecomputeDims(Transaction tr, Database db, HashSet<ObjectId> styles)
        {
            if (styles.Count == 0)
            {
                return;
            }

            var blocks = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in blocks)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (block.IsFromExternalReference || block.IsDependent)
                {
                    continue;
                }

                foreach (ObjectId id in block)
                {
                    if (!id.ObjectClass.IsDerivedFrom(DimensionClass))
                    {
                        continue;
                    }

                    try
                    {
                        var dim = (Dimension)tr.GetObject(id, OpenMode.ForRead);
                        if (styles.Contains(dim.DimensionStyle))
                        {
                            dim.UpgradeOpen();
                            dim.RecomputeDimensionBlock(true);
                        }
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // layer khóa… → dim giữ hình cũ tới lần REGEN
                    }
                }
            }
        }

        private static readonly Autodesk.AutoCAD.Runtime.RXClass DimensionClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Dimension));

        /// <summary>
        /// "Chữ dim" trên tab (kiểu C 15/12) → cỡ chữ của mọi kiểu dim mẫu đã có trong bản vẽ (tên theo mẫu, vd. M-Dim_1.100) đổi theo; kiểu dim khác giữ nguyên.
        /// Chỉ mở ghi kiểu dim khác cỡ (mục 33).
        /// </summary>
        public static void UpdateDimText(Transaction tr, Database db, DimStyleSpec spec)
        {
            int brace = (spec.Name ?? string.Empty).IndexOf('{');
            string prefix = brace > 0 ? spec.Name!.Substring(0, brace) : spec.Name ?? string.Empty;
            if (prefix.Length == 0)
            {
                return;
            }

            var table = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            foreach (ObjectId id in table)
            {
                var style = (DimStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (style.Name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase) && System.Math.Abs(style.Dimtxt - spec.TextHeight) > 1e-9)
                {
                    style.UpgradeOpen();
                    style.Dimtxt = spec.TextHeight;
                }
            }
        }
    }
}
