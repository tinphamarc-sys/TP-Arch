using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Quét trúng đúng MỘT cửa → rê ký hiệu theo con trỏ (V8-3): hình tạm cam (AGENTS mục 17) = vòng tròn / vạch + chữ đã điền; Enter / Space = chỗ mặc định (luật tag cửa).
    /// Nhẹ: chỉ vài nét + chữ của một ký hiệu.
    /// </summary>
    internal sealed class DoorTagJig : DrawJig
    {
        private readonly DoorTagShape _shape;
        private readonly IReadOnlyDictionary<string, string> _texts;
        private readonly double _scale;
        private readonly double _rotation;
        private Point3d _cursor;

        public DoorTagJig(DoorTagShape shape, IReadOnlyDictionary<string, string> texts, double scale, double rotation, Point3d start)
        {
            _shape = shape;
            _texts = texts;
            _scale = scale;
            _rotation = rotation;
            _cursor = start;
        }

        /// <summary>Chỗ đã bấm (WCS).</summary>
        public Point3d At => _cursor;

        /// <summary>Người dùng bấm Enter / Space (đặt ở chỗ mặc định).</summary>
        public bool Entered { get; private set; }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm chỗ đặt ký hiệu, Enter = chỗ mặc định")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
            };

            PromptPointResult result = prompts.AcquirePoint(options);
            Entered = result.Status == PromptStatus.None;
            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            draw.SubEntityTraits.Color = TransientPreview.TentativeColor;
            double cos = Math.Cos(_rotation), sin = Math.Sin(_rotation);
            Point3d At(double x, double y) => new Point3d(_cursor.X + (((x * cos) - (y * sin)) * _scale), _cursor.Y + (((x * sin) + (y * cos)) * _scale), _cursor.Z);
            if (_shape.CircleRadius > 0)
            {
                draw.Geometry.Circle(_cursor, _shape.CircleRadius * _scale, Vector3d.ZAxis);
            }

            if (_shape.Outline.Count > 1)
            {
                var points = new Point3dCollection();
                foreach (TPArch.Core.Geometry.Vector2 p in _shape.Outline)
                {
                    points.Add(At(p.X, p.Y));
                }

                points.Add(points[0]);
                draw.Geometry.Polyline(points, Vector3d.ZAxis, IntPtr.Zero);
            }

            foreach (TPArch.Core.Geometry.Segment2 line in _shape.Dividers)
            {
                draw.Geometry.WorldLine(At(line.Start.X, line.Start.Y), At(line.End.X, line.End.Y));
            }

            var direction = new Vector3d(cos, sin, 0);
            foreach (DoorTagRow row in _shape.Rows)
            {
                if (!_texts.TryGetValue(row.Tag, out string? text) || string.IsNullOrEmpty(text))
                {
                    continue;
                }

                double height = row.Height * _scale;
                double width = height * row.WidthFactor * 0.62 * text.Length; // ước bề rộng chữ để canh giữa (hình tạm)
                double y = row.Baseline ? row.Anchor.Y : row.Anchor.Y - (row.Height / 2);
                Point3d start = At(row.Anchor.X - (width / 2 / _scale), y);
                draw.Geometry.Text(start, Vector3d.ZAxis, direction, height, row.WidthFactor, 0, text);
            }

            return true;
        }
    }
}
