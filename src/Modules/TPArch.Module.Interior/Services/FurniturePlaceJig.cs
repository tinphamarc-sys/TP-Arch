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

        private const short ShapeColor = TransientPreview.TentativeColor; // cam — khác nét thật
        private const short DimColor = 2;        // vàng
        private const short ActiveDimColor = 30; // cam — dim đang gõ số
        private const short TightColor = 1;      // đỏ — chỗ trống hẹp hơn món (vẫn đặt được)
        private const short AlignColor = 5;      // xanh — nét dóng thẳng tâm

        private readonly FurnitureScene _scene;
        private readonly double _textHeight;
        private readonly double _baseAngle;
        private readonly JigBlock _block = new JigBlock();
        private readonly List<Segment2> _dashes = new List<Segment2>(); // hình tạm theo toạ độ khối (tính một lần mỗi món)
        private Point3d _cursor = new Point3d(double.NaN, double.NaN, 0);
        private bool _dirty = true;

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

        public Vector2 Cursor => _cursor.ToVector2();

        /// <summary>Đồ dựng sẵn đổi được cỡ; block giữ cỡ thật.</summary>
        public bool CanResize => Item.Source == FurnitureSource.Builtin;

        /// <summary>Đọc lại lựa chọn nhớ trên máy (áp tường, bước kéo, xoay chỗ trống, lật).</summary>
        public void ReloadOptions()
        {
            Options.SnapToWall = InteriorRuntime.FurnitureSnap;
            Options.Step = InteriorRuntime.FurnitureStep;
            Options.FreeRotation = _baseAngle + (InteriorRuntime.FurnitureTurn * Math.PI / 2);
            Options.Mirrored = InteriorRuntime.FurnitureMirrored;
            Invalidate();
        }

        /// <param name="sameItem">Chỉ đổi cỡ (giữ mặt quay vào tường); món khác → lại quay lưng vào tường.</param>
        public void SetItem(Furniture item, ObjectId blockId, FurnitureBox box, bool sameItem)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            BlockId = blockId;
            Box = box;
            if (!sameItem)
            {
                Options.WallTurn = 0;
            }

            double dash = _textHeight * 0.4, gap = _textHeight * 0.2;
            _dashes.Clear();
            if (item.Source == FurnitureSource.Builtin)
            {
                FurnitureShape shape = FurnitureRules.Shape(item.Key, item.Width, item.Depth);
                foreach (Segment2 line in shape.Lines)
                {
                    _dashes.AddRange(Dashes.Split(new[] { line.Start, line.End }, false, dash, gap));
                }

                foreach ((Vector2 center, double radius) in shape.Circles)
                {
                    _dashes.AddRange(Dashes.Split(
                        Enumerable.Range(0, 24).Select(i => center + (new Vector2(Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12)) * radius)).ToList(), true, dash, gap));
                }
            }
            else
            {
                _dashes.AddRange(Dashes.Split(
                    new[] { new Vector2(box.X0, box.Y0), new Vector2(box.X1, box.Y0), new Vector2(box.X1, box.Y1), new Vector2(box.X0, box.Y1) }, true, dash, gap));
            }

            Invalidate();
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
            _scene.Add(new PlacedFurniture(Box.Corners(pose), new Vector2(Math.Cos(pose.Rotation), Math.Sin(pose.Rotation))));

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
            if (!CanResize && !BlockId.IsNull)
            {
                sketch.Block(FurnitureStore.Reference(BlockId, pose.Position.ToPoint3d(), pose.Rotation, pose.Mirrored));
                sketch.Color(ShapeColor);
            }

            foreach (Segment2 dash in _dashes)
            {
                sketch.Line(pose.Map(dash.Start).ToPoint3d(), pose.Map(dash.End).ToPoint3d());
            }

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
    }
}
