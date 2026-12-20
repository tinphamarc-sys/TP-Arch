using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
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

            List<Vector2> edge = MoldingRules.EdgeFromWall(wallPath, closed, molding.WallLeft, molding.Width, molding.SquareEnds);
            if (edge.Count < 2)
            {
                return (dashes, null);
            }

            dashes.AddRange(Dashes.Split(edge, closed, dash, dash * 0.6));
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(molding), molding.Width, molding.OutlineOnly);
            foreach (MoldingLine line in MoldingRules.PlanLines(edge, closed, molding.WallLeft, molding.Width, ribs, molding.SquareEnds))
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
            List<Vector2> outline = MoldingRules.SectionOutline(MoldingRules.Scaled(molding), corner, flip);
            return (Dashes.Split(outline, true, dash, dash * 0.6), outline);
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
            var options = new JigPromptPointOptions("\nGóc trần")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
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

    /// <summary>Dịch con trỏ 1 điểm ảnh để jig vẽ lại ngay sau khi đổi số trên mini panel (như module Tường).</summary>
    internal static class CursorNudge
    {
        private static int _step = 1;
        private static int _last = Environment.TickCount - 1000;

        public static void Nudge()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _last) < 40)
            {
                return;
            }

            _last = now;
            if (GetCursorPos(out NativePoint p))
            {
                SetCursorPos(p.X + _step, p.Y);
                _step = -_step;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);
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
                    var points = new List<Vector2>();
                    int n = pl.NumberOfVertices;
                    int segments = pl.Closed ? n : n - 1;
                    for (int i = 0; i < n; i++)
                    {
                        points.Add(pl.GetPoint2dAt(i).ToVector2());
                        if (i < segments && Math.Abs(pl.GetBulgeAt(i)) > 1e-9)
                        {
                            CircularArc2d arc = pl.GetArcSegment2dAt(i);
                            AddArc(points, arc.StartPoint, arc.EndPoint, arc.Center, arc.Radius, !arc.IsClockWise);
                        }
                    }

                    return (points, pl.Closed);
                }

                case Arc arc:
                {
                    var points = new List<Vector2> { arc.StartPoint.ToVector2() };
                    AddArc(points, new Point2d(arc.StartPoint.X, arc.StartPoint.Y), new Point2d(arc.EndPoint.X, arc.EndPoint.Y),
                        new Point2d(arc.Center.X, arc.Center.Y), arc.Radius, true);
                    points.Add(arc.EndPoint.ToVector2());
                    return (points, false);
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

        /// <summary>Điểm giữa cung (không gồm hai đầu), mỗi đoạn ≤ 10°.</summary>
        private static void AddArc(List<Vector2> points, Point2d start, Point2d end, Point2d center, double radius, bool ccw)
        {
            double a0 = Math.Atan2(start.Y - center.Y, start.X - center.X);
            double a1 = Math.Atan2(end.Y - center.Y, end.X - center.X);
            double sweep = ccw ? a1 - a0 : a0 - a1;
            while (sweep <= 0)
            {
                sweep += 2 * Math.PI;
            }

            int n = Math.Max(2, (int)Math.Ceiling(sweep / (Math.PI / 18)));
            for (int i = 1; i < n; i++)
            {
                double a = a0 + ((ccw ? 1 : -1) * sweep * i / n);
                points.Add(new Vector2(center.X + (radius * Math.Cos(a)), center.Y + (radius * Math.Sin(a))));
            }
        }
    }
}
