using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Một mặt đặt được hốc: mặt tường tool (biết bề dày), một đoạn nét CAD thẳng, hoặc một đoạn nét trong xref / block (<see cref="Nested"/>) — bề dày nét CAD đo từ nét song song
    /// (<see cref="NicheRules.Opposite"/>).
    /// </summary>
    internal sealed class NicheFace
    {
        public NicheFace(Segment2 line, double thickness, bool nested = false)
        {
            Line = line;
            Thickness = thickness;
            Nested = nested;
        }

        public Segment2 Line { get; }

        /// <summary>Bề dày tường (mm); &lt; 0 = chưa đo (nét CAD), 0 = không tìm được nét mặt kia.</summary>
        public double Thickness { get; set; }

        /// <summary>Nét nằm trong xref / block (hốc che bằng vùng che vừa khít).</summary>
        public bool Nested { get; }

        /// <summary>
        /// Mặt của mọi tường TP-Arch (mép trái / phải) + mọi đoạn thẳng của Line / Polyline trong không gian hiện tại (nét CAD, nền đối tác đã chép vào) + nét trong xref / block
        /// (18/12 "bắt mặt tường trong xref / block lồng"). Chỉ đọc; tối đa <see cref="MaxCadSegments"/> đoạn nét CAD.
        /// </summary>
        public static List<NicheFace> Collect(Transaction tr, Database db, List<string> warnings)
        {
            var result = new List<NicheFace>();
            foreach (WallCandidate wall in WallCandidate.Collect(tr, db, warnings))
            {
                // Mặt HOÀN THIỆN (mặt vữa nếu có trát) + bề dày tính cả vữa — 19/12: bám mặt lõi làm hốc lùi vào đúng bề dày vữa ("hốc tường tool tạo ra lệch với tường").
                if (!(NicheRules.FinishedFaces(wall.Wall) is (List<Vector2> left, List<Vector2> right, double thickness)))
                {
                    continue;
                }

                foreach (List<Vector2> edge in new[] { left, right })
                {
                    result.AddRange(Polyline2.Segments(edge, wall.Wall.Closed).Where(s => !s.IsDegenerate).Select(s => new NicheFace(s, thickness)));
                }
            }

            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass lineClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Line));
            Autodesk.AutoCAD.Runtime.RXClass polylineClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Autodesk.AutoCAD.DatabaseServices.Polyline));
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            int budget = MaxCadSegments;
            var references = new List<ObjectId>();
            foreach (ObjectId id in space)
            {
                if (budget <= 0)
                {
                    break;
                }

                if (id.ObjectClass.IsDerivedFrom(lineClass) || id.ObjectClass.IsDerivedFrom(polylineClass))
                {
                    var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                    if (NicheEntities.IsCarrier(curve) || NicheEntities.IsPart(curve))
                    {
                        continue;
                    }

                    foreach (Segment2 segment in NicheWriter.Segments(curve).Where(s => !s.IsDegenerate))
                    {
                        result.Add(new NicheFace(segment, -1));
                        budget--;
                    }
                }
                else if (id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    references.Add(id);
                }
            }

            foreach (ObjectId id in references)
            {
                if (budget <= 0)
                {
                    break;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!reference.Visible || (!reference.ExtensionDictionary.IsNull && Fingerprints.Read(tr, reference) != null))
                {
                    continue; // block của tool (cửa, ký hiệu…) không phải mặt tường
                }

                foreach (Segment2 segment in NicheWriter.NestedSegments(tr, reference.BlockTableRecord, reference.BlockTransform, 0, ref budget).Where(s => !s.IsDegenerate))
                {
                    result.Add(new NicheFace(segment, -1, nested: true));
                }
            }

            if (budget <= 0)
            {
                warnings.Add("Bản vẽ nhiều nét: chỉ bắt hốc trên " + MaxCadSegments + " đoạn nét đầu tiên.");
            }

            return result;
        }

        private const int MaxCadSegments = 60000;
    }

    /// <summary>
    /// Rê hốc dọc mặt tường kiểu Revit (spec walls/niche.md "Đặt hốc"): con trỏ gần mặt nào → hốc dính vào mặt đó, khoét vào trong tường (ngược phía con trỏ, F = lật), trượt dọc
    /// mặt theo bước kéo, gần giữa thì hút giữa ("EQ"), dim tạm tới hai đầu mặt (Tab = gõ số, như đặt cửa); không gần mặt nào → hốc đứng tự do tại con trỏ (vẽ trên bản vẽ trống vẫn
    /// được — AGENTS mục 34). Phép tính ở Core <see cref="NicheRules"/>.
    /// </summary>
    internal sealed class NicheJig : DrawJig
    {
        public const string KeySize = "Size";
        public const string KeyFlip = "Flip";
        public const string KeyFrame = "Frame";
        public const string KeyLines = "Lines";

        /// <summary>Tab (KeyHook gửi) — gõ số trên dim tạm.</summary>
        public const string KeyDistance = "Distance";

        private const short DimColor = 2;        // vàng — như dim tạm đặt cửa
        private const short ActiveDimColor = 30; // cam — dim đang gõ số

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

        /// <summary>Hiện từ khóa C / D: sang đặt hốc trên mặt cắt, mặt đứng.</summary>
        public bool Views { get; set; }

        /// <summary>Bước kéo dọc mặt (mini panel tường — số trên dim tạm khớp bước, AGENTS mục 19).</summary>
        public double Step => WallsRuntime.SnapStep;

        /// <summary>Mặt đang bám (null = hốc tự do tại con trỏ).</summary>
        public NicheFace? Face { get; private set; }

        public Vector2 Origin { get; private set; }

        public Vector2 Dir { get; private set; } = new Vector2(1, 0);

        public bool Centered { get; private set; }

        public bool HasPoint => !double.IsNaN(_cursor.X);

        public Vector2 Cursor => _cursor.ToVector2();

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
            if (Views)
            {
                DrawViewKeys.Add(options.Keywords, TPArch.Core.Palette.DrawViews.Plan);
            }

            options.Keywords.Add(KeyDistance, KeyDistance, KeyDistance, false, true); // Tab — ẩn ở dòng lệnh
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

            (Vector2 origin, Vector2 dir, bool centered) = NicheRules.Place(best.Line, cursor, Niche.Width, Flip, Step);
            Origin = origin;
            Dir = dir;
            Centered = centered;
            Measure(best);
        }

        /// <summary>Đặt hốc ở khoảng hở <paramref name="value"/> (gõ trên dim tạm) tính từ đầu / cuối mặt đang bám. Không vừa → false.</summary>
        public bool PlaceAt(double value, bool fromStart)
        {
            if (!(Face is NicheFace face) || !(NicheRules.AtClearance(face.Line.Length, Niche.Width, value, fromStart) is double start))
            {
                return false;
            }

            (Vector2 origin, Vector2 dir) = NicheRules.Orient(face.Line, start, Niche.Width, Dir.PerpendicularLeft());
            Origin = origin;
            Dir = dir;
            Centered = false;
            return true;
        }

        /// <summary>Khoảng hở hiện tại (đầu mặt → hốc, hốc → cuối mặt); chưa bám mặt → null.</summary>
        public (double Before, double After)? Clearances() =>
            Face is NicheFace face ? NicheRules.Clearances(face.Line, Origin, Dir, Niche.Width) : ((double, double)?)null;

        /// <summary>Con trỏ gần đầu mặt hơn (Tab mở ô số ở dim phía đó trước).</summary>
        public bool CursorNearStart() =>
            !(Face is NicheFace face) || (Cursor - face.Line.Start).Dot(face.Line.Direction) <= face.Line.Length / 2;

        private void Measure(NicheFace face)
        {
            if (face.Thickness < 0)
            {
                Vector2 inward = Dir.PerpendicularLeft();
                face.Thickness = NicheRules.Opposite(Origin, Origin + (Dir * Niche.Width), inward, _faces.Where(f => !ReferenceEquals(f, face)).Select(f => f.Line));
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

            Sketch((a, b, color) =>
            {
                draw.SubEntityTraits.Color = color;
                draw.Geometry.WorldLine(a, b);
            }, (at, direction, text, color) =>
            {
                draw.SubEntityTraits.Color = color;
                draw.Geometry.Text(at, Vector3d.ZAxis, direction, _textHeight, 1.0, 0.0, text);
            }, null);
            return true;
        }

        /// <summary>Hình hốc + dim tạm đứng yên trong lúc ô gõ số đang mở (Tab) — như đặt cửa; dim đang gõ tô cam. Dispose để xóa.</summary>
        public TransientPreview Freeze(bool activeStartSide)
        {
            var preview = new TransientPreview();
            try
            {
                Sketch((a, b, color) => preview.Add(new Line(a, b), color),
                    (at, direction, text, color) => preview.Add(
                        new DBText { Position = at, Height = _textHeight, Rotation = Math.Atan2(direction.Y, direction.X), TextString = text }, color),
                    activeStartSide);
            }
            catch (System.Exception)
            {
                preview.Dispose();
                throw;
            }

            return preview;
        }

        /// <summary>Chỗ số của dim tạm phía đầu / cuối mặt — để đặt ô gõ số đè lên (Tab). Chưa bám mặt → null.</summary>
        public Point3d? DimLabel(bool startSide)
        {
            if (!(Face is NicheFace face) || !(Clearances() is (double before, double after)))
            {
                return null;
            }

            Vector2 u = face.Line.Direction;
            Vector2 n = -Dir.PerpendicularLeft();
            double offset = _textHeight * 1.6;
            double ta = startSide ? 0 : face.Line.Length - after;
            double tb = startSide ? before : face.Line.Length;
            return (face.Line.Start + (u * ((ta + tb) / 2)) + (n * offset)).ToPoint3d();
        }

        /// <summary>Vẽ đường bao hốc + "EQ" + dim tạm tới hai đầu mặt (dùng chung cho khung jig và hình đứng yên).</summary>
        private void Sketch(Action<Point3d, Point3d, short> line, Action<Point3d, Vector3d, string, short> text, bool? active)
        {
            WallNiche niche = Result();
            var placed = new PlacedNiche(niche, Origin, Dir);
            List<Vector2> outline = NicheRules.WorldOutline(placed);
            for (int i = 0; i < outline.Count; i++)
            {
                line(outline[i].ToPoint3d(), outline[(i + 1) % outline.Count].ToPoint3d(), TransientPreview.TentativeColor);
            }

            if (!(Face is NicheFace face) || !(Clearances() is (double before, double after)))
            {
                return;
            }

            Vector2 u = face.Line.Direction;
            Vector2 n = -Dir.PerpendicularLeft(); // ra ngoài mặt tường (phía con trỏ)
            double offset = _textHeight * 1.6;
            Dimension(line, text, face.Line.Start, u, n, 0, before, offset, Centered, active == true ? ActiveDimColor : DimColor);
            Dimension(line, text, face.Line.Start, u, n, face.Line.Length - after, face.Line.Length, offset, Centered, active == false ? ActiveDimColor : DimColor);
        }

        /// <summary>Dim tạm từ ta tới tb dọc mặt (gióng về mặt, gạch chéo, số đọc xuôi) — cùng kiểu dim tạm đặt cửa.</summary>
        private void Dimension(Action<Point3d, Point3d, short> line, Action<Point3d, Vector3d, string, short> text, Vector2 start, Vector2 u, Vector2 n, double ta, double tb,
            double offset, bool equal, short color)
        {
            double length = tb - ta;
            if (length < 1)
            {
                return;
            }

            Vector2 a = start + (u * ta) + (n * offset);
            Vector2 b = start + (u * tb) + (n * offset);
            line(a.ToPoint3d(), b.ToPoint3d(), color);
            double tick = _textHeight * 0.35;
            foreach (Vector2 p in new[] { a, b })
            {
                line((p - (n * _textHeight * 1.2)).ToPoint3d(), (p + (n * tick)).ToPoint3d(), color);
                line((p - ((u + n) * tick)).ToPoint3d(), (p + ((u + n) * tick)).ToPoint3d(), color);
            }

            string label = (equal ? "EQ " : string.Empty) + length.ToString("0", CultureInfo.InvariantCulture);
            Vector2 direction = u.X < -1e-9 || (Math.Abs(u.X) <= 1e-9 && u.Y < 0) ? u * -1 : u;
            Vector2 up = new Vector2(-direction.Y, direction.X);
            double width = label.Length * _textHeight * 0.8;
            Vector2 middle = (a + b) * 0.5;
            Vector2 position = middle - (direction * (width / 2)) + ((up * (_textHeight * 0.3)) * (up.Dot(n) >= 0 ? 1 : -3.3));
            text(position.ToPoint3d(), new Vector3d(direction.X, direction.Y, 0), label, color);
        }
    }
}
