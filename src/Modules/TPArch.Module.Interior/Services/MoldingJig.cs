using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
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

        public static void Draw(WorldDraw draw, (List<Segment2> Dashes, List<Vector2>? Fill) sketch)
        {
            draw.SubEntityTraits.Color = TransientPreview.TentativeColor;
            if (sketch.Fill != null && sketch.Fill.Count >= 3)
            {
                try
                {
                    draw.SubEntityTraits.FillType = FillType.FillAlways;
                    draw.SubEntityTraits.Transparency = new Transparency((byte)38);
                    var points = new Point3dCollection();
                    foreach (Vector2 p in sketch.Fill)
                    {
                        points.Add(p.ToPoint3d());
                    }

                    draw.Geometry.Polygon(points);
                }
                catch (System.Exception)
                {
                    // Card đồ họa không tô được: chỉ còn nét đứt.
                }
                finally
                {
                    draw.SubEntityTraits.FillType = FillType.FillNever;
                    draw.SubEntityTraits.Transparency = new Transparency((byte)255);
                }
            }

            foreach (Segment2 s in sketch.Dashes)
            {
                draw.Geometry.WorldLine(s.Start.ToPoint3d(), s.End.ToPoint3d());
            }
        }

        /// <summary>Hình đứng yên (TransientPreview) — lúc hỏi phía chỉ sau khi chọn nét / phòng.</summary>
        public static void Freeze(TransientPreview preview, (List<Segment2> Dashes, List<Vector2>? Fill) sketch)
        {
            preview.Clear();
            foreach (Segment2 s in sketch.Dashes)
            {
                preview.Add(EntityFactory.CreateLine(s), TransientPreview.TentativeColor);
            }
        }

        /// <summary>Cỡ nét đứt theo vùng đang xem (khoảng 1/150 chiều cao màn hình).</summary>
        public static double DashSize(Editor ed)
        {
            try
            {
                using (ViewTableRecord view = ed.GetCurrentView())
                {
                    return Math.Max(view.Height / 150.0, 1);
                }
            }
            catch (System.Exception)
            {
                return 40;
            }
        }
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

    /// <summary>Đặt biên dạng trên mặt cắt: con trỏ = góc trần – tường; F lật trái / phải; bấm = đặt; Enter / Space xong.</summary>
    internal sealed class MoldingSectionJig : DrawJig
    {
        public const string KeyFlip = "Flip";

        private readonly double _dash;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);

        public MoldingSectionJig(CeilingMolding template, double dash)
        {
            Template = template ?? throw new ArgumentNullException(nameof(template));
            _dash = dash > 0 ? dash : 40;
        }

        public CeilingMolding Template { get; set; }

        public bool Flip { get; set; }

        public Point3d Cursor => _cursor;

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions(Template.IsFloor ? "\nGóc sàn" : "\nGóc trần")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            MoldingModeKeys.Add(options.Keywords, MoldingDrawState.ModeSection); // M / N / P đổi cách vẽ (nhớ cho lần sau)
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
            if (!double.IsNaN(_cursor.X))
            {
                (List<Segment2> dashes, List<Vector2> fill) = MoldingPreview.Section(_cursor.ToVector2(), Flip, Template, _dash);
                MoldingPreview.Draw(draw, (dashes, fill));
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
        private readonly double _dash;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);

        public MoldingRunJig(Point3d first, CeilingMolding template, bool flip, double dash)
        {
            _clicks.Add(first.ToVector2());
            Template = template ?? throw new ArgumentNullException(nameof(template));
            Flip = flip;
            _dash = dash > 0 ? dash : 40;
        }

        public CeilingMolding Template { get; set; }

        /// <summary>Một điểm: biên dạng quay trái (lật) / phải.</summary>
        public bool Flip { get; set; }

        public int EndA { get; set; } = MoldingEnds.Cut;

        /// <summary>Đầu ở điểm cuối (đang kéo); null = mặc định cắt.</summary>
        public int EndB { get; set; } = MoldingEnds.Cut;

        public IReadOnlyList<Vector2> Clicks => _clicks;

        public Point3d Cursor => _cursor;

        public Vector2 First => _clicks[0];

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

            if (!double.IsNaN(_cursor.X) && result.Value.DistanceTo(_cursor) < 1e-6)
            {
                return SamplerStatus.NoChange;
            }

            _cursor = result.Value;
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
    /// Từ khóa đổi cách vẽ chỉ trần ở lời nhắc đầu của mỗi cách: M Mặt bằng (bấm điểm) / N Từ nét / P Phòng / C Mặt cắt — trừ cách đang dùng. Cách chọn được nhớ
    /// (<see cref="MoldingDrawState.Mode"/>), gọi lại lệnh vào thẳng cách đó.
    /// </summary>
    internal static class MoldingModeKeys
    {
        public const string KeyPlan = "Plan";
        public const string KeyLines = "Lines";
        public const string KeyRoom = "Room";
        public const string KeySection = "Section";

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
        }

        /// <summary>Cách vẽ của từ khóa; null = không phải từ khóa đổi cách (xong lệnh).</summary>
        public static string? ModeOf(string? keyword) =>
            keyword == KeyPlan ? MoldingDrawState.ModePlan
            : keyword == KeyLines ? MoldingDrawState.ModeLines
            : keyword == KeyRoom ? MoldingDrawState.ModeRoom
            : keyword == KeySection ? MoldingDrawState.ModeSection
            : null;
    }
}
