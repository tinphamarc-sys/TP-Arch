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
using TPArch.Core.Palette;
using TPArch.Core.Sections;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Ô số trên dim tạm của đồ (Tab vòng: trái → rộng → phải; tường đứng: trên → rộng → dưới; trên mặt cắt / mặt đứng thêm cách sàn).</summary>
    internal enum FurnitureCell
    {
        Lower,
        Width,
        Upper,
        Elevation,
    }

    /// <summary>
    /// Rê đồ nội thất (spec interior/furniture-free-place.md phần 1 — cùng cách rê của Đặt cửa): gần mặt tường thì áp mặt hoàn thiện, dừng sát góc / đồ bên cạnh, hút giữa, thẳng tâm
    /// đồ đối diện; chỗ trống thì theo con trỏ. Trên mặt cắt / mặt đứng (spec ui/draw-any-view.md mục 11): món đứng trên sàn của phòng quanh con trỏ. Hình tạm nét đứt cam + dim tạm hai bên. Phép tính
    /// ở Core (<see cref="FurniturePlacement"/>, <see cref="FurnitureStanding"/>) — lớp này chỉ hỏi điểm và vẽ.
    /// </summary>
    internal sealed class FurniturePlaceJig : DrawJig, IDisposable
    {
        public const string KeyDistance = "Distance";
        public const string KeyRotate = "Rotate";
        public const string KeyFlip = "Flip";
        public const string KeySample = "Sample";
        public const string KeyFace = "Face";

        /// <summary>Hình có nhiều nét hơn số này → rê bằng chính block (nhẹ hơn hàng nghìn gạch đứt).</summary>
        private const int MaxDashes = 1200;

        /// <summary>Trên mặt cắt / mặt đứng: ngần này ms xem lại cỡ khung nhìn một lần (vừa phóng to / thu nhỏ thì chữ và nét đứt giữ cỡ trên màn hình).</summary>
        private const int ViewCheck = 300;

        private const short ShapeColor = TransientPreview.TentativeColor; // cam — khác nét thật
        private const short DimColor = 2;        // vàng
        private const short ActiveDimColor = 30; // cam — dim đang gõ số
        private const short TightColor = 1;      // đỏ — chỗ trống hẹp hơn món (vẫn đặt được)
        private const short AlignColor = 5;      // xanh — nét dóng thẳng tâm
        private const short ClearColor = 4;      // xanh nhạt — vùng trống nên chừa phía trước

        private readonly Editor _ed;
        private readonly double _baseAngle;
        private readonly JigBlock _block = new JigBlock();
        private readonly List<Segment2> _dashes = new List<Segment2>(); // hình tạm theo toạ độ khối (tính một lần mỗi món)
        private FurnitureScene _plan = new FurnitureScene(null, null);
        private FurnitureFaceScene? _faces; // đang vẽ trên mặt cắt / mặt đứng
        private StandingRoom? _room;
        private FurnitureModel? _model;
        private double _textHeight = 250;
        private int _sizedAt;
        private bool _away; // mặt bên: người dùng vừa lật cho lưng quay ra phía kia
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _dirty = true;
        private bool _showBlock;   // rê bằng chính block + khung bao (block thường, hình nhiều nét)
        private double _frontRoom; // khoảng trống thật trước món (mm), tính khi con trỏ đổi

        /// <param name="baseAngle">Hướng trục X của UCS (radian).</param>
        public FurniturePlaceJig(Editor ed, double baseAngle)
        {
            _ed = ed ?? throw new ArgumentNullException(nameof(ed));
            _baseAngle = baseAngle;
            Options = new FurnitureSnapOptions();
            ReloadOptions();
        }

        public FurnitureSnapOptions Options { get; }

        public Furniture Item { get; private set; } = new Furniture();

        public ObjectId BlockId { get; private set; }

        public FurnitureBox Box { get; private set; }

        public FurnitureSpot? Spot { get; private set; }

        /// <summary>Hình đang vẽ (<see cref="DrawViews"/>).</summary>
        public string View { get; private set; } = DrawViews.Plan;

        /// <summary>Món có hình riêng cho từng mặt (đồ dựng sẵn, mẫu ba mặt); block thường chỉ có một hình.</summary>
        public bool HasFaces => Item.Source == FurnitureSource.Builtin || _model != null;

        /// <summary>Con trỏ vừa dời (điểm WCS) — mini panel tự chuyển thư viện theo phòng đang đứng.</summary>
        public Action<Vector2>? CursorMoved { get; set; }

        public Vector2 Cursor => _cursor.ToVector2();

        /// <summary>Đồ dựng sẵn, mẫu Giãn đổi được cỡ; block, mẫu Cố định giữ cỡ.</summary>
        public bool CanResize { get; private set; }

        /// <summary>Đọc lại lựa chọn nhớ trên máy (áp tường, bước kéo, xoay chỗ trống, lật).</summary>
        public void ReloadOptions()
        {
            Options.SnapToWall = InteriorRuntime.FurnitureSnap;
            Options.Step = InteriorRuntime.FurnitureStep;
            Options.FreeRotation = _baseAngle + (InteriorRuntime.FurnitureTurn * Math.PI / 2);
            Options.Mirrored = InteriorRuntime.FurnitureMirrored;
            Invalidate();
        }

        /// <summary>Vẽ trên mặt bằng.</summary>
        /// <param name="textHeight">Cao chữ dim tạm theo tỷ lệ tầng.</param>
        public void Use(FurnitureScene plan, double textHeight)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            (_faces, View) = (null, DrawViews.Plan);
            _textHeight = textHeight > 0 ? textHeight : 250;
            Invalidate();
        }

        /// <summary>Vẽ trên mặt cắt / mặt đứng.</summary>
        public void Use(FurnitureFaceScene faces, string view)
        {
            _faces = faces ?? throw new ArgumentNullException(nameof(faces));
            View = DrawViews.Normalize(view);
            _textHeight = FaceText(_ed);
            Invalidate();
        }

        /// <summary>Cao chữ dim tạm trên mặt cắt / mặt đứng: theo khung nhìn (các hình đó vẽ ở đủ mọi tỷ lệ) — cùng cỡ với dim lúc vẽ tường, sàn trên mặt cắt.</summary>
        public static double FaceText(Editor ed) => TentativePreview.DashSize(ed) * 3;

        /// <param name="model">Mẫu ba mặt của món; null = đồ dựng sẵn / block thường.</param>
        /// <param name="sameItem">Chỉ đổi cỡ (giữ mặt quay vào tường); món khác → lại quay lưng vào tường.</param>
        public void SetItem(Furniture item, ObjectId blockId, FurnitureBox box, bool sameItem, FurnitureModel? model)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            BlockId = blockId;
            Box = box;
            _model = model;
            CanResize = item.Source == FurnitureSource.Builtin || (model != null && !model.Fixed);
            if (!sameItem)
            {
                Options.WallTurn = 0;
                _away = false;
            }

            Options.Bottom = item.Elevation;
            Options.Top = FurnitureSurroundings.Top(item);
            Options.Middle = item.Middle;
            Dash();
            Invalidate();
        }

        /// <summary>Hình của mặt đang vẽ thành nét đứt (toạ độ khối); block thường / hình quá nhiều nét → null.</summary>
        public static List<Segment2>? Outline(Furniture item, FurnitureModel? model, double dash, double gap)
        {
            bool builtin = item.Source == FurnitureSource.Builtin;
            if (!builtin && model is null)
            {
                return null;
            }

            var lines = new List<Segment2>();
            foreach ((IReadOnlyList<Vector2> points, bool closed) in
                FurnitureFaceRules.Strokes(builtin ? item.Key : null, model, item.View, item.Width, item.Depth, FurnitureFaceRules.HeightOf(item.Height, model)))
            {
                lines.AddRange(Dashes.Split(points, closed, dash, gap));
                if (lines.Count > MaxDashes)
                {
                    return null;
                }
            }

            return lines;
        }

        /// <summary>R trên mặt bằng: chỗ trống → xoay 90° (nhớ trên máy); đang áp tường → quay mặt kế tiếp vào tường. (Trên mặt cắt / mặt đứng: lệnh đổi mặt đứng ↔ mặt bên.)</summary>
        public void Rotate()
        {
            if (Spot?.OnWall == true)
            {
                Options.WallTurn++;
                Invalidate();
            }
            else
            {
                InteriorRuntime.FurnitureTurn++;
                ReloadOptions();
            }
        }

        /// <summary>F: lật gương trái ↔ phải, chỗ chiếm giữ nguyên (nhớ trên máy). Mặt bên: quay lưng ra phía kia, chỉ với món đang rê — món kế lại tự quay lưng vào tường gần hơn.</summary>
        public void Flip()
        {
            if (Item.View == FurnitureView.Side)
            {
                _away = !_away;
                Invalidate();
                return;
            }

            InteriorRuntime.FurnitureMirrored = !InteriorRuntime.FurnitureMirrored;
            ReloadOptions();
        }

        public void Invalidate() => _dirty = true;

        /// <summary>Vừa đặt một món: thành vật bên cạnh của món kế.</summary>
        public void AddPlaced(FurniturePose pose)
        {
            if (_faces != null)
            {
                _faces.Add(BlockId, Box.Corners(pose));
                return;
            }

            _plan.Add(new PlacedFurniture(Box.Corners(pose), new Vector2(Math.Cos(pose.Rotation), Math.Sin(pose.Rotation)), Options.Bottom, Options.Top));
        }

        /// <summary>Trên mặt cắt / mặt đứng: đúng chỗ này đã có đúng hình này.</summary>
        public bool Has(FurniturePose pose) => _faces?.Has(BlockId, Box.Corners(pose)) == true;

        /// <summary>Cách sàn thật của món khi đặt ở đây (đang "Tự do" thì món đứng đúng con trỏ); không thấy sàn → số của món.</summary>
        public double ElevationAt(FurniturePose pose) =>
            _faces is null || _room is null ? Item.Elevation : Math.Max(0, Math.Round(Box.Corners(pose).Min(c => c.Y) - _room.Floor, 1));

        /// <summary>Chỗ đặt khi gõ khoảng cách tới mép trái (<paramref name="fromLower"/>); không vừa → null.</summary>
        public FurnitureSpot? AtClearance(FurnitureSpot reference, double fromLower) => _faces is null
            ? FurniturePlacement.AtClearance(reference, Box, Options, fromLower)
            : FurnitureStanding.AtClearance(reference, Box, Item.Elevation, fromLower);

        /// <summary>Các ô gõ số đang có, theo thứ tự Tab.</summary>
        public List<FurnitureCell> Cells()
        {
            var cells = new List<FurnitureCell>();
            if (Spot is null)
            {
                return cells;
            }

            bool sides = Spot.OnWall && Spot.Fits;
            if (sides)
            {
                cells.Add(FurnitureCell.Lower);
            }

            if (CanResize)
            {
                cells.Add(FurnitureCell.Width);
            }

            if (sides)
            {
                cells.Add(FurnitureCell.Upper);
            }

            if (_faces != null && Spot.OnWall)
            {
                cells.Add(FurnitureCell.Elevation);
            }

            return cells;
        }

        public double Value(FurnitureCell cell)
        {
            (double a, double b) = Range(cell);
            return Math.Max(0, b - a);
        }

        /// <summary>Tâm số của dim tạm — chỗ đặt ô gõ số.</summary>
        public Point3d? DimLabel(FurnitureCell cell)
        {
            if (Spot is null)
            {
                return null;
            }

            (double a, double b) = Range(cell);
            return (cell == FurnitureCell.Elevation ? Spot.PointAt(Spot.Span.Center, b / 2) : Spot.PointAt((a + b) / 2, DimOffset)).ToPoint3d();
        }

        /// <summary>Hình + dim đứng yên trong lúc ô gõ số đang mở; dim đang gõ tô cam. Dispose để xóa.</summary>
        public TransientPreview Freeze(FurnitureCell active)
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

        public void Dispose() => _block.Dispose();

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            var options = new JigPromptPointOptions("\nBấm chỗ đặt đồ" + (_faces is null ? string.Empty : " (" + DrawViews.Name(View).ToLowerInvariant() + ")"))
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted | UserInputControls.GovernedByUCSDetect,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyDistance, "K", "Khoảng cách");
            options.Keywords.AddKey(KeyRotate, "R", "Xoay");
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            options.Keywords.AddKey(KeySample, "S", "Lấy mẫu");
            options.Keywords.AddKey(KeyFace, "E", "Đổi mặt");
            DrawViewKeys.Add(options.Keywords, View);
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
            if (_faces != null)
            {
                Follow();
                bool elevation = View == DrawViews.Elevation;
                _room = _faces.RoomAt(Cursor, TentativePreview.PixelSize() * SectionSteering.HandPixels, elevation);
                Spot = FurnitureStanding.Solve(_room, Box, Item.Elevation, Item.View, Item.View == FurnitureView.Side ? _away : Options.Mirrored, Cursor, Options);
                return SamplerStatus.OK;
            }

            Spot = FurniturePlacement.Solve(_plan, Box, Cursor, Options);
            _frontRoom = Item.Clear > 0 ? FurniturePlacement.FrontRoom(_plan, Box, Spot.Pose, Item.Clear, Options.Bottom, Options.Top) : 0;
            CursorMoved?.Invoke(Cursor);
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            Sketch(new WorldJigSketch(draw, _block), null);
            return true;
        }

        private double DimOffset => (Spot?.Front ?? 0) + (_textHeight * 1.6);

        private (double A, double B) Range(FurnitureCell cell)
        {
            TPArch.Core.Walls.OpeningSpot span = Spot!.Span;
            return cell == FurnitureCell.Elevation ? (0, Item.Elevation)
                : cell == FurnitureCell.Lower ? (span.Lower, span.Start) : cell == FurnitureCell.Upper ? (span.End, span.Upper) : (span.Start, span.End);
        }

        /// <summary>Nét đứt của món theo cỡ chữ hiện tại.</summary>
        private void Dash()
        {
            double dash = _textHeight * 0.4, gap = _textHeight * 0.2;
            _dashes.Clear();
            List<Segment2>? outline = Outline(Item, _model, dash, gap);
            _showBlock = outline is null;
            _dashes.AddRange(outline ?? Dashes.Split(
                new[] { new Vector2(Box.X0, Box.Y0), new Vector2(Box.X1, Box.Y0), new Vector2(Box.X1, Box.Y1), new Vector2(Box.X0, Box.Y1) }, true, dash, gap));
        }

        /// <summary>Trên mặt cắt / mặt đứng: khung nhìn vừa phóng to, thu nhỏ → chữ, nét đứt theo lại.</summary>
        private void Follow()
        {
            if (unchecked((uint)(Environment.TickCount - _sizedAt)) <= ViewCheck)
            {
                return;
            }

            _sizedAt = Environment.TickCount;
            double height = FaceText(_ed);
            if (Math.Abs(height - _textHeight) > _textHeight * 0.05)
            {
                _textHeight = height;
                Dash();
            }
        }

        private void Sketch(IJigSketch sketch, FurnitureCell? active)
        {
            if (Spot is null)
            {
                return;
            }

            FurniturePose pose = Spot.Pose;
            sketch.Color(ShapeColor);
            if (_showBlock && !BlockId.IsNull)
            {
                sketch.Block(FurnitureStore.Reference(BlockId, pose.Position.ToPoint3d(), pose.Rotation, pose.Mirrored));
                sketch.Color(ShapeColor);
            }

            foreach (Segment2 dash in _dashes)
            {
                sketch.Line(pose.Map(dash.Start).ToPoint3d(), pose.Map(dash.End).ToPoint3d());
            }

            DrawClear(sketch, pose);
            void Dim(double a, double b, short color, bool equal)
            {
                sketch.Color(color);
                JigDims.Draw(sketch, Spot.PointAt(a, DimOffset), Spot.PointAt(b, DimOffset), b - a, Spot.Along, Spot.Normal, _textHeight, equal);
            }

            short Of(FurnitureCell cell) => active == cell ? ActiveDimColor : DimColor;
            if (Spot.OnWall && !Spot.Fits && active is null)
            {
                Dim(Spot.Span.Lower, Spot.Span.Upper, TightColor, false); // số = chỗ trống thật, hẹp hơn món
                return;
            }

            (double w0, double w1) = Range(FurnitureCell.Width);
            Dim(w0, w1, Of(FurnitureCell.Width), false);
            if (!Spot.OnWall)
            {
                return;
            }

            foreach (FurnitureCell side in new[] { FurnitureCell.Lower, FurnitureCell.Upper })
            {
                (double a, double b) = Range(side);
                Dim(a, b, Of(side), Spot.Span.Centered);
            }

            if (_faces != null && Item.Elevation >= 1)
            {
                sketch.Color(Of(FurnitureCell.Elevation));
                JigDims.Draw(sketch, Spot.PointAt(Spot.Span.Center, 0), Spot.PointAt(Spot.Span.Center, Item.Elevation), Item.Elevation, Spot.Normal, -Spot.Along, _textHeight, false);
            }

            if (Spot.AlignFrom is Vector2 from)
            {
                sketch.Color(AlignColor);
                foreach (Segment2 dash in Dashes.Split(new[] { from, Spot.PointAt(Spot.Span.Center, Spot.Front / 2) }, false, _textHeight * 0.8, _textHeight * 0.5))
                {
                    sketch.Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d());
                }
            }
        }

        /// <summary>Vùng trống nên chừa trước món: khung nét đứt (chỉ lúc rê). Thiếu chỗ → số đo thật màu vàng; không bao giờ chặn đặt.</summary>
        private void DrawClear(IJigSketch sketch, FurniturePose pose)
        {
            if (Item.Clear <= 0 || _faces != null)
            {
                return;
            }

            Vector2 At(double x, double y) => pose.Map(new Vector2(x, y));
            sketch.Color(ClearColor);
            foreach (Segment2 dash in Dashes.Split(
                new[] { At(Box.X0, Box.Y1), At(Box.X0, Box.Y1 + Item.Clear), At(Box.X1, Box.Y1 + Item.Clear), At(Box.X1, Box.Y1) }, false, _textHeight * 0.3, _textHeight * 0.4))
            {
                sketch.Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d());
            }

            if (_frontRoom < Item.Clear - 1)
            {
                double x = Box.Center.X;
                Vector2 a = At(x, Box.Y1), b = At(x, Box.Y1 + _frontRoom), out1 = At(x, Box.Y1 + 1) - a;
                sketch.Color(DimColor);
                JigDims.Draw(sketch, a, b, _frontRoom, out1, new Vector2(-out1.Y, out1.X), _textHeight, false);
            }
        }
    }
}
