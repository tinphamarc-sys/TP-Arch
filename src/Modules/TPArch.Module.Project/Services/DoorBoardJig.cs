using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Project;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Chọn chỗ đặt bảng cửa: khung khổ + khung bảng + đường kẻ đi theo con trỏ (góc trái dưới khung đầu) — hình tạm cam (AGENTS mục 17), chỉ vài chục nét thẳng.
    /// Từ khóa T (16/12): đổi tỷ lệ 1/50 A4 ↔ 1/100 A3 — lệnh nhận <see cref="KeywordScale"/> rồi kéo lại ngay tại chỗ con trỏ (hình tạm vẽ lại theo khổ mới, AGENTS mục 16).
    /// </summary>
    internal sealed class DoorBoardJig : DrawJig
    {
        /// <summary>Từ khóa toàn cục "đổi tỷ lệ".</summary>
        public const string KeywordScale = "TyLe";

        private readonly List<List<Vector2>> _lines;
        private readonly double _scale;
        private readonly string _paper;
        private Point3d _cursor;

        public DoorBoardJig(IReadOnlyList<DoorBoardColumn> columns, double scale, int perSheet, string paper, Point3d start)
        {
            _scale = scale;
            _paper = paper;
            _lines = DoorBoardRules.Layout(columns, scale, Vector2.Zero, perSheet, paper: paper)
                .Where(p => p.Kind == DoorBoardPartKinds.Polyline && (p.Role == DoorBoardRoles.Sheet || p.Role == DoorBoardRoles.Grid))
                .Select(p => p.Closed ? p.Points.Concat(new[] { p.Points[0] }).ToList() : p.Points.ToList())
                .ToList();
            _cursor = start;
        }

        /// <summary>Góc trái dưới khung đầu (WCS).</summary>
        public Point3d At => _cursor;

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm góc trái dưới khung bảng " + DoorBoardRules.ScaleLabel(_scale, _paper))
            {
                UserInputControls = UserInputControls.Accept3dCoordinates,
            };
            double other = DoorBoardRules.ToggleScale(_scale);
            options.Keywords.AddKey(KeywordScale, "T", "Tỷ lệ " + DoorBoardRules.ScaleLabel(other, DoorBoardRules.PaperFor(other)));
            options.AppendKeywordsToMessage = true;

            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Keyword)
            {
                return SamplerStatus.OK; // lệnh đọc từ khóa ở kết quả Drag
            }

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
            foreach (List<Vector2> line in _lines)
            {
                var points = new Point3dCollection();
                foreach (Vector2 p in line)
                {
                    points.Add(new Point3d(_cursor.X + p.X, _cursor.Y + p.Y, _cursor.Z));
                }

                draw.Geometry.Polyline(points, Vector3d.ZAxis, IntPtr.Zero);
            }

            return true;
        }
    }
}
