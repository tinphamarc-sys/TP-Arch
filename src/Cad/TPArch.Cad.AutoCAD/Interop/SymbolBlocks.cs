using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Định nghĩa block ký hiệu dựng từ <see cref="DeploySymbol"/> (TK13, ADR-0010 / 0011) — DÙNG CHUNG cho bộ triển khai phòng và mặt bằng gốc (25/11: cos mặt bằng dưới tag
    /// phòng — mục 31 "cùng block ở mọi bản vẽ"). Tên theo băm hình học (<see cref="DeploySymbol.BlockName"/>); nét layer 0 màu ByBlock, vùng tô hatch SOLID xám 251, thuộc tính
    /// trên layer chữ (<paramref name="textLayer"/> trong <see cref="Ensure"/>), chữ Arial (kiểu chữ riêng theo thuộc tính).
    /// </summary>
    public static class SymbolBlocks
    {
        /// <summary>Sai số gộp dây cung → cung cho vùng tô của ký hiệu (toạ độ mm giấy, vài mm) — sai số mặc định 0,6 mm làm cả tâm quạt lọt vào cung.</summary>
        public const double ArcTolerance = 0.01;

        /// <summary>Định nghĩa block của ký hiệu (tạo nếu chưa có; block đã mất hết nét → vẽ lại nét vào chính nó).</summary>
        public static ObjectId Ensure(Transaction tr, Database db, DeploySymbol symbol, ObjectId textLayer)
        {
            string name = symbol.BlockName;
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            ObjectId zero = SymbolTables.EnsureLayer(tr, db, "0", 7);
            ObjectId arialStyle = SymbolTables.EnsureTextStyle(tr, db, "Arial", "arial.ttf");
            if (table.Has(name))
            {
                // Block đã bị lỗi trên mất hết nét (chỉ còn thuộc tính) → vẽ lại nét vào chính định nghĩa đó (mọi ký hiệu đang chèn tự hiện lại).
                ObjectId existing = table[name];
                var current = (BlockTableRecord)tr.GetObject(existing, OpenMode.ForRead);
                bool hasGeometry = current.Cast<ObjectId>().Any(e => !e.IsErased && !(tr.GetObject(e, OpenMode.ForRead) is AttributeDefinition));
                if (!hasGeometry && (symbol.Lines.Count > 0 || symbol.Circles.Count > 0 || symbol.Fills.Count > 0 || symbol.HatchLoops.Count > 0))
                {
                    current.UpgradeOpen();
                    AddGeometry(tr, db, current, symbol, zero);
                }

                return existing;
            }

            ObjectId id = ToolBlocks.Create(tr, db, name, "TP-Arch: ký hiệu (block có thuộc tính — sửa chữ bằng EATTEDIT)");
            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            block.BlockScaling = BlockScaling.Uniform;
            AddGeometry(tr, db, block, symbol, zero);

            foreach (DeployAttribute attribute in symbol.Attributes)
            {
                var definition = new AttributeDefinition();
                definition.SetDatabaseDefaults(db);
                definition.Tag = attribute.Tag;
                definition.Prompt = attribute.Prompt;
                definition.TextString = attribute.Value;
                definition.Height = attribute.Height;
                definition.WidthFactor = attribute.WidthFactor > 0 ? attribute.WidthFactor : 0.8;
                definition.TextStyleId = !string.IsNullOrEmpty(attribute.TextStyle)
                    ? SymbolTables.EnsureTextStyle(tr, db, attribute.TextStyle, RoomAttributeTags.FontFor(attribute.TextStyle)) // "Arial Bold" → arialbd.ttf (tên phòng đậm)
                    : arialStyle;
                definition.LayerId = textLayer;
                definition.ColorIndex = 256; // ByLayer theo layer chữ

                if (attribute.Centered)
                {
                    definition.HorizontalMode = TextHorizontalMode.TextCenter;
                    definition.VerticalMode = attribute.UseCenterJustification ? TextVerticalMode.TextBase : TextVerticalMode.TextVerticalMid;
                    definition.AlignmentPoint = attribute.Position.ToPoint3d();
                }
                else if (attribute.RightAligned)
                {
                    definition.HorizontalMode = TextHorizontalMode.TextRight; // tên chi tiết bên trái vòng: căn phải sát vòng (V4c)
                    definition.VerticalMode = TextVerticalMode.TextBase;
                    definition.AlignmentPoint = attribute.Position.ToPoint3d();
                }
                else
                {
                    definition.Position = attribute.Position.ToPoint3d();
                }

                tr.AppendTo(block, definition);
                if (attribute.Centered || attribute.RightAligned)
                {
                    definition.AdjustAlignment(db);
                }
            }

            foreach (ObjectId entityId in block)
            {
                if (tr.GetObject(entityId, OpenMode.ForWrite) is Entity entity && !(entity is AttributeDefinition) && !(entity is Hatch)) // vùng tô giữ xám (V4)
                {
                    entity.ColorIndex = 0; // ByBlock
                }
            }

            return id;
        }

        /// <summary>Nét của ký hiệu (đường, vòng tròn, vùng tô) vào định nghĩa block — layer 0, màu ByBlock; vùng tô có đảo = hatch SOLID xám 251 (thêm trước, nét đè lên).</summary>
        private static void AddGeometry(Transaction tr, Database db, BlockTableRecord block, DeploySymbol symbol, ObjectId zero)
        {
            if (symbol.HatchLoops.Count > 0)
            {
                try
                {
                    Hatch hatch = tr.AppendHatch(block, symbol.HatchLoops.Select(l => (IReadOnlyList<Vector2>)l).ToList(), "SOLID", 1, zero, 0,
                        ArcTolerance); // hình mm giấy: sai số gộp cung nhỏ (ô quạt R1,667 của cos tròn)
                    hatch.ColorIndex = 251;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không tô được: ký hiệu vẫn đủ nét.
                }
            }

            var added = new List<Entity>();
            foreach (Segment2 line in symbol.Lines)
            {
                added.Add(EntityFactory.CreateLine(line));
            }

            foreach ((Vector2 center, double radius) in symbol.Circles)
            {
                added.Add(new Circle(center.ToPoint3d(), Vector3d.ZAxis, radius));
            }

            foreach (List<Vector2> fill in symbol.Fills.Where(f => f.Count >= 3))
            {
                Point3d d = (fill.Count > 3 ? fill[3] : fill[2]).ToPoint3d();
                added.Add(new Solid(fill[0].ToPoint3d(), fill[1].ToPoint3d(), d, fill[2].ToPoint3d()));
            }

            foreach (Entity entity in added)
            {
                entity.SetDatabaseDefaults(db);
                entity.LayerId = zero;
                tr.AppendTo(block, entity);
                entity.ColorIndex = 0; // ByBlock
            }
        }
    }
}
