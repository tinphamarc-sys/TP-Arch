using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đường cắt vẽ bằng BLOCK ĐỘNG ký hiệu mặt cắt của công ty (ADR-0011 I8d, spec interop "Ghi chú I8d"): reference = CHÍNH block động ở cấp ngoài
    /// cùng (gốc = điểm đầu, góc = phương đầu → cuối), tham số dài = chiều dài, tham số lật = phía nhìn, thuộc tính ký hiệu = tên mặt cắt. Đối tác kéo
    /// tay nắm / bấm lật / sửa ký hiệu → tool đọc lại. Dữ liệu <c>tpa.sectioncut</c> + vân tay như đường cắt của tool.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Block động ký hiệu mặt cắt của công trình (có trong bản vẽ, là block động); không → null (dùng đường cắt của tool + báo).</summary>
        private ObjectId? CustomCutBlock()
        {
            SectionCutBlockMap map = _project.SectionCutBlock ?? new SectionCutBlockMap();
            if (!map.Enabled)
            {
                return null;
            }

            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            if (!table.Has(map.BlockName))
            {
                Warnings.Add($"Không thấy block ký hiệu mặt cắt \"{map.BlockName}\" trong bản vẽ — dùng đường cắt của tool (chèn block công ty vào bản vẽ rồi ⟳).");
                return null;
            }

            ObjectId blockId = table[map.BlockName];
            if (!((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead)).IsDynamicBlock)
            {
                Warnings.Add($"Block \"{map.BlockName}\" không còn là block động — dùng đường cắt của tool.");
                return null;
            }

            return blockId;
        }

        /// <summary>Bảng ánh xạ block ký hiệu mặt cắt của công trình (tên block rỗng = đường cắt của tool).</summary>
        public SectionCutBlockMap CutBlockMap => _project.SectionCutBlock ?? new SectionCutBlockMap();

        /// <summary>Đường cắt là block công ty đang ánh xạ (không phải đường cắt của tool).</summary>
        public bool IsCustomCut(BlockReference reference)
        {
            SectionCutBlockMap map = _project.SectionCutBlock ?? new SectionCutBlockMap();
            return map.Enabled && reference.IsDynamicBlock
                && string.Equals(Fingerprints.EffectiveName(_tr, reference), map.BlockName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Chiều dài + phía nhìn THẬT của đường cắt (theo hình trên bản vẽ): block công ty → tham số dài / lật + MIRROR; đường cắt tool → chiều dài dữ
        /// liệu × tỷ lệ X, phía nhìn đảo khi MIRROR.
        /// </summary>
        public (double Length, bool LookLeft) CutGeometry(BlockReference cutRef, SectionCut cut)
        {
            bool mirrored = cutRef.ScaleFactors.X * cutRef.ScaleFactors.Y < 0;
            if (IsCustomCut(cutRef))
            {
                return SectionCutBlocks.Read(_project.SectionCutBlock, CutParameters(cutRef), cutRef.ScaleFactors.X, mirrored, cut.Length);
            }

            return (cut.Length * Math.Abs(cutRef.ScaleFactors.X), mirrored ? !cut.LookLeft : cut.LookLeft);
        }

        /// <summary>
        /// Dữ liệu đường cắt theo tham số động hiện tại của block công ty (khung toạ độ block, chưa tính MIRROR / tỷ lệ — như dữ liệu đường cắt tool).
        /// Trả về false nếu không phải block công ty.
        /// </summary>
        public bool ReadCustomCut(BlockReference cutRef, SectionCut cut)
        {
            if (!IsCustomCut(cutRef))
            {
                return false;
            }

            (double length, bool lookLeft) = SectionCutBlocks.Read(_project.SectionCutBlock, CutParameters(cutRef), 1, mirrored: false, cut.Length);
            cut.Length = length;
            cut.LookLeft = lookLeft;
            return true;
        }

        private ObjectId CreateCustomCut(SectionCut cut, Vector2 start, double angle, ObjectId blockId)
        {
            var reference = new BlockReference(start.ToPoint3d(), blockId) { Rotation = angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            AppendMappedAttributes(reference, blockId, SectionCutBlocks.Attributes(cut, _project.SectionCutBlock));
            SetCutParameters(reference, cut);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Cuts.Wrap(cut));
            Fingerprints.Stamp(_tr, reference, SymbolObjects.CutBimId(cut.SectionId), BimKinds.SectionCut);
            return id;
        }

        /// <summary>
        /// Vẽ lại đường cắt bằng block công ty tại chỗ (giữ vị trí / góc / MIRROR người dùng đặt): đường cắt tool cũ → đổi sang block công ty; block công
        /// ty → chỉ đặt tham số khác dữ liệu (giữ tham số ngoài ánh xạ) + chữ ký hiệu.
        /// </summary>
        private void UpdateCustomCut(BlockReference reference, SectionCut cut, ObjectId blockId)
        {
            Dictionary<string, string> values = SectionCutBlocks.Attributes(cut, _project.SectionCutBlock);
            if (!(reference.IsDynamicBlock && reference.DynamicBlockTableRecord == blockId))
            {
                ObjectId oldId = reference.BlockTableRecord;
                foreach (ObjectId attributeId in reference.AttributeCollection.Cast<ObjectId>().ToList())
                {
                    if (!attributeId.IsErased)
                    {
                        _tr.GetObject(attributeId, OpenMode.ForWrite, false, true).Erase();
                    }
                }

                cut.Length *= Math.Abs(reference.ScaleFactors.X); // đường cắt tool kéo dài bằng SCALE → chiều dài thật
                reference.BlockTableRecord = blockId;
                reference.ScaleFactors = new Autodesk.AutoCAD.Geometry.Scale3d(
                    reference.ScaleFactors.X < 0 ? -1 : 1, reference.ScaleFactors.Y < 0 ? -1 : 1, 1); // tỷ lệ chiều dài cũ → tham số dài
                ToolBlocks.PurgeUnused(_tr, oldId, SymbolObjects.SectionCutPrefix);
                AppendMappedAttributes(reference, blockId, values);
            }
            else
            {
                foreach (ObjectId attributeId in reference.AttributeCollection)
                {
                    if (attributeId.IsErased || !(_tr.GetObject(attributeId, OpenMode.ForWrite, false, true) is AttributeReference attribute))
                    {
                        continue;
                    }

                    string? mapped = values.FirstOrDefault(v => DynamicDoors.Is(attribute.Tag, v.Key)).Value;
                    if (mapped != null && !string.Equals(attribute.TextString, mapped, StringComparison.Ordinal))
                    {
                        attribute.TextString = mapped;
                        if (attribute.Justify != AttachmentPoint.BaseLeft)
                        {
                            attribute.AdjustAlignment(_db);
                        }
                    }
                }
            }

            SetCutParameters(reference, cut);
            EnvelopeStore.Write(_tr, reference, SectionStorage.Cuts.Wrap(cut));
            Fingerprints.Stamp(_tr, reference, SymbolObjects.CutBimId(cut.SectionId), BimKinds.SectionCut);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Thuộc tính của block (ánh xạ → tên mặt cắt; khác → chữ mặc định của block, vd. số bản vẽ để đối tác tự ghi).</summary>
        private void AppendMappedAttributes(BlockReference reference, ObjectId blockId, IReadOnlyDictionary<string, string> values)
        {
            var definition = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            foreach (ObjectId entityId in definition)
            {
                if (!(_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition attributeDefinition) || attributeDefinition.Constant)
                {
                    continue;
                }

                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(attributeDefinition, reference.BlockTransform);
                string? mapped = values.FirstOrDefault(v => DynamicDoors.Is(attributeDefinition.Tag, v.Key)).Value;
                attribute.TextString = mapped ?? attributeDefinition.TextString;
                reference.AttributeCollection.AppendAttribute(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
                if (attribute.Justify != AttachmentPoint.BaseLeft)
                {
                    attribute.AdjustAlignment(_db);
                }
            }
        }

        private void SetCutParameters(BlockReference reference, SectionCut cut)
        {
            var warnings = new List<string>();
            DynamicBlocks.Set(reference, SectionCutBlocks.Values(cut, _project.SectionCutBlock), warnings);
            foreach (string warning in warnings.Distinct())
            {
                Warnings.Add($"Đường cắt {cut.Name}: {warning}");
            }
        }

        private static Dictionary<string, double> CutParameters(BlockReference reference)
        {
            var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (DynamicParameterInfo parameter in DynamicBlocks.Parameters(reference))
            {
                if (!values.ContainsKey(parameter.Name))
                {
                    values[parameter.Name] = parameter.Value;
                }
            }

            return values;
        }
    }
}
