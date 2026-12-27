using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Chữ (thuộc tính) trên bản chèn mà người dùng đã sửa khác khối: kéo đi chỗ khác, xoay, đổi màu, layer, cỡ, kiểu chữ. Đọc TRƯỚC khi vẽ lại (<see cref="ToolBlocks.MovedAttributes"/>), đưa
    /// vào <see cref="ToolBlocks.SetAttributes"/>: chữ dựng lại vẫn y như người dùng để (AGENTS mục 29).
    /// </summary>
    public sealed class AttributeEdits : Dictionary<string, AttributeEdit>
    {
        public AttributeEdits(bool mirrored = false)
            : base(StringComparer.OrdinalIgnoreCase)
        {
            Mirrored = mirrored;
        }

        /// <summary>Lúc đo, bản chèn đang lật. Khối dựng lại không còn lật (hoặc ngược lại) thì khoảng dời, góc xoay đo được không dùng được nữa.</summary>
        public bool Mirrored { get; }
    }

    /// <summary>Phần người dùng đã sửa trên một dòng chữ.</summary>
    public sealed class AttributeEdit
    {
        /// <summary>Lệch tối thiểu (đơn vị trong khối) để coi chữ đã bị dời tay.</summary>
        private const double MovedTolerance = 0.01;

        private const double TurnTolerance = 1e-4;

        private Color? _color;
        private ObjectId _layer = ObjectId.Null;
        private ObjectId _style = ObjectId.Null;
        private double _height = 1;
        private double _width = 1;
        private double _slant;

        /// <summary>Khoảng dời theo toạ độ trong khối.</summary>
        public Vector3d Offset { get; private set; }

        /// <summary>Góc xoay thêm (radian) so với chữ mặc định.</summary>
        public double Turn { get; private set; }

        private bool Dressed => _color != null || !_layer.IsNull || !_style.IsNull || _height != 1 || _width != 1 || _slant != 0;

        /// <summary>Chữ đang có khác chữ mặc định của khối ra sao; không khác → null.</summary>
        /// <param name="written">Chữ tool ghi lần trước (null = không biết). Người dùng gõ chữ dài hơn vào chữ căn trái thì giữa chữ dịch đi: đó không phải dời chữ, nên đo theo chữ cũ.</param>
        internal static AttributeEdit? Read(AttributeReference seen, AttributeDefinition definition, Matrix3d place, bool mirrored, Database db, string? written = null)
        {
            var edit = new AttributeEdit();
            string text = written ?? seen.TextString;
            using (AttributeReference plain = Plain(definition, place, text, db))
            {
                edit.ReadLook(seen, plain);
                if (!mirrored || Placeable(seen))
                {
                    double turn = Math.IEEERemainder(seen.Rotation - (mirrored ? Upright(definition, place) : plain.Rotation), 2 * Math.PI);
                    edit.Turn = Math.Abs(turn) > TurnTolerance && Placeable(seen) ? turn : 0;
                    Vector3d offset = !mirrored && edit.Turn == 0
                        ? Anchor(seen).TransformBy(place.Inverse()) - Anchor(definition)
                        : MiddleWith(seen, text, db).TransformBy(place.Inverse()) - edit.Home(definition, text, db);
                    edit.Offset = offset.Length > MovedTolerance ? offset : default;
                }
            }

            return edit.Dressed || edit.Turn != 0 || edit.Offset.Length > 0 ? edit : null;
        }

        /// <summary>Màu, layer, cỡ, kiểu chữ người dùng đã chọn → lên chữ vừa dựng (gọi trước <see cref="Place"/>: cỡ chữ đổi thì bề rộng đổi).</summary>
        internal void Dress(AttributeReference text)
        {
            if (!_style.IsNull && !_style.IsErased)
            {
                text.TextStyleId = _style;
            }

            if (_height != 1)
            {
                text.Height *= _height;
            }

            if (_width != 1)
            {
                text.WidthFactor *= _width;
            }

            if (_slant != 0)
            {
                text.Oblique += _slant;
            }

            if (!_layer.IsNull && !_layer.IsErased)
            {
                text.LayerId = _layer;
            }

            if (_color != null)
            {
                text.Color = _color;
            }
        }

        /// <summary>
        /// Đặt chữ vừa dựng vào chỗ: mặc định của khối + phần người dùng đã dời, xoay. Bản chèn lật (MIRROR): chữ nằm đúng ô của nó trong hình lật và vẫn đọc xuôi, như AutoCAD làm lúc lật;
        /// <c>SetAttributeFromBlock</c> thì để chữ đứng quay ngược đầu (đo 26/12).
        /// </summary>
        internal static void Place(AttributeReference text, AttributeDefinition definition, Matrix3d place, bool mirrored, AttributeEdit? edit, Database db)
        {
            if (!Placeable(text) || (!mirrored && (edit is null || edit.Turn == 0)))
            {
                if (!mirrored && edit != null && edit.Offset.Length > 0)
                {
                    Point3d at = (Anchor(definition) + edit.Offset).TransformBy(place);
                    if (text.Justify == AttachmentPoint.BaseLeft)
                    {
                        text.Position = at;
                    }
                    else
                    {
                        text.AlignmentPoint = at;
                    }
                }

                Align(text, db);
                return;
            }

            Point3d middle = ((edit ?? new AttributeEdit()).Home(definition, text.TextString, db) + (edit?.Offset ?? default)).TransformBy(place);
            double angle = (mirrored ? Upright(definition, place) : text.Rotation) + (edit?.Turn ?? 0);
            text.IsMirroredInX = false;
            text.IsMirroredInY = false;
            text.Rotation = angle;
            Align(text, db);
            text.TransformBy(Matrix3d.Displacement(middle - Middle(text)));
        }

        /// <summary>Đổi chữ tại chỗ. Chữ căn trái mà đang quay ngược chiều khối (bản chèn lật) thì giữ đứng yên đầu bên kia: chữ dài ra về phía trống như khối thường.</summary>
        internal static void Write(AttributeReference text, string value, AttributeDefinition? definition, Matrix3d place, Database db)
        {
            bool backward = text.Justify == AttachmentPoint.BaseLeft && definition != null && Placeable(text)
                && Direction(definition.Rotation).TransformBy(place).DotProduct(Direction(text.Rotation)) < 0;
            double before = backward ? Span(text).To : 0;
            text.TextString = value;
            Align(text, db);
            if (backward)
            {
                text.TransformBy(Matrix3d.Displacement(Direction(text.Rotation) * (before - Span(text).To)));
            }
        }

        /// <summary>Điểm neo của chữ: căn trái dưới → chỗ đặt, kiểu căn khác → điểm căn.</summary>
        private static Point3d Anchor(DBText text) => text.Justify == AttachmentPoint.BaseLeft ? text.Position : text.AlignmentPoint;

        /// <summary>Đo được, xếp được: chữ một dòng đang hiện.</summary>
        private static bool Placeable(AttributeReference text) => !text.Invisible && !text.IsMTextAttribute;

        private static void Align(DBText text, Database db)
        {
            if (text.Justify != AttachmentPoint.BaseLeft)
            {
                text.AdjustAlignment(db);
            }
        }

        private static Vector3d Direction(double angle) => new Vector3d(Math.Cos(angle), Math.Sin(angle), 0);

        /// <summary>Góc chữ đọc xuôi trên bản chèn lật.</summary>
        private static double Upright(AttributeDefinition definition, Matrix3d place)
        {
            Vector3d along = Direction(definition.Rotation).TransformBy(place);
            return AnnotationRules.Readable(Math.Atan2(along.Y, along.X));
        }

        /// <summary>Chữ đúng như khối khai báo (không đưa vào bản vẽ).</summary>
        private static AttributeReference Plain(AttributeDefinition definition, Matrix3d place, string value, Database db)
        {
            var text = new AttributeReference();
            text.SetAttributeFromBlock(definition, place);
            text.TextString = value;
            Align(text, db);
            return text;
        }

        /// <summary>Giữa ô chữ trong khối, với chữ và cỡ đang dùng.</summary>
        private Point3d Home(AttributeDefinition definition, string value, Database db)
        {
            using (AttributeReference text = Plain(definition, Matrix3d.Identity, value, db))
            {
                Dress(text);
                Align(text, db);
                return Middle(text);
            }
        }

        /// <summary>Giữa ô chữ nếu chữ là <paramref name="value"/>, điểm neo giữ nguyên.</summary>
        private static Point3d MiddleWith(DBText text, string value, Database db)
        {
            if (string.Equals(text.TextString, value, StringComparison.Ordinal))
            {
                return Middle(text);
            }

            using (var other = (DBText)text.Clone())
            {
                other.TextString = value;
                Align(other, db);
                return Middle(other);
            }
        }

        private static Point3d Middle(DBText text)
        {
            (double from, double to) = Span(text);
            Vector3d along = Direction(text.Rotation);
            return text.Position + (along * ((from + to) / 2)) + (new Vector3d(-along.Y, along.X, 0) * (text.Height / 2));
        }

        /// <summary>Hai đầu chữ theo phương chữ, tính từ chỗ đặt (đo bằng phông thật). Không đo được (chữ trống) → 0, 0.</summary>
        private static (double From, double To) Span(DBText text)
        {
            using (var level = (DBText)text.Clone())
            {
                level.TransformBy(Matrix3d.Rotation(-text.Rotation, Vector3d.ZAxis, text.Position));
                try
                {
                    Extents3d box = level.GeometricExtents;
                    return (box.MinPoint.X - text.Position.X, box.MaxPoint.X - text.Position.X);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    return (0, 0);
                }
            }
        }

        private void ReadLook(AttributeReference seen, AttributeReference plain)
        {
            if (!seen.Color.Equals(plain.Color) && !(Follows(seen.Color) && Follows(plain.Color)))
            {
                _color = seen.Color;
            }

            _layer = seen.LayerId != plain.LayerId ? seen.LayerId : ObjectId.Null;
            _style = seen.TextStyleId != plain.TextStyleId ? seen.TextStyleId : ObjectId.Null;
            _height = Ratio(seen.Height, plain.Height);
            _width = Ratio(seen.WidthFactor, plain.WidthFactor);
            _slant = Math.Abs(seen.Oblique - plain.Oblique) > TurnTolerance ? seen.Oblique - plain.Oblique : 0;
        }

        /// <summary>ByLayer (khối bản cũ) và ByBlock (khối bản mới) đều là "theo ký hiệu".</summary>
        private static bool Follows(Color color) => color.IsByLayer || color.IsByBlock;

        private static double Ratio(double seen, double plain) => seen > 0 && plain > 0 && Math.Abs((seen / plain) - 1) > 1e-6 ? seen / plain : 1;
    }
}
