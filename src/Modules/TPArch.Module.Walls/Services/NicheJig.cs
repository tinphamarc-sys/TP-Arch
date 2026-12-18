using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Một mặt đặt được hốc: mặt tường tool (biết bề dày) hoặc một đoạn nét CAD thẳng (bề dày đo từ nét song song — <see cref="NicheRules.Opposite"/>).</summary>
    internal sealed class NicheFace
    {
        public NicheFace(Segment2 line, double thickness)
        {
            Line = line;
            Thickness = thickness;
        }

        public Segment2 Line { get; }

        /// <summary>Bề dày tường (mm); &lt; 0 = chưa đo (nét CAD), 0 = không tìm được nét mặt kia.</summary>
        public double Thickness { get; set; }

        /// <summary>
        /// Mặt của mọi tường TP-Arch (mép trái / phải) + mọi đoạn thẳng của Line / Polyline trong không gian hiện tại (nét CAD, nền đối tác đã chép vào bản vẽ). Chỉ đọc.
        /// </summary>
        public static List<NicheFace> Collect(Transaction tr, Database db, List<string> warnings)
        {
            var result = new List<NicheFace>();
            foreach (WallCandidate wall in WallCandidate.Collect(tr, db, warnings))
            {
                foreach (IReadOnlyList<Vector2> edge in new[] { wall.LeftEdge, wall.RightEdge })
                {
                    result.AddRange(Polyline2.Segments(edge.ToList(), wall.Wall.Closed).Where(s => !s.IsDegenerate).Select(s => new NicheFace(s, wall.Wall.Thickness)));
                }
            }

            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass lineClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Line));
            Autodesk.AutoCAD.Runtime.RXClass polylineClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Autodesk.AutoCAD.DatabaseServices.Polyline));
            int count = 0;
            foreach (ObjectId id in space)
            {
                if (count > MaxCadSegments)
                {
                    warnings.Add("Bản vẽ nhiều nét: chỉ bắt hốc trên " + MaxCadSegments + " đoạn nét đầu tiên.");
                    break;
                }

                if (id.ObjectClass.IsDerivedFrom(lineClass))
                {
                    var line = (Line)tr.GetObject(id, OpenMode.ForRead);
                    var segment = new Segment2(line.StartPoint.ToVector2(), line.EndPoint.ToVector2());
                    if (!segment.IsDegenerate)
                    {
                        result.Add(new NicheFace(segment, -1));
                        count++;
                    }
                }
                else if (id.ObjectClass.IsDerivedFrom(polylineClass))
                {
                    var polyline = (Autodesk.AutoCAD.DatabaseServices.Polyline)tr.GetObject(id, OpenMode.ForRead);
                    int n = polyline.NumberOfVertices;
                    int last = polyline.Closed ? n : n - 1;
                    for (int i = 0; i < last; i++)
                    {
                        if (Math.Abs(polyline.GetBulgeAt(i)) > 1e-9)
                        {
                            continue;
                        }

                        Point2d a = polyline.GetPoint2dAt(i);
                        Point2d b = polyline.GetPoint2dAt((i + 1) % n);
                        var segment = new Segment2(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y));
                        if (!segment.IsDegenerate)
                        {
                            result.Add(new NicheFace(segment, -1));
                            count++;
                        }
                    }
                }
            }

            return result;
        }

        private const int MaxCadSegments = 60000;
    }

    /// <summary>
    /// Rê hốc dọc mặt tường kiểu Revit (spec walls/niche.md "Đặt hốc"): con trỏ gần mặt nào → hốc dính vào mặt đó, khoét vào trong tường (ngược phía con trỏ, F = lật), trượt dọc
    /// mặt, gần giữa thì hút giữa ("EQ"); không gần mặt nào → hốc đứng tự do tại con trỏ (vẽ trên bản vẽ trống vẫn được — AGENTS mục 34). Phép tính ở Core <see cref="NicheRules"/>.
    /// </summary>
    internal sealed class NicheJig : DrawJig
    {
        public const string KeySize = "Size";
        public const string KeyFlip = "Flip";
        public const string KeyFrame = "Frame";
        public const string KeyLines = "Lines";

        private readonly IReadOnlyList<NicheFace> _faces;
        private readonly double _pickTolerance;
        private readonly double _textHeight;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);

        public NicheJig(IReadOnlyList<NicheFace> faces, WallNiche niche, double pickTolerance, double textHeight)
        {
            _faces = faces ?? throw new ArgumentNullException(nameof(faces));
            Niche = niche ?? throw new ArgumentNullException(nameof(niche));
            _pickTolerance = pickTolerance > 0 ? pickTolerance : 100;
            _textHeight = textHeight > 0 ? textHeight : 125;
        }

        public WallNiche Niche { get; set; }

        public bool Flip { get; set; }

        /// <summary>Mặt đang bám (null = hốc tự do tại con trỏ).</summary>
        public NicheFace? Face { get; private set; }

        public Vector2 Origin { get; private set; }

        public Vector2 Dir { get; private set; } = new Vector2(1, 0);

        public bool Centered { get; private set; }

        public bool HasPoint => !double.IsNaN(_cursor.X);

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nĐặt hốc")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
            };
            options.Keywords.AddKey(KeySize, "K", "Kích thước");
            options.Keywords.AddKey(KeyFlip, "F", "Lật mặt");
            options.Keywords.AddKey(KeyFrame, "V", "Vẽ khung");
            options.Keywords.AddKey(KeyLines, "N", "Từ nét");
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

            if (HasPoint && result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            Solve();
            return SamplerStatus.OK;
        }

        /// <summary>Tính lại chỗ đặt theo con trỏ / kích thước / lật hiện tại (gọi sau khi đổi số trên panel).</summary>
        public void Solve()
        {
            if (!HasPoint)
            {
                return;
            }

            Vector2 cursor = _cursor.ToVector2();
            NicheFace? best = null;
            double bestDistance = _pickTolerance;
            foreach (NicheFace face in _faces)
            {
                double d = face.Line.DistanceTo(cursor);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = face;
                }
            }

            Face = best;
            if (best is null)
            {
                // Tự do: miệng hốc nằm ngang giữa con trỏ, khoét lên (F = khoét xuống).
                Dir = Flip ? new Vector2(-1, 0) : new Vector2(1, 0);
                Origin = cursor - (Dir * (Niche.Width / 2));
                Centered = false;
                return;
            }

            (Vector2 origin, Vector2 dir, bool centered) = NicheRules.Place(best.Line, cursor, Niche.Width, Flip);
            Origin = origin;
            Dir = dir;
            Centered = centered;
            if (best.Thickness < 0)
            {
                Vector2 inward = dir.PerpendicularLeft();
                best.Thickness = NicheRules.Opposite(origin, origin + (dir * Niche.Width), inward, _faces.Where(f => !ReferenceEquals(f, best)).Select(f => f.Line));
            }
        }

        /// <summary>Hốc như sẽ đặt (bản sao, bề dày theo mặt đang bám).</summary>
        public WallNiche Result()
        {
            WallNiche copy = Niche.Clone();
            copy.Thickness = Face is null ? 0 : Math.Max(0, Face.Thickness);
            return copy;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            if (!HasPoint)
            {
                return true;
            }

            WallNiche niche = Result();
            var placed = new PlacedNiche(niche, Origin, Dir);
            List<Vector2> outline = placed.ToWorld(NicheRules.Outline(niche));
            var points = new Point3dCollection();
            foreach (Vector2 p in outline.Concat(new[] { outline[0] }))
            {
                points.Add(p.ToPoint3d());
            }

            draw.SubEntityTraits.Color = TransientPreview.TentativeColor;
            draw.Geometry.Polyline(points, Vector3d.ZAxis, IntPtr.Zero);
            if (Centered)
            {
                Vector2 mid = placed.ToWorld(new Vector2(niche.Width / 2, -_textHeight * 1.5));
                draw.Geometry.Text(mid.ToPoint3d(), Vector3d.ZAxis, new Vector3d(Dir.X, Dir.Y, 0), _textHeight, 1.0, 0.0, "EQ");
            }

            return true;
        }
    }
}
