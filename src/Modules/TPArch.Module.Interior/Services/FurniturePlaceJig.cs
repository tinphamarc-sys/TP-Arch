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

namespace TPArch.Module.Interior.Services
{
    /// <summary>Ô số trên dim tạm của đồ (Tab vòng: trái → rộng → phải; tường đứng: trên → rộng → dưới).</summary>
    internal enum FurnitureCell
    {
        Lower,
        Width,
        Upper,
    }

    /// <summary>
    /// Rê đồ nội thất (spec interior/furniture-free-place.md phần 1 — cùng cách rê của Đặt cửa): gần mặt tường thì áp mặt hoàn thiện, dừng sát góc / đồ bên cạnh, hút giữa, thẳng tâm
    /// đồ đối diện; chỗ trống thì theo con trỏ. Hình tạm nét đứt cam + dim tạm hai bên. Phép tính ở Core (<see cref="FurniturePlacement"/>) — lớp này chỉ hỏi điểm và vẽ.
    /// </summary>
    internal sealed class FurniturePlaceJig : DrawJig, IDisposable
    {
        public const string KeyDistance = "Distance";
        public const string KeyRotate = "Rotate";
        public const string KeyFlip = "Flip";
        public const string KeySample = "Sample";

        /// <summary>Hình có nhiều nét hơn số này → rê bằng chính block (nhẹ hơn hàng nghìn gạch đứt).</summary>
        private const int MaxDashes = 1200;

        private const short ShapeColor = TransientPreview.TentativeColor; // cam — khác nét thật
        private const short DimColor = 2;        // vàng
        private const short ActiveDimColor = 30; // cam — dim đang gõ số
        private const short TightColor = 1;      // đỏ — chỗ trống hẹp hơn món (vẫn đặt được)
        private const short AlignColor = 5;      // xanh — nét dóng thẳng tâm
        private const short ClearColor = 4;      // xanh nhạt — vùng trống nên chừa phía trước

        private readonly FurnitureScene _scene;
        private readonly double _textHeight;
        private readonly double _baseAngle;
        private readonly JigBlock _block = new JigBlock();
        private readonly List<Segment2> _dashes = new List<Segment2>(); // hình tạm theo toạ độ khối (tính một lần mỗi món)
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _dirty = true;
        private bool _showBlock;   // rê bằng chính block + khung bao (block thường, hình nhiều nét)
        private double _frontRoom; // khoảng trống thật trước món (mm), tính khi con trỏ đổi

        /// <param name="baseAngle">Hướng trục X của UCS (radian).</param>
        public FurniturePlaceJig(FurnitureScene scene, double textHeight, double baseAngle)
        {
            _scene = scene ?? throw new ArgumentNullException(nameof(scene));
            _textHeight = textHeight > 0 ? textHeight : 250;
            _baseAngle = baseAngle;
            Options = new FurnitureSnapOptions();
            ReloadOptions();
        }

        public FurnitureSnapOptions Options { get; }

        public Furniture Item { get; private set; } = new Furniture();

        public ObjectId BlockId { get; private set; }

        public FurnitureBox Box { get; private set; }

        public FurnitureSpot? Spot { get; private set; }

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

        /// <param name="model">Mẫu ba mặt của món; null = đồ dựng sẵn / block thường.</param>
        /// <param name="sameItem">Chỉ đổi cỡ (giữ mặt quay vào tường); món khác → lại quay lưng vào tường.</param>
        public void SetItem(Furniture item, ObjectId blockId, FurnitureBox box, bool sameItem, FurnitureModel? model)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            BlockId = blockId;
            Box = box;
            CanResize = item.Source == FurnitureSource.Builtin || (model != null && !model.Fixed);
            if (!sameItem)
            {
                Options.WallTurn = 0;
            }

            Options.Bottom = item.Elevation;
            Options.Top = FurnitureSurroundings.Top(item);
            Options.Middle = item.Middle;
            double dash = _textHeight * 0.4, gap = _textHeight * 0.2;
            _dashes.Clear();
            List<Segment2>? outline = Outline(item, model, dash, gap);
            _showBlock = outline is null;
            if (outline != null)
            {
                _dashes.AddRange(outline);
            }
            else
            {
                _dashes.AddRange(Dashes.Split(
                    new[] { new Vector2(box.X0, box.Y0), new Vector2(box.X1, box.Y0), new Vector2(box.X1, box.Y1), new Vector2(box.X0, box.Y1) }, true, dash, gap));
            }

            Invalidate();
        }

        /// <summary>Hình mặt bằng của món thành nét đứt (toạ độ khối); block thường / hình quá nhiều nét → null.</summary>
        public static List<Segment2>? Outline(Furniture item, FurnitureModel? model, double dash, double gap)
        {
            IEnumerable<(IReadOnlyList<Vector2> Points, bool Closed)>? strokes = item.Source == FurnitureSource.Builtin
                ? FurnitureRules.Shape(item.Key, item.Width, item.Depth).Strokes()
                : model is null ? null : FurnitureModelRules.Strokes(model, FurnitureView.Plan, item.Width, item.Depth, item.Height);
            if (strokes is null)
            {
                return null;
            }

            var lines = new List<Segment2>();
            foreach ((IReadOnlyList<Vector2> points, bool closed) in strokes)
            {
                lines.AddRange(Dashes.Split(points, closed, dash, gap));
                if (lines.Count > MaxDashes)
                {
                    return null;
                }
            }

            return lines;
        }

        /// <summary>R: chỗ trống → xoay 90° (nhớ trên máy); đang áp tường → quay mặt kế tiếp vào tường.</summary>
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

        /// <summary>F: lật gương trái ↔ phải, chỗ chiếm giữ nguyên (nhớ trên máy).</summary>
        public void Flip()
        {
            InteriorRuntime.FurnitureMirrored = !InteriorRuntime.FurnitureMirrored;
            ReloadOptions();
        }

        public void Invalidate() => _dirty = true;

        /// <summary>Vừa đặt một món: thành vật bên cạnh của món kế.</summary>
        public void AddPlaced(FurniturePose pose) =>
            _scene.Add(new PlacedFurniture(Box.Corners(pose), new Vector2(Math.Cos(pose.Rotation), Math.Sin(pose.Rotation)), Options.Bottom, Options.Top));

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
            return Spot.PointAt((a + b) / 2, DimOffset).ToPoint3d();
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
            var options = new JigPromptPointOptions("\nBấm chỗ đặt đồ")
            {
                UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted | UserInputControls.GovernedByUCSDetect,
                AppendKeywordsToMessage = true,
            };
            options.Keywords.AddKey(KeyDistance, "K", "Khoảng cách");
            options.Keywords.AddKey(KeyRotate, "R", "Xoay");
            options.Keywords.AddKey(KeyFlip, "F", "Lật");
            options.Keywords.AddKey(KeySample, "S", "Lấy mẫu");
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
            Spot = FurniturePlacement.Solve(_scene, Box, Cursor, Options);
            _frontRoom = Item.Clear > 0 ? FurniturePlacement.FrontRoom(_scene, Box, Spot.Pose, Item.Clear, Options.Bottom, Options.Top) : 0;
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
            return cell == FurnitureCell.Lower ? (span.Lower, span.Start) : cell == FurnitureCell.Upper ? (span.End, span.Upper) : (span.Start, span.End);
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
            if (Item.Clear <= 0)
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
