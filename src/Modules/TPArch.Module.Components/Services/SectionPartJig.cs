using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Sections;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Rê dầm, sàn, cột, tường, cửa, hốc, trần trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md): hình tạm nét đứt cam đúng chỗ sẽ vẽ (đã chạm sàn, treo dưới sàn, nằm gọn trong tường), dim tạm tới cấu kiện hai bên. Phép tính ở Core
    /// (<see cref="SectionPlacer"/>) — lớp này chỉ hỏi điểm và vẽ.
    /// </summary>
    internal sealed class SectionPartJig : DrawJig, IDisposable
    {
        public const string KeyAlign = "Align";
        public const string KeyTurn = "Turn";
        public const string KeyFlip = "Flip";
        public const string KeyLines = "Lines";
        public const string KeyUndo = "Undo";

        /// <summary>Từ khóa ẩn: phím Tab (gõ số trên dim tạm) gửi vào lượt rê.</summary>
        public const string KeyDistance = "TempDim";

        private const short ShapeColor = TransientPreview.TentativeColor; // cam — khác nét thật
        private const short DimColor = 2;        // vàng
        private const short ActiveDimColor = 30; // cam — dim đang gõ số
        private const int ViewCheck = 250;       // ms giữa hai lần xem lại cỡ vùng nhìn
        private const double GrabPixels = 24;    // con trỏ cách mặt tường chừng này vẫn là đang chỉ vào tường (đặt cửa, hốc)
        private const short GuideColor = 3;      // xanh — nét dóng thẳng hàng, như đường dóng của AutoCAD

        private readonly Editor _ed;
        private readonly SectionScene _scene;
        private readonly JigBlock _block = new JigBlock();
        private readonly List<Vector2> _clicks = new List<Vector2>();
        private readonly SnapWatch _snaps;
        private readonly Func<bool> _typed;
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _dirty = true;
        private Segment2? _guide;
        private double _pixel = TentativePreview.PixelSize();
        private double _dash;
        private int _dashAt;

        /// <param name="typed">Điểm vừa nhận là số người dùng gõ (<see cref="Shortcuts.OneTouchKeys.Typed"/>).</param>
        public SectionPartJig(Editor ed, SectionScene scene, Func<bool> typed)
        {
            _ed = ed ?? throw new ArgumentNullException(nameof(ed));
            _scene = scene ?? throw new ArgumentNullException(nameof(scene));
            _typed = typed ?? throw new ArgumentNullException(nameof(typed));
            _snaps = new SnapWatch(ed);
            _dash = TentativePreview.DashSize(ed);
            _dashAt = Environment.TickCount;
            Options.Grab = _pixel * GrabPixels;
        }

        public SectionPart Part { get; private set; } = new SectionPart();

        public SectionDrawOptions Options { get; } = new SectionDrawOptions();

        /// <summary>Hình đang vẽ (<see cref="DrawViews"/>) — trần ở mặt đứng cũng là nét cắt nên không đọc được từ <see cref="Part"/>.</summary>
        public string View { get; private set; } = DrawViews.Section;

        /// <summary>Điểm đã bấm của hình đang vẽ (sàn, dầm nhìn dọc, mảng tường).</summary>
        public IReadOnlyList<Vector2> Clicks => _clicks;

        public Vector2 Cursor => _cursor.ToVector2();

        public bool HasCursor => !double.IsNaN(_cursor.X);

        /// <summary>Hình tại con trỏ; null khi chưa đủ điểm.</summary>
        public SectionDraft? Draft { get; private set; }

        /// <summary>Cửa, hốc đang rê: miệng / phía mở ở mặt trái tường, cửa mặt đứng không bị lật; khe rèm: ở đầu trái trần. Con trỏ sang bên kia là đổi.</summary>
        public bool MouthLeft { get; private set; } = true;

        /// <summary><see cref="MouthLeft"/> vừa đổi — hình trên bảng nhỏ quay theo.</summary>
        public Action? Turned { get; set; }

        public SectionGesture Gesture => SectionPlacer.GestureOf(Part);

        /// <summary>Có món vừa đặt để lùi.</summary>
        public bool CanUndo { get; set; }

        /// <summary>Hiện từ khóa Xoay / Nhìn dọc.</summary>
        public bool CanTurn { get; set; }

        private double TextHeight => _dash * 3;

        /// <summary>Đổi cấu kiện đang rê (kiểu, cỡ, canh, vữa…). Cách bấm khác đi (dầm cắt ngang ↔ nhìn dọc) thì bỏ điểm đang bấm dở.</summary>
        public void Set(SectionPart part, double fixedHeight)
        {
            SectionGesture before = Gesture;
            Part = part ?? throw new ArgumentNullException(nameof(part));
            Options.FixedHeight = fixedHeight;
            if (Gesture != before)
            {
                _clicks.Clear();
            }

            Invalidate();
        }

        /// <summary>Sang mặt cắt / mặt đứng.</summary>
        public void SetView(string view)
        {
            View = DrawViews.Normalize(view);
            Options.Elevation = View == DrawViews.Elevation;
            Invalidate();
        }

        public void Click(Vector2 at)
        {
            _clicks.Add(at);
            Invalidate();
        }

        /// <summary>Bỏ điểm vừa bấm; không có điểm nào → false.</summary>
        public bool Back()
        {
            if (_clicks.Count == 0)
            {
                return false;
            }

            _clicks.RemoveAt(_clicks.Count - 1);
            Invalidate();
            return true;
        }

        /// <summary>Bắt đầu hình mới.</summary>
        public void Restart()
        {
            _clicks.Clear();
            Invalidate();
        }

        /// <summary>Lần rê kế tính lại dù con trỏ đứng yên.</summary>
        public void Invalidate()
        {
            _dirty = true;
            if (HasCursor)
            {
                Rebuild();
            }
        }

        public SectionDraft? BuildAt(Vector2 cursor) => SectionPlacer.Build(Part, Options, _clicks, cursor, _scene);

        /// <summary>Sàn từ các điểm ĐÃ bấm (Enter); chưa đủ hai điểm → null.</summary>
        public SectionDraft? Finished() =>
            _clicks.Count < 2 ? null : SectionPlacer.Build(Part, Options, _clicks.Take(_clicks.Count - 1).ToList(), _clicks[_clicks.Count - 1], _scene);

        /// <summary>Tâm số của dim tạm — chỗ đặt ô gõ số.</summary>
        public Point3d? Label(string key)
        {
            if (!(Draft?.Dims.FirstOrDefault(d => d.Key == key) is SectionDim dim) || dim.Value < 1)
            {
                return null;
            }

            Vector2 u = (dim.B - dim.A).Normalized();
            Vector2 way = u.X < -1e-9 || (Math.Abs(u.X) <= 1e-9 && u.Y < 0) ? u * -1 : u;
            Vector2 up = way.PerpendicularLeft();
            return (Middle(dim) + Shift(dim) + (up * (TextHeight * (up.Dot(dim.Outward) >= 0 ? 0.8 : -0.5)))).ToPoint3d();
        }

        /// <summary>Hình + dim đứng yên trong lúc ô gõ số đang mở; dim đang gõ tô cam. Dispose để xóa.</summary>
        public TransientPreview Freeze(string active)
        {
            var preview = new TransientPreview();
            try
            {
                Sketch(new FrozenJigSketch(preview, ShapeColor), active);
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
            _snaps.Dispose();
            _block.Dispose();
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\n" + Message())
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted | UserInputControls.GovernedByOrthoMode,
                AppendKeywordsToMessage = true,
            };
            if (_clicks.Count > 0)
            {
                options.UseBasePoint = true;
                options.BasePoint = _clicks[_clicks.Count - 1].ToPoint3d();
            }

            AddKeywords(options.Keywords);
            PromptPointResult result = prompts.AcquirePoint(options);
            if (result.Status == PromptStatus.Keyword || result.Status == PromptStatus.None)
            {
                return SamplerStatus.OK;
            }

            if (result.Status != PromptStatus.OK)
            {
                return SamplerStatus.Cancel;
            }

            if (unchecked(Environment.TickCount - _dashAt) > ViewCheck)
            {
                _dash = TentativePreview.DashSize(_ed); // vừa phóng to / thu nhỏ: nét đứt, chữ giữ cỡ trên màn hình
                _pixel = TentativePreview.PixelSize();
                Options.Grab = _pixel * GrabPixels;
                _dashAt = Environment.TickCount;
            }

            Point3d point = Steady(result.Value);
            if (!_dirty && point.IsEqualTo(_cursor))
            {
                return SamplerStatus.NoChange;
            }

            _cursor = point;
            _dirty = false;
            Rebuild();
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            if (Draft is null)
            {
                return true;
            }

            if (Draft.Outline.Count == 4)
            {
                draw.SubEntityTraits.Color = ShapeColor;
                TentativePreview.Fill(draw, Draft.Outline);
            }

            Sketch(new WorldJigSketch(draw, _block), null);
            return true;
        }

        private void Rebuild()
        {
            Draft = BuildAt(Cursor);
            bool? left = Part.IsHole ? SectionFrame.Of(Draft?.Outline)?.FacesRight : Part.IsCeiling ? SlotLeft() : null;
            if (left is bool now && now != MouthLeft)
            {
                MouthLeft = now;
                Turned?.Invoke();
            }
        }

        /// <summary>Khe rèm đang rê nằm ở nửa trái trần; hình khác đối xứng → như chưa lật.</summary>
        private bool? SlotLeft()
        {
            if (Part.TypeId != SectionCeilingKinds.Curtain)
            {
                return true;
            }

            return Draft?.Dims.FirstOrDefault(d => d.Key.StartsWith(SectionCeilings.SpanPrefix, StringComparison.Ordinal)) is SectionDim slot
                ? slot.A.X + slot.B.X < Draft.Outline.Min(p => p.X) + Draft.Outline.Max(p => p.X) : (bool?)null;
        }

        /// <summary>Nắn điểm rê tự do (ngang, thẳng hàng, số tròn — <see cref="SectionSteering"/>); điểm bắt vào nét hoặc gõ thì giữ đúng.</summary>
        private Point3d Steady(Point3d point)
        {
            _guide = null;
            Vector2 at = point.ToVector2();
            if (_typed())
            {
                at = Gesture == SectionGesture.Path && _clicks.Count > 0 && HasCursor ? SectionSteering.TypedLength(_clicks[_clicks.Count - 1], at, Cursor) : at;
            }
            else if (!_snaps.IsHeld(point))
            {
                SectionSteer steer = SectionSteering.Steer(Part, Options, _clicks, at, _scene, _pixel);
                (at, _guide) = (steer.At, steer.Guide);
            }

            return new Point3d(at.X, at.Y, point.Z);
        }

        private string Message()
        {
            string view = DrawViews.Name(View).ToLowerInvariant();
            switch (Gesture)
            {
                case SectionGesture.Place when Part.IsCeiling:
                    return _clicks.Count > 0 ? "Đầu kia của trần hoặc gõ chiều dài"
                        : HasCursor && Draft is null ? "Đầu trần (" + view + ")"
                        : "Bấm trong phòng để vẽ " + SectionPartNames.InText(SectionPartNames.Of(Part)) + " (" + view + ")";
                case SectionGesture.Path when _clicks.Count == 0:
                    return (Part.Align > 0 ? "Điểm đầu đáy sàn (" : "Điểm đầu mặt sàn (") + view + ")";
                case SectionGesture.Path:
                    return _clicks.Count == 1 ? "Điểm tiếp theo hoặc gõ chiều dài" : "Điểm tiếp theo, Enter xong";
                case SectionGesture.Run when _clicks.Count == 0:
                    return Part.IsBeam ? "Đầu dầm (" + view + ")" : "Mép tường (" + view + ")";
                case SectionGesture.Run:
                    return "Đầu kia hoặc gõ chiều dài";
                default:
                    return (Part.IsHole && Part.IsCut ? "Bấm vào tường để đặt " : "Bấm chỗ đặt ") + SectionPartNames.Of(Part).ToLowerInvariant() + " (" + view + ")";
            }
        }

        private void AddKeywords(KeywordCollection keywords)
        {
            if (Part.IsSlab)
            {
                keywords.AddKey(KeyAlign, "F", Part.Align > 0 ? "Bấm theo mặt sàn" : "Bấm theo đáy sàn");
            }
            else if (Part.IsHole && Part.IsCut)
            {
                if (Part.IsNiche)
                {
                    keywords.AddKey(KeyAlign, "F", "Đổi phía");
                }
                else if (SectionHoles.CanPlace(Part))
                {
                    keywords.AddKey(KeyAlign, "F", "Chỗ trong tường");
                }
            }
            else if (Part.IsCeiling)
            {
                if (SectionCeilings.CanCove(Part.Ceiling))
                {
                    keywords.AddKey(KeyAlign, "F", "Gờ hắt");
                }
            }
            else if (Gesture == SectionGesture.Place)
            {
                keywords.AddKey(KeyAlign, "F", "Canh mép");
            }

            if (Part.IsOpening && SectionHoles.CanFlip(Part))
            {
                keywords.AddKey(KeyFlip, "V", Part.IsCut ? "Đổi phía mở" : "Lật");
            }

            if (_clicks.Count == 0)
            {
                if (CanTurn)
                {
                    keywords.AddKey(KeyTurn, "R", TurnText(Part));
                }

                keywords.AddKey(KeyLines, "N", "Từ nét");
            }

            if (_clicks.Count > 0 || CanUndo)
            {
                keywords.AddKey(KeyUndo, "U", "Lùi");
            }

            if (_clicks.Count == 0)
            {
                DrawViewKeys.Add(keywords, View);
            }

            keywords.Add(KeyDistance, KeyDistance, KeyDistance, false, true);
        }

        /// <summary>Chữ của từ khóa / phím Xoay: sẽ đổi sang gì.</summary>
        public static string TurnText(SectionPart part) =>
            part.IsCeiling ? (SectionCeilings.IsMiddleLow(part.Ceiling) ? "Giữa cao" : "Giữa thấp") : !part.IsBeam ? "Đổi cạnh" : part.Along ? "Cắt ngang" : "Nhìn dọc";

        private static bool IsGap(SectionDim dim) => dim.Key == SectionDim.Left || dim.Key == SectionDim.Right;

        /// <summary>Trần: khe hẹp hơn chữ số của chính nó → khoảng cách hai bên khe, chiều dài cả trần xuống hẳn hàng dưới, khỏi đè lên số rộng khe.</summary>
        private Vector2 Shift(SectionDim dim) => dim.Outward * (TextHeight * (Part.IsCeiling && (IsGap(dim) || dim.Key == SectionDim.Length) ? 3.4 : IsGap(dim) ? 2.2 : 1.6));

        /// <summary>Tâm số trên dim: giữa đoạn; số cao (dim đứng) né số khoảng trống nằm ngang cạnh nó.</summary>
        private Vector2 Middle(SectionDim dim)
        {
            Vector2 middle = (dim.A + dim.B) * 0.5;
            if (dim.Key != SectionDim.Height || !(Draft?.Dims.FirstOrDefault(IsGap) is SectionDim gap))
            {
                return middle;
            }

            double line = gap.A.Y + Shift(gap).Y - TextHeight, room = TextHeight * 4, low = Math.Min(dim.A.Y, dim.B.Y) + (TextHeight * 2), high = Math.Max(dim.A.Y, dim.B.Y) - (TextHeight * 2);
            if (Math.Abs(middle.Y - line) >= room)
            {
                return middle;
            }

            double y = line + room <= high ? line + room : line - room >= low ? line - room : middle.Y;
            return new Vector2(middle.X, y);
        }

        private void Sketch(IJigSketch sketch, string? active)
        {
            if (!(Draft is SectionDraft draft))
            {
                return;
            }

            sketch.Color(ShapeColor);
            Dashed(sketch, draft.Outline, _dash);
            foreach ((string side, List<Vector2> points) in draft.Layers)
            {
                if (Part.LayerAt(side) > _dash * 0.35)
                {
                    Dashed(sketch, points, _dash * 0.6);
                }
            }

            foreach (SectionBit bit in draft.Bits.Where(b => Extent(b.Points) > _dash))
            {
                Dashed(sketch, bit.Points, _dash * 0.6, bit.Closed);
            }

            if (_guide is Segment2 guide)
            {
                sketch.Color(GuideColor);
                Dashed(sketch, new[] { guide.Start, guide.End }, _dash * 0.4, false);
            }

            double? left = draft.Dims.FirstOrDefault(d => d.Key == SectionDim.Left)?.Value, right = draft.Dims.FirstOrDefault(d => d.Key == SectionDim.Right)?.Value;
            bool equal = left.HasValue && right.HasValue && Math.Abs(left.Value - right.Value) < 1;
            foreach (SectionDim dim in draft.Dims.Where(d => d.Value >= 1))
            {
                Vector2 shift = Shift(dim);
                sketch.Color(dim.Key == active ? ActiveDimColor : DimColor);
                bool eq = IsGap(dim) && equal;
                double value = eq ? (left!.Value + right!.Value) / 2 : dim.Value; // hai bên bằng nhau thì ghi một số, khỏi ra 708 | 707
                JigDims.Draw(sketch, dim.A + shift, dim.B + shift, value, (dim.B - dim.A).Normalized(), dim.Outward, TextHeight, eq, Middle(dim) + shift);
            }
        }

        private static double Extent(IReadOnlyList<Vector2> points) => Math.Max(points.Max(p => p.X) - points.Min(p => p.X), points.Max(p => p.Y) - points.Min(p => p.Y));

        private static void Dashed(IJigSketch sketch, IReadOnlyList<Vector2> outline, double dash, bool closed = true)
        {
            foreach (Segment2 s in Dashes.Split(outline, closed, dash, dash * 0.6))
            {
                sketch.Line(s.Start.ToPoint3d(), s.End.ToPoint3d());
            }
        }
    }
}
