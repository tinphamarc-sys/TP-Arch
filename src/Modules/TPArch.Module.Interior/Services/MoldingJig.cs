using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Sections;
using Tolerance = TPArch.Core.Geometry.Tolerance;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Hình tạm chỉ trần (AGENTS mục 17 + người dùng 20/12 "hình tạm màu cam phải có nét đứt và thể hiện giống demo"): MỌI nét của chỉ (mép + gân + đầu chỉ) nét đứt cam
    /// <see cref="TransientPreview.TentativeColor"/>, nền cam nhạt trong dải chỉ.
    /// </summary>
    internal static class MoldingPreview
    {
        /// <summary>Đoạn nét đứt + vùng tô của chỉ mặt bằng chạy theo đường mặt tường <paramref name="wallPath"/>.</summary>
        public static (List<Segment2> Dashes, List<Vector2>? Fill) Plan(IReadOnlyList<Vector2> wallPath, bool closed, CeilingMolding molding, double dash)
        {
            var dashes = new List<Segment2>();
            if (wallPath.Count < 2)
            {
                return (dashes, null);
            }

            if (molding.IsFloor)
            {
                // Len (spec skirting.md câu 3): MỘT nét trùng mặt tường; tô dải dày len phía phòng cho dễ thấy phía.
                dashes.AddRange(Dashes.Split(wallPath, closed, dash, dash * 0.6));
                List<Vector2> band = MoldingRules.EdgeFromWall(wallPath, false, molding.WallLeft, Math.Max(molding.Width, dash * 0.6), true);
                return (dashes, closed || band.Count < 2 ? null : wallPath.Concat(Enumerable.Reverse(band)).ToList());
            }

            List<Vector2> edge = MoldingRules.EdgeFromWall(wallPath, closed, molding.WallLeft, molding.Width, molding.SquareEnds);
            if (edge.Count < 2)
            {
                return (dashes, null);
            }

            dashes.AddRange(Dashes.Split(edge, closed, dash, dash * 0.6));
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(molding), molding.Width, molding.OutlineOnly);
            foreach (MoldingLine line in MoldingRules.PlanLines(edge, closed, molding.WallLeft, molding.Width, ribs, molding.SquareEnds, back: true))
            {
                dashes.AddRange(Dashes.Split(line.Points, line.Closed, dash, dash * 0.6));
            }

            List<Vector2>? fill = null;
            if (!closed)
            {
                List<Vector2> wall = MoldingRules.WallPath(edge, false, molding.WallLeft, molding.Width, molding.SquareEnds);
                fill = edge.Concat(Enumerable.Reverse(wall)).ToList();
            }

            return (dashes, fill);
        }

        /// <summary>Đoạn nét đứt + vùng tô của biên dạng mặt cắt đặt ở góc <paramref name="corner"/>.</summary>
        public static (List<Segment2> Dashes, List<Vector2> Fill) Section(Vector2 corner, bool flip, CeilingMolding molding, double dash)
        {
            List<Vector2> outline = MoldingRules.SectionOutline(MoldingRules.Scaled(molding), corner, flip, molding.Away);
            return (Dashes.Split(outline, true, dash, dash * 0.6), outline);
        }

        /// <summary>Nét đứt của chỉ nhiều điểm trên mặt cắt (biên dạng cắt / thấy, nét thấy, nét đáy); tô cam nhạt các biên dạng cắt.</summary>
        public static (List<Segment2> Dashes, List<Vector2>? Fill) Run(CeilingMolding molding, double dash)
        {
            var dashes = new List<Segment2>();
            MoldingRunShape shape = MoldingRunRules.Build(molding);
            foreach (List<Vector2> cut in shape.Cut)
            {
                dashes.AddRange(Dashes.Split(cut, true, dash, dash * 0.6));
            }

            foreach (List<Vector2> seen in shape.Seen)
            {
                dashes.AddRange(Dashes.Split(seen, false, dash, dash * 0.6));
            }

            dashes.AddRange(Dashes.Split(new[] { shape.BottomA, shape.BottomB }, false, dash, dash * 0.6));
            return (dashes, shape.Cut.Count > 0 ? shape.Cut[0] : null);
        }

        public static void Draw(WorldDraw draw, (List<Segment2> Dashes, List<Vector2>? Fill) sketch) => TentativePreview.Draw(draw, sketch.Dashes, sketch.Fill);

        /// <summary>Hình đứng yên (TransientPreview) — lúc hỏi phía chỉ sau khi chọn nét / phòng.</summary>
        public static void Freeze(TransientPreview preview, (List<Segment2> Dashes, List<Vector2>? Fill) sketch) => TentativePreview.Freeze(preview, sketch.Dashes);

        /// <summary>Cỡ nét đứt theo vùng đang xem (khoảng 1/150 chiều cao màn hình).</summary>
        public static double DashSize(Editor ed) => TentativePreview.DashSize(ed);
    }

    /// <summary>Vẽ chỉ mặt bằng như PLINE: bấm từng điểm dọc mặt tường; F lật phía, U lùi một điểm, Enter / Space xong.</summary>
    internal sealed class MoldingPathJig : DrawJig
    {
        public const string KeyFlip = "Flip";
        public const string KeyUndo = "Undo";

        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly double _dash;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);

        public MoldingPathJig(Point3d first, CeilingMolding template, double dash)
        {
            _points.Add(first.ToVector2());
            Template = template ?? throw new ArgumentNullException(nameof(template));
            _dash = dash > 0 ? dash : 40;
        }

        public CeilingMolding Template { get; set; }

        public IReadOnlyList<Vector2> Points => _points;

        public Point3d Cursor => _cursor;

        public void Add(Point3d point)
        {
            Vector2 p = point.ToVector2();
            if (!p.IsEqualTo(_points[_points.Count - 1], Tolerance.Length))
            {
                _points.Add(p);
            }
        }

        public bool Undo()
        {
            if (_points.Count <= 1)
            {
                return false;
            }

            _points.RemoveAt(_points.Count - 1);
            return true;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nĐiểm tiếp")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
                UseBasePoint = true,
                BasePoint = _points[_points.Count - 1].ToPoint3d(),
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            options.Keywords.AddKey(KeyUndo, "U", "Lùi");
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Cancel || result.Status == PromptStatus.Error)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.OK;
            }

            if (!double.IsNaN(_cursor.X) && result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            var path = new List<Vector2>(_points);
            if (!double.IsNaN(_cursor.X) && !_cursor.ToVector2().IsEqualTo(path[path.Count - 1], Tolerance.Length))
            {
                path.Add(_cursor.ToVector2());
            }

            MoldingPreview.Draw(draw, MoldingPreview.Plan(path, false, Template, _dash));
            return true;
        }
    }

    /// <summary>
    /// Rê chỉ / len trên mặt cắt, mặt đứng (spec ui/draw-any-view.md mục 10): trong phòng thì tự nằm vào góc — giữa phòng là cả dải giữa hai mặt tường, sát tường là một góc, biên dạng tự quay vào phòng
    /// (F lật lại). Điểm bắt vào nét hoặc gõ thì giữ đúng chỗ. Chỗ trống: con trỏ là góc, F lật trái / phải.
    /// </summary>
    internal sealed class MoldingSectionJig : DrawJig, IDisposable
    {
        public const string KeyFlip = "Flip";
        public const string KeyUndo = "Undo";

        private const double GrabPixels = 24; // con trỏ cách mặt tường chừng này điểm ảnh là đang chỉ vào góc

        private readonly double _dash;
        private readonly SectionScene _scene;
        private readonly SnapWatch _snaps;
        private readonly Func<bool> _typed;
        private readonly bool _elevation;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _exact;
        private bool _found;
        private bool _turned;

        /// <param name="typed">Điểm vừa nhận là số người dùng gõ.</param>
        public MoldingSectionJig(Editor ed, SectionScene scene, CeilingMolding template, bool elevation, bool flip, Func<bool> typed)
        {
            _scene = scene ?? throw new ArgumentNullException(nameof(scene));
            _typed = typed ?? throw new ArgumentNullException(nameof(typed));
            Template = template ?? throw new ArgumentNullException(nameof(template));
            _elevation = elevation;
            Flip = flip;
            _snaps = new SnapWatch(ed);
            _dash = TentativePreview.DashSize(ed) is double dash && dash > 0 ? dash : 40;
        }

        public CeilingMolding Template { get; }

        /// <summary>Phía quay ở chỗ không có phòng nào quanh con trỏ (nhớ trên máy).</summary>
        public bool Flip { get; private set; }

        /// <summary>Có dải vừa vẽ để lùi.</summary>
        public bool CanUndo { get; set; }

        /// <summary>Chỗ sẽ vẽ tại con trỏ; null = chưa rê vào bản vẽ.</summary>
        public MoldingSpot? Spot { get; private set; }

        /// <summary>Con trỏ đang ở chỗ trống (không có phòng nào quanh đó).</summary>
        public bool IsFree => !_found;

        public void Face(bool flip) => Flip = flip;

        /// <summary>Đang bắt (OSNAP) đúng một chỗ: đầu nét, giao nét, tâm… → giữ nguyên. Bắt giữa chừng một nét, trúng nét trong lòng tường thì vẫn nắn vào mặt tường.</summary>
        public bool IsPlace(Point3d point) => _snaps.IsHeld(point) && MoldingSpots.IsPlace(_scene, point.ToVector2(), _elevation);

        /// <summary>F: đổi phía quay của góc đang rê (cả dải thì hai đầu đã quay vào nhau, không có gì để lật). true = vừa đổi phía nhớ cho lần sau.</summary>
        public bool Turn()
        {
            if (Spot?.IsWhole == true)
            {
                return false;
            }

            bool free = !_found;
            (Flip, _turned) = free ? (!Flip, _turned) : (Flip, !_turned);
            Rebuild();
            return free;
        }

        /// <summary>Tính lại chỗ vẽ (đổi biên dạng, cỡ, kiểu đầu trên bảng nhỏ).</summary>
        public void Rebuild()
        {
            if (double.IsNaN(_cursor.X))
            {
                Spot = null;
                return;
            }

            Vector2 at = _cursor.ToVector2();
            if (_exact)
            {
                bool? side = MoldingSpots.SideAt(_scene, at, Template, _elevation);
                _found = side.HasValue;
                Spot = new MoldingSpot(at, side.HasValue ? side.Value ^ _turned : Flip);
                return;
            }

            MoldingSpot? spot = MoldingSpots.Find(_scene, at, Template, TentativePreview.PixelSize() * GrabPixels, _elevation, Template.Run?.EndA ?? MoldingEnds.Cut, Template.Run?.EndB ?? MoldingEnds.Cut);
            _found = spot != null;
            Spot = spot is null ? new MoldingSpot(at, Flip) : spot.IsWhole ? spot : new MoldingSpot(spot.Corner, spot.Flip ^ _turned);
        }

        /// <summary>Vừa vẽ xong một dải: lần sau tool lại tự chọn phía.</summary>
        public void Restart()
        {
            _turned = false;
            Rebuild();
        }

        public void Dispose() => _snaps.Dispose();

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            string view = _elevation ? " (mặt đứng)" : " (mặt cắt)";
            string message = Spot?.IsWhole == true ? (_elevation ? "Bấm lên tường" : "Bấm trong phòng") : Template.IsFloor ? "Góc sàn" : "Góc trần";
            var options = new JigPromptPointOptions("\n" + message + view)
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            if (CanUndo)
            {
                options.Keywords.AddKey(KeyUndo, "U", "Lùi");
            }

            MoldingModeKeys.Add(options.Keywords, _elevation ? MoldingDrawState.ModeElevation : MoldingDrawState.ModeSection); // đổi cách vẽ, đổi hình (nhớ cho lần sau)
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Cancel || result.Status == PromptStatus.Error)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.OK;
            }

            if (!double.IsNaN(_cursor.X) && result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
            _exact = _typed() || IsPlace(_cursor);
            Rebuild();
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            if (!(Spot is MoldingSpot spot))
            {
                return true;
            }

            if (!spot.IsWhole)
            {
                MoldingPreview.Draw(draw, MoldingPreview.Section(spot.Corner, spot.Flip, Template, _dash));
                return true;
            }

            foreach (MoldingRun run in spot.Runs)
            {
                CeilingMolding molding = Template.Clone();
                molding.Kind = MoldingKinds.Run;
                molding.Run = run;
                MoldingPreview.Draw(draw, MoldingPreview.Run(molding, _dash));
            }

            return true;
        }
    }

    /// <summary>
    /// Chỉ NHIỀU ĐIỂM trên mặt cắt (người dùng 21/12, demo đã duyệt): đã bấm góc trần → bấm các góc gấp của tường → điểm cuối; mọi điểm khóa ở cao độ điểm đầu. F lật biên dạng ở góc
    /// vừa bấm (chưa có góc → lật trái / phải), C đổi đầu đang kéo (cắt → thấy → cụt), U lùi một điểm, Enter / Space xong (một điểm = biên dạng cắt đơn như cũ). Hình tạm nét đứt cam.
    /// </summary>
    internal sealed class MoldingRunJig : DrawJig
    {
        public const string KeyFlip = "Flip";
        public const string KeyEnd = "End";
        public const string KeyUndo = "Undo";

        private readonly List<Vector2> _clicks = new List<Vector2>();
        private readonly List<int> _faces = new List<int>();
        private readonly Func<Point3d, Point3d> _steady;
        private readonly double _dash;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);

        /// <param name="steady">Nắn điểm rê tự do vào mặt tường gần đó.</param>
        public MoldingRunJig(Vector2 first, CeilingMolding template, bool flip, double dash, Func<Point3d, Point3d> steady)
        {
            _clicks.Add(first);
            Template = template ?? throw new ArgumentNullException(nameof(template));
            Flip = flip;
            _dash = dash > 0 ? dash : 40;
            _steady = steady ?? throw new ArgumentNullException(nameof(steady));
        }

        public CeilingMolding Template { get; set; }

        /// <summary>Một điểm: biên dạng quay trái (lật) / phải.</summary>
        public bool Flip { get; set; }

        public int EndA { get; set; } = MoldingEnds.Cut;

        /// <summary>Đầu ở điểm cuối (đang kéo).</summary>
        public int EndB { get; set; } = MoldingEnds.Cut;

        public IReadOnlyList<Vector2> Clicks => _clicks;

        public Point3d Cursor => _cursor;

        public Vector2 First => _clicks[0];

        public Vector2 Last => _clicks[_clicks.Count - 1];

        /// <summary>Điểm đã bấm (Y khóa theo điểm đầu).</summary>
        public void Add(Point3d point)
        {
            var p = new Vector2(point.X, _clicks[0].Y);
            if (Math.Abs(p.X - _clicks[_clicks.Count - 1].X) >= MoldingRunRules.MinStep)
            {
                _clicks.Add(p);
                _faces.Add(0);
            }
        }

        public bool Undo()
        {
            if (_clicks.Count <= 1)
            {
                return false;
            }

            _clicks.RemoveAt(_clicks.Count - 1);
            _faces.RemoveAt(_faces.Count - 1);
            return true;
        }

        /// <summary>F: lật biên dạng thấy ở góc vừa bấm; chưa có góc → lật biên dạng đơn.</summary>
        public void FlipLast()
        {
            int i = _clicks.Count - 1;
            if (i < 1)
            {
                Flip = !Flip;
                return;
            }

            int current = _faces[i - 1] != 0 ? _faces[i - 1] : MoldingRunRules.DefaultFace(i);
            _faces[i - 1] = -current;
        }

        public void NextEnd() => EndB = MoldingEnds.Next(EndB);

        /// <summary>Chỉ nhiều điểm từ các điểm đã bấm (+ con trỏ nếu <paramref name="withCursor"/>); null = một điểm.</summary>
        public MoldingRun? Run(bool withCursor)
        {
            var clicks = new List<Vector2>(_clicks);
            if (withCursor && !double.IsNaN(_cursor.X))
            {
                clicks.Add(new Vector2(_cursor.X, _clicks[0].Y));
            }

            return MoldingRunRules.FromClicks(clicks, _faces, EndA, EndB);
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nĐiểm tiếp")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
                UseBasePoint = true,
                BasePoint = _clicks[_clicks.Count - 1].ToPoint3d(),
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            options.Keywords.AddKey(KeyEnd, "C", "Đầu");
            options.Keywords.AddKey(KeyUndo, "U", "Lùi");
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Cancel || result.Status == PromptStatus.Error)
            {
                return SamplerStatus.Cancel;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.OK;
            }

            Point3d point = _steady(result.Value);
            if (!double.IsNaN(_cursor.X) && point.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = point;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            MoldingRun? run = Run(true);
            if (run is null)
            {
                MoldingPreview.Draw(draw, MoldingPreview.Section(_clicks[0], Flip, Template, _dash));
                return true;
            }

            CeilingMolding molding = Template.Clone();
            molding.Kind = MoldingKinds.Run;
            molding.Run = run;
            MoldingPreview.Draw(draw, MoldingPreview.Run(molding, _dash));
            return true;
        }
    }

    /// <summary>Đọc đỉnh của nét người dùng chọn (LINE / LWPOLYLINE / cung / polyline 2D) — cung chia nhỏ.</summary>
    internal static class CurvePoints
    {
        public static (List<Vector2> Points, bool Closed)? Read(Entity entity)
        {
            switch (entity)
            {
                case Line line:
                    return (new List<Vector2> { line.StartPoint.ToVector2(), line.EndPoint.ToVector2() }, false);
                case Polyline pl:
                {
                    // Cung chia mịn (dây cung võng ≤ 0,02 mm) — mép / gân / biên dạng ghi lại thành cung thật, không gãy 10° như trước.
                    var bulges = new List<BulgePoint>(pl.NumberOfVertices);
                    for (int i = 0; i < pl.NumberOfVertices; i++)
                    {
                        bulges.Add(new BulgePoint(pl.GetPoint2dAt(i).ToVector2(), pl.GetBulgeAt(i)));
                    }

                    return (MoldingRules.Dense(bulges, pl.Closed), pl.Closed);
                }

                case Arc arc:
                {
                    double sweep = arc.EndAngle - arc.StartAngle;
                    while (sweep <= 0)
                    {
                        sweep += 2 * Math.PI;
                    }

                    var bulges = new List<BulgePoint> { new BulgePoint(arc.StartPoint.ToVector2(), Math.Tan(sweep / 4)), new BulgePoint(arc.EndPoint.ToVector2(), 0) };
                    return (MoldingRules.Dense(bulges, false), false);
                }

                case Curve curve:
                    try
                    {
                        // Polyline 2D / spline: chia đều 64 đoạn.
                        var points = new List<Vector2>();
                        double start = curve.StartParam, end = curve.EndParam;
                        for (int i = 0; i <= 64; i++)
                        {
                            points.Add(curve.GetPointAtParameter(start + ((end - start) * i / 64)).ToVector2());
                        }

                        return (points, curve.Closed);
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        return null;
                    }

                default:
                    return null;
            }
        }
    }
}

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Từ khóa đổi cách vẽ chỉ trần ở lời nhắc đầu của mỗi cách: M Mặt bằng (bấm điểm) / N Từ nét / P Phòng / C Mặt cắt / D Mặt đứng — trừ cách đang dùng. Cách chọn được nhớ
    /// (<see cref="MoldingDrawState.Remember"/>), gọi lại lệnh vào thẳng cách đó.
    /// </summary>
    internal static class MoldingModeKeys
    {
        public const string KeyPlan = "Plan";
        public const string KeyLines = "Lines";
        public const string KeyRoom = "Room";
        public const string KeySection = "Section";
        public const string KeyElevation = "Elevation";

        public static void Add(Autodesk.AutoCAD.EditorInput.KeywordCollection keywords, string current)
        {
            if (current != MoldingDrawState.ModePlan)
            {
                keywords.AddKey(KeyPlan, "M", "Mặt bằng");
            }

            if (current != MoldingDrawState.ModeLines)
            {
                keywords.AddKey(KeyLines, "N", "Từ nét");
            }

            if (current != MoldingDrawState.ModeRoom)
            {
                keywords.AddKey(KeyRoom, "P", "Phòng");
            }

            if (current != MoldingDrawState.ModeSection)
            {
                keywords.AddKey(KeySection, "C", "Mặt cắt");
            }

            if (current != MoldingDrawState.ModeElevation)
            {
                keywords.AddKey(KeyElevation, "D", "Mặt đứng");
            }
        }

        /// <summary>Cách vẽ của từ khóa; null = không phải từ khóa đổi cách (xong lệnh).</summary>
        public static string? ModeOf(string? keyword) =>
            keyword == KeyPlan ? MoldingDrawState.ModePlan
            : keyword == KeyLines ? MoldingDrawState.ModeLines
            : keyword == KeyRoom ? MoldingDrawState.ModeRoom
            : keyword == KeySection ? MoldingDrawState.ModeSection
            : keyword == KeyElevation ? MoldingDrawState.ModeElevation
            : null;
    }
}
