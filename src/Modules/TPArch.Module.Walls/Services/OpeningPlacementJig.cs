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

        private const short ValidColor = TransientPreview.TentativeColor; // cam — cửa tạm khác nét thật
        private const short InvalidColor = 1; // đỏ
        private const short DimColor = 2;     // vàng
        private const short GhostColor = 8;   // xám — vị trí cũ khi đang sửa

        private readonly IReadOnlyList<WallCandidate> _walls;
        private readonly double _textHeight;
        private readonly double _pickTolerance;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _dirty = true;
        private BlockReference? _blockPreview;

        public OpeningPlacementJig(IReadOnlyList<WallCandidate> walls, OpeningTemplate template, string symbol, double textHeight, double pickTolerance)
        {
            _walls = walls ?? throw new ArgumentNullException(nameof(walls));
            Template = template ?? throw new ArgumentNullException(nameof(template));
            Symbol = symbol;
            _textHeight = textHeight > 0 ? textHeight : 125;
            _pickTolerance = pickTolerance;
            HingeOnViewerLeft = template.HingeOnViewerLeft;
            OpenTowardCursor = template.OpenTowardCursor;
        }

        public OpeningTemplate Template { get; private set; }

        public string Symbol { get; private set; }

        public bool HingeOnViewerLeft { get; set; }

        public bool OpenTowardCursor { get; set; }

        /// <summary>Dòng nhắc (đặt mới / sửa cửa).</summary>
        public string Prompt { get; set; } = "\nBấm để đặt cửa";

        /// <summary>Đang sửa cửa: thêm lựa chọn "Giữ vị trí" (= Enter) và vẽ vị trí cũ màu xám.</summary>
        public bool EditMode { get; set; }

        /// <summary>Ô cửa cũ (WCS) — vẽ xám khi đang sửa để thấy cửa được dời từ đâu.</summary>
        public Point3dCollection? Ghost { get; set; }

        /// <summary>Tìm định nghĩa block cửa trong bản vẽ theo tên (model dùng block tự vẽ); null = luôn vẽ theo tham số.</summary>
        public Func<string, ObjectId>? BlockLookup { get; set; }

        /// <summary>Hút vào giữa khoảng trống (gõ G để bật / tắt).</summary>
        public bool CenterSnap { get; set; } = true;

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
            return t;
        }

        public void FlipHinge()
        {
            HingeOnViewerLeft = !HingeOnViewerLeft;
            Invalidate();
        }

        public void FlipSwing()
        {
            OpenTowardCursor = !OpenTowardCursor;
            Invalidate();
        }

        /// <summary>Bắt jig tính / vẽ lại ở lần lấy điểm kế tiếp.</summary>
        public void Invalidate() => _dirty = true;

        /// <summary>Chỗ số của dim tạm tới nách phía đầu (<paramref name="startSide"/>) / phía cuối — để đặt ô gõ số đè lên (Tab). Null nếu chưa ở trên tường.</summary>
        public Point3d? DimLabel(bool startSide)
        {
            if (Wall is null || Spot is null)
            {
                return null;
            }

            WallPathFrame frame = Wall.Frame;
            int k = Spot.Segment;
            double segmentStart = frame.SegmentStart(k);
            double face = Spot.CursorOnLeft ? Wall.LeftFace : Wall.RightFace;
            double outward = Spot.CursorOnLeft ? 1 : -1;
            double dimOffset = face + (outward * _textHeight * 1.6);
            double ta = startSide ? Spot.Lower - segmentStart : Spot.End - segmentStart;
            double tb = startSide ? Spot.Start - segmentStart : Spot.Upper - segmentStart;
            return frame.PointAt(k, (ta + tb) / 2, dimOffset).ToPoint3d();
        }

        /// <summary>(Swing, Hinge) theo dữ liệu tường cho vị trí hiện tại.</summary>
        public (string Swing, string Hinge) Orientation(OpeningSpot spot) =>
            OpeningOrientation.ToModel(spot.CursorOnLeft, OpenTowardCursor, HingeOnViewerLeft);

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions(Prompt)
            {
                UserInputControls = UserInputControls.Accept3dCoordinates
                    | UserInputControls.NullResponseAccepted
                    | UserInputControls.GovernedByUCSDetect,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.Add(KeyDistance, "Khoangcach", "Khoảng cách");
            options.Keywords.Add(KeyParams, "Thongso", "Thông số");
            options.Keywords.Add(KeyMiddle, "Giua", "Giữa");
            if (EditMode)
            {
                options.Keywords.Add(KeyKeep, "Nguyenvitri", "giữ Nguyên vị trí");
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
            if (Ghost != null && Ghost.Count > 1)
            {
                draw.SubEntityTraits.Color = GhostColor;
                draw.Geometry.Polyline(Ghost, Vector3d.ZAxis, IntPtr.Zero);
                draw.Geometry.WorldLine(Ghost[0], Ghost[2]);
                draw.Geometry.WorldLine(Ghost[1], Ghost[3]);
            }

            if (Wall is null || Spot is null)
            {
                return true;
            }

            WallPathFrame frame = Wall.Frame;
            int k = Spot.Segment;
            double segmentStart = frame.SegmentStart(k);
            double t0 = Spot.Start - segmentStart;
            double t1 = Spot.End - segmentStart;
            WorldGeometry g = draw.Geometry;

            draw.SubEntityTraits.Color = Spot.Valid ? ValidColor : InvalidColor;

            // Ô cửa.
            var outline = new Point3dCollection
            {
                frame.PointAt(k, t0, Wall.LeftFace).ToPoint3d(),
                frame.PointAt(k, t1, Wall.LeftFace).ToPoint3d(),
                frame.PointAt(k, t1, Wall.RightFace).ToPoint3d(),
                frame.PointAt(k, t0, Wall.RightFace).ToPoint3d(),
                frame.PointAt(k, t0, Wall.LeftFace).ToPoint3d(),
            };
            g.Polyline(outline, Vector3d.ZAxis, IntPtr.Zero);

            // Cánh / cung / nét cửa sổ.
            (string swing, string hinge) = Orientation(Spot);
            WallOpening preview = Template.CreateOpening(Spot.Center, hinge, swing);
            OpeningSymbol symbol = OpeningSymbolGeometry.Build(frame, k, t0, t1, Wall.LeftFace, Wall.RightFace, preview, Symbol);
            if (!DrawBlock(g, symbol))
            {
                DrawSymbol(g, symbol);
            }

            // Kích thước tạm tới hai nách — vẽ ở phía con trỏ, ngoài mặt tường.
            draw.SubEntityTraits.Color = DimColor;
            double face = Spot.CursorOnLeft ? Wall.LeftFace : Wall.RightFace;
            double outward = Spot.CursorOnLeft ? 1 : -1;
            double dimOffset = face + (outward * _textHeight * 1.6);
            DrawDimension(g, frame, k, Spot.Lower - segmentStart, t0, dimOffset, outward, Spot.Centered);
            DrawDimension(g, frame, k, t1, Spot.Upper - segmentStart, dimOffset, outward, Spot.Centered);
            return true;
        }

        public void Dispose()
        {
            _blockPreview?.Dispose();
            _blockPreview = null;
        }

        /// <summary>Vẽ block tự vẽ của model (nếu có trong bản vẽ). False → vẽ hình tham số.</summary>
        private bool DrawBlock(WorldGeometry g, OpeningSymbol symbol)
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

            _blockPreview?.Dispose();
            _blockPreview = DoorBlocks.CreateReference(id, symbol.Block);
            g.Draw(_blockPreview);
            return true;
        }

        private static void DrawSymbol(WorldGeometry g, OpeningSymbol symbol)
        {
            foreach (Segment2 line in symbol.Lines)
            {
                g.WorldLine(line.Start.ToPoint3d(), line.End.ToPoint3d());
            }

            foreach (ArcData arc in symbol.Arcs)
            {
                double sweep = arc.EndAngle - arc.StartAngle;
                while (sweep <= 0)
                {
                    sweep += 2 * Math.PI;
                }

                var start = new Vector3d(Math.Cos(arc.StartAngle), Math.Sin(arc.StartAngle), 0);
                g.CircularArc(arc.Center.ToPoint3d(), arc.Radius, Vector3d.ZAxis, start, sweep, ArcType.ArcSimple);
            }
        }

        private void Recompute()
        {
            Vector2 cursor = _cursor.ToVector2();
            WallCandidate? best = null;
            double bestDistance = double.MaxValue;
            foreach (WallCandidate wall in _walls)
            {
                double distance = wall.DistanceTo(cursor);
                double tolerance = Math.Max(_pickTolerance, wall.Wall.Thickness * 1.5);
                if (distance <= tolerance && distance < bestDistance)
                {
                    best = wall;
                    bestDistance = distance;
                }
            }

            Wall = best;
            Spot = best is null
                ? null
                : OpeningPlacementSolver.Solve(
                    best.Frame,
                    best.Limits,
                    best.Wall.Openings,
                    best.Crossings,
                    cursor,
                    Template.Width,
                    SnapStep,
                    CenterSnap ? Math.Max(Template.Width * 0.15, 100) : 0);
        }

        /// <summary>Đường kích thước từ ta tới tb (trong đoạn k) ở khoảng dời <paramref name="offset"/>, có gạch chéo hai đầu và số.</summary>
        private void DrawDimension(WorldGeometry g, WallPathFrame frame, int k, double ta, double tb, double offset, double outward, bool equal)
        {
            double length = tb - ta;
            if (length < 1)
            {
                return;
            }

            Vector2 a = frame.PointAt(k, ta, offset);
            Vector2 b = frame.PointAt(k, tb, offset);
            g.WorldLine(a.ToPoint3d(), b.ToPoint3d());

            // Đường gióng về mặt tường + gạch chéo 45°.
            Vector2 u = frame.Direction(k);
            Vector2 n = frame.Normal(k) * outward;
            double tick = _textHeight * 0.35;
            foreach (Vector2 p in new[] { a, b })
            {
                g.WorldLine((p - (n * _textHeight * 1.2)).ToPoint3d(), (p + (n * tick)).ToPoint3d());
                g.WorldLine((p - ((u + n) * tick)).ToPoint3d(), (p + ((u + n) * tick)).ToPoint3d());
            }

            // Chữ: đọc được từ dưới lên / từ phải sang (không lộn ngược).
            string text = (equal ? "EQ " : string.Empty) + length.ToString("0", CultureInfo.InvariantCulture);
            Vector2 direction = u.X < -1e-9 || (Math.Abs(u.X) <= 1e-9 && u.Y < 0) ? u * -1 : u;
            Vector2 up = new Vector2(-direction.Y, direction.X);
            double textWidth = text.Length * _textHeight * 0.8;
            Vector2 middle = (a + b) * 0.5;
            Vector2 position = middle - (direction * (textWidth / 2)) + (up * (_textHeight * 0.3)) * (up.Dot(n) >= 0 ? 1 : -3.3);
            g.Text(
                position.ToPoint3d(),
                Vector3d.ZAxis,
                new Vector3d(direction.X, direction.Y, 0),
                _textHeight,
                1.0,
                0.0,
                text);
        }
    }
}
