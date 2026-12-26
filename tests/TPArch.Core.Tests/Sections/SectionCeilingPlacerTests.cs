using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;
using static TPArch.Core.Tests.Sections.SectionCeilingsTests;

namespace TPArch.Core.Tests.Sections
{
    public class SectionCeilingPlacerTests
    {
        private const double T = 10;
        private static readonly List<SectionType> Types = SectionCeilingKinds.Shapes.Select(s => SectionType.Ceiling(s, T, SectionCeilings.Template(s))).ToList();

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        /// <summary>Hai sàn (mặt 0 và 3600, dày 100), hai tường lõi 200 trát 15 | 20 quanh phòng 4120 → 6885.</summary>
        private static SectionScene Room(double top = 3600, double doorTop = 0)
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 9000, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 9000, top - 100, top), true, SolidKinds.Slab);
            foreach (double x in new[] { 4000.0, 7000 })
            {
                double foot = x == 4000 ? doorTop : 0;
                scene.AddShape(SectionShapes.Rect(x - 100, x + 100, foot, top - 100), true, SolidKinds.Wall);
                scene.AddShape(SectionShapes.Rect(x - 115, x - 100, foot, top - 100), true);
                scene.AddShape(SectionShapes.Rect(x + 100, x + 120, foot, top - 100), true);
            }

            if (doorTop > 0)
            {
                scene.AddShape(SectionShapes.Rect(3885, 4120, 0, doorTop), true, SectionHoleKinds.Opening);
            }

            return scene;
        }

        private static SectionPart Part(string shape, string view = DrawViews.Section) =>
            SectionPartEdits.New(SectionCeilingKinds.Ceiling, view, Types.Single(t => t.Id == shape), 25);

        private static SectionDraft? Build(string shape, SectionScene scene, Vector2 at, double height = 0, bool elevation = false, params Vector2[] clicks) =>
            SectionPlacer.Build(Part(shape), new SectionDrawOptions { DefaultHeight = 3600, FixedHeight = height, Elevation = elevation }, clicks, at, scene);

        private static string Spans(SectionDraft draft) => Text(SectionCeilings.Read(draft.Outline)!.Value.Spans);

        private static (double X0, double X1, double Low, double High) Box(IReadOnlyList<Vector2> ring) => (Round(ring.Min(p => p.X)), Round(ring.Max(p => p.X)), Round(ring.Min(p => p.Y)), Round(ring.Max(p => p.Y)));

        private static double Round(double value) => Math.Round(value, 3);

        private static string Over(SectionPart part) => part.Ceiling!.Over is null ? "—" : string.Join(" ", part.Ceiling.Over.Select(o => FormattableString.Invariant($"{o.From:0.#}–{o.To:0.#}^{o.Level:0.#}")));

        /// <summary>Đặt hình vừa tính vào bản vẽ — như bên vẽ làm sau mỗi lần bấm.</summary>
        private static int Place(SectionScene scene, SectionDraft draft)
        {
            if (draft.Target is int old)
            {
                scene.Remove(old);
            }

            int source = scene.AddShape(draft.Outline, true, SectionCeilingKinds.Ceiling);
            scene.Ceilings[source] = (draft.Fitted!.Clone(), draft.Outline);
            return source;
        }

        [Fact]
        public void OneClick_RunsWallToWall_WithHeightFromTheFloor_AndHangersToTheSlab()
        {
            SectionDraft draft = Build(SectionCeilingKinds.Step, Room(), P(5000, 1500))!;
            Assert.Equal((4120, 6885, 3200, 3310), Box(draft.Outline));
            Assert.Equal("600^0~150/60 1565^100~150/60 600^0", Spans(draft));
            Assert.Equal(3200, draft.Fitted!.Height);
            Assert.Equal("0–2765^300", Over(draft.Fitted));
            Assert.Equal(0, draft.Floor);
            Assert.Equal(new[] { ("height", 3200d), ("span.0", 600d) }, draft.Dims.Select(d => (d.Key, Round(d.Value))).OrderBy(d => d.Key));
            Assert.Equal(new[] { "frame", "led.1", "led.2" }, draft.Bits.Select(b => b.Key)); // khi rê không vẽ hatch ty treo
            Assert.Null(draft.Target);
            Assert.Null(draft.Piece);
        }

        [Fact]
        public void EveryShape_FitsTheSameRoom()
        {
            Assert.Equal((4120, 6885, 3200, 3210), Box(Build(SectionCeilingKinds.Flat, Room(), P(5000, 1500))!.Outline));
            Assert.Equal("200^150 2565^0", Spans(Build(SectionCeilingKinds.Curtain, Room(), P(5000, 1500))!));
            Assert.Equal("2565^0 200^150", Spans(Build(SectionCeilingKinds.Curtain, Room(), P(6500, 1500))!));
            SectionDraft led = Build(SectionCeilingKinds.Led, Room(), P(5120, 1500))!;
            Assert.Equal("925^0~150/60 150^200~150/60 1690^0", Spans(led));
            Assert.Equal((P(5045, 3200), P(5195, 3200)), led.Piece);
            Assert.Equal(new[] { ("height", 3200d), ("left", 925d), ("right", 1690d), ("span.1", 150d) }, led.Dims.Select(d => (d.Key, Round(d.Value))).OrderBy(d => d.Key));
        }

        [Theory]
        [InlineData(3000, 2600)] // tầng thấp: cùng công thức với cao trần mặc định của phòng
        [InlineData(3600, 3200)]
        public void Height_FollowsTheStorey(double top, double height)
        {
            Assert.Equal(height, Build(SectionCeilingKinds.Flat, Room(top), P(5000, 1500))!.Fitted!.Height);
        }

        [Fact]
        public void TypedHeight_Wins()
        {
            SectionDraft draft = Build(SectionCeilingKinds.Step, Room(), P(5000, 1500), height: 2750)!;
            Assert.Equal((2750, 2750), (draft.Fitted!.Height, Round(draft.Outline.Min(p => p.Y))));
            Assert.Equal("0–2765^750", Over(draft.Fitted));
        }

        [Fact]
        public void Beams_PushTheCeilingDown_AndHaveNoHangers()
        {
            SectionScene scene = Room();
            scene.AddShape(SectionShapes.Rect(5000, 5220, 3100, 3500), true, SolidKinds.Beam);
            SectionDraft flat = Build(SectionCeilingKinds.Flat, scene, P(5500, 1500))!;
            Assert.Equal(3000, flat.Fitted!.Height); // dưới dầm 50, tròn 50
            Assert.Equal("0–880^500 1100–2765^500", Over(flat.Fitted));
            Assert.Equal(2950, Build(SectionCeilingKinds.Step, scene, P(5500, 1500))!.Fitted!.Height); // phần trần cao nằm ngay dưới dầm
        }

        [Fact]
        public void SecondClick_AddsToTheCeilingThatIsThere()
        {
            SectionScene scene = Room();
            int first = Place(scene, Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!);
            Assert.Equal(first, SectionCeilingPlacer.Target(scene, P(5000, 1500)));
            Assert.False(SectionCeilingPlacer.IsOpen(scene, P(5000, 1500), false));

            SectionDraft curtain = Build(SectionCeilingKinds.Curtain, scene, P(4200, 1500))!;
            Assert.Equal(first, curtain.Target);
            Assert.Equal((4120, 6885, 3200, 3360), Box(curtain.Outline));
            Assert.Equal("200^150 400^0~150/60 1565^100~150/60 600^0", Spans(curtain));
            Assert.Equal(3200, curtain.Fitted!.Height);
            Place(scene, curtain);

            Assert.Null(Build(SectionCeilingKinds.Curtain, scene, P(4200, 1500))); // đầu này đã có khe rèm
            Assert.Equal("200^150 400^0~150/60 1565^100~150/60 400^0 200^150", Spans(Build(SectionCeilingKinds.Curtain, scene, P(6800, 1500))!));
            Assert.Null(Build(SectionCeilingKinds.Flat, scene, P(5000, 1500))); // đã có trần: "phẳng" không vẽ chồng lên

            // Trên trần (khoảng treo) cũng là đang chỉ vào trần đó; tầng trên thì không.
            Assert.NotNull(SectionCeilingPlacer.Target(scene, P(5000, 3400)));
            Assert.Null(SectionCeilingPlacer.Target(scene, P(5000, 3800)));
            Assert.Null(SectionCeilingPlacer.Target(scene, P(1000, 1500)));
        }

        [Fact]
        public void SlotInALowPlace_StaysUnderTheSlab()
        {
            SectionScene scene = Room();
            Place(scene, Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!);

            // Phần giữa ở 3300, đáy sàn 3500: khe sâu 200 sẽ chọc vào sàn → nông lại, còn đủ tấm và khung xương.
            SectionDraft led = Build(SectionCeilingKinds.Led, scene, P(5500, 1500))!;
            Assert.Equal((4120, 6885, 3200, 3470), Box(led.Outline));
            Assert.Contains(" 150^260~150/60 ", Spans(led));

            // Ngoài rìa còn chỗ: đúng số đã chọn; phần giữa đang có để yên.
            Assert.Contains(" 150^200~150/60 ", Spans(Build(SectionCeilingKinds.Led, scene, P(6600, 1500))!));
        }

        [Fact]
        public void TileOnThePanel_AddsASlotThatFitsToo()
        {
            SectionScene scene = Room();
            SectionDraft step = Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!;
            SectionPart part = step.Fitted!, next = part.Clone();
            SectionPartEdits.Apply(next, new SectionPartPatch { TypeId = SectionCeilingKinds.Led }, Types);
            SectionCeilingPlacer.KeepUnder(next, part.Ceiling, step.Outline, scene);
            List<Vector2> outline = SectionPartEdits.Outline(part, next, step.Outline)!;
            Assert.Contains(" 150^260~150/60 ", Text(SectionCeilings.Read(outline)!.Value.Spans));

            // Số gõ tay thì không ép: người dùng muốn sâu bao nhiêu cũng được.
            SectionPart typed = next.Clone();
            SectionPartEdits.Apply(typed, new SectionPartPatch { CeilingKey = "step.1", CeilingValue = 200 }, Types);
            Assert.Contains(" 150^300~", Text(typed.Ceiling!.Spans));
        }

        [Fact]
        public void SlotUnderABeam_StaysUnderTheBeam()
        {
            SectionScene scene = Room();
            scene.AddShape(SectionShapes.Rect(5000, 5220, 3300, 3500), true, SolidKinds.Beam);
            Place(scene, Build(SectionCeilingKinds.Flat, scene, P(5500, 1500), height: 3100)!);
            Assert.Contains(" 150^160~", Spans(Build(SectionCeilingKinds.Led, scene, P(5110, 1500))!));
            Assert.Contains(" 150^200~", Spans(Build(SectionCeilingKinds.Led, scene, P(6300, 1500))!));
        }

        [Fact]
        public void TypedHeight_CloseToTheSlab_MakesTheStepShallower()
        {
            Assert.Equal("600^0~150/20 1565^60~150/20 600^0", Spans(Build(SectionCeilingKinds.Step, Room(), P(5000, 1500), height: 3400)!));
            Assert.Equal((4120, 6885, 3470, 3580), Box(Build(SectionCeilingKinds.Step, Room(), P(5000, 1500), height: 3470)!.Outline)); // sát quá: giữ số người dùng chọn
        }

        [Fact]
        public void AddingToAMirroredCeiling_LandsUnderTheCursor()
        {
            SectionScene scene = Room();
            SectionDraft curtain = Build(SectionCeilingKinds.Curtain, scene, P(4200, 1500))!;
            curtain.Outline = curtain.Outline.Select(p => P(4120 + 6885 - p.X, p.Y)).ToList(); // người dùng MIRROR: khe rèm sang phải
            Place(scene, curtain);
            SectionDraft led = Build(SectionCeilingKinds.Led, scene, P(5000, 1500))!;
            Assert.Equal((4925d, 5075d), (Round(Math.Min(led.Piece!.Value.From.X, led.Piece.Value.To.X)), Round(Math.Max(led.Piece.Value.From.X, led.Piece.Value.To.X))));
            Assert.Equal((4120, 6885, 3200, 3410), Box(led.Outline));
            Assert.Equal(805, Round(led.Dims.Single(d => d.Key == SectionDim.Left).Value)); // trái phải theo màn hình, không theo dữ liệu
            Assert.Equal(1610, Round(led.Dims.Single(d => d.Key == SectionDim.Right).Value));
        }

        [Fact]
        public void DoorInTheWall_OrATallCabinet_DoesNotShortenTheCeiling()
        {
            Assert.Equal((4120, 6885, 3200, 3310), Box(Build(SectionCeilingKinds.Step, Room(doorTop: 2200), P(5000, 1500))!.Outline));
            SectionScene scene = Room();
            scene.AddShape(SectionShapes.Rect(4120, 4720, 0, 2600), true); // tủ áo sát tường
            Assert.Equal((4120, 6885, 3200, 3310), Box(Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!.Outline));
        }

        [Fact]
        public void NoWalls_TwoClicksGiveTheEnds()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 9000, -100, 0), true, SolidKinds.Slab);
            Assert.True(SectionCeilingPlacer.IsOpen(scene, P(2000, 2800), false));
            Assert.Null(Build(SectionCeilingKinds.Step, scene, P(2000, 2800)));
            SectionDraft draft = Build(SectionCeilingKinds.Step, scene, P(5000, 2500), clicks: P(2000, 2800))!;
            Assert.Equal((2000, 5000, 2800, 2910), Box(draft.Outline)); // cao theo lần bấm đầu
            Assert.Equal(2800, draft.Fitted!.Height);
            Assert.Equal("—", Over(draft.Fitted));
            Assert.Equal(3000, Round(draft.Dims.Single(d => d.Key == SectionDim.Length).Value));
            Assert.Equal((2000, 5000, 2600, 2710), Box(Build(SectionCeilingKinds.Step, scene, P(5000, 2500), height: 2600, clicks: P(2000, 2800))!.Outline));
            Assert.Equal((2000, 5000), (Box(Build(SectionCeilingKinds.Flat, scene, P(2000, 2500), clicks: P(5000, 2800))!.Outline).X0, 5000)); // bấm ngược cũng được

            // Khe rèm nằm ở đầu bấm trước, bấm từ trái hay từ phải.
            Assert.Equal("200^150 2800^0", Spans(Build(SectionCeilingKinds.Curtain, scene, P(5000, 2500), clicks: P(2000, 2800))!));
            Assert.Equal("2800^0 200^150", Spans(Build(SectionCeilingKinds.Curtain, scene, P(2000, 2500), clicks: P(5000, 2800))!));

            // Gõ chiều dài khi rê: theo phương ngang, đúng số.
            Assert.Equal(P(4500, 2800), SectionPlacer.CursorFor(Part(SectionCeilingKinds.Step), draft, SectionDim.Length, 2500, P(5000, 2500), new[] { P(2000, 2800) }));
        }

        [Fact]
        public void NoFloor_NoSlab_StillDraws()
        {
            var scene = new SectionScene(); // chỉ có hai nét tường
            scene.AddShape(new[] { P(0, 0), P(0, 3000) }, false);
            scene.AddShape(new[] { P(4000, 0), P(4000, 3000) }, false);
            SectionDraft draft = Build(SectionCeilingKinds.Step, scene, P(1500, 2700))!;
            Assert.Equal((0, 4000, 2700), (Box(draft.Outline).X0, Box(draft.Outline).X1, Box(draft.Outline).Low)); // cao theo con trỏ
            Assert.Equal(0, draft.Fitted!.Height);
            Assert.DoesNotContain(draft.Dims, d => d.Key == SectionDim.Height);
        }

        [Fact]
        public void Elevation_UsesTheWallPanel()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(1000, 6000, 0, 3300), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(2000, 2900, 0, 2200), true, SectionHoleKinds.Opening);
            SectionDraft draft = Build(SectionCeilingKinds.Step, scene, P(3500, 1500), elevation: true)!;
            Assert.Equal((1000, 6000), (Box(draft.Outline).X0, Box(draft.Outline).X1));
            Assert.True(draft.Fitted!.Height > 2000 && draft.Fitted.Height < 3300, draft.Fitted.Height.ToString());
            Assert.Equal(draft.Fitted.Height, Box(draft.Outline).Low);
        }

        [Fact]
        public void Measure_ReadsTheDrawing_AfterAnyEdit()
        {
            SectionScene scene = Room();
            SectionDraft draft = Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!;
            SectionPart part = draft.Fitted!.Clone();
            SectionCeilingPlacer.Measure(part, draft.Outline.Select(p => p + P(0, -250)).ToList(), scene); // MOVE xuống
            Assert.Equal((2950, "0–2765^550"), (part.Height, Over(part)));

            SectionCeilingPlacer.Measure(part, draft.Outline, new SectionScene()); // không thấy sàn: ty treo giữ như cũ, cao để trống
            Assert.Equal((0, "0–2765^550"), (part.Height, Over(part)));

            SectionPart mirrored = draft.Fitted.Clone();
            scene.AddShape(SectionShapes.Rect(5000, 5220, 3400, 3500), true, SolidKinds.Beam);
            SectionCeilingPlacer.Measure(mirrored, draft.Outline.Select(p => P(4120 + 6885 - p.X, p.Y)).ToList(), scene);
            Assert.Equal("0–1665^300 1885–2765^300", Over(mirrored)); // toạ độ theo chiều dữ liệu

        }

        /// <summary>Người dùng thêm một đỉnh, kéo rìa trái xuống thấp hơn: hết đọc ra số, nhưng cao trần và ty treo vẫn theo đúng hình đó.</summary>
        [Fact]
        public void Measure_AFreeShape_StillFollowsFloorAndSlab()
        {
            SectionScene scene = Room();
            SectionDraft draft = Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!;
            SectionPart free = draft.Fitted!.Clone();
            List<Vector2> outline = draft.Outline.ToList();
            outline.Insert(1, P(4400, 3100));
            SectionCeilingPlacer.Measure(free, outline, scene);
            Assert.Equal((3100, "0–2765^400", 10), (free.Height, Over(free), free.Width));
            Assert.Equal(Spans(draft), Text(free.Ceiling!.Spans));
            Assert.Equal(new[] { 3500.0 }, SectionCeilings.Bits(free, outline).Where(b => b.Fill != null).Select(b => b.Points.Max(p => p.Y)).Distinct());
        }

        /// <summary>Uốn cong rồi dời: cao trần tính từ chỗ thấp nhất của đường cong, ty treo dừng đúng đáy sàn.</summary>
        [Fact]
        public void Measure_ACurvedCeiling_FollowsFloorAndSlab()
        {
            SectionScene scene = Room();
            SectionPart part = Build(SectionCeilingKinds.Flat, scene, P(5000, 1500))!.Fitted!.Clone();
            foreach (bool mirrored in new[] { false, true })
            {
                List<BulgePoint> loop = SectionCeilingsTests.Put(SectionCeilingsTests.Vault(-150), p => P(mirrored ? 6500 - p.X : 4500 + p.X, 3150 + p.Y));
                SectionCeilingPlacer.Measure(part, loop, scene);
                Assert.InRange(part.Height, 3000, 3000.3);
                Assert.InRange(part.Ceiling!.Over!.Single().Level, 499.7, 500);
                Assert.Equal((0, 2000), (part.Ceiling.Over[0].From, Round(part.Ceiling.Over[0].To)));
                Assert.Equal(3500, SectionCeilings.Bits(part, loop).Single(b => b.Fill != null).Points.Max(p => p.Y), 2);
            }
        }

        [Theory]
        [InlineData(SectionCeilingKinds.Flat, "2765^0")]
        [InlineData(SectionCeilingKinds.Step, "600^0~150/60 1565^100~150/60 600^0")]
        [InlineData(SectionCeilingKinds.Curtain, "200^150 2565^0")]
        [InlineData(SectionCeilingKinds.Led, "1307.5^0~150/60 150^200~150/60 1307.5^0")]
        public void Remake_PutsAFreeShapeBack_WhereItStands(string shape, string expected)
        {
            SectionScene scene = Room();
            SectionDraft draft = Build(SectionCeilingKinds.Step, scene, P(5000, 1500))!;
            SectionPart part = draft.Fitted!.Clone();
            part.Ceiling!.SetOff(SectionCeilings.Hanger, true);
            foreach (bool mirrored in new[] { false, true })
            {
                List<Vector2> outline = draft.Outline.Select(p => mirrored ? P(4120 + 6885 - p.X, p.Y) : p).ToList();
                outline.Insert(4, outline[3] + P(5, 25));
                outline.Insert(1, (outline[0] + outline[1]) * 0.5 + P(0, -40)); // một đỉnh trễ xuống: trần dựng lại vẫn cao 3200
                Assert.True(SectionCeilings.IsFree(part, outline));
                SectionCeilingPlacer.Measure(part, outline, scene);
                Assert.Equal((3160, "0–2765^340"), (part.Height, Over(part)));
                (SectionPart made, List<Vector2> ring) = SectionCeilingPlacer.Remake(part, SectionCeilings.Template(shape), shape, outline, scene)!.Value;
                Assert.Equal((4120, 6885, 3200), (Box(ring).X0, Box(ring).X1, Box(ring).Low));
                Assert.Equal(expected, Text(SectionCeilings.Read(ring)!.Value.Spans));
                Assert.Equal(expected, Text(made.Ceiling!.Spans));
                Assert.Equal((shape, 3200), (made.TypeId, made.Height));
                Assert.Equal("0–2765^300", Over(made));
                Assert.True(made.Ceiling.IsOff(SectionCeilings.Hanger)); // thứ đã tắt vẫn tắt
            }
        }

        [Fact]
        public void Remake_AScaledDetail_KeepsItsScale()
        {
            SectionPart part = Build(SectionCeilingKinds.Step, Room(), P(5000, 1500))!.Fitted!;
            SectionCeilings.Rescale(part, 4);
            List<Vector2> outline = SectionCeilings.Outline(part.Ceiling!, part.Width);
            outline.Insert(1, P(700, -90));
            (SectionPart made, List<Vector2> ring) = SectionCeilingPlacer.Remake(part, null, SectionCeilingKinds.Curtain, outline, new SectionScene())!.Value;
            Assert.Equal("800^600 10260^0", Text(SectionCeilings.Read(ring, 4)!.Value.Spans));
            Assert.Equal((40, 4), (made.Width, made.Ceiling!.Zoom));
        }

        [Fact]
        public void Measure_CutPiece_KeepsHangersInsideIt()
        {
            SectionPart part = Build(SectionCeilingKinds.Flat, Room(), P(5000, 1500))!.Fitted!;
            SectionCeilingPlacer.Measure(part, SectionShapes.Rect(4120, 5120, 3200, 3210), null);
            Assert.Equal(("1000^0", "0–1000^300"), (Text(part.Ceiling!.Spans), Over(part)));
            SectionCeilingPlacer.Measure(part, SectionShapes.Rect(4120, 6000, 3200, 3210), null); // kéo dài ra: ty treo theo tới mép
            Assert.Equal("0–1880^300", Over(part));
        }

        [Fact]
        public void Refit_FollowsMovedWalls_AndTheSlab()
        {
            SectionDraft draft = Build(SectionCeilingKinds.Step, Room(), P(5000, 1500))!;
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 9000, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 9000, 3200, 3300), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(3500, 3700, 0, 3200), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(7000, 7200, 0, 3200), true, SolidKinds.Wall);
            (SectionPart part, List<Vector2> outline) = SectionCeilingPlacer.Refit(draft.Fitted!, draft.Outline, scene, 3600, false)!.Value;
            Assert.Equal((3700d, 7000d, 2900d), (Box(outline).X0, Box(outline).X1, Box(outline).Low));
            Assert.Equal("1020^0~150/60 1565^100~150/60 715^0", Text(SectionCeilings.Read(outline)!.Value.Spans)); // giật cấp đứng yên, hai rìa chạy theo tường
            Assert.Equal((2900, "0–3300^300"), (part.Height, Over(part)));
            Assert.Null(SectionCeilingPlacer.Refit(draft.Fitted!, new[] { P(0, 0), P(500, 0), P(300, 200) }, scene, 3600, false));
            Assert.Null(SectionCeilingPlacer.Refit(draft.Fitted!, draft.Outline, new SectionScene(), 3600, false));
        }

        [Fact]
        public void LedSlot_LinesUp_CentresAndComesOutRound()
        {
            const double Pixel = 10; // 6 điểm ảnh = 60 mm
            SectionScene scene = Room();
            SectionPart led = Part(SectionCeilingKinds.Led);
            Vector2 Steer(double x) => SectionSteering.Steer(led, new SectionDrawOptions { DefaultHeight = 3600 }, Array.Empty<Vector2>(), P(x, 1500), scene, Pixel).At;
            Assert.Equal((4120 + 6885) / 2.0, Steer(5520).X, 6); // giữa phòng
            Assert.Equal(4120 + 900 + 75, Steer(5098).X, 6);     // cách tường số tròn
            scene.AddShape(new[] { P(4900, 200), P(4900, 2200) }, false); // trục đèn, tim cửa thấy phía sau
            Assert.Equal(4900, Steer(4930).X, 6);
            Assert.Equal(P(5007, 1500), SectionSteering.Steer(Part(SectionCeilingKinds.Step), new SectionDrawOptions { DefaultHeight = 3600 }, Array.Empty<Vector2>(), P(5007, 1500), scene, Pixel).At); // trần chạy hết phòng: không có gì để nắn
        }

        [Fact]
        public void TypedDistances_PutTheSlotThere()
        {
            SectionScene scene = Room();
            SectionPart led = Part(SectionCeilingKinds.Led);
            var options = new SectionDrawOptions { DefaultHeight = 3600 };
            foreach ((string key, double value, double from) in new[] { (SectionDim.Left, 500d, 4620d), (SectionDim.Right, 700d, 6035d) })
            {
                SectionDraft? shown = SectionPlacer.Build(led, options, Array.Empty<Vector2>(), P(5120, 1500), scene);
                Vector2 at = SectionPlacer.CursorFor(led, shown, key, value, P(5120, 1500), Array.Empty<Vector2>())!.Value;
                Assert.Equal(from, Round(SectionPlacer.Build(led, options, Array.Empty<Vector2>(), at, scene)!.Piece!.Value.From.X));
            }
        }
    }
}
