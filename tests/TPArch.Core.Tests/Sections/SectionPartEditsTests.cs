using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionPartEditsTests
    {
        private static readonly List<SectionType> Walls = new List<SectionType>
        {
            new SectionType("t100", "T100", 100, materialId: "brick-fired"),
            new SectionType("t110", "T110", 80, materialId: "brick-fired", leftCoat: 15, rightCoat: 15),
            new SectionType("t230", "T230", 200, materialId: "brick-fired", leftCoat: 15, rightCoat: 20),
        };

        private static readonly List<SectionType> Beams = new List<SectionType>
        {
            new SectionType("d1", "DM200x300", 200, 300, materialId: "concrete"),
            new SectionType("d2", "DM220x400", 220, 400, materialId: "concrete"),
        };

        private static readonly List<SectionType> Columns = new List<SectionType> { new SectionType("c1", "C220x300", 220, other: 300, materialId: "concrete") };

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static void Box(IReadOnlyList<Vector2>? outline, double x0, double y0, double x1, double y1)
        {
            Assert.NotNull(outline);
            Assert.Equal(x0, outline!.Min(p => p.X), 6);
            Assert.Equal(y0, outline.Min(p => p.Y), 6);
            Assert.Equal(x1, outline.Max(p => p.X), 6);
            Assert.Equal(y1, outline.Max(p => p.Y), 6);
        }

        // ---------- Kiểu của bản vẽ ----------
        [Fact]
        public void Types_ComeFromTheSameTypesAsThePlan()
        {
            SectionType beam = SectionType.Of(new BeamType { Id = "b", Code = "DM220x400", Width = 220, Depth = 400 });
            Assert.Equal((220, 400), (beam.Width, beam.Height));
            Assert.Equal(ConstructionMaterials.Concrete, beam.MaterialId);

            SectionType column = SectionType.Of(new ColumnType { Id = "c", Width = 220, Depth = 300, Hatch = true, MaterialId = "concrete" });
            Assert.Equal((220, 300, "concrete"), (column.Width, column.Other, column.MaterialId));
            Assert.Equal(300, SectionType.Of(new ColumnType { Shape = ColumnShape.Round, Width = 300, Depth = 999, MaterialId = "concrete" }).Other);
            Assert.Equal(string.Empty, SectionType.Of(new ColumnType { Hatch = false, MaterialId = "concrete" }).MaterialId);

            var wall = new WallType { Id = "w", Code = "T110", Thickness = 80, MaterialId = "brick-fired" };
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            SectionType type = SectionType.Of(wall);
            Assert.Equal((80, 15, 0), (type.Width, type.LeftCoat, type.RightCoat));
            Assert.Equal(120, SectionType.Of(new SlabType { Thickness = 120 }).Width);
        }

        [Fact]
        public void Match_PrefersTheTypeInUse_AndEitherSideOfAColumn()
        {
            var part = new SectionPart { Kind = SolidKinds.Column, Width = 300 };
            Assert.Equal("c1", SectionType.Match(part, Columns)?.Id);
            part.Width = 250;
            Assert.Null(SectionType.Match(part, Columns));

            var twins = new List<SectionType> { new SectionType("a", "A", 100), new SectionType("b", "B", 100) };
            Assert.Equal("a", SectionType.Match(new SectionPart { Width = 100 }, twins)?.Id);
            Assert.Equal("b", SectionType.Match(new SectionPart { Width = 100, TypeId = "b" }, twins)?.Id);
            Assert.Null(SectionType.Match(new SectionPart { Kind = SolidKinds.Beam, Width = 220, Height = 350 }, Beams)); // rộng đúng, cao khác
        }

        // ---------- Đổi trên bảng nhỏ ----------
        [Fact]
        public void New_SectionHasHatchAndCoats_ElevationOnlyLines()
        {
            SectionPart cut = SectionPartEdits.New(SolidKinds.Wall, DrawViews.Section, Walls[2], 50);
            Assert.Equal(("brick-fired", 200, 15, 20), (cut.MaterialId, cut.Width, cut.LayerAt(SectionSides.Left), cut.LayerAt(SectionSides.Right)));

            SectionPart seen = SectionPartEdits.New(SolidKinds.Wall, DrawViews.Elevation, Walls[2], 50);
            Assert.Equal(string.Empty, seen.MaterialId);
            Assert.Empty(seen.Layers);
            Assert.True(SectionPartEdits.New(SolidKinds.Beam, DrawViews.Elevation, Beams[0], 50).Along);
            Assert.False(SectionPartEdits.New(SolidKinds.Beam, DrawViews.Section, Beams[0], 50).Along);
        }

        [Fact]
        public void ChoosingAType_BringsItsCoats_UnlessTheUserTurnedThemOff()
        {
            SectionPart part = SectionPartEdits.New(SolidKinds.Wall, DrawViews.Section, Walls[0], 50);
            Assert.Empty(part.Layers); // T100 không trát
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "t110" }, Walls);
            Assert.Equal((80, "T110", 2), (part.Width, part.Code, part.Layers.Count));

            SectionPartEdits.Apply(part, new SectionPartPatch { Coats = false }, Walls);
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "t230" }, Walls);
            Assert.Empty(part.Layers);
            SectionPartEdits.Apply(part, new SectionPartPatch { Coats = true }, Walls);
            Assert.Equal((15, 20), (part.LayerAt(SectionSides.Left), part.LayerAt(SectionSides.Right)));
            SectionPartEdits.Apply(part, new SectionPartPatch { Flip = true }, Walls);
            Assert.Equal((20, 15), (part.LayerAt(SectionSides.Left), part.LayerAt(SectionSides.Right)));
        }

        [Fact]
        public void CoatsOnAPlainWallType_AreFifteenBothSides_AndFloorFinishOnASlab()
        {
            SectionPart wall = SectionPartEdits.New(SolidKinds.Wall, DrawViews.Section, Walls[0], 50);
            SectionPartEdits.Apply(wall, new SectionPartPatch { Coats = true }, Walls);
            Assert.Equal((15, 15), (wall.LayerAt(SectionSides.Left), wall.LayerAt(SectionSides.Right)));

            SectionPart slab = SectionPartEdits.New(SolidKinds.Slab, DrawViews.Section, new SectionType("s", "S120", 120), 50);
            Assert.Empty(slab.Layers);
            SectionPartEdits.Apply(slab, new SectionPartPatch { Coats = true }, null);
            Assert.Equal((50, 0), (slab.LayerAt(SectionSides.Top), slab.LayerAt(SectionSides.Bottom)));
        }

        [Fact]
        public void TypingASize_FindsTheMatchingType_OrBecomesFree()
        {
            SectionPart part = SectionPartEdits.New(SolidKinds.Beam, DrawViews.Section, Beams[0], 50);
            SectionPartEdits.Apply(part, new SectionPartPatch { Width = 220 }, Beams);
            Assert.Equal((string.Empty, string.Empty), (part.TypeId, part.Code)); // 220 × 300: chưa có kiểu
            SectionPartEdits.Apply(part, new SectionPartPatch { Height = 400 }, Beams);
            Assert.Equal("DM220x400", part.Code);
            SectionPartEdits.Apply(part, new SectionPartPatch { Width = 0, Height = -5 }, Beams);
            Assert.Equal((220, 400), (part.Width, part.Height)); // số vô lý: bỏ qua
        }

        [Fact]
        public void Turn_SwapsTheColumnSide_AndTheBeamDirection()
        {
            SectionPart column = SectionPartEdits.New(SolidKinds.Column, DrawViews.Section, Columns[0], 50);
            SectionPartEdits.Apply(column, new SectionPartPatch { Turn = true }, Columns);
            Assert.Equal(300, column.Width);
            SectionPartEdits.Apply(column, new SectionPartPatch { Turn = true }, Columns);
            Assert.Equal(220, column.Width);

            SectionPart beam = SectionPartEdits.New(SolidKinds.Beam, DrawViews.Section, Beams[0], 50);
            SectionPartEdits.Apply(beam, new SectionPartPatch { Turn = true }, Beams);
            Assert.True(beam.Along);
        }

        [Fact]
        public void CutToSeenAndBack_KeepsTheType()
        {
            SectionPart part = SectionPartEdits.New(SolidKinds.Wall, DrawViews.Section, Walls[1], 50);
            SectionPartEdits.Apply(part, new SectionPartPatch { View = DrawViews.Elevation }, Walls);
            Assert.Equal((string.Empty, 0, 80), (part.MaterialId, part.Layers.Count, part.Width));
            SectionPartEdits.Apply(part, new SectionPartPatch { View = DrawViews.Section }, Walls);
            Assert.Equal(("brick-fired", 2, "T110"), (part.MaterialId, part.Layers.Count, part.Code));
        }

        [Fact]
        public void Hatch_CanBeTurnedOffAndOn_AndChanged()
        {
            SectionPart part = SectionPartEdits.New(SolidKinds.Wall, DrawViews.Section, Walls[0], 50);
            SectionPartEdits.Apply(part, new SectionPartPatch { Hatch = false }, Walls);
            Assert.Equal(string.Empty, part.MaterialId);
            SectionPartEdits.Apply(part, new SectionPartPatch { Hatch = true }, Walls);
            Assert.Equal("brick-fired", part.MaterialId);
            SectionPartEdits.Apply(part, new SectionPartPatch { MaterialId = "concrete", Scale = 25 }, Walls);
            Assert.Equal(("concrete", 25), (part.MaterialId, part.Scale));
        }

        // ---------- Hình đổi theo ----------
        [Theory]
        [InlineData(-1, 0, 300)] // mép trái đứng yên
        [InlineData(0, -50, 250)]
        [InlineData(1, -100, 200)]
        public void Width_GrowsAroundTheChosenEdge(int align, double x0, double x1)
        {
            var before = new SectionPart { Kind = SolidKinds.Wall, Width = 200, Height = 3000, Align = align };
            SectionPart after = before.Clone();
            after.Width = 300;
            Box(SectionPartEdits.Outline(before, after, SectionShapes.Rect(0, 200, 0, 3000)), x0, 0, x1, 3000);
        }

        [Fact]
        public void ChangingTheAlignment_PutsTheNewEdgeWhereTheOldOneWas()
        {
            var before = new SectionPart { Kind = SolidKinds.Wall, Width = 200, Height = 3000 }; // tim ở x = 0
            SectionPart after = before.Clone();
            after.Align = -1;
            Box(SectionPartEdits.Outline(before, after, SectionShapes.Rect(-100, 100, 0, 3000)), 0, 0, 200, 3000);
            after.Align = 1;
            Box(SectionPartEdits.Outline(before, after, SectionShapes.Rect(-100, 100, 0, 3000)), -200, 0, 0, 3000);
        }

        [Fact]
        public void BeamHeight_IsMeasuredFromTheSlabTop_AndTheTopStays()
        {
            var before = new SectionPart { Kind = SolidKinds.Beam, Width = 200, Height = 400, Cover = 120 };
            SectionPart after = before.Clone();
            after.Height = 600;
            Box(SectionPartEdits.Outline(before, after, SectionShapes.Rect(0, 200, 3200, 3480)), 0, 3000, 200, 3480);
        }

        [Fact]
        public void RunParts_KeepTheirLength()
        {
            var before = new SectionPart { Kind = SolidKinds.Beam, Along = true, Width = 200, Height = 400 };
            SectionPart after = before.Clone();
            after.Width = 300; // bề rộng không nhìn thấy khi nhìn dọc
            after.Height = 500;
            Box(SectionPartEdits.Outline(before, after, SectionShapes.Rect(0, 5000, 3200, 3600)), 0, 3100, 5000, 3600);
        }

        [Fact]
        public void SlabThickness_KeepsTheClickedFace_AndCanFlipSides()
        {
            List<Vector2> onTop = SectionShapes.Band(new[] { P(0, 0), P(3000, 0), P(3000, -300), P(6000, -300) }, 120)!;
            var before = new SectionPart { Kind = SolidKinds.Slab, Width = 120 };
            SectionPart after = before.Clone();
            after.Width = 200;
            List<Vector2> thick = SectionPartEdits.Outline(before, after, onTop)!;
            Assert.Equal(200, SectionShapes.Measure(SolidKinds.Slab, thick).Thickness, 6);
            Assert.Equal(0, thick.Max(p => p.Y), 6);

            after = before.Clone();
            after.Align = 1; // đường bấm thành mặt dưới
            List<Vector2> above = SectionPartEdits.Outline(before, after, onTop)!;
            Assert.Equal((-300, 120), (above.Min(p => p.Y), above.Max(p => p.Y)));
            List<Vector2> back = SectionPartEdits.Outline(after, before, above)!;
            Assert.True(SectionShapes.Same(onTop, back));

            SectionPart thicker = after.Clone();
            thicker.Width = 200;
            Assert.Equal((-300, 200), (SectionPartEdits.Outline(after, thicker, above)!.Min(p => p.Y), SectionPartEdits.Outline(after, thicker, above)!.Max(p => p.Y)));
        }

        [Fact]
        public void FreeShapes_AreLeftAlone()
        {
            var part = new SectionPart { Kind = SolidKinds.Beam, Width = 200, Height = 400 };
            SectionPart after = part.Clone();
            after.Width = 500;
            Assert.Null(SectionPartEdits.Outline(part, after, new[] { P(0, 0), P(300, 0), P(300, 200), P(150, 300), P(0, 200) }));
        }

        // ---------- Lựa chọn nhớ trên máy ----------
        private static SectionSetup Start(SectionSetup? saved, string current, string view = DrawViews.Section) =>
            SectionSetup.Start(saved, SolidKinds.Wall, view, Walls, current, 100);

        private static SectionSetup Reload(SectionSetup setup) => JsonCodec.Deserialize<SectionSetup>(JsonCodec.Serialize(setup));

        [Fact]
        public void Setup_FollowsTheTypeOfTheDrawing_AndRemembersTheRest()
        {
            SectionSetup setup = Start(null, "t110");
            Assert.Equal(("T110", 100, 2), (setup.Part.Code, setup.Part.Scale, setup.Part.Layers.Count));
            setup.Apply(new SectionPartPatch { Align = -1, Scale = 25, Coats = false, Height = 2700 }, Walls);

            SectionSetup next = Start(Reload(setup), "t230", DrawViews.Section);
            Assert.Equal(("T230", 200, -1, 25, 2700), (next.Part.Code, next.Part.Width, next.Part.Align, next.Part.Scale, next.FixedHeight));
            Assert.Empty(next.Part.Layers); // trát đang tắt: kiểu mới cũng không trát
            next.Apply(new SectionPartPatch { Coats = true }, Walls);
            next.Apply(new SectionPartPatch { TypeId = "t100" }, Walls);
            next.Apply(new SectionPartPatch { TypeId = "t110" }, Walls);
            Assert.Equal(2, next.Part.Layers.Count); // qua kiểu không trát rồi quay lại: vẫn có trát
            next.Apply(new SectionPartPatch { Touch = true }, Walls);
            Assert.Equal(0, next.FixedHeight);
        }

        [Fact]
        public void Setup_KeepsATypedSize_WhileTheSameTypeIsInUse()
        {
            SectionSetup setup = Start(null, "t110");
            setup.Apply(new SectionPartPatch { Width = 150 }, Walls);
            Assert.Equal(150, Start(Reload(setup), "t110").Part.Width);
            Assert.Equal(200, Start(Reload(setup), "t230").Part.Width);
        }

        [Fact]
        public void Setup_KeepsTypedCoats_WhenTheTypedWidthIsAnotherType()
        {
            SectionSetup setup = Start(null, "t110");
            setup.Apply(new SectionPartPatch { Width = 200 }, Walls); // đúng cỡ T230: từ đây là T230
            setup.Apply(new SectionPartPatch { LayerSide = SectionSides.Left, LayerThickness = 25 }, Walls);
            SectionSetup next = Start(Reload(setup), "t230");
            Assert.Equal(("T230", 200, 25), (next.Part.Code, next.Part.Width, next.Part.LayerAt(SectionSides.Left)));
        }

        [Fact]
        public void Setup_FollowsATypeThatWasResized()
        {
            SectionSetup setup = Start(null, "t110");
            var edited = new List<SectionType> { new SectionType("t110", "T110", 90, materialId: "brick-fired", leftCoat: 10, rightCoat: 10) };
            SectionSetup next = SectionSetup.Start(Reload(setup), SolidKinds.Wall, DrawViews.Section, edited, "t110", 100);
            Assert.Equal((90, 10), (next.Part.Width, next.Part.LayerAt(SectionSides.Left)));
        }

        [Fact]
        public void Setup_OfAnotherView_StartsFresh()
        {
            SectionSetup setup = Start(Start(null, "t110"), "t110", DrawViews.Elevation);
            Assert.Equal((DrawViews.Elevation, string.Empty), (setup.Part.View, setup.Part.MaterialId));
            setup.Apply(new SectionPartPatch { TypeId = "t230" }, Walls);
            Assert.Equal((string.Empty, 0), (setup.Part.MaterialId, setup.Part.Layers.Count)); // mặt đứng vẫn chỉ nét thấy
        }

        [Fact]
        public void Setup_BeamHeightBelongsToTheBeam_NotToTheCommand()
        {
            SectionSetup setup = SectionSetup.Start(null, SolidKinds.Beam, DrawViews.Section, Beams, "d1", 50);
            setup.Apply(new SectionPartPatch { Height = 450 }, Beams);
            Assert.Equal((450, 0), (setup.Part.Height, setup.FixedHeight));
        }

        // ---------- Chạm lại, gõ chiều dài ----------
        [Fact]
        public void Retouch_ReachesTheNewFloorAndCeiling()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 10000, -120, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 10000, 3880, 4000), true, SolidKinds.Slab);
            var wall = new SectionPart { Kind = SolidKinds.Wall, Width = 200, Height = 3480 };
            Box(SectionPlacer.Retouch(wall, SectionShapes.Rect(100, 300, 0, 3480), scene)?.Outline, 100, 0, 300, 3880);
            Assert.Null(SectionPlacer.Retouch(wall, SectionShapes.Rect(100, 300, 0, 3480), new SectionScene())); // không có gì để chạm
            Assert.Null(SectionPlacer.Retouch(new SectionPart { Kind = SolidKinds.Beam }, SectionShapes.Rect(100, 300, 0, 400), scene));
        }

        [Theory]
        [InlineData(3000, 500, false, 3000)] // bấm chuột: chỉ lấy phương ngang
        [InlineData(-3000, 0, true, -3000)] // gõ toạ độ
        [InlineData(1800, 2400, true, 1800)] // toạ độ gõ tròn số: đúng toạ độ đó
        [InlineData(-2598.0762113533, 1500, true, -3000)] // gõ 3000 khi con trỏ đang chếch 30°
        public void RunEnd_UsesTheTypedLength(double dx, double dy, bool typed, double expected)
        {
            Vector2 end = SectionPlacer.RunEnd(P(100, 50), P(100 + dx, 50 + dy), typed);
            Assert.Equal(100 + expected, end.X, 4);
            Assert.Equal(50, end.Y, 6);
        }

        [Fact]
        public void Finish_StoresTheRealHeightOfAWall_AndTheCoverOfABeam()
        {
            var draft = new SectionDraft { Outline = SectionShapes.Rect(0, 200, 0, 3480), Cover = 0 };
            Assert.Equal(3480, SectionPlacer.Finish(new SectionPart { Kind = SolidKinds.Wall, Id = "x" }, draft).Height);
            draft = new SectionDraft { Outline = SectionShapes.Rect(0, 200, 3200, 3480), Cover = 120 };
            SectionPart beam = SectionPlacer.Finish(new SectionPart { Kind = SolidKinds.Beam, Height = 400, Id = "x" }, draft);
            Assert.Equal((400, 120, string.Empty), (beam.Height, beam.Cover, beam.Id));
        }

        private static readonly List<SectionType> Doors = new List<SectionType>
        {
            SectionType.Of(new DoorType { Id = "d1", Code = "D1", Symbol = DoorSymbol.Door1, Width = 900, Height = 2200 }, null),
            SectionType.Of(new DoorType { Id = "s1", Code = "S1", Symbol = DoorSymbol.Window, Width = 1200, Height = 1400, SillHeight = 900 }, null),
            SectionType.Of(new DoorType { Id = "s2", Code = "S2", Symbol = DoorSymbol.Window, Width = 600, Height = 600, SillHeight = 1600 }, null),
        };

        [Fact]
        public void DoorTypes_BringTheirSillAndLintels()
        {
            SectionPart door = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, Doors[0], 25), window = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, Doors[1], 25);
            Assert.Equal((900, 2200, 0, 100, 0), (door.Width, door.Height, door.Hole!.Sill, door.Hole.LintelTop, door.Hole.LintelBottom));
            Assert.Equal((1200, 1400, 900, 100, 100), (window.Width, window.Height, window.Hole!.Sill, window.Hole.LintelTop, window.Hole.LintelBottom));
            Assert.Equal((DoorSymbol.Window, "S1", string.Empty), (window.Hole.Symbol, window.Code, window.MaterialId));
            Assert.Empty(window.Layers);
            var narrow = new LintelSettings { MinOpeningWidth = 1000, Height = 150 };
            Assert.Equal(0, SectionType.Of(new DoorType { Width = 900 }, narrow).LintelTop);
            Assert.Equal(150, SectionType.Of(new DoorType { Width = 1000 }, narrow).LintelTop);
        }

        /// <summary>Đổi kiểu: cao đáy người dùng đã đặt riêng thì giữ; đổi cửa đi ↔ cửa sổ thì theo kiểu mới.</summary>
        [Fact]
        public void ChangingADoorType_KeepsWhatTheUserSet()
        {
            SectionPart part = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, Doors[1], 25);
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "s2" }, Doors);
            Assert.Equal((600, 1600), (part.Height, part.Hole!.Sill));
            SectionPartEdits.Apply(part, new SectionPartPatch { Sill = 1000, LintelBottom = 0 }, Doors);
            Assert.Equal("s2", part.TypeId); // cao đáy là của từng cửa, không đổi kiểu
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "s1" }, Doors);
            Assert.Equal((1400, 1000, 0, 100), (part.Height, part.Hole.Sill, part.Hole.LintelBottom, part.Hole.LintelTop));
            SectionPartEdits.Apply(part, new SectionPartPatch { TypeId = "d1" }, Doors);
            Assert.Equal((2200, 0, DoorSymbol.Door1), (part.Height, part.Hole.Sill, part.Hole.Symbol));
            SectionPartEdits.Apply(part, new SectionPartPatch { Height = 2300 }, Doors);
            Assert.Equal((string.Empty, 2300), (part.TypeId, part.Height));
            SectionPartEdits.Apply(part, new SectionPartPatch { View = DrawViews.Elevation, Sill = -5 }, Doors);
            Assert.Equal((DrawViews.Section, 0), (part.View, part.Hole.Sill));
        }

        [Fact]
        public void HoleOutline_MovesWithTheSill_AndGrowsAtTheHead()
        {
            SectionPart before = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, Doors[1], 25), after = before.Clone();
            SectionPartEdits.Apply(after, new SectionPartPatch { Sill = 1000, Height = 1200, Width = 5000 }, Doors);
            Assert.True(SectionShapes.Same(SectionShapes.Rect(0, 220, 1000, 2200), SectionPartEdits.Outline(before, after, SectionShapes.Rect(0, 220, 900, 2300)))); // bề ngang là tường

            before.View = after.View = DrawViews.Elevation;
            after.Width = 1800;
            Assert.True(SectionShapes.Same(SectionShapes.Rect(-300, 1500, 1000, 2200), SectionPartEdits.Outline(before, after, SectionShapes.Rect(0, 1200, 900, 2300))));
            before.Align = after.Align = -1;
            Assert.True(SectionShapes.Same(SectionShapes.Rect(0, 1800, 1000, 2200), SectionPartEdits.Outline(before, after, SectionShapes.Rect(0, 1200, 900, 2300))));
        }

        /// <summary>Hốc: đổi sâu giữ miệng, đổi phía là đổi miệng sang mặt kia.</summary>
        [Fact]
        public void Niche_KeepsItsMouth()
        {
            SectionType type = SectionType.Niche(600, 700, 100, 900, 100, 0);
            SectionPart before = SectionPartEdits.New(SectionHoleKinds.Niche, DrawViews.Section, type, 25), after = before.Clone();
            Assert.Equal((600, 700, 100, 900), (before.Width, before.Height, before.Hole!.Depth, before.Hole.Sill));
            SectionPartEdits.Apply(after, new SectionPartPatch { Depth = 150 }, new[] { type });
            Assert.Equal((150, string.Empty), (after.Hole!.Depth, after.TypeId));
            var mouthRight = new List<Vector2> { new Vector2(220, 900), new Vector2(120, 900), new Vector2(120, 1600), new Vector2(220, 1600) };
            var deeper = new List<Vector2> { new Vector2(220, 900), new Vector2(70, 900), new Vector2(70, 1600), new Vector2(220, 1600) };
            Assert.True(SectionShapes.Same(deeper, SectionPartEdits.Outline(before, after, mouthRight)));
            Assert.Equal(new Vector2(70, 900), SectionPartEdits.Outline(before, after, mouthRight, flip: true)![0]);
        }

        [Fact]
        public void TurningALintelOnAgain_BringsBackErasedLines()
        {
            SectionPart part = SectionPartEdits.New(SectionHoleKinds.Opening, DrawViews.Section, Doors[1], 25);
            part.Hole!.SetOff(SectionHoles.LintelTop, true);
            part.Hole.SetOff(SectionHoles.Glass, true);
            SectionPartEdits.Apply(part, new SectionPartPatch { LintelTop = 150 }, Doors);
            Assert.False(part.Hole.IsOff(SectionHoles.LintelTop));
            Assert.True(part.Hole.IsOff(SectionHoles.Glass));
            SectionPartEdits.Apply(part, new SectionPartPatch { Frame = true }, Doors);
            Assert.Null(part.Hole.Off);
        }

        /// <summary>Cao đáy gõ lúc vẽ được nhớ; sửa kiểu trong bảng kiểu cửa thì theo số mới.</summary>
        [Fact]
        public void Setup_RemembersATypedSill_UntilTheTypeChanges()
        {
            SectionSetup setup = SectionSetup.Start(null, SectionHoleKinds.Opening, DrawViews.Section, Doors, "s1", 25);
            setup.Apply(new SectionPartPatch { Sill = 1100 }, Doors);
            setup.Part.Hole!.Bed = new SectionBed();
            SectionSetup again = SectionSetup.Start(setup, SectionHoleKinds.Opening, DrawViews.Section, Doors, "s1", 25);
            Assert.Equal((1100, "s1"), (again.Part.Hole!.Sill, again.Part.TypeId));
            Assert.Null(again.Part.Hole.Bed);
            var edited = new List<SectionType> { SectionType.Of(new DoorType { Id = "s1", Code = "S1", Symbol = DoorSymbol.Window, Width = 1200, Height = 1400, SillHeight = 800 }, null) };
            Assert.Equal(800, SectionSetup.Start(setup, SectionHoleKinds.Opening, DrawViews.Section, edited, "s1", 25).Part.Hole!.Sill);
            Assert.Equal(1600, SectionSetup.Start(setup, SectionHoleKinds.Opening, DrawViews.Section, Doors, "s2", 25).Part.Hole!.Sill);
        }

        [Fact]
        public void Setup_FollowsPlasterChangedInTheTypeTable()
        {
            var before = new List<SectionType> { new SectionType("w", "T220", 220, materialId: "brick", leftCoat: 15, rightCoat: 15) };
            var after = new List<SectionType> { new SectionType("w", "T220", 220, materialId: "brick", leftCoat: 20, rightCoat: 15) };
            SectionSetup setup = SectionSetup.Start(null, SolidKinds.Wall, DrawViews.Section, before, "w", 25);
            Assert.Equal(20, SectionSetup.Start(setup, SolidKinds.Wall, DrawViews.Section, after, "w", 25).Part.LayerAt(SectionSides.Left));
        }
    }
}
