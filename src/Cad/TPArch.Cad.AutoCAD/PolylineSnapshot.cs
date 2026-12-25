using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Polyline của người dùng trước khi tool nhận làm cấu kiện (từ khóa N Từ nét): đỉnh, cung, bề rộng nét, màu, layer… Lùi một bước trong lệnh → trả lại đúng như cũ NGAY TRÊN đối tượng đó, nên hatch,
    /// dim của người dùng đang bám vào nó không đứt.
    /// </summary>
    public sealed class PolylineSnapshot
    {
        private readonly List<(Point2d Point, double Bulge, double Start, double End)> _vertices = new List<(Point2d, double, double, double)>();
        private readonly Vector3d _normal;
        private readonly bool _closed;
        private readonly ObjectId _layer;
        private readonly Color _color;
        private readonly ObjectId _linetype;
        private readonly double _linetypeScale;
        private readonly LineWeight _lineWeight;
        private readonly Transparency _transparency;

        public PolylineSnapshot(Polyline polyline)
        {
            if (polyline is null)
            {
                throw new ArgumentNullException(nameof(polyline));
            }

            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                _vertices.Add((polyline.GetPoint2dAt(i), polyline.GetBulgeAt(i), polyline.GetStartWidthAt(i), polyline.GetEndWidthAt(i)));
            }

            _normal = polyline.Normal;
            _closed = polyline.Closed;
            _layer = polyline.LayerId;
            _color = polyline.Color;
            _linetype = polyline.LinetypeId;
            _linetypeScale = polyline.LinetypeScale;
            _lineWeight = polyline.LineWeight;
            _transparency = polyline.Transparency;
        }

        /// <summary>Trả lại (polyline đã mở ghi).</summary>
        public void Restore(Polyline polyline)
        {
            polyline.Normal = _normal; // trước khi đặt đỉnh: toạ độ ghi theo pháp tuyến này
            for (int i = 0; i < _vertices.Count; i++)
            {
                (Point2d point, double bulge, double start, double end) = _vertices[i];
                if (i < polyline.NumberOfVertices)
                {
                    polyline.SetPointAt(i, point);
                    polyline.SetBulgeAt(i, bulge);
                    polyline.SetStartWidthAt(i, start);
                    polyline.SetEndWidthAt(i, end);
                }
                else
                {
                    polyline.AddVertexAt(i, point, bulge, start, end);
                }
            }

            while (polyline.NumberOfVertices > _vertices.Count && polyline.NumberOfVertices > 2)
            {
                polyline.RemoveVertexAt(polyline.NumberOfVertices - 1);
            }

            polyline.Closed = _closed;
            polyline.LayerId = _layer;
            polyline.Color = _color;
            polyline.LinetypeId = _linetype;
            polyline.LinetypeScale = _linetypeScale;
            polyline.LineWeight = _lineWeight;
            polyline.Transparency = _transparency;
        }
    }
}
