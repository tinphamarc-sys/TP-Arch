using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Dời món đang chọn bằng tay nắm giữa (spec furniture-free-place "Dời tự do"): món dính con trỏ ở tâm, giữ hướng xoay, KHÔNG tự quay lưng vào tường, không chặn chồng đồ; chỉ hút nhẹ khi mép gần
    /// tường / đồ hoặc thẳng mép, thẳng tim (<see cref="FurnitureMove"/>); trên mặt cắt / mặt đứng thêm hút sàn (<see cref="Level"/>). Shift (hoặc ORTHO) = đi ngang / dọc, Ctrl = không hút, gõ số = dời đúng số đó.
    /// </summary>
    internal sealed class FurnitureMoveJig : DrawJig
    {
        public const string KeyRotate = "Rotate";
        public const string KeyFlip = "Flip";

        private const int SnapPixels = 6;
        private const short DimColor = 2;   // vàng — như dim tạm lúc đặt
        private const short GuideColor = 5; // xanh — như nét dóng thẳng tâm lúc đặt

        private readonly Func<IReadOnlyList<Vector2>, FurnitureScene> _around;
        private readonly Func<bool> _typed;
        private readonly double _textHeight;
        private readonly double _bottom;
        private readonly double _top;
        private readonly double _ucs;
        private readonly Point3d _center;
        private readonly List<Vector2> _home;
        private readonly List<Segment2> _shape;
        private List<Vector2> _corners;
        private List<Segment2> _dashes;
        private FurnitureMoveSnap? _snap;
        private List<(TempDim Dim, Vector2 Direction)> _dims = new List<(TempDim Dim, Vector2 Direction)>();
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _straight;
        private bool _loose;
        private bool _dirty = true;

        /// <param name="around">Tường, đồ quanh món khi bốn góc của nó ở chỗ này (mặt cắt / mặt đứng: phòng đang rê tới).</param>
        /// <param name="shape">Nét đứt của món, toạ độ bản vẽ.</param>
        /// <param name="ucs">Góc trục X của UCS (radian).</param>
        /// <param name="typed">Điểm vừa nhận do gõ số.</param>
        public FurnitureMoveJig(Func<IReadOnlyList<Vector2>, FurnitureScene> around, PlacedFurniture item, List<Segment2> shape, double textHeight, double ucs, Func<bool> typed)
        {
            _around = around ?? throw new ArgumentNullException(nameof(around));
            _typed = typed;
            _textHeight = textHeight > 0 ? textHeight : 250;
            _bottom = item.Bottom;
            _top = item.Top;
            _ucs = ucs;
            _center = item.Center.ToPoint3d();
            _home = item.Corners.ToList();
            _corners = _home;
            _shape = shape;
            _dashes = shape;
        }

        /// <summary>Xoay được trong lúc dời; hình trên mặt cắt / mặt đứng thì không (đổi mặt ở bảng nhỏ).</summary>
        public bool CanRotate { get; set; } = true;

        /// <summary>Trên mặt cắt / mặt đứng: (bốn góc ở chỗ đang rê, tầm hút mép) → độ nhích đứng để món vẫn đứng đúng sàn; null = để nguyên.</summary>
        public Func<IReadOnlyList<Vector2>, double, double?>? Level { get; set; }

        /// <summary>Xoay / lật quanh tâm trong lúc dời.</summary>
        public Matrix3d Turn { get; private set; } = Matrix3d.Identity;

        public Vector2 Delta => _snap?.Delta ?? Vector2.Zero;

        public void Rotate() => Apply(Matrix3d.Rotation(Math.PI / 2, Vector3d.ZAxis, _center));

        /// <summary>Lật gương trái ↔ phải của món, chỗ chiếm giữ nguyên.</summary>
        public void Flip()
        {
            Vector2 side = _corners[1] - _corners[0];
            Apply(Matrix3d.Mirroring(new Plane(_center, new Vector3d(side.X, side.Y, 0))));
        }

        public void Invalidate() => _dirty = true;

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm chỗ mới")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted | UserInputControls.GovernedByUCSDetect
                    | UserInputControls.GovernedByOrthoMode,
                AppendKeywordsToMessage = true,
                UseBasePoint = true,
                BasePoint = _center,
            };
            if (CanRotate)
            {
                options.Keywords.AddKey(KeyRotate, "R", "Xoay");
            }

            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Keyword || result.Status == PromptStatus.None)
            {
                return SamplerStatus.OK;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.Cancel;
            }

            System.Windows.Input.ModifierKeys held = System.Windows.Input.Keyboard.Modifiers;
            bool typed = _typed();
            bool straight = !typed && (held & System.Windows.Input.ModifierKeys.Shift) != 0 != Ortho();
            bool loose = typed || (held & System.Windows.Input.ModifierKeys.Control) != 0;
            if (!_dirty && result.Value.IsEqualTo(_cursor) && straight == _straight && loose == _loose)
            {
                return SamplerStatus.NoChange;
            }

            (_cursor, _straight, _loose, _dirty) = (result.Value, straight, loose, false);
            var delta = new Vector2(_cursor.X - _center.X, _cursor.Y - _center.Y);
            Vector2? along = null;
            if (straight)
            {
                var x = new Vector2(Math.Cos(_ucs), Math.Sin(_ucs));
                along = Math.Abs(delta.Dot(x)) >= Math.Abs(delta.Cross(x)) ? x : x.PerpendicularLeft();
            }

            double reach = loose ? 0 : SnapPixels * ViewPixel();
            if (!loose && !straight && Level?.Invoke(_corners.Select(c => c + delta).ToList(), reach) is double lift)
            {
                delta += new Vector2(0, lift);
            }

            FurnitureScene scene = _around(_corners.Select(c => c + delta).ToList());
            _snap = FurnitureMove.Snap(scene, _corners, delta, reach, _bottom, _top, along);
            _dims = FurnitureDims.Around(scene, _corners.Select(c => c + _snap.Delta).ToList(), _bottom, _top, false);
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            if (_snap is null)
            {
                return true;
            }

            using (var block = new JigBlock())
            {
                var sketch = new WorldJigSketch(draw, block);
                Vector2 d = _snap.Delta;
                sketch.Color(TransientPreview.TentativeColor);
                foreach (Segment2 dash in _dashes)
                {
                    sketch.Line((dash.Start + d).ToPoint3d(), (dash.End + d).ToPoint3d());
                }

                sketch.Color(DimColor);
                foreach ((TempDim dim, Vector2 direction) in _dims)
                {
                    JigDims.Draw(sketch, dim.From, dim.To, dim.Value, direction, direction.PerpendicularLeft(), _textHeight, false);
                }

                sketch.Color(GuideColor);
                foreach (Segment2 guide in _snap.Guides)
                {
                    foreach (Segment2 dash in Dashes.Split(new[] { guide.Start, guide.End }, false, _textHeight * 0.8, _textHeight * 0.5))
                    {
                        sketch.Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d());
                    }
                }
            }

            return true;
        }

        private void Apply(Matrix3d m)
        {
            Turn = m * Turn;
            Vector2 Map(Vector2 p)
            {
                Point3d q = p.ToPoint3d().TransformBy(Turn);
                return new Vector2(q.X, q.Y);
            }

            _corners = _home.Select(Map).ToList();
            _dashes = _shape.Select(s => new Segment2(Map(s.Start), Map(s.End))).ToList();
            Invalidate();
        }

        private static bool Ortho()
        {
            try
            {
                return Convert.ToInt32(AcApp.GetSystemVariable("ORTHOMODE"), CultureInfo.InvariantCulture) == 1;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>Cỡ một điểm ảnh (đơn vị bản vẽ) của khung nhìn.</summary>
        private static double ViewPixel()
        {
            try
            {
                if (AcApp.GetSystemVariable("VIEWSIZE") is double height && AcApp.GetSystemVariable("SCREENSIZE") is Point2d screen && screen.Y > 0)
                {
                    return height / screen.Y;
                }
            }
            catch (System.Exception)
            {
                // Không đọc được biến khung nhìn: dùng cỡ mặc định.
            }

            return 10;
        }
    }
}
