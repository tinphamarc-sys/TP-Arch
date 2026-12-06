using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Rê lưới mới theo con trỏ lúc hỏi điểm gốc (V4 06/12 — bảng vẽ lưới gọn / thẻ lưới đã lưu): nét trục tạm màu cam (AGENTS mục 17), gốc = giao trục đầu ở con
    /// trỏ, phương theo UCS. Hình tạm nhẹ nhất: chỉ nét trục (cung chia đoạn), không bóng tên, tính bố cục MỘT lần lúc mở (mục 33).
    /// </summary>
    internal sealed class GridPlaceJig : DrawJig
    {
        private readonly List<Vector2[]> _paths;
        private readonly double _angle;
        private Point3d _cursor;

        public GridPlaceJig(GridSystem system, GridTolerances tolerances, double angle, Point3d start)
        {
            _angle = angle;
            _cursor = start;
            GridLayoutResult layout = new PlacedGrid(system, 0, 0, 0).Layout(0, tolerances);
            _paths = layout.Axes.Select(a => a.Curve.IsArc ? a.Curve.Tessellate(Math.Max(1, a.Curve.Radius * 0.002)).ToArray() : new[] { a.Curve.Start, a.Curve.End }).ToList();
        }

        /// <summary>Điểm gốc (WCS) đã bấm.</summary>
        public Point3d Origin => _cursor;

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm điểm gốc lưới (giao trục đầu)")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates,
            };

            PromptPointResult result = prompts.AcquirePoint(options);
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
            var origin = new Vector2(_cursor.X, _cursor.Y);
            double cos = Math.Cos(_angle);
            double sin = Math.Sin(_angle);
            foreach (Vector2[] path in _paths)
            {
                using (var points = new Point3dCollection(path.Select(p => new Point3d(origin.X + (p.X * cos) - (p.Y * sin), origin.Y + (p.X * sin) + (p.Y * cos), _cursor.Z)).ToArray()))
                {
                    draw.Geometry.Polyline(points, Vector3d.ZAxis, IntPtr.Zero);
                }
            }

            return true;
        }
    }
}
