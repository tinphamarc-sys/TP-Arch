using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Nét trong khối ↔ <see cref="PartLook"/> (hình, áo, chữ): đọc, đóng thẻ <see cref="PartMark"/>, đưa áo hoặc chữ từ nét này sang nét kia. Vẽ lại khối mà giữ phần người dùng đã
    /// sửa khi mở khối: tính ở Core <see cref="ViewParts"/>, làm ở <c>ViewRenderer.Redraw</c>.
    /// </summary>
    public static class PartLooks
    {
        /// <param name="shift"><see cref="PartBook.Shift"/> cộng vào toạ độ trong khối.</param>
        public static PartLook Read(Transaction tr, Entity entity, Vector2 shift = default)
        {
            var numbers = new List<double>();
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            string type = entity.GetType().Name, text = string.Empty;
            var dress = new List<string> // không có độ giãn nét: tool tự đổi theo layer (LayerLinetypeScales)
            {
                entity.Layer, ColorOf(entity), entity.Linetype, ((int)entity.LineWeight).ToString(CultureInfo.InvariantCulture), entity.Visible ? "1" : "0",
                entity.Transparency.ToString(),
            };
            void Corner(double x, double y)
            {
                (x, y) = (x + shift.X, y + shift.Y);
                numbers.Add(x);
                numbers.Add(y);
                (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
            }

            void At(Point3d p) => Corner(p.X, p.Y);

            switch (entity)
            {
                case Line line:
                    At(line.StartPoint);
                    At(line.EndPoint);
                    break;
                case Polyline path:
                    numbers.Add(path.Closed ? 1 : 0);
                    for (int i = 0; i < path.NumberOfVertices; i++)
                    {
                        At(path.GetPoint3dAt(i));
                        numbers.AddRange(new[] { path.GetBulgeAt(i) * 1000, path.GetStartWidthAt(i), path.GetEndWidthAt(i) });
                    }

                    break;
                case Arc arc:
                    At(arc.Center);
                    numbers.AddRange(new[] { arc.Radius, arc.StartAngle * 1000, arc.EndAngle * 1000 });
                    break;
                case Circle circle:
                    At(circle.Center);
                    numbers.Add(circle.Radius);
                    break;
                case Solid solid:
                    for (short i = 0; i < 4; i++)
                    {
                        At(solid.GetPointAt(i));
                    }

                    break;
                case DBText label: // cả ATTDEF
                    At(label.Justify == AttachmentPoint.BaseLeft ? label.Position : label.AlignmentPoint);
                    numbers.Add(Turn(label.Rotation));
                    text = label.TextString;
                    dress.AddRange(new[] { Round(label.Height), Round(label.WidthFactor), Round(label.Oblique), label.TextStyleName, ((int)label.Justify).ToString(CultureInfo.InvariantCulture) });
                    if (label is AttributeDefinition attribute)
                    {
                        type += attribute.Tag;
                        dress.Add(attribute.Invisible ? "ẩn" : "hiện");
                    }

                    break;
                case MText paragraph:
                    At(paragraph.Location);
                    numbers.AddRange(new[] { Turn(paragraph.Rotation), paragraph.Width });
                    text = paragraph.Contents;
                    dress.AddRange(new[] { Round(paragraph.TextHeight), paragraph.TextStyleName, ((int)paragraph.Attachment).ToString(CultureInfo.InvariantCulture) });
                    break;
                case Hatch hatch:
                    for (int i = 0; i < hatch.NumberOfLoops; i++)
                    {
                        HatchLoop loop = hatch.GetLoopAt(i);
                        if (loop.IsPolyline)
                        {
                            foreach (BulgeVertex vertex in loop.Polyline)
                            {
                                Corner(vertex.Vertex.X, vertex.Vertex.Y);
                                numbers.Add(vertex.Bulge * 1000);
                            }
                        }
                        else
                        {
                            foreach (Curve2d curve in loop.Curves)
                            {
                                Corner(curve.StartPoint.X, curve.StartPoint.Y);
                                Corner(curve.EndPoint.X, curve.EndPoint.Y);
                            }
                        }
                    }

                    dress.AddRange(new[] { hatch.PatternName, Round(hatch.PatternScale), Round(hatch.PatternAngle) });
                    break;
                case BlockReference reference:
                    At(reference.Position);
                    numbers.AddRange(new[] { Turn(reference.Rotation), reference.ScaleFactors.X * 1000, reference.ScaleFactors.Y * 1000 });
                    string name = ((BlockTableRecord)tr.GetObject(ToolBlocks.DefinitionOf(reference), OpenMode.ForRead)).Name;
                    dress.Add(name.StartsWith("*", StringComparison.Ordinal) ? "*" : ToolBlockNames.Canonical(name));
                    var texts = new List<string>();
                    foreach (AttributeReference value in ToolBlocks.LiveAttributes(tr, reference))
                    {
                        At(value.Justify == AttachmentPoint.BaseLeft ? value.Position : value.AlignmentPoint);
                        texts.Add(value.Tag + "=" + value.TextString);
                    }

                    text = string.Join("|", texts);
                    break;
                case RotatedDimension dimension:
                    At(dimension.XLine1Point);
                    At(dimension.XLine2Point);
                    At(dimension.DimLinePoint);
                    At(dimension.TextPosition);
                    numbers.Add(Turn(dimension.Rotation));
                    text = dimension.DimensionText;
                    dress.AddRange(new[] { dimension.DimensionStyleName, Round(dimension.Dimlfac) });
                    break;
                default:
                    if (entity.Bounds is Extents3d bounds)
                    {
                        At(bounds.MinPoint);
                        At(bounds.MaxPoint);
                    }

                    break;
            }

            bool plain = (entity is Line || entity is Polyline || entity is Hatch) && minX <= maxX; // nét, tô của tường, sàn
            return new PartLook(ViewParts.Shape(type, numbers), ViewParts.Short(string.Join("|", dress)), text.Length == 0 ? string.Empty : ViewParts.Short(text),
                plain ? (new Vector2(minX, minY), new Vector2(maxX, maxY)) : ((Vector2, Vector2)?)null);
        }

        /// <summary>Khối ẩn danh lồng bên trong (nét chép của trích đoạn): mỗi lần vẽ là một khối mới, không so theo hình được.</summary>
        public static bool IsCopiedContent(Transaction tr, Entity entity) =>
            entity is BlockReference reference && !reference.IsDynamicBlock && ((BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead)).IsAnonymous;

        public static PartMark? ReadMark(Entity entity)
        {
            using (ResultBuffer? data = entity.GetXDataForApplication(PartMark.App))
            {
                return data is null ? null
                    : PartMark.Parse(data.AsArray().Where(v => v.TypeCode == (short)DxfCode.ExtendedDataAsciiString).Select(v => v.Value as string).FirstOrDefault());
            }
        }

        /// <param name="mark">Null = gỡ thẻ (từ nay là nét của người dùng).</param>
        public static void WriteMark(Transaction tr, Database db, Entity entity, PartMark? mark)
        {
            SymbolTables.EnsureRegApp(tr, db, PartMark.App);
            var values = new List<TypedValue> { new TypedValue((int)DxfCode.ExtendedDataRegAppName, PartMark.App) };
            if (mark != null)
            {
                values.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, mark.ToString()));
            }

            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                tr.ForWriting(entity).XData = buffer;
            }
        }

        public static PartBook? ReadBook(Transaction tr, BlockReference reference)
        {
            try
            {
                return EnvelopeStore.ReadKey(tr, reference, PartBookStorage.Key) is DataEnvelope envelope && envelope.Type == PartBookStorage.Type
                    ? PartBookStorage.Serializer.Unwrap(envelope) : null;
            }
            catch (System.Exception)
            {
                return null; // sổ hỏng hoặc của bản mới hơn: coi như khối cũ, vẽ lại hết
            }
        }

        /// <summary>Sổ y như cũ thì không ghi.</summary>
        public static void WriteBook(Transaction tr, BlockReference reference, PartBook? before, PartBook book)
        {
            if (before is null || before.DrawnText != book.DrawnText || before.RemovedText != book.RemovedText || !before.Shift.IsEqualTo(book.Shift, 0))
            {
                EnvelopeStore.WriteKey(tr, reference, PartBookStorage.Key, PartBookStorage.Serializer.Wrap(book));
            }
        }

        /// <summary>Áo: layer, màu, kiểu nét, cỡ và kiểu chữ, mẫu tô.</summary>
        public static void CopyDress(Entity from, Entity to)
        {
            to.LayerId = from.LayerId;
            to.Color = from.Color;
            to.LinetypeId = from.LinetypeId;
            to.LineWeight = from.LineWeight;
            to.LinetypeScale = from.LinetypeScale;
            to.Visible = from.Visible;
            to.Transparency = from.Transparency;
            switch (from)
            {
                case DBText a when to is DBText b:
                    b.TextStyleId = a.TextStyleId;
                    b.Height = a.Height;
                    b.WidthFactor = a.WidthFactor;
                    b.Oblique = a.Oblique;
                    if (a is AttributeDefinition hidden && b is AttributeDefinition shown)
                    {
                        shown.Invisible = hidden.Invisible;
                    }

                    Settle(b);
                    break;
                case MText a when to is MText b:
                    b.TextStyleId = a.TextStyleId;
                    b.TextHeight = a.TextHeight;
                    break;
                case Hatch a when to is Hatch b && (a.PatternName != b.PatternName || Round(a.PatternScale) != Round(b.PatternScale) || Round(a.PatternAngle) != Round(b.PatternAngle)):
                    b.PatternScale = a.PatternScale;
                    b.SetHatchPattern(a.PatternType, a.PatternName);
                    b.PatternAngle = a.PatternAngle; // sau SetHatchPattern
                    b.EvaluateHatch(true);
                    break;
                case Dimension a when to is Dimension b:
                    b.DimensionStyle = a.DimensionStyle;
                    break;
            }
        }

        public static void CopyText(Transaction tr, Entity from, Entity to)
        {
            switch (from)
            {
                case DBText a when to is DBText b:
                    b.TextString = a.TextString;
                    Settle(b);
                    break;
                case MText a when to is MText b:
                    b.Contents = a.Contents;
                    break;
                case Dimension a when to is Dimension b:
                    b.DimensionText = a.DimensionText;
                    break;
                case BlockReference a when to is BlockReference b:
                    ToolBlocks.SetTexts(tr, b, ToolBlocks.LiveAttributes(tr, a).GroupBy(x => x.Tag, StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(g => g.Key, g => g.First().TextString, StringComparer.OrdinalIgnoreCase));
                    break;
            }
        }

        private static void Settle(DBText text)
        {
            if (text.Justify != AttachmentPoint.BaseLeft)
            {
                text.AdjustAlignment(text.Database);
            }
        }

        private static string ColorOf(Entity entity)
        {
            Autodesk.AutoCAD.Colors.Color color = entity.Color;
            return color.IsByLayer ? "layer" : color.IsByBlock ? "khối" : color.IsByAci ? color.ColorIndex.ToString(CultureInfo.InvariantCulture) : color.ToString();
        }

        /// <summary>Góc trong [0, 2π) nhân 1000; sát 2π coi là 0.</summary>
        private static double Turn(double angle)
        {
            double turn = angle % (2 * Math.PI);
            turn = turn < 0 ? turn + (2 * Math.PI) : turn;
            return turn > (2 * Math.PI) - 1e-6 ? 0 : turn * 1000;
        }

        private static string Round(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
