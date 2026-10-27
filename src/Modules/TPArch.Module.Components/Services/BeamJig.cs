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
        public const string KeywordArc = "Cung";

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

        /// <summary>
        /// G5b — dầm cong: đã có điểm cuối, con trỏ là ĐIỂM TRÊN CUNG (không hút nút). null = rê điểm cuối như thường.
        /// </summary>
        public Vector2? FixedEnd { get; set; }

        /// <summary>Đã bật "Cung" (từ khóa): sau điểm cuối sẽ hỏi điểm trên cung.</summary>
        public bool ArcNext { get; set; }

        public Vector2 End => FixedEnd ?? Node?.Point ?? new Vector2(_cursor.X, _cursor.Y);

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

            double bulge = FixedEnd.HasValue ? ArcFit.BulgeThrough(Start, new Vector2(_cursor.X, _cursor.Y), End) : 0;
            return BeamRules.Create(_type, Start, End, Offset, mark, bulge);
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            string message = FixedEnd.HasValue ? "\nĐiểm trên cung (dầm cong)"
                : ArcNext ? "\nĐiểm cuối dầm CONG (sau đó bấm điểm trên cung), Enter xong"
                : "\nĐiểm cuối dầm (hút giao trục / tâm cột), Enter xong";
            var options = new JigPromptPointOptions(message)
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted
                    | UserInputControls.GovernedByOrthoMode,
                UseBasePoint = true,
                BasePoint = new Point3d(Start.X, Start.Y, 0),
                Cursor = CursorType.RubberBand,
            };
            if (!FixedEnd.HasValue)
            {
                options.Keywords.Add(KeywordOffset, KeywordOffset, "Lệch tim");
                options.Keywords.Add(KeywordGrid, KeywordGrid, "Trục (mọi nhịp trong khung)");
                options.Keywords.Add(KeywordArc, KeywordArc, ArcNext ? "Cung (tắt)" : "Cung");
            }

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
            if (FixedEnd.HasValue)
            {
                return SamplerStatus.OK; // điểm trên cung: không hút nút
            }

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
            draw.Geometry.Polygon(new Point3dCollection(BeamRules.Outline(beam).Select(p => p.ToPoint3d()).ToArray()));
            if (Node.HasValue && Node.Value.Name.Length > 0)
            {
                Vector2 at = Node.Value.Point + new Vector2(_textHeight * 0.6, _textHeight * 0.6);
                draw.Geometry.Text(at.ToPoint3d(), Vector3d.ZAxis, Vector3d.XAxis, _textHeight, 1.0, 0.0, Node.Value.Name);
            }

            return true;
        }
    }
}
