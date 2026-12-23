using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// <summary>Ô số trên dim tạm của cửa (Tab vòng: nách đầu → rộng cửa → nách cuối — spec door-free-place).</summary>
    internal enum DimCell
    {
        Start,
        Width,
        End,
    }

    /// <summary>
    /// Rê cửa trên tường kiểu Revit (spec opening.md mục "Đặt cửa kiểu Revit"):
    /// - con trỏ gần tường nào thì cửa "dính" vào tường đó, trượt dọc tường, không vượt qua nách;
    /// - hiện hình cửa (ô cửa, cánh, cung) + 2 kích thước tạm từ mép cửa tới nách hai bên;
    /// - gần giữa khoảng trống thì hút vào giữa (ghi "EQ"); ngoài ra khoảng cách tới nách làm tròn theo bước;
    /// - phía con trỏ quyết định mở vào / ra; phím một chạm lật / vào–ra / hút giữa / gõ khoảng cách (KeyHook.ForDoor, theo bảng Phím tắt).
    /// Toàn bộ phép tính ở Core (OpeningPlacementSolver, OpeningSymbolGeometry) — lớp này chỉ hỏi điểm và vẽ.
    /// </summary>
    internal sealed class OpeningPlacementJig : DrawJig, IDisposable
    {
        public const string KeyDistance = "Distance";
        public const string KeyParams = "Params";
        public const string KeyMiddle = "Middle";
        public const string KeyKeep = "Keep";
        public const string KeyEdges = "Edges";
        public const string KeyRotate = "Rotate";

        private const short ValidColor = TransientPreview.TentativeColor; // cam — cửa tạm khác nét thật
        private const short InvalidColor = 1; // đỏ
        private const short DimColor = 2;     // vàng
        private const short ActiveDimColor = 30; // cam — dim đang gõ số (cùng màu viền ô số)
        private const short GhostColor = 8;   // xám — vị trí cũ khi đang sửa
        private const short AlignColor = 5;   // xanh — nét dóng thẳng tâm cửa khác

        private readonly IReadOnlyList<WallCandidate> _walls;
        private readonly double _textHeight;
        private readonly double _pickTolerance;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _dirty = true;
        private BlockReference? _blockPreview;

        // Tâm + hướng mọi cửa đang có (để hút thẳng hàng — spec door-free-place). Tính một lần khi mở lệnh.
        private readonly List<(WallCandidate Wall, int Segment, Vector2 Center, Vector2 Direction)> _doors =
            new List<(WallCandidate, int, Vector2, Vector2)>();

        private Vector2? _alignFrom;
        private bool _dimOnLeft;

        public OpeningPlacementJig(IReadOnlyList<WallCandidate> walls, OpeningTemplate template, string symbol, double textHeight, double pickTolerance)
        {
            _walls = walls ?? throw new ArgumentNullException(nameof(walls));
            Template = template ?? throw new ArgumentNullException(nameof(template));
            Symbol = symbol;
            _textHeight = textHeight > 0 ? textHeight : 125;
            _pickTolerance = pickTolerance;
            HingeOnViewerLeft = template.HingeOnViewerLeft;
            OpenTowardCursor = template.OpenTowardCursor;
            foreach (WallCandidate wall in _walls)
            {
                foreach (WallOpening opening in wall.Wall.Openings)
                {
                    if (wall.Frame.Locate(opening.Station, out int k, out double t))
                    {
                        _doors.Add((wall, k, wall.Frame.PointAt(k, t, 0), wall.Frame.Direction(k)));
                    }
                }
            }
        }

        public OpeningTemplate Template { get; private set; }

        /// <summary>Bản lề sát nách gần (spec door-free-place câu 3) — rê sang nửa kia tự đổi; F đảo (<see cref="NearFlipped"/>).</summary>
        public bool HingeNear { get; set; }

        /// <summary>Đã bấm F khi đang "sát nách": bản lề phía nách xa.</summary>
        public bool NearFlipped { get; set; }

        /// <summary>Hút mép cửa cách nách gần (mm, 0 = tắt — spec door-free-place câu 5).</summary>
        public double NachOffset { get; set; }

        public string Symbol { get; private set; }

        public bool HingeOnViewerLeft { get; set; }

        public bool OpenTowardCursor { get; set; }

        /// <summary>Dòng nhắc (đặt mới / sửa cửa).</summary>
        public string Prompt { get; set; } = "\nBấm để đặt cửa";

        /// <summary>Đang sửa cửa: thêm lựa chọn "Giữ vị trí" (= Enter) và vẽ vị trí cũ màu xám.</summary>
        public bool EditMode { get; set; }

        /// <summary>Ô cửa cũ (WCS) — vẽ xám khi đang sửa để thấy cửa được dời từ đâu.</summary>
        public Point3dCollection? Ghost { get; set; }

        /// <summary>
        /// Tường tạm từ cặp nét CAD quanh điểm (spec door-free-place phần 2) — hỏi khi không có tường TP-Arch trong tầm bắt. Null = chỉ tường tool.
        /// </summary>
        public Func<Vector2, WallCandidate?>? RawLookup { get; set; }

        /// <summary>
        /// Dày khung cửa ĐỨNG RIÊNG (mm): con trỏ ở chỗ trống (không tường, không cặp nét) → cửa đi theo con trỏ, bấm là đặt (spec door-free-place phần 3). 0 = tắt (dời cửa, layout).
        /// </summary>
        public double StandingThickness { get; set; }

        /// <summary>Hướng trục X của UCS (radian) — cửa đứng riêng xoay theo UCS.</summary>
        public double StandingBase { get; set; }

        /// <summary>Hướng ô cửa đứng riêng trên bản vẽ (radian).</summary>
        public double StandingAngle => StandingBase + (WallsRuntime.DoorStandingTurn * Math.PI / 2);

        /// <summary>R: cửa đứng riêng xoay 90° (nhớ trên máy). Đang trên tường thì hướng theo tường — không làm gì.</summary>
        public void RotateStanding()
        {
            if (Wall?.IsStanding == true)
            {
                WallsRuntime.DoorStandingTurn++;
                Invalidate();
            }
        }

        /// <summary>Tìm định nghĩa block cửa trong bản vẽ theo tên (model dùng block tự vẽ); null = luôn vẽ theo tham số.</summary>
        public Func<string, ObjectId>? BlockLookup { get; set; }

        /// <summary>Hút vào giữa khoảng trống (gõ G để bật / tắt).</summary>
        public bool CenterSnap { get; set; } = WallsRuntime.DoorCenterSnap; // nhớ trên máy (22/12)

        /// <summary>Bật / tắt hút giữa (phím G, từ khóa G): nhớ trên máy, ô "Giữa" trên mini panel đổi theo.</summary>
        public void ToggleCenter()
        {
            CenterSnap = !CenterSnap;
            WallsRuntime.DoorCenterSnap = CenterSnap;
            WallsRuntime.DoorPanel?.RefreshOptions();
            Invalidate();
        }

        /// <summary>Bước làm tròn khoảng cách tới nách (mm).</summary>
        public double SnapStep => WallsRuntime.SnapStep; // R2f: bước chọn trên mini panel (0 = tắt)

        public WallCandidate? Wall { get; private set; }

        public OpeningSpot? Spot { get; private set; }

        /// <summary>Con trỏ hiện tại (WCS) — để biết nách nào gần con trỏ hơn khi gõ khoảng cách.</summary>
        public Vector2 Cursor => _cursor.ToVector2();

        public void SetTemplate(OpeningTemplate template, string symbol)
        {
            Template = template ?? throw new ArgumentNullException(nameof(template));
            Symbol = symbol;
            HingeOnViewerLeft = template.HingeOnViewerLeft;
            OpenTowardCursor = template.OpenTowardCursor;
            Invalidate();
        }

        /// <summary>Thông số đang dùng kèm trạng thái lật hiện tại (để mở lại bảng "Thông số" đúng như đang thấy).</summary>
        public OpeningTemplate CurrentTemplate()
        {
            OpeningTemplate t = Template.Clone();
            t.HingeOnViewerLeft = HingeOnViewerLeft;
            t.OpenTowardCursor = OpenTowardCursor;
            if (HingeNear && Spot != null)
            {
                (string swing, string hinge) = Orientation(Spot);
                t.HingeOnViewerLeft = OpeningOrientation.HingeOnViewerLeft(new WallOpening { Swing = swing, Hinge = hinge });
            }

            return t;
        }

        public void FlipHinge()
        {
            if (HingeNear)
            {
                NearFlipped = !NearFlipped;
            }
            else
            {
                HingeOnViewerLeft = !HingeOnViewerLeft;
            }

            Invalidate();
        }

        public void FlipSwing()
        {
            OpenTowardCursor = !OpenTowardCursor;
            Invalidate();
        }

        /// <summary>Bắt jig tính / vẽ lại ở lần lấy điểm kế tiếp.</summary>
        public void Invalidate() => _dirty = true;

        /// <summary>Chỗ số của dim tạm <paramref name="cell"/> (nách đầu / rộng / nách cuối) — để đặt ô gõ số đè lên (Tab). Null nếu chưa ở trên tường.</summary>
        public Point3d? DimLabel(DimCell cell)
        {
            if (Wall is null || Spot is null)
            {
                return null;
            }

            WallPathFrame frame = Wall.Frame;
            int k = Spot.Segment;
            double segmentStart = frame.SegmentStart(k);
            double dimOffset = DimOffset(out _);
            (double ta, double tb) = cell == DimCell.Start ? (Spot.Lower, Spot.Start) : cell == DimCell.Width ? (Spot.Start, Spot.End) : (Spot.End, Spot.Upper);
            return frame.PointAt(k, ((ta + tb) / 2) - segmentStart, dimOffset).ToPoint3d();
        }

        /// <summary>(Swing, Hinge) theo dữ liệu tường cho vị trí hiện tại. "Sát nách": bản lề phía nách gần (đảo khi đã bấm F).</summary>
        public (string Swing, string Hinge) Orientation(OpeningSpot spot)
        {
            (string swing, string hinge) = OpeningOrientation.ToModel(spot.CursorOnLeft, OpenTowardCursor, HingeOnViewerLeft);
            return HingeNear ? (swing, OpeningPlacementSolver.NearHinge(spot, NearFlipped)) : (swing, hinge);
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions(Prompt)
            {
                UserInputControls = UserInputControls.Accept3dCoordinates
                    | UserInputControls.NullResponseAccepted
                    | UserInputControls.GovernedByUCSDetect,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyDistance, "K", "Khoảng cách");
            options.Keywords.AddKey(KeyParams, "T", "Thông số");
            options.Keywords.AddKey(KeyMiddle, "G", "Giữa");
            if (EditMode)
            {
                options.Keywords.AddKey(KeyKeep, "N", "Giữ nguyên vị trí");
            }
            else
            {
                options.Keywords.AddKey(KeyEdges, "W", "Hai mép");
                if (StandingThickness > 0)
                {
                    options.Keywords.AddKey(KeyRotate, "R", "Xoay");
                }
            }

            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Keyword || result.Status == PromptStatus.None)
            {
                return SamplerStatus.OK;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.Cancel;
            }

            if (!_dirty && result.Value.IsEqualTo(_cursor))
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            _dirty = false;
            Recompute();
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            Sketch(new WorldSketch(draw, this), active: null);
            return true;
        }

        /// <summary>
        /// Hình cửa + dim tạm đứng yên trên bản vẽ trong lúc jig tạm dừng chờ gõ số (Tab) — lỗi 28/10: Tab làm hình tạm biến mất, không thấy đang gõ
        /// cho dim nào. Dim đang gõ tô cam. Dispose để xóa.
        /// </summary>
        public TransientPreview Freeze(DimCell active)
        {
            var preview = new TransientPreview();
            try
            {
                Sketch(new FrozenSketch(preview), active);
            }
            catch (System.Exception)
            {
                preview.Dispose();
                throw;
            }

            return preview;
        }

        public void Dispose()
        {
            _blockPreview?.Dispose();
            _blockPreview = null;
        }

        /// <summary>Vẽ ô cửa, ký hiệu, dim tạm (dùng chung cho khung jig và hình đứng yên).</summary>
        private void Sketch(ISketch sketch, DimCell? active)
        {
            if (Ghost != null && Ghost.Count > 1)
            {
                sketch.Color(GhostColor);
                sketch.Polyline(Ghost);
                sketch.Line(Ghost[0], Ghost[2]);
                sketch.Line(Ghost[1], Ghost[3]);
            }

            if (Wall is null || Spot is null)
            {
                return;
            }

            WallPathFrame frame = Wall.Frame;
            int k = Spot.Segment;
            double segmentStart = frame.SegmentStart(k);
            double t0 = Spot.Start - segmentStart;
            double t1 = Spot.End - segmentStart;

            sketch.Color(Spot.Valid ? ValidColor : InvalidColor);

            // Ô cửa.
            var outline = new Point3dCollection
            {
                frame.PointAt(k, t0, Wall.LeftFace).ToPoint3d(),
                frame.PointAt(k, t1, Wall.LeftFace).ToPoint3d(),
                frame.PointAt(k, t1, Wall.RightFace).ToPoint3d(),
                frame.PointAt(k, t0, Wall.RightFace).ToPoint3d(),
                frame.PointAt(k, t0, Wall.LeftFace).ToPoint3d(),
            };
            sketch.Polyline(outline);

            // Cánh / cung / nét cửa sổ.
            (string swing, string hinge) = Orientation(Spot);
            WallOpening preview = Template.CreateOpening(Spot.Center, hinge, swing);
            OpeningSymbol symbol = OpeningSymbolGeometry.Build(frame, k, t0, t1, Wall.LeftFace, Wall.RightFace, preview, Symbol);
            if (!DrawBlock(sketch, symbol))
            {
                DrawSymbol(sketch, symbol);
            }

            // Dim tạm: nách đầu · rộng cửa · nách cuối — phía KHÔNG có cánh (không đè cung); cửa sổ / ô thủng: phía con trỏ (spec door-free-place).
            _dimOnLeft = symbol.Arcs.Count > 0 ? swing != OpeningSwing.Left : Spot.CursorOnLeft;
            double dimOffset = DimOffset(out double outward);
            sketch.Color(active == DimCell.Start ? ActiveDimColor : DimColor);
            DrawDimension(sketch, frame, k, Spot.Lower - segmentStart, t0, dimOffset, outward, Spot.Centered);
            sketch.Color(active == DimCell.Width ? ActiveDimColor : DimColor);
            DrawDimension(sketch, frame, k, t0, t1, dimOffset, outward, false);
            sketch.Color(active == DimCell.End ? ActiveDimColor : DimColor);
            DrawDimension(sketch, frame, k, t1, Spot.Upper - segmentStart, dimOffset, outward, Spot.Centered);

            // Nét dóng xanh nét đứt: tâm cửa thẳng hàng với tâm cửa trên tường song song.
            if (_alignFrom is Vector2 from && Spot.Aligned >= 0)
            {
                Vector2 to = frame.PointAt(k, Spot.Center - segmentStart, 0);
                sketch.Color(AlignColor);
                foreach (Segment2 dash in Dashes.Split(new[] { from, to }, false, _textHeight * 0.8, _textHeight * 0.5))
                {
                    sketch.Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d());
                }
            }
        }

        /// <summary>Khoảng dời của đường dim tạm (theo phía đã chọn khi vẽ hình — <see cref="_dimOnLeft"/>).</summary>
        private double DimOffset(out double outward)
        {
            outward = _dimOnLeft ? 1 : -1;
            double face = _dimOnLeft ? Wall!.LeftFace : Wall!.RightFace;
            return face + (outward * _textHeight * 1.6);
        }

        /// <summary>Vẽ block tự vẽ của model (nếu có trong bản vẽ). False → vẽ hình tham số.</summary>
        private bool DrawBlock(ISketch sketch, OpeningSymbol symbol)
        {
            if (symbol.Block is null || BlockLookup is null)
            {
                return false;
            }

            ObjectId id = BlockLookup(symbol.Block.Name);
            if (id.IsNull)
            {
                return false;
            }

            sketch.Block(id, symbol.Block);
            return true;
        }

        private static void DrawSymbol(ISketch sketch, OpeningSymbol symbol)
        {
            foreach (Segment2 line in symbol.Lines)
            {
                sketch.Line(line.Start.ToPoint3d(), line.End.ToPoint3d());
            }

            foreach (ArcData arc in symbol.Arcs)
            {
                double sweep = arc.EndAngle - arc.StartAngle;
                while (sweep <= 0)
                {
                    sweep += 2 * Math.PI;
                }

                sketch.Arc(arc.Center.ToPoint3d(), arc.Radius, arc.StartAngle, sweep);
            }
        }

        /// <summary>Tường gần điểm nhất (trong tầm bắt: max(sai số bấm, 1,5 × dày)); null nếu không có.</summary>
        public WallCandidate? NearestWall(Vector2 point)
        {
            WallCandidate? best = null;
            double bestDistance = double.MaxValue;
            foreach (WallCandidate wall in _walls)
            {
                double distance = wall.DistanceTo(point);
                double tolerance = Math.Max(_pickTolerance, wall.Wall.Thickness * 1.5);
                if (distance <= tolerance && distance < bestDistance)
                {
                    best = wall;
                    bestDistance = distance;
                }
            }

            return best ?? RawLookup?.Invoke(point);
        }

        private void Recompute()
        {
            Vector2 cursor = _cursor.ToVector2();
            WallCandidate? best = NearestWall(cursor);
            Wall = best;
            _alignFrom = null;
            if (best is null && StandingThickness > 0)
            {
                Wall = WallCandidate.FromStanding(cursor, StandingAngle, Template.Width, StandingThickness);
                Spot = StandingDoors.Spot(Template.Width);
                return;
            }

            if (best is null)
            {
                Spot = null;
                return;
            }

            // Station thẳng hàng: tâm cửa trên đoạn tường song song (trừ chính đoạn đang rê).
            var options = new OpeningSnapOptions
            {
                Step = SnapStep,
                CenterMagnet = CenterSnap ? Math.Max(Template.Width * 0.15, 100) : 0,
                NachOffset = NachOffset,
            };
            var sources = new List<int>();
            var centers = new List<Vector2>();
            if (_doors.Count > 0 && best.Raw is null && best.Frame.Locate(best.Frame.Project(cursor, out _), out int segment, out _))
            {
                var parallel = new List<(Vector2, Vector2)>();
                foreach ((WallCandidate wall, int k, Vector2 center, Vector2 direction) in _doors)
                {
                    if (!(ReferenceEquals(wall, best) && k == segment))
                    {
                        parallel.Add((center, direction));
                        centers.Add(center);
                    }
                }

                options.AlignStations = OpeningPlacementSolver.AlignStations(best.Frame, segment, parallel, sources);
            }

            Spot = OpeningPlacementSolver.Solve(best.Frame, best.Limits, best.Wall.Openings, best.Crossings, cursor, Template.Width, options);
            if (Spot.Aligned >= 0 && Spot.Aligned < sources.Count)
            {
                _alignFrom = centers[sources[Spot.Aligned]];
            }
        }

        /// <summary>Đường kích thước từ ta tới tb (trong đoạn k) ở khoảng dời <paramref name="offset"/>, có gạch chéo hai đầu và số.</summary>
        private void DrawDimension(ISketch g, WallPathFrame frame, int k, double ta, double tb, double offset, double outward, bool equal)
        {
            double length = tb - ta;
            if (length < 1)
            {
                return;
            }

            Vector2 a = frame.PointAt(k, ta, offset);
            Vector2 b = frame.PointAt(k, tb, offset);
            g.Line(a.ToPoint3d(), b.ToPoint3d());

            // Đường gióng về mặt tường + gạch chéo 45°.
            Vector2 u = frame.Direction(k);
            Vector2 n = frame.Normal(k) * outward;
            double tick = _textHeight * 0.35;
            foreach (Vector2 p in new[] { a, b })
            {
                g.Line((p - (n * _textHeight * 1.2)).ToPoint3d(), (p + (n * tick)).ToPoint3d());
                g.Line((p - ((u + n) * tick)).ToPoint3d(), (p + ((u + n) * tick)).ToPoint3d());
            }

            // Chữ: đọc được từ dưới lên / từ phải sang (không lộn ngược).
            string text = (equal ? "EQ " : string.Empty) + length.ToString("0", CultureInfo.InvariantCulture);
            Vector2 direction = u.X < -1e-9 || (Math.Abs(u.X) <= 1e-9 && u.Y < 0) ? u * -1 : u;
            Vector2 up = new Vector2(-direction.Y, direction.X);
            double textWidth = text.Length * _textHeight * 0.8;
            Vector2 middle = (a + b) * 0.5;
            Vector2 position = middle - (direction * (textWidth / 2)) + (up * (_textHeight * 0.3)) * (up.Dot(n) >= 0 ? 1 : -3.3);
            g.Text(position.ToPoint3d(), new Vector3d(direction.X, direction.Y, 0), _textHeight, text);
        }

        /// <summary>Nơi vẽ hình cửa tạm: khung jig (<see cref="WorldSketch"/>) hoặc hình đứng yên khi ô gõ số đang mở (<see cref="FrozenSketch"/>).</summary>
        private interface ISketch
        {
            void Color(short color);

            void Line(Point3d a, Point3d b);

            void Polyline(Point3dCollection points);

            void Arc(Point3d center, double radius, double startAngle, double sweep);

            void Text(Point3d position, Vector3d direction, double height, string text);

            void Block(ObjectId blockId, BlockPlacement placement);
        }

        private sealed class WorldSketch : ISketch
        {
            private readonly WorldDraw _draw;
            private readonly OpeningPlacementJig _owner;

            public WorldSketch(WorldDraw draw, OpeningPlacementJig owner)
            {
                _draw = draw;
                _owner = owner;
            }

            public void Color(short color) => _draw.SubEntityTraits.Color = color;

            public void Line(Point3d a, Point3d b) => _draw.Geometry.WorldLine(a, b);

            public void Polyline(Point3dCollection points) => _draw.Geometry.Polyline(points, Vector3d.ZAxis, IntPtr.Zero);

            public void Arc(Point3d center, double radius, double startAngle, double sweep) =>
                _draw.Geometry.CircularArc(
                    center, radius, Vector3d.ZAxis, new Vector3d(Math.Cos(startAngle), Math.Sin(startAngle), 0), sweep, ArcType.ArcSimple);

            public void Text(Point3d position, Vector3d direction, double height, string text) =>
                _draw.Geometry.Text(position, Vector3d.ZAxis, direction, height, 1.0, 0.0, text);

            public void Block(ObjectId blockId, BlockPlacement placement)
            {
                // Jig vẽ lại liên tục: giữ MỘT block ref tạm, thay ở lần vẽ sau.
                _owner._blockPreview?.Dispose();
                _owner._blockPreview = DoorBlocks.CreateReference(blockId, placement);
                _draw.Geometry.Draw(_owner._blockPreview);
            }
        }

        /// <summary>Hình đứng yên bằng entity tạm (không vào bản vẽ, không vào UNDO) — <see cref="TransientPreview"/> giữ và tự xóa.</summary>
        private sealed class FrozenSketch : ISketch
        {
            private readonly TransientPreview _preview;
            private short _color = ValidColor;

            public FrozenSketch(TransientPreview preview) => _preview = preview;

            public void Color(short color) => _color = color;

            public void Line(Point3d a, Point3d b) => _preview.Add(new Line(a, b), _color);

            public void Polyline(Point3dCollection points)
            {
                var polyline = new Autodesk.AutoCAD.DatabaseServices.Polyline();
                for (int i = 0; i < points.Count; i++)
                {
                    polyline.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0, 0, 0);
                }

                _preview.Add(polyline, _color);
            }

            public void Arc(Point3d center, double radius, double startAngle, double sweep) =>
                _preview.Add(new Arc(center, Vector3d.ZAxis, radius, startAngle, startAngle + sweep), _color);

            public void Text(Point3d position, Vector3d direction, double height, string text) =>
                _preview.Add(
                    new DBText { Position = position, Height = height, Rotation = Math.Atan2(direction.Y, direction.X), TextString = text },
                    _color);

            public void Block(ObjectId blockId, BlockPlacement placement) =>
                _preview.Add(DoorBlocks.CreateReference(blockId, placement), _color);
        }
    }
}
