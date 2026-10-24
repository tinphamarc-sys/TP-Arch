using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Rê điểm cuối dầm (R3b): thân dầm từ điểm đầu tới con trỏ; trong bán kính hút quanh giao trục / tâm cột → điểm cuối nhảy vào
    /// đó (cyan + tên). Bắt điểm (OSNAP) / F8 của AutoCAD vẫn dùng được khi ngoài vùng hút. Từ khóa: Lech (lệch tim), Truc (quét khung).
    /// </summary>
    internal sealed class BeamJig : DrawJig
    {
        public const string KeywordOffset = "Lech";
        public const string KeywordGrid = "Truc";

        private readonly IReadOnlyList<GridNode> _nodes;
        private readonly double _textHeight;
        private Point3d _cursor;
        private BeamType _type;

        public BeamJig(BeamType type, Vector2 start, IReadOnlyList<GridNode> nodes, double textHeight)
        {
            _type = type ?? throw new ArgumentNullException(nameof(type));
            Start = start;
            _nodes = nodes ?? Array.Empty<GridNode>();
            _textHeight = textHeight > 0 ? textHeight : 250;
            _cursor = new Point3d(start.X, start.Y, 0);
        }

        public Vector2 Start { get; }

        /// <summary>Lệch tim (mm, dương = sang trái theo chiều vẽ).</summary>
        public double Offset { get; set; }

        public GridNode? Node { get; private set; }

        public Vector2 End => Node?.Point ?? new Vector2(_cursor.X, _cursor.Y);

        public double SnapRadius => Math.Max(500, 1.5 * _type.Width);

        public void SetType(BeamType type)
        {
            if (type != null)
            {
                _type = type;
            }
        }

        /// <summary>Dầm sẽ tạo nếu bấm bây giờ; null nếu quá ngắn.</summary>
        public Beam? Build(string mark)
        {
            if (End.DistanceTo(Start) < 10)
            {
                return null;
            }

            return BeamRules.Create(_type, Start, End, Offset, mark);
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nĐiểm cuối dầm (hút giao trục / tâm cột), Enter xong")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted
                    | UserInputControls.GovernedByOrthoMode,
                UseBasePoint = true,
                BasePoint = new Point3d(Start.X, Start.Y, 0),
                Cursor = CursorType.RubberBand,
            };
            options.Keywords.Add(KeywordOffset, KeywordOffset, "Lệch tim");
            options.Keywords.Add(KeywordGrid, KeywordGrid, "Trục (mọi nhịp trong khung)");
            options.AppendKeywordsToMessage = true;

            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Cancel || result.Status == PromptStatus.Error)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.OK;
            }

            if (result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            Node = ColumnRules.Nearest(_nodes.Where(n => n.Point.DistanceTo(Start) > 1), new Vector2(_cursor.X, _cursor.Y), SnapRadius);
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            Beam? beam = Build(string.Empty);
            if (beam is null)
            {
                return true;
            }

            draw.SubEntityTraits.Color = (short)(Node.HasValue ? 4 : 2);
            draw.Geometry.Polygon(new Point3dCollection(BeamRules.Corners(beam).Select(p => p.ToPoint3d()).ToArray()));
            if (Node.HasValue && Node.Value.Name.Length > 0)
            {
                Vector2 at = Node.Value.Point + new Vector2(_textHeight * 0.6, _textHeight * 0.6);
                draw.Geometry.Text(at.ToPoint3d(), Vector3d.ZAxis, Vector3d.XAxis, _textHeight, 1.0, 0.0, Node.Value.Name);
            }

            return true;
        }
    }
}
