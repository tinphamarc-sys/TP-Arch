using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionPlacerTests
    {
        private static readonly SectionDrawOptions Options = new SectionDrawOptions { DefaultHeight = 3600 };
        private static readonly Vector2[] None = Array.Empty<Vector2>();

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static SectionPart Part(string kind, double width, double height = 0, string view = DrawViews.Section) =>
            new SectionPart { Kind = kind, Width = width, Height = height, View = view };

        /// <summary>Hai sàn dày 120: mặt sàn 0 và 3600.</summary>
        private static SectionScene TwoFloors()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 10000, -120, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 10000, 3480, 3600), true, SolidKinds.Slab);
            return scene;
        }

        private static void Box(SectionDraft? draft, double x0, double y0, double x1, double y1)
        {
            Assert.NotNull(draft);
            Assert.Equal(x0, draft!.Outline.Min(p => p.X), 6);
            Assert.Equal(y0, draft.Outline.Min(p => p.Y), 6);
            Assert.Equal(x1, draft.Outline.Max(p => p.X), 6);
            Assert.Equal(y1, draft.Outline.Max(p => p.Y), 6);
        }

        [Fact]
        public void EveryTool_HasItsWayOfClicking()
        {
            Assert.Equal(SectionGesture.Path, SectionPlacer.GestureOf(Part(SolidKinds.Slab, 120)));
            Assert.Equal(SectionGesture.Place, SectionPlacer.GestureOf(Part(SolidKinds.Beam, 200, 400)));
            Assert.Equal(SectionGesture.Run, SectionPlacer.GestureOf(new SectionPart { Kind = SolidKinds.Beam, Along = true }));
            Assert.Equal(SectionGesture.Place, SectionPlacer.GestureOf(Part(SolidKinds.Wall, 200)));
            Assert.Equal(SectionGesture.Run, SectionPlacer.GestureOf(Part(SolidKinds.Wall, 200, view: DrawViews.Elevation)));
            Assert.Equal(SectionGesture.Place, SectionPlacer.GestureOf(Part(SolidKinds.Column, 200, view: DrawViews.Elevation)));
        }

        // ---------- Tường, cột: một lần bấm là đầy ----------
        [Theory]
        [InlineData(1500)] // giữa phòng
        [InlineData(0)] // bắt vào mặt sàn
        [InlineData(-60)] // trong bề dày sàn dưới
        [InlineData(3480)] // bắt vào đáy sàn trên
        public void Wall_FillsFromFloorToTheSlabAbove(double y)
        {
            SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, y), TwoFloors());
            Box(draft, 2900, 0, 3100, 3480);
            Assert.True(draft!.OnFloor);
            Assert.True(draft.UnderCeiling);
            Assert.Equal(new[] { 1, 2 }, draft.Touches);
            Assert.Equal(3480, draft.Dims.Single(d => d.Key == SectionDim.Height).Value, 6);
        }

        [Fact]
        public void Wall_StopsUnderABeam()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(2900, 3100, 3200, 3480), true, SolidKinds.Beam);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 1000), scene), 2900, 0, 3100, 3200);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 3200), scene), 2900, 0, 3100, 3200); // bắt vào đáy dầm
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(6000, 1000), scene), 5900, 0, 6100, 3480);
        }

        [Fact]
        public void Wall_IgnoresOtherWallsAndFinishes()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(0, 10000, 0, 50), true); // lớp lát
            scene.AddShape(SectionShapes.Rect(2000, 4000, 900, 1100), true, SolidKinds.Wall);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 600), scene), 2900, 0, 3100, 3480);
        }

        [Fact]
        public void Wall_OnAnEmptyDrawing_StandsOnTheClick_WithTheDefaultHeight()
        {
            SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(100, 50), new SectionScene());
            Box(draft, 0, 50, 200, 3650);
            Assert.False(draft!.OnFloor);
            Assert.Empty(draft.Touches);
        }

        [Fact]
        public void Wall_WithOnlyAFloor_OrOnlyACeiling_UsesTheDefaultHeight()
        {
            var floor = new SectionScene();
            floor.AddShape(SectionShapes.Rect(0, 10000, -120, 0), true, SolidKinds.Slab);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 800), floor), 2900, 0, 3100, 3600);
            var ceiling = new SectionScene();
            ceiling.AddShape(SectionShapes.Rect(0, 10000, 3480, 3600), true, SolidKinds.Slab);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 800), ceiling), 2900, -120, 3100, 3480);
        }

        [Fact]
        public void Wall_WithATypedHeight_StandsOnTheFloor()
        {
            var options = new SectionDrawOptions { DefaultHeight = 3600, FixedHeight = 1200 };
            SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Wall, 100), options, None, P(3000, 2000), TwoFloors());
            Box(draft, 2950, 0, 3050, 1200);
            Assert.False(draft!.UnderCeiling);
        }

        [Fact]
        public void Wall_FitsBetweenPlainCadLines()
        {
            var scene = new SectionScene();
            scene.Add(new SectionEdge(new Segment2(P(0, 0), P(8000, 0)), 1));
            scene.Add(new SectionEdge(new Segment2(P(0, 60), P(8000, 60)), 2)); // nét hoàn thiện sát sàn
            scene.Add(new SectionEdge(new Segment2(P(0, 3300), P(8000, 3300)), 3));
            scene.Add(new SectionEdge(new Segment2(P(0, 20000), P(8000, 20000)), 4));
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 1500), scene), 2900, 60, 3100, 3300);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 0), scene), 2900, 0, 3100, 3300);
            Box(SectionPlacer.Build(Part(SolidKinds.Wall, 200), Options, None, P(3000, 4000), scene), 2900, 3300, 3100, 6900); // khung tên ở xa không phải trần
        }

        [Theory]
        [InlineData(-1, 3000, 3200)]
        [InlineData(0, 2900, 3100)]
        [InlineData(1, 2800, 3000)]
        public void Alignment_PutsTheClickOnTheEdgeOrTheMiddle(int align, double x0, double x1)
        {
            SectionPart part = Part(SolidKinds.Column, 200);
            part.Align = align;
            Box(SectionPlacer.Build(part, Options, None, P(3000, 1000), TwoFloors()), x0, 0, x1, 3480);
        }

        [Fact]
        public void Wall_InElevation_IsDrawnBetweenTwoClicks()
        {
            SectionPart part = Part(SolidKinds.Wall, 200, view: DrawViews.Elevation);
            Assert.Null(SectionPlacer.Build(part, Options, None, P(1000, 500), TwoFloors()));
            SectionDraft? draft = SectionPlacer.Build(part, Options, new[] { P(1000, 500) }, P(4000, 2000), TwoFloors());
            Box(draft, 1000, 0, 4000, 3480);
            Assert.Equal(3000, draft!.Dims.Single(d => d.Key == SectionDim.Length).Value, 6);
        }

        // ---------- Lớp vữa, dim hai bên ----------
        [Fact]
        public void SideGaps_AreMeasuredFromTheFinishedFace_AndTypingMovesTheWall()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(0, 200, 0, 3480), true, SolidKinds.Wall);
            SectionPart part = Part(SolidKinds.Wall, 200);
            part.SetLayer(SectionSides.Left, 15);
            part.SetLayer(SectionSides.Right, 15);
            Vector2 cursor = P(3000, 1000);
            SectionDraft draft = SectionPlacer.Build(part, Options, None, cursor, scene)!;
            Assert.Equal(2, draft.Layers.Count);
            SectionDim left = draft.Dims.Single(d => d.Key == SectionDim.Left);
            Assert.Equal(2900 - 15 - 200, left.Value, 6);
            Assert.Equal(1000, left.A.Y, 6);

            Vector2 moved = SectionPlacer.CursorFor(part, draft, SectionDim.Left, 3000, cursor, None)!.Value;
            SectionDraft placed = SectionPlacer.Build(part, Options, None, moved, scene)!;
            Assert.Equal(3000, placed.Dims.Single(d => d.Key == SectionDim.Left).Value, 6);
        }

        [Fact]
        public void TypingTheRightGap_MovesTheOtherWay()
        {
            SectionScene scene = TwoFloors();
            scene.AddShape(SectionShapes.Rect(8000, 8200, 0, 3480), true, SolidKinds.Column);
            SectionPart part = Part(SolidKinds.Column, 300);
            Vector2 cursor = P(3000, 1000);
            SectionDraft draft = SectionPlacer.Build(part, Options, None, cursor, scene)!;
            Vector2 moved = SectionPlacer.CursorFor(part, draft, SectionDim.Right, 3600, cursor, None)!.Value;
            Box(SectionPlacer.Build(part, Options, None, moved, scene), 4100, 0, 4400, 3480);
        }

        [Fact]
        public void TypingALength_SetsTheEnd_AlongTheCursorDirection()
        {
            SectionPart slab = Part(SolidKinds.Slab, 120);
            Vector2[] clicks = { P(0, 0) };
            SectionDraft draft = SectionPlacer.Build(slab, Options, clicks, P(300, 400), new SectionScene())!;
            Assert.True(P(600, 800).IsEqualTo(SectionPlacer.CursorFor(slab, draft, SectionDim.Length, 1000, P(300, 400), clicks)!.Value, 1e-6));

            SectionPart wall = Part(SolidKinds.Wall, 200, view: DrawViews.Elevation);
            draft = SectionPlacer.Build(wall, Options, clicks, P(-300, 400), new SectionScene())!;
            Assert.True(P(-2500, 0).IsEqualTo(SectionPlacer.CursorFor(wall, draft, SectionDim.Length, 2500, P(-300, 400), clicks)!.Value, 1e-6));
            Assert.Null(SectionPlacer.CursorFor(wall, draft, SectionDim.Height, 2500, P(-300, 400), clicks));
        }

        // ---------- Dầm ----------
        [Theory]
        [InlineData(1000)] // trong phòng, dưới sàn trên
        [InlineData(3480)] // bắt đáy sàn
        [InlineData(3550)] // trong bề dày sàn
        [InlineData(3600)] // bắt mặt sàn
        [InlineData(3700)] // rê lố lên trên một chút
        public void Beam_HangsUnderTheSlab_TopFlushWithTheFloor(double y)
        {
            SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Beam, 200, 400), Options, None, P(3000, y), TwoFloors());
            Box(draft, 2900, 3200, 3100, 3480);
            Assert.Equal(120, draft!.Cover, 6);
            Assert.Equal(new[] { 2 }, draft.Touches);
        }

        [Fact]
        public void Beam_HangsUnderTheSlabDrawnWithPlainLines()
        {
            var scene = new SectionScene();
            scene.Add(new SectionEdge(new Segment2(P(0, 3480), P(8000, 3480)), 1));
            scene.Add(new SectionEdge(new Segment2(P(0, 3600), P(8000, 3600)), 2));
            foreach (double y in new[] { 2500, 3480, 3540, 3600.0 })
            {
                SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Beam, 200, 400), Options, None, P(3000, y), scene);
                Box(draft, 2900, 3200, 3100, 3480);
                Assert.Empty(draft!.Touches);
            }
        }

        [Fact]
        public void Beam_WithoutASlab_HasItsTopOnTheClick()
        {
            SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Beam, 200, 400), Options, None, P(3000, 1000), new SectionScene());
            Box(draft, 2900, 600, 3100, 1000);
            Assert.Equal(0, draft!.Cover);
        }

        [Fact]
        public void ThinBeam_InsideTheSlab_KeepsItsFullHeight()
        {
            SectionDraft? draft = SectionPlacer.Build(Part(SolidKinds.Beam, 800, 120), Options, None, P(3000, 3550), TwoFloors());
            Box(draft, 2600, 3480, 3400, 3600);
            Assert.Equal(0, draft!.Cover);
        }

        [Fact]
        public void Beam_SeenAlong_RunsBetweenTwoClicks()
        {
            SectionPart part = Part(SolidKinds.Beam, 200, 400);
            part.Along = true;
            SectionDraft? draft = SectionPlacer.Build(part, Options, new[] { P(1000, 3500) }, P(5000, 2000), TwoFloors());
            Box(draft, 1000, 3200, 5000, 3480);
            Assert.Equal(4000, draft!.Dims.Single(d => d.Key == SectionDim.Length).Value, 6);
        }

        // ---------- Sàn ----------
        [Fact]
        public void Slab_FollowsTheClicks()
        {
            SectionPart part = Part(SolidKinds.Slab, 120);
            part.SetLayer(SectionSides.Top, 50);
            Assert.Null(SectionPlacer.Build(part, Options, None, P(0, 0), new SectionScene()));
            SectionDraft? draft = SectionPlacer.Build(part, Options, new[] { P(0, 0) }, P(5000, 0), new SectionScene());
            Box(draft, 0, -120, 5000, 0);
            Assert.Equal(50, draft!.Layers.Single().Points.Max(p => p.Y), 6);
            part.Align = 1;
            Box(SectionPlacer.Build(part, Options, new[] { P(0, 0) }, P(5000, 0), new SectionScene()), 0, 0, 5000, 120);
        }

        // ---------- Vẽ sàn sau ----------
        [Fact]
        public void LaterSlab_ShortensWhatReachesIntoIt()
        {
            List<Vector2> slab = SectionShapes.Rect(0, 10000, 3480, 3600);
            (List<Vector2> outline, double cover) = SectionPlacer.TrimUnder(SectionShapes.Rect(2900, 3100, 3200, 3600), slab)!.Value;
            Assert.Equal(SectionShapes.Rect(2900, 3100, 3200, 3480), outline);
            Assert.Equal(120, cover, 6);
            Assert.Null(SectionPlacer.TrimUnder(SectionShapes.Rect(2900, 3100, 0, 3480), slab)); // chỉ chạm đáy
            Assert.Null(SectionPlacer.TrimUnder(SectionShapes.Rect(2900, 3100, 0, 5000), slab)); // xuyên qua sàn: người dùng cố ý
            Assert.Null(SectionPlacer.TrimUnder(SectionShapes.Rect(9900, 10100, 0, 3600), slab)); // chỉ chạm một phần
        }

        [Fact]
        public void LaterSlab_LeavesTurnedShapesAlone()
        {
            var turned = new List<Vector2> { P(3000, 3000), P(3100, 3050), P(2900, 3550), P(2800, 3500) };
            Assert.Null(SectionPlacer.TrimUnder(turned, SectionShapes.Rect(0, 10000, 3480, 3600)));
        }

        private static SectionPart Hole(string kind, double width, double height, double sill, string view = DrawViews.Section, double depth = 100) => new SectionPart
        {
            Kind = kind, Width = width, Height = height, View = view, Hole = new SectionHole { Symbol = DoorSymbol.Window, Sill = sill, Depth = depth, LintelTop = 100, LintelBottom = 100 },
        };

        /// <summary>Tường 220 (vữa 15 + 15) ở x = 1000 giữa hai sàn.</summary>
        private static SectionScene WithWall()
        {
            SectionScene scene = TwoFloors();
            SectionPart wall = Part(SolidKinds.Wall, 190, 3480);
            wall.SetLayer(SectionSides.Left, 15);
            wall.SetLayer(SectionSides.Right, 15);
            List<Vector2> outline = SectionShapes.Rect(1000, 1190, 0, 3480);
            scene.Walls.Put(scene.AddShape(outline, true, SolidKinds.Wall), wall, outline);
            return scene;
        }

        /// <summary>Bấm chỗ nào trên tường cũng ra cửa nằm gọn trong tường, đáy đúng cao đáy của kiểu.</summary>
        [Theory]
        [InlineData(1095, 200)]
        [InlineData(990, 1500)]
        [InlineData(1250, 3300)]
        public void Window_SitsInTheWallUnderTheCursor(double x, double y)
        {
            var options = new SectionDrawOptions { Grab = 60 };
            SectionPart window = Hole(SectionHoleKinds.Opening, 1200, 1400, 900);
            SectionDraft draft = SectionPlacer.Build(window, options, None, P(x, y), WithWall())!;
            Box(draft, 985, 900, 1205, 2300);
            Assert.True(draft.InWall);
            Assert.False(draft.Loose);
            Assert.Equal(0, draft.Floor);
            Assert.Contains(draft.Bits, b => b.Key == SectionHoles.LintelTop);
            Assert.Contains(draft.Bits, b => b.Key == SectionHoles.Body);
            Assert.Equal(new[] { SectionDim.Sill, SectionDim.Height }, draft.Dims.Select(d => d.Key));
            Assert.Equal(new[] { 900d, 1400d }, draft.Dims.Select(d => d.Value));

            SectionPart done = SectionPlacer.Finish(window, draft);
            Assert.NotNull(done.Hole!.Bed);
            Assert.Equal((900, 220, string.Empty), (done.Hole.Sill, done.Hole.Depth, done.Id));
            Assert.Null(window.Hole!.Bed); // mẫu để vẽ tiếp không dính tường của lần này
        }

        /// <summary>Chỗ quen đã có cửa: ô mới đi theo con trỏ (ô gió trên cửa đi); đè lên cửa cũ thì không vẽ.</summary>
        [Fact]
        public void SecondOpeningOnTheSameWall_FollowsTheCursor()
        {
            SectionScene scene = WithWall();
            var options = new SectionDrawOptions { Grab = 60 };
            SectionPart door = Hole(SectionHoleKinds.Opening, 900, 2200, 0), vent = Hole(SectionHoleKinds.Opening, 900, 400, 0);
            SectionDraft first = SectionPlacer.Build(door, options, None, P(1095, 1000), scene)!;
            scene.Walls.Cut(77, first.Fitted!, first.Outline, adapt: true);
            Assert.Null(SectionPlacer.Build(vent, options, None, P(1095, 1500), scene));
            SectionDraft second = SectionPlacer.Build(vent, options, None, P(1095, 2607), scene)!;
            Box(second, 985, 2607, 1205, 3007);
            Assert.True(second.Loose);
            SectionSteer steer = SectionSteering.Steer(vent, options, None, P(1095, 2607), scene, 12);
            Assert.Equal(P(1095, 2600), steer.At); // rê tự do: cao đáy ra số tròn
        }

        [Fact]
        public void Niche_OpensTowardTheCursorSide_AndFlips()
        {
            SectionPart niche = Hole(SectionHoleKinds.Niche, 600, 600, 900);
            var options = new SectionDrawOptions { Grab = 60 };
            SectionDraft left = SectionPlacer.Build(niche, options, None, P(1010, 1000), WithWall())!, right = SectionPlacer.Build(niche, options, None, P(1180, 1000), WithWall())!;
            Box(left, 985, 900, 1085, 1500);
            Box(right, 1105, 900, 1205, 1500);
            Assert.Equal(P(985, 900), left.Outline[0]); // đỉnh đầu ở miệng hốc
            Assert.Equal(P(1205, 900), right.Outline[0]);
            options.Flip = true;
            Box(SectionPlacer.Build(niche, options, None, P(1010, 1000), WithWall()), 1105, 900, 1205, 1500);
        }

        /// <summary>Phía cửa mở là phía con trỏ đang đứng, F đổi sang phía kia; ô vẫn trùm hết bề dày tường. Mặt đứng: lật trái phải.</summary>
        [Fact]
        public void Door_OpensTowardTheCursorSide_AndFlips()
        {
            SectionPart window = Hole(SectionHoleKinds.Opening, 1200, 1400, 900);
            window.Align = -1;
            var options = new SectionDrawOptions { Grab = 60 };
            Vector2 Corner(double x) => SectionPlacer.Build(window, options, None, P(x, 1000), WithWall())!.Outline[0];
            (double Low, double High) Body(double x)
            {
                List<double> xs = SectionPlacer.Build(window, options, None, P(x, 1000), WithWall())!.Bits.Where(b => b.Key == SectionHoles.Body).SelectMany(b => b.Points).Select(p => p.X).ToList();
                return (xs.Min(), xs.Max());
            }

            Assert.Equal((P(985, 900), P(1205, 900)), (Corner(1010), Corner(1180)));
            Assert.Equal((985, 1045), Body(1010)); // canh "sát phía mở"
            Assert.Equal((1145, 1205), Body(1180));
            options.Flip = true;
            Assert.Equal((P(1205, 900), P(985, 900)), (Corner(1010), Corner(1180)));

            Box(SectionPlacer.Build(window, options, None, P(5000, 2000), new SectionScene { }), 4885, 2000, 5115, 3400); // đứng riêng: canh trong tường không làm lệch ô
            SectionPart face = Hole(SectionHoleKinds.Opening, 900, 2200, 0, DrawViews.Elevation);
            Assert.Equal(P(1450, 0), SectionPlacer.Build(face, options, None, P(1000, 0), new SectionScene())!.Outline[0]);
            options.Flip = false;
            Assert.Equal(P(550, 0), SectionPlacer.Build(face, options, None, P(1000, 0), new SectionScene())!.Outline[0]);
        }

        /// <summary>Chưa có tường: ô vẫn vẽ được — đứng trên sàn nếu có, bản vẽ trống thì đáy ở điểm bấm.</summary>
        [Fact]
        public void Opening_WithoutAWall_StandsAlone()
        {
            SectionPart window = Hole(SectionHoleKinds.Opening, 1200, 1400, 900);
            var options = new SectionDrawOptions { WallDepth = 130 };
            SectionDraft onFloor = SectionPlacer.Build(window, options, None, P(5000, 2000), TwoFloors())!, empty = SectionPlacer.Build(window, options, None, P(5000, 2000), new SectionScene())!;
            Box(onFloor, 4935, 900, 5065, 2300);
            Box(empty, 4935, 2000, 5065, 3400);
            Assert.Null(onFloor.Fitted!.Hole!.Bed);
            Assert.False(onFloor.InWall);
            Assert.DoesNotContain(empty.Dims, d => d.Key == SectionDim.Sill);
            Assert.Equal(900, SectionPlacer.Finish(window, empty).Hole!.Sill);
        }

        /// <summary>Mặt đứng: đứng trên sàn / chân mảng tường, dim tới mép tường và cửa bên cạnh, canh trái phải như tường.</summary>
        [Fact]
        public void Opening_InElevation_IsPlacedAlongTheWall()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 5000, 150, 3450), true, SolidKinds.Wall);
            SectionPart door = Hole(SectionHoleKinds.Opening, 900, 2200, 0, DrawViews.Elevation), window = Hole(SectionHoleKinds.Opening, 1200, 1400, 900, DrawViews.Elevation);
            SectionDraft draft = SectionPlacer.Build(door, Options, None, P(1000, 1200), scene)!;
            Box(draft, 550, 150, 1450, 2350);
            Assert.Empty(draft.Bits);
            Assert.Equal(new[] { SectionDim.Left, SectionDim.Right, SectionDim.Height }, draft.Dims.Select(d => d.Key));
            Assert.Equal(550, draft.Dims[0].Value);

            List<Vector2> outline = draft.Outline;
            scene.Walls.Put(scene.AddShape(outline, true, SectionHoleKinds.Opening), door, outline);
            SectionDraft next = SectionPlacer.Build(window, Options, None, P(3000, 1200), scene)!;
            Box(next, 2400, 1050, 3600, 2450);
            Assert.Equal(950, next.Dims.Single(d => d.Key == SectionDim.Left).Value); // tới mép cửa bên cạnh
            Assert.Equal(P(3050, 1200), SectionPlacer.CursorFor(window, next, SectionDim.Left, 1000, P(3000, 1200), None));
            Assert.Null(SectionPlacer.Build(window, Options, None, P(1200, 1200), scene)); // đè lên cửa đang có
            window.Align = -1;
            Box(SectionPlacer.Build(window, Options, None, P(3000, 1200), scene), 3000, 1050, 4200, 2450);
        }

        /// <summary>Tường ngoài chạy suốt hai tầng: cao đáy tính từ sàn của tầng đang chỉ.</summary>
        [Fact]
        public void TallWall_CountsTheSillFromTheFloorBesideTheCursor()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(1220, 8000, -120, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(1220, 8000, 3480, 3600), true, SolidKinds.Slab);
            List<Vector2> outline = SectionShapes.Rect(1000, 1220, -300, 7000);
            scene.Walls.Put(scene.AddShape(outline, true, SolidKinds.Wall), Part(SolidKinds.Wall, 220, 7300), outline);
            SectionPart window = Hole(SectionHoleKinds.Opening, 1200, 1400, 900);
            Box(SectionPlacer.Build(window, Options, None, P(1100, 1500), scene), 1000, 900, 1220, 2300);
            Box(SectionPlacer.Build(window, Options, None, P(1100, 5000), scene), 1000, 4500, 1220, 5900);
        }

        /// <summary>Đọc lại cao đáy của ô đang có đúng như lúc đặt — kể cả sau khi người dùng kéo nó.</summary>
        [Fact]
        public void SillOf_ReadsTheRealHeightAboveTheFloor()
        {
            SectionScene scene = WithWall();
            SectionPart window = Hole(SectionHoleKinds.Opening, 1200, 1400, 0);
            (SectionPart part, List<Vector2> outline) = scene.Walls.Cut(5, window, SectionShapes.Rect(1000, 1190, 700, 2100), adapt: true);
            Assert.Equal(700, SectionPlacer.SillOf(part, outline, scene));
            Assert.Equal(1234.5, SectionPlacer.SillOf(window, SectionShapes.Rect(4000, 4200, 1234.5, 2000), TwoFloors()));
            Assert.Null(SectionPlacer.SillOf(window, SectionShapes.Rect(4000, 4200, 1234.5, 2000), new SectionScene()));
            Assert.Null(SectionPlacer.SillOf(window, outline.Select(p => P(p.Y, p.X)).ToList(), scene)); // nằm ngang
        }

        [Fact]
        public void LaterSlab_ShortensAWallThatHasANiche()
        {
            var ring = new List<Vector2> { P(0, 0), P(200, 0), P(200, 900), P(120, 900), P(120, 1500), P(200, 1500), P(200, 3500), P(0, 3500) };
            (List<Vector2> outline, double cover) = SectionPlacer.TrimUnder(ring, SectionShapes.Rect(-1000, 1000, 3400, 3520))!.Value;
            Assert.Equal(100, cover, 6);
            Assert.Equal(new[] { 0d, 0, 900, 900, 1500, 1500, 3400, 3400 }, outline.Select(p => p.Y));
            Assert.Null(SectionPlacer.TrimUnder(ring, SectionShapes.Rect(-1000, 1000, 1400, 3520))); // sàn nuốt cả hốc: để yên
        }
    }
}
