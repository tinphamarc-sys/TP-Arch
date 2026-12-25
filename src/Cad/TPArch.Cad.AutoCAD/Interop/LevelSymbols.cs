using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Ký hiệu cos đang có trên bản vẽ (hai đầu trục cos, dưới tên phòng) viết lại theo dữ liệu mới. Chỗ, góc, phía, cỡ, màu chữ người dùng đã đặt thì giữ (AGENTS mục 29, 37); block người dùng thay
    /// (block động / block công ty) thì chỉ đổi chữ + cỡ.
    /// </summary>
    public static class LevelSymbols
    {
        /// <param name="definition">Định nghĩa của mẫu đang dùng, bản có vạch chạy sang trái / phải.</param>
        /// <param name="factor">Phóng quanh điểm đặt (tỷ lệ bản vẽ đổi).</param>
        public static void Dress(Transaction tr, BlockReference mark, Func<bool, ObjectId> definition, Dictionary<string, string> values, double factor = 1)
        {
            if (factor != 1)
            {
                mark.TransformBy(Matrix3d.Scaling(factor, mark.Position)); // thuộc tính đi theo
            }

            ObjectId current = ToolBlocks.DefinitionOf(mark);
            if (ToolBlocks.Is(((BlockTableRecord)tr.GetObject(current, OpenMode.ForRead)).Name, DeploySymbolKinds.Prefix(DeploySymbolKinds.Level)) && RunsLeft(tr, current) is bool left
                && definition(left) != current)
            {
                Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(tr, mark); // đọc TRƯỚC khi đổi block (mục 29)
                if (ToolBlocks.Mirrored(mark))
                {
                    // Người dùng đã MIRROR: bản lật gương của phía này = bản thường của phía kia → chữ dựng lại không bị ngược.
                    Scale3d scale = mark.ScaleFactors;
                    mark.Rotation += scale.Y < 0 ? Math.PI : 0;
                    mark.ScaleFactors = new Scale3d(Math.Abs(scale.X), Math.Abs(scale.Y), Math.Abs(scale.Z));
                    left = !left;
                }

                mark.BlockTableRecord = definition(left);
                ToolBlocks.SetAttributes(tr, mark, values, moved);
                return;
            }

            ToolBlocks.SetTexts(tr, mark, values);
        }

        /// <summary>Bản ký hiệu có vạch cos chạy sang trái: chữ cos canh phải (<see cref="LevelMarkTemplates.Build"/>); người dùng đã sửa mất chữ cos trong block → null.</summary>
        private static bool? RunsLeft(Transaction tr, ObjectId definition)
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(definition, OpenMode.ForRead))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition text && string.Equals(text.Tag, LevelMarkTemplates.CosTag, StringComparison.OrdinalIgnoreCase))
                {
                    return text.HorizontalMode == TextHorizontalMode.TextRight;
                }
            }

            return null;
        }
    }
}
