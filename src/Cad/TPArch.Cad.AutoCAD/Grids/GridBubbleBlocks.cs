using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Block bóng trục (ADR-0020, <see cref="GridBubble"/>): định nghĩa 1:1 mm giấy, Scale Uniformly — vòng đậm (polyline có bề rộng) + chữ trên layer chữ, vòng mảnh
    /// + 4 vạch trên layer 0 màu ByBlock (theo layer ký hiệu của block reference); thuộc tính <see cref="GridAxisObjects.NameTag"/> Arial 0,8 căn Middle.
    /// Chèn với Scale X/Y/Z = tỷ lệ bản vẽ. Dùng cho lưới trên mặt bằng (mỗi bóng một block reference) và bóng trong khung mặt cắt / trích đoạn.
    /// </summary>
    public static class GridBubbleBlocks
    {
        private const string Comment = "TP-Arch: bóng tên trục (thuộc tính TEN — bấm đúp sửa tên trục). Block 1:1 mm giấy, Scale = tỷ lệ bản vẽ.";

        /// <summary>Định nghĩa block bóng (có rồi thì dùng lại; mất nét → vẽ lại nét vào đúng định nghĩa đó).</summary>
        public static ObjectId Ensure(Transaction tr, Database db, ProjectSettings settings)
        {
            LayerDefinition textDefinition = settings.GetLayer(LayerIds.Text);
            string name = GridBubble.BlockName(textDefinition.Layer);
            ObjectId textLayer = SymbolTables.EnsureLayer(tr, db, textDefinition);
            ObjectId zero = db.LayerZero;
            ObjectId found = ToolBlocks.Find(tr, db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                // Đối tác BEDIT xóa mất nét / thuộc tính TEN → vẽ lại phần thiếu vào đúng định nghĩa đó (mọi bóng đang chèn tự hiện lại).
                var existing = (BlockTableRecord)tr.GetObject(found, OpenMode.ForRead);
                bool hasGeometry = false;
                bool hasName = false;
                foreach (ObjectId id in existing)
                {
                    DBObject item = tr.GetObject(id, OpenMode.ForRead);
                    hasName |= !id.IsErased && item is AttributeDefinition def && string.Equals(def.Tag, GridAxisObjects.NameTag, StringComparison.OrdinalIgnoreCase);
                    hasGeometry |= !id.IsErased && !(item is AttributeDefinition);
                }

                if (!hasGeometry || !hasName)
                {
                    existing.UpgradeOpen();
                    if (!hasGeometry)
                    {
                        AddGeometry(tr, db, existing, textLayer, zero);
                    }

                    if (!hasName)
                    {
                        AddName(tr, db, existing, textLayer);
                    }
                }

                return existing.ObjectId;
            }

            ObjectId blockId = ToolBlocks.Create(tr, db, name, Comment);
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            block.BlockScaling = BlockScaling.Uniform;
            AddGeometry(tr, db, block, textLayer, zero);
            AddName(tr, db, block, textLayer);
            return blockId;
        }

        private static void AddName(Transaction tr, Database db, BlockTableRecord block, ObjectId textLayer)
        {
            var attribute = new AttributeDefinition();
            attribute.SetDatabaseDefaults(db);
            attribute.Tag = GridAxisObjects.NameTag;
            attribute.Prompt = GridAxisObjects.Prompt(GridAxisObjects.NameTag);
            attribute.TextString = string.Empty;
            attribute.Height = GridBubble.TextHeight;
            attribute.WidthFactor = GridBubble.WidthFactor;
            attribute.TextStyleId = SymbolTables.EnsureTextStyle(tr, db, GridBubble.TextStyle, GridBubble.FontFile);
            attribute.HorizontalMode = TextHorizontalMode.TextMid; // Middle: tâm chữ đúng tâm vòng
            attribute.AlignmentPoint = Point3d.Origin;
            attribute.LockPositionInBlock = true;
            attribute.LayerId = textLayer;
            tr.AppendTo(block, attribute);
            attribute.ColorIndex = 256; // ByLayer theo layer chữ
            attribute.AdjustAlignment(db);
        }

        /// <summary>Chèn một bóng vào <paramref name="owner"/> (Model hoặc block khung nhìn): tâm, Scale = <paramref name="scale"/>, góc xoay, chữ tên trục.</summary>
        public static BlockReference Insert(Transaction tr, Database db, BlockTableRecord owner, ObjectId blockId, Vector2 center, double scale, double rotation,
            string name, ObjectId layer)
        {
            var reference = new BlockReference(center.ToPoint3d(), blockId);
            reference.SetDatabaseDefaults(db);
            tr.AppendTo(owner, reference);
            Place(tr, reference, center, scale, rotation, name, layer);
            return reference;
        }

        /// <summary>Đặt lại một bóng có sẵn (vẽ lại lưới): định nghĩa, tâm, Scale, góc, layer, chữ.</summary>
        public static void Place(Transaction tr, BlockReference reference, Vector2 center, double scale, double rotation, string name, ObjectId layer)
        {
            reference.Normal = Vector3d.ZAxis;
            reference.Position = center.ToPoint3d();
            reference.Rotation = rotation;
            reference.ScaleFactors = new Scale3d(scale > 0 ? scale : 1);
            reference.LayerId = layer;
            reference.SetByLayer();
            ToolBlocks.SetAttributes(tr, reference, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [GridAxisObjects.NameTag] = name ?? string.Empty });
        }

        /// <summary>Dời + xoay + phóng bóng từ tư thế này sang tư thế kia: chữ (thuộc tính) đi cùng, bóng đang lật vẫn lật.</summary>
        public static void Carry(BlockReference bubble, GridBubblePose from, GridBubblePose to)
        {
            Point3d center = bubble.Position;
            Vector2 shift = to.Center - from.Center;
            double factor = from.Scale > 0 && to.Scale > 0 ? to.Scale / from.Scale : 1;
            bubble.TransformBy(Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0)) * Matrix3d.Rotation(to.Rotation - from.Rotation, Vector3d.ZAxis, center)
                * Matrix3d.Scaling(factor, center));
        }

        private static void AddGeometry(Transaction tr, Database db, BlockTableRecord block, ObjectId textLayer, ObjectId zero)
        {
            // Vòng đậm: polyline kín hai cung nửa vòng (bulge 1) có bề rộng — đậm như mẫu, in ra đúng bề rộng ở mọi tỷ lệ.
            var ring = new Polyline();
            ring.SetDatabaseDefaults(db);
            ring.AddVertexAt(0, new Point2d(-GridBubble.InnerRadius, 0), 1, GridBubble.RingWidth, GridBubble.RingWidth);
            ring.AddVertexAt(1, new Point2d(GridBubble.InnerRadius, 0), 1, GridBubble.RingWidth, GridBubble.RingWidth);
            ring.Closed = true;
            ring.LayerId = textLayer;
            tr.AppendTo(block, ring);
            ring.ColorIndex = 256;

            var outer = new Circle(Point3d.Origin, Vector3d.ZAxis, GridBubble.OuterRadius);
            outer.SetDatabaseDefaults(db);
            outer.LayerId = zero;
            tr.AppendTo(block, outer);
            outer.ColorIndex = 0; // ByBlock

            foreach (Segment2 tick in GridBubble.Ticks())
            {
                var line = new Line(tick.Start.ToPoint3d(), tick.End.ToPoint3d());
                line.SetDatabaseDefaults(db);
                line.LayerId = zero;
                tr.AppendTo(block, line);
                line.ColorIndex = 0;
            }
        }
    }
}
