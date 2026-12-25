using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionBodyTests
    {
        /// <summary>Ô cửa trong tường lõi 200, vữa 15 + 20, chân ở x = −15.</summary>
        private static readonly List<Vector2> InWall = SectionShapes.Rect(-15, 220, 900, 2300);

        private static SectionPart Opening(string symbol = DoorSymbol.Window, string view = DrawViews.Section, DoorSample? sample = null) => new SectionPart
        {
            Kind = SectionHoleKinds.Opening,
            View = view,
            Width = 1200,
            Height = 1400,
            Hole = new SectionHole
            {
                Sill = 900, Symbol = symbol, Depth = 235, Sample = sample, SampleCode = sample is null ? null : "S1",
                Bed = view == DrawViews.Section ? new SectionBed { Core0 = 15, Core1 = 215, Coat = 20, Below = 900, Above = 1300 } : null,
            },
        };

        /// <summary>Mẫu: khung bao + một thanh ngang lệch về phía mở (hoặc phía bản lề) để thấy được chiều.</summary>
        private static DoorSample Sample(string view, double width, double height, double bar = 40)
        {
            DoorSampleShape Rect(double x0, double x1, double y0, double y1) =>
                DoorSampleShape.Curve(SectionShapes.Rect(x0, x1, y0, y1).Select(p => new BulgePoint(p, 0)), closed: true);
            DoorSample sample = DoorSamples.Normalize(view, new[] { Rect(0, width, 0, height), Rect(0, bar, 0, height) })!;
            (sample.ForWidth, sample.ForHeight) = (view == DoorViewKind.Section ? 0 : width, height);
            return sample;
        }

        private static DoorType Type(string id, DoorSample? section = null, DoorSample? elevation = null, string? placement = null, double width = 1200) => new DoorType
        {
            Id = id, Code = id.ToUpperInvariant(), Symbol = DoorSymbol.Window, Width = width, Height = 1400, SillHeight = 900,
            Style = new OpeningStyle { Samples = new[] { section, elevation }.OfType<DoorSample>().ToList(), DepthPlacement = placement ?? string.Empty },
        };

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static void Near(double expected, double actual) => Assert.True(Math.Abs(expected - actual) < 1e-6, $"cần {expected}, có {actual}");

        private static void SameShape(IReadOnlyList<Vector2> expected, IReadOnlyList<Vector2> actual) =>
            Assert.True(SectionShapes.Same(expected, actual, 1e-6), string.Join(" ", actual.Select(p => p.ToString())));

        private static (double, double, double, double) Box(IEnumerable<Vector2> points)
        {
            List<Vector2> all = points.ToList();
            return (Math.Round(all.Min(p => p.X), 3), Math.Round(all.Max(p => p.X), 3), Math.Round(all.Min(p => p.Y), 3), Math.Round(all.Max(p => p.Y), 3));
        }

        private static (double, double, double, double) World(SectionBody body) => Box(body.Lines().SelectMany(l => body.Pose.Map(l.Points)));

        // ---------- Hình mặc định ----------
        [Fact]
        public void Window_WithoutASample_IsFrameAndGlass_InTheMiddleOfTheCore()
        {
            SectionBody body = SectionBody.Of(Opening(), InWall)!;
            Assert.Equal((DoorViewKind.Section, 60, 1400, 85), (body.View, body.Width, body.Height, body.Offset));
            Assert.Equal(P(70, 900), body.Pose.Origin);
            Assert.Equal((70, 130, 900, 2300), World(body));
            Assert.Equal(new[] { true, false }, body.Lines().Select(l => l.Closed)); // khung, kính
            Assert.Equal(OpeningObjects.BlockPrefix + "CUASO_MC_60x1400", body.DefaultName);
        }

        [Fact]
        public void Door_WithoutASample_IsHeadAndLeaf()
        {
            SectionPart door = Opening(DoorSymbol.Door1);
            SectionBody body = SectionBody.Of(door, SectionShapes.Rect(-15, 220, 0, 2200))!;
            Assert.Equal((50, 150, 10, 2200), World(body)); // khuôn 100, cánh hở sàn 10
            Assert.Equal((30, 70, 10, 2150), Box(body.Lines().OrderByDescending(l => l.Points.Max(p => p.Y) - l.Points.Min(p => p.Y)).First().Points)); // cánh 40 giữa khuôn
            Assert.Equal(OpeningObjects.BlockPrefix + "CUADI_MC_100x2200", body.DefaultName);
        }

        [Fact]
        public void NothingStandsInAHole_ANiche_OrAnElevationWithoutASample()
        {
            Assert.Null(SectionBody.Of(Opening(DoorSymbol.Hole), InWall));
            Assert.Null(SectionBody.Of(Opening(view: DrawViews.Elevation), InWall));
            Assert.Null(SectionBody.Of(new SectionPart { Kind = SectionHoleKinds.Niche, Hole = new SectionHole { Depth = 100 } }, InWall));
            Assert.Null(SectionBody.Of(Opening(), new List<Vector2> { P(0, 0), P(1, 0) }));
            Assert.Empty(SectionBody.Of(Opening(sample: SectionBody.Stub(Sample(DoorViewKind.Section, 60, 1400))), InWall)!.Lines()); // mẫu còn cỡ, mất nét: chỗ đứng vẫn đúng
        }

        [Theory]
        [InlineData(-1, -15, 220)]
        [InlineData(0, 70, 130)] // giữa lõi: đổi phía mở thì thân vẫn đúng chỗ đó
        [InlineData(1, 160, 45)]
        public void Align_PutsTheBodyAtOneFace_OrTheMiddle(int align, double x, double flipped)
        {
            SectionPart part = Opening();
            part.Align = align;
            Near(x, SectionBody.Of(part, InWall)!.Pose.Origin.X);
            Near(flipped, SectionBody.Of(Mirrored(part), SectionHoles.Flip(InWall))!.Pose.Origin.X);
        }

        /// <summary>Nền tường tính từ mặt kia (cửa đổi phía).</summary>
        private static SectionPart Mirrored(SectionPart part)
        {
            SectionPart copy = part.Clone();
            (copy.Hole!.Bed!.Core0, copy.Hole.Bed.Core1) = (235 - part.Hole!.Bed!.Core1, 235 - part.Hole.Bed.Core0);
            return copy;
        }

        // ---------- Mẫu của kiểu cửa ----------
        [Theory]
        [InlineData(-1, 0)]
        [InlineData(0, 67.5)]
        [InlineData(1, 135)]
        public void Sample_StandsInTheWall_LikeTheDeployedSection(int align, double offset)
        {
            SectionPart part = Opening(sample: Sample(DoorViewKind.Section, 100, 1200));
            part.Align = align;
            SectionBody body = SectionBody.Of(part, InWall)!;
            Assert.Equal((100, 1400, offset), (body.Width, body.Height, body.Offset));
            Assert.Equal((-15 + offset, 85 + offset, 900, 2300), World(body)); // cao giãn theo ô, sâu giữ như mẫu
        }

        [Fact]
        public void Sample_AFewMillimetresOffTheWall_FitsItExactly()
        {
            Assert.Equal((235, 0), (SectionBody.Of(Opening(sample: Sample(DoorViewKind.Section, 232, 1400)), InWall)!.Width, SectionBody.Of(Opening(sample: Sample(DoorViewKind.Section, 232, 1400)), InWall)!.Offset));
            Assert.Equal(300, SectionBody.Of(Opening(sample: Sample(DoorViewKind.Section, 300, 1400)), InWall)!.Width);
        }

        [Fact]
        public void Sample_OfTheOtherView_IsNotUsed()
        {
            Assert.Null(SectionBody.Of(Opening(sample: Sample(DoorViewKind.Elevation, 1200, 1400)), InWall)!.Sample);
            Assert.Null(SectionBody.Of(Opening(view: DrawViews.Elevation, sample: Sample(DoorViewKind.Section, 100, 1400)), InWall));
        }

        [Fact]
        public void Elevation_Sample_FillsTheOpening_AndTurnsWithTheOutline()
        {
            SectionPart part = Opening(view: DrawViews.Elevation, sample: Sample(DoorViewKind.Elevation, 900, 1200, bar: 100));
            List<Vector2> outline = SectionShapes.Rect(1000, 2200, 900, 2300);
            SectionBody body = SectionBody.Of(part, outline)!, turned = SectionBody.Of(part, SectionHoles.Flip(outline))!;
            Assert.Equal((1200, 1400, 1), (body.Width, body.Height, body.Pose.ScaleX));
            Assert.Equal((1000, 1100, 900, 2300), Box(body.Pose.Map(body.Lines()[1].Points)));
            Assert.Equal((2100, 2200, 900, 2300), Box(turned.Pose.Map(turned.Lines()[1].Points)));
            Assert.Equal(-1, turned.Pose.ScaleX);
            Near(0, turned.Pose.Rotation);
        }

        // ---------- Thế đứng ----------
        [Theory]
        [InlineData(0, 1, false)]
        [InlineData(0.7, 1, false)]
        [InlineData(-2.3, 2, true)]
        [InlineData(Math.PI, 0.5, true)]
        public void Pose_ReadsBackAsABlockReference(double angle, double scale, bool mirrored)
        {
            var x = P(Math.Cos(angle), Math.Sin(angle)) * (mirrored ? -scale : scale);
            var y = P(-Math.Sin(angle), Math.Cos(angle)) * scale;
            var pose = new SectionPose(P(100, -40), x, y);
            Near(0, Math.Sin(pose.Rotation - angle));
            Near(1, Math.Cos(pose.Rotation - angle));
            Near(mirrored ? -scale : scale, pose.ScaleX);
            Near(scale, pose.ScaleY);
            Assert.True(pose.IsSame(SectionPose.Of(pose.Points())));
            var flipped = new SectionPose(pose.Origin, -pose.X, pose.Y);
            Assert.False(pose.IsSame(flipped));
            Assert.True(pose.IsSameSpot(flipped));
            Assert.False(pose.IsSameSpot(new SectionPose(P(101, -40), x, y)));
            Assert.Null(SectionPose.Of(new List<Vector2> { P(0, 0), P(0, 0), P(0, 1) }));
        }

        // ---------- Dời riêng thân cửa ----------
        private static SectionPose Moved(SectionPose pose, Func<Vector2, Vector2> move) => SectionPose.Of(pose.Points().Select(move).ToList())!;

        [Fact]
        public void Follow_AlongTheWall_TakesTheWholeOpeningAlong()
        {
            SectionPart part = Opening();
            SectionPose was = SectionBody.Of(part, InWall)!.Pose;
            (SectionPart after, List<Vector2> outline) = SectionBody.Follow(part, InWall, was, Moved(was, p => p + P(0, 300)))!.Value;
            SameShape(SectionShapes.Rect(-15, 220, 1200, 2600), outline);
            Assert.Null(after.Hole!.Offset);
            Assert.NotSame(part, after);
        }

        /// <summary>Dời ngang trong bề dày tường: ô đứng yên, thân nhớ chỗ mới; trả về chỗ cũ thì quên.</summary>
        [Fact]
        public void Follow_AcrossTheWall_MovesOnlyTheBody()
        {
            SectionPart part = Opening();
            SectionPose was = SectionBody.Of(part, InWall)!.Pose;
            (SectionPart after, List<Vector2> outline) = SectionBody.Follow(part, InWall, was, Moved(was, p => p + P(40, 0)))!.Value;
            SameShape(InWall, outline);
            Assert.Equal(125, after.Hole!.Offset);
            SectionPose now = SectionBody.Of(after, outline)!.Pose;
            Assert.Equal(P(110, 900), now.Origin);
            (SectionPart back, List<Vector2> _) = SectionBody.Follow(after, outline, now, was)!.Value;
            Assert.Null(back.Hole!.Offset);
        }

        /// <summary>Ra khỏi tường, bị xoay: thân đứng đúng chỗ vừa thả (vữa hai mặt 15 | 20 không còn nên nét bao xê 2,5 cho cân), chứ không phải ngược lại.</summary>
        [Fact]
        public void Follow_OutOfTheWall_TurnedOrResized_LeavesTheBodyWhereItWasDropped()
        {
            SectionPart part = Opening();
            SectionPose was = SectionBody.Of(part, InWall)!.Pose;
            Vector2 Turn(Vector2 p) => P(-p.Y, p.X);
            foreach (Func<Vector2, Vector2> move in new Func<Vector2, Vector2>[] { p => p + P(3000, 0), Turn })
            {
                (SectionPart after, List<Vector2> outline) = SectionBody.Follow(part, InWall, was, Moved(was, move))!.Value;
                SameShape(SectionShapes.Rect(-17.5, 217.5, 900, 2300).Select(move).ToList(), outline);
                after.Hole!.Bed = null; // chỗ mới không có tường
                Assert.True(SectionBody.Of(after, outline)!.Pose.IsSame(Moved(was, move)));
            }

            // Phóng to thân đang đứng ngoài tường: cao ô theo, bề dày thân giữ nên tim phải đứng yên.
            part.Hole!.Bed = null;
            was = SectionBody.Of(part, InWall)!.Pose;
            (SectionPart big, List<Vector2> tall) = SectionBody.Follow(part, InWall, was, Moved(was, p => P(102.5, 900) + ((p - P(102.5, 900)) * 1.2)))!.Value;
            Assert.Equal((72.5, 132.5, 900, 2580), World(SectionBody.Of(big, tall)!));

            // SCALE 1,5 quanh gốc thân: cao ô theo, bề dày là của tường.
            part = Opening();
            was = SectionBody.Of(part, InWall)!.Pose;
            SameShape(SectionShapes.Rect(-15, 220, 900, 3000), SectionBody.Follow(part, InWall, was, Moved(was, p => was.Origin + ((p - was.Origin) * 1.5)))!.Value.Outline);
        }

        /// <summary>MIRROR quanh tim của chính nó: phía cửa mở sang mặt kia, ô không xê dịch.</summary>
        [Fact]
        public void Follow_MirroredInPlace_OpensToTheOtherSide()
        {
            SectionPart part = Opening(sample: Sample(DoorViewKind.Section, 100, 1400));
            part.Align = -1;
            SectionPose was = SectionBody.Of(part, InWall)!.Pose;
            (SectionPart after, List<Vector2> outline) = SectionBody.Follow(part, InWall, was, Moved(was, p => P(205 - p.X, p.Y)))!.Value;
            SameShape(SectionHoles.Flip(InWall), outline);
            Assert.Null(after.Hole!.Offset); // vẫn sát phía mở, chỉ là phía mở đã đổi
        }

        [Fact]
        public void Follow_InElevation_KeepsWidthAndHeight()
        {
            SectionPart part = Opening(view: DrawViews.Elevation, sample: Sample(DoorViewKind.Elevation, 1200, 1400));
            List<Vector2> outline = SectionShapes.Rect(1000, 2200, 900, 2300);
            SectionPose was = SectionBody.Of(part, outline)!.Pose;
            SameShape(SectionShapes.Rect(1500, 2700, 900, 2300), SectionBody.Follow(part, outline, was, Moved(was, p => p + P(500, 0)))!.Value.Outline);
            SameShape(SectionShapes.Rect(1000, 3400, 900, 2300), SectionBody.Follow(part, outline, was, Moved(was, p => P(1000 + ((p.X - 1000) * 2), p.Y)))!.Value.Outline);
            SameShape(SectionHoles.Flip(outline), SectionBody.Follow(part, outline, was, Moved(was, p => P(3200 - p.X, p.Y)))!.Value.Outline);
            Assert.Null(SectionBody.Follow(Opening(DoorSymbol.Hole), InWall, was, was));
        }

        /// <summary>Thân của mẫu cũ đang đứng trên bản vẽ (chưa vẽ lại theo mẫu mới): vẫn suy ra đúng chỗ ô.</summary>
        [Fact]
        public void Follow_CountsFromWhereTheToolPutTheBlock()
        {
            SectionPart part = Opening();
            var was = new SectionPose(P(500, 500), P(1, 0), P(0, 1));
            SameShape(SectionShapes.Rect(-15, 220, 1000, 2400), SectionBody.Follow(part, InWall, was, Moved(was, p => p + P(0, 100)))!.Value.Outline);
        }

        // ---------- Dữ liệu ----------
        [Fact]
        public void Clone_SharesTheSample_SlimDropsItsLines()
        {
            DoorSample sample = Sample(DoorViewKind.Section, 100, 1400);
            SectionPart part = Opening(sample: sample), copy = part.Clone(), slim = part.Slim();
            Assert.Same(sample, copy.Hole!.Sample);
            Assert.Same(sample, part.Hole!.Sample);
            Assert.Equal("S1", copy.Hole.SampleCode);
            Assert.NotSame(part.Hole.Bed, copy.Hole.Bed);
            Assert.Empty(slim.Hole!.Sample!.Shapes);
            Assert.Equal((100, 1400), (slim.Hole.Sample.Width, slim.Hole.Sample.Height));
            Assert.Equal(SectionBody.Of(part, InWall)!.Pose.Points(), SectionBody.Of(slim, InWall)!.Pose.Points());
            Assert.True(JsonCodec.Serialize(slim).Length < 900);

            SectionPart stored = SectionPartStorage.Serializer.Unwrap(SectionPartStorage.Serializer.Wrap(part));
            Assert.Equal(SectionBody.Print(sample), SectionBody.Print(stored.Hole!.Sample));
            Assert.Null(JsonCodec.Deserialize<SectionPart>("{\"kind\":\"opening\",\"hole\":{\"model\":\"S1\"}}").Hole!.SampleCode);
        }

        [Fact]
        public void Print_TellsSamplesApart()
        {
            Assert.Equal(string.Empty, SectionBody.Print(null));
            Assert.Equal(SectionBody.Print(Sample(DoorViewKind.Section, 100, 1400)), SectionBody.Print(Sample(DoorViewKind.Section, 100, 1400)));
            Assert.NotEqual(SectionBody.Print(Sample(DoorViewKind.Section, 100, 1400)), SectionBody.Print(Sample(DoorViewKind.Section, 100, 1400, bar: 41)));
        }

        // ---------- Kiểu cửa ----------
        [Fact]
        public void NewDoor_TakesTheSampleOfItsType_ForTheViewItIsDrawnIn()
        {
            DoorSample section = Sample(DoorViewKind.Section, 100, 1400), elevation = Sample(DoorViewKind.Elevation, 1200, 1400);
            SectionType type = SectionType.Of(Type("s1", section, elevation, DoorDepthPlacement.Other), null), plain = SectionType.Of(Type("s2", placement: DoorDepthPlacement.Other), null);
            SectionPart cut = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, type, 50), face = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Elevation, type, 50);
            Assert.Same(section, cut.Hole!.Sample);
            Assert.Same(elevation, face.Hole!.Sample);
            Assert.Equal(("S1", 1, 0), (cut.Hole.SampleCode, cut.Align, face.Align)); // mặt đứng: canh theo điểm bấm, không phải bề dày tường
            SectionPart without = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, plain, 50);
            Assert.Null(without.Hole!.Sample);
            Assert.Null(without.Hole.SampleCode);
            Assert.Equal(0, without.Align); // chưa có mẫu: giữa tường như hình triển khai
        }

        /// <summary>Đổi kiểu: hình theo kiểu mới, chỗ đứng trong tường người dùng đã chọn thì giữ.</summary>
        [Fact]
        public void ChangingTheType_ChangesThePicture_KeepsTheChosenPlace()
        {
            var types = new List<SectionType>
            {
                SectionType.Of(Type("s1", Sample(DoorViewKind.Section, 100, 1400), placement: DoorDepthPlacement.Open), null),
                SectionType.Of(Type("s2", Sample(DoorViewKind.Section, 120, 1400), placement: DoorDepthPlacement.Center, width: 1800), null),
                SectionType.Of(Type("s3", width: 1500), null),
            };
            SectionPart part = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, types[0], 50);
            Assert.Equal(-1, part.Align);
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "s2" }, types);
            Assert.Equal((0, 120, "S2"), (part.Align, part.Hole!.Sample!.Width, part.Hole.SampleCode));
            part.Hole.Offset = 33;
            SectionPartEdits.Apply(part, new SectionPartPatch { WallSide = 1 }, types);
            Assert.Equal((1, (double?)null), (part.Align, part.Hole.Offset));
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "s1" }, types);
            Assert.Equal((1, 100), (part.Align, part.Hole.Sample!.Width));
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "s3" }, types);
            Assert.Null(part.Hole.Sample);
        }

        /// <summary>Icon "sát mặt trái" là mặt trái ĐANG THẤY trên bản vẽ, cửa mở về phía nào cũng vậy; "canh mép" của mặt đứng không đụng thân cửa mặt cắt và ngược lại.</summary>
        [Theory]
        [InlineData(true, -1, 0)]
        [InlineData(false, -1, 0)]
        [InlineData(true, 1, 135)]
        [InlineData(false, 1, 135)]
        public void WallSide_IsTheSideSeenOnTheDrawing(bool mouthLeft, int side, double left)
        {
            SectionPart part = Opening(sample: Sample(DoorViewKind.Section, 100, 1400));
            (part.Align, part.Hole!.Offset) = (0, 42);
            List<Vector2> outline = mouthLeft ? SectionShapes.Rect(0, 235, 0, 1400) : SectionHoles.Flip(SectionShapes.Rect(0, 235, 0, 1400));
            Assert.Equal(mouthLeft, SectionFrame.Of(outline)!.FacesRight);
            SectionPartEdits.Apply(part, new SectionPartPatch { WallSide = side }, null, mouthLeft);
            (double x0, double x1, double _, double _) = Box(SectionBody.Of(part, outline)!.Pose.Map(new[] { P(0, 0), P(100, 1400) }));
            Assert.Equal((left, left + 100), (x0, x1));

            int align = part.Align;
            SectionPartEdits.Apply(part, new SectionPartPatch { Align = 0 }, null);
            Assert.Equal(align, part.Align);
            SectionPart face = Opening(view: DrawViews.Elevation);
            SectionPartEdits.Apply(face, new SectionPartPatch { WallSide = side }, null, mouthLeft);
            Assert.Equal(0, face.Align);
        }

        /// <summary>Cửa mặt đứng đã lật: gõ rộng, đổi cách canh vẫn theo mép trái / phải đang thấy.</summary>
        [Fact]
        public void FlippedElevationDoor_StillAlignsToTheEdgeSeenOnTheDrawing()
        {
            SectionPart before = Opening(view: DrawViews.Elevation, sample: Sample(DoorViewKind.Elevation, 1200, 1400)), after = before.Clone();
            List<Vector2> flipped = SectionHoles.Flip(SectionShapes.Rect(0, 1200, 0, 1400));
            before.Align = after.Align = -1;
            after.Width = 1800;
            SameShape(SectionHoles.Flip(SectionShapes.Rect(0, 1800, 0, 1400)), SectionPartEdits.Outline(before, after, flipped)!);
            (after.Width, after.Align) = (1200, 1); // mép trái đang ở 0 → mép phải về 0
            SameShape(SectionHoles.Flip(SectionShapes.Rect(-1200, 0, 0, 1400)), SectionPartEdits.Outline(before, after, flipped)!);
            SameShape(SectionShapes.Rect(-1200, 0, 0, 1400), SectionPartEdits.Outline(before, after, flipped, flip: true)!);
        }

        [Fact]
        public void PlaceAndFlip_AreOfferedOnlyWhereTheyShow()
        {
            DoorSample cut = Sample(DoorViewKind.Section, 100, 1400), seen = Sample(DoorViewKind.Elevation, 1200, 1400);
            (bool, bool) Can(SectionPart part) => (SectionHoles.CanPlace(part), SectionHoles.CanFlip(part));
            Assert.Equal((true, false), Can(Opening()));
            Assert.Equal((true, true), Can(Opening(sample: cut)));
            Assert.Equal((false, false), Can(Opening(DoorSymbol.Hole)));
            Assert.Equal((false, false), Can(Opening(view: DrawViews.Elevation)));
            Assert.Equal((false, true), Can(Opening(view: DrawViews.Elevation, sample: seen)));
            SectionPart off = Opening(sample: cut);
            off.Hole!.SetOff(SectionHoles.Body, true);
            Assert.Equal((false, false), Can(off));
            Assert.Equal((false, true), Can(new SectionPart { Kind = SectionHoleKinds.Niche, Hole = new SectionHole { Depth = 100 } }));
            Assert.Equal((false, false), Can(new SectionPart { Kind = SectionHoleKinds.Niche, View = DrawViews.Elevation, Hole = new SectionHole() }));
            Assert.Equal((false, false), Can(new SectionPart()));
        }

        /// <summary>Hai kiểu cùng cỡ khác hình: kéo cửa S1 rộng bằng S2 không biến thành S2, cỡ trở lại thì về đúng S1.</summary>
        [Fact]
        public void Match_DoesNotSwapThePicture()
        {
            DoorSample a = Sample(DoorViewKind.Elevation, 1200, 1400), b = Sample(DoorViewKind.Elevation, 1800, 1400);
            var types = new List<SectionType> { SectionType.Of(Type("s1", elevation: a), null), SectionType.Of(Type("s2", elevation: b, width: 1800), null) };
            SectionPart part = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Elevation, types[0], 50);
            SectionPartEdits.Apply(part, new SectionPartPatch { Width = 1800 }, types);
            Assert.Equal(string.Empty, part.TypeId);
            Assert.Same(a, part.Hole!.Sample);
            Assert.Equal("S1", part.Hole.SampleCode);
            SectionPartEdits.Apply(part, new SectionPartPatch { Width = 1200 }, types);
            Assert.Equal("s1", part.TypeId);
        }

        [Fact]
        public void UseSample_UpdatesDoorsAlreadyDrawn_WithoutTouchingTheirSizes()
        {
            SectionType old = SectionType.Of(Type("s1"), null), next = SectionType.Of(Type("s1", Sample(DoorViewKind.Section, 100, 1400), placement: DoorDepthPlacement.Open), null);
            SectionPart part = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, old, 50), placed = part.Clone();
            (part.Height, placed.Align) = (1650, 1);
            Assert.True(SectionPartEdits.UseSample(part, next, old.Place));
            Assert.Equal((1650, -1, "S1"), (part.Height, part.Align, part.Hole!.SampleCode));
            Assert.False(SectionPartEdits.UseSample(part, next, next.Place));
            Assert.True(SectionPartEdits.UseSample(placed, next, old.Place));
            Assert.Equal(1, placed.Align); // người dùng đã canh riêng
            Assert.True(SectionPartEdits.UseSample(part, old, next.Place));
            Assert.Null(part.Hole.Sample);
            Assert.Null(part.Hole.SampleCode);
            Assert.False(SectionPartEdits.UseSample(new SectionPart(), next, 0));
        }

        /// <summary>Sửa mẫu của cửa vẽ rời (không theo kiểu nào): chỉ cửa cùng mặt chiếu, chỉ khi mẫu thật sự khác.</summary>
        [Fact]
        public void UseSample_OfALooseDoor_OnlyOnItsOwnView()
        {
            DoorSample cut = Sample(DoorViewKind.Section, 100, 1400), front = Sample(DoorViewKind.Elevation, 1200, 1400);
            SectionPart part = Opening(sample: Sample(DoorViewKind.Section, 60, 1400));
            Assert.False(SectionPartEdits.UseSample(part, DoorViewKind.Elevation, front));
            Assert.False(SectionPartEdits.UseSample(part, DoorViewKind.Elevation, cut));
            Assert.True(SectionPartEdits.UseSample(part, DoorViewKind.Section, cut));
            Assert.Same(cut, part.Hole!.Sample);
            Assert.False(SectionPartEdits.UseSample(part, DoorViewKind.Section, Sample(DoorViewKind.Section, 100, 1400))); // y nguyên nét
            Assert.True(SectionPartEdits.UseSample(Opening(view: DrawViews.Elevation, sample: Sample(DoorViewKind.Elevation, 900, 1400)), DoorViewKind.Elevation, front));
            Assert.False(SectionPartEdits.UseSample(new SectionPart(), DoorViewKind.Section, cut));
        }

        /// <summary>Máy chỉ nhớ lựa chọn; nét mẫu lúc nào cũng lấy từ kiểu của bản vẽ đang mở.</summary>
        [Fact]
        public void Setup_RemembersChoices_NotSampleLines()
        {
            var types = new List<SectionType> { SectionType.Of(Type("s1", Sample(DoorViewKind.Section, 100, 1400), placement: DoorDepthPlacement.Open), null) };
            SectionSetup Again(SectionSetup from, List<SectionType> now) => SectionSetup.Start(JsonCodec.Deserialize<SectionSetup>(JsonCodec.Serialize(from.Slim())), SectionHoleKinds.Opening, DrawViews.Section, now, "s1", 50);
            SectionSetup setup = SectionSetup.Start(null, SectionHoleKinds.Opening, DrawViews.Section, types, "s1", 50);
            setup.Apply(new SectionPartPatch { WallSide = -1 }, types, mouthLeft: false);
            Assert.Empty(setup.Slim().Part.Hole!.Sample!.Shapes);

            SectionSetup again = Again(setup, types);
            Assert.Same(types[0].SampleOf(DrawViews.Section), again.Part.Hole!.Sample);
            Assert.Equal((1, "s1"), (again.Part.Align, again.Part.TypeId));

            var edited = new List<SectionType> { SectionType.Of(Type("s1", Sample(DoorViewKind.Section, 140, 1400), placement: DoorDepthPlacement.Open), null) };
            Assert.Equal((-1, 140), (Again(setup, edited).Part.Align, Again(setup, edited).Part.Hole!.Sample!.Width)); // vừa quét mẫu mới: đứng như kiểu
            var none = new List<SectionType> { SectionType.Of(Type("s1"), null) };
            Assert.Equal(0, Again(setup, none).Part.Align);
            Assert.Null(Again(setup, none).Part.Hole!.Sample);
        }

        // ---------- Hình trên bảng nhỏ ----------
        [Fact]
        public void Figure_ShowsTheRealSample_OnItsSide()
        {
            SectionPart part = Opening(sample: Sample(DoorViewKind.Section, 100, 1400));
            part.Align = -1;
            List<Vector2> Bar(Figure figure) => figure.Shapes.Where(s => s.Tone == FigureTone.Layer && s.Points.Count == 4).Select(s => s.Points.ToList()).OrderBy(p => p.Max(q => q.X) - p.Min(q => q.X)).First();
            Figure left = SectionFigures.Of(part, string.Empty, 0, mouthLeft: true), right = SectionFigures.Of(part, string.Empty, 0);
            Assert.True(Bar(left).Max(p => p.X) < 0 && Bar(right).Min(p => p.X) > 0);
            Near(Bar(left).Min(p => p.X), -Bar(right).Max(p => p.X));

            int all = left.Shapes.Count;
            part.Hole!.SetOff(SectionHoles.Body, true);
            Figure off = SectionFigures.Of(part, string.Empty, 0, mouthLeft: true);
            Assert.Equal(all, off.Shapes.Count);
            Assert.True(off.Shapes.Count(s => s.Tone == FigureTone.Ghost) > left.Shapes.Count(s => s.Tone == FigureTone.Ghost));

            SectionPart face = Opening(view: DrawViews.Elevation, sample: Sample(DoorViewKind.Elevation, 1200, 1400, bar: 100));
            FigureShape main = SectionFigures.Of(face, string.Empty, 0, mouthLeft: true).Shapes.Single(s => s.Tone == FigureTone.Main);
            Near(main.Points.Min(p => p.X), Bar(SectionFigures.Of(face, string.Empty, 0, mouthLeft: true)).Min(p => p.X));
            Near(main.Points.Max(p => p.X), Bar(SectionFigures.Of(face, string.Empty, 0)).Max(p => p.X));
        }
    }
}
