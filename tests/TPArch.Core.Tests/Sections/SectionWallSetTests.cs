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
    public class SectionWallSetTests
    {
        private const int WallKey = 1, HoleKey = 50;

        private static readonly Dictionary<string, Func<Vector2, Vector2>> Ways = new Dictionary<string, Func<Vector2, Vector2>>
        {
            ["yên"] = p => p,
            ["dời"] = p => new Vector2(p.X + 5123.4, p.Y - 812.7),
            ["lật"] = p => new Vector2(-p.X + 300, p.Y),
            ["xoay"] = p => new Vector2((p.X * 0.6) - (p.Y * 0.8), (p.X * 0.8) + (p.Y * 0.6)),
            ["xoay 180"] = p => new Vector2(-p.X, -p.Y),
        };

        public static TheoryData<string> EveryWay()
        {
            var data = new TheoryData<string>();
            foreach (string way in Ways.Keys)
            {
                data.Add(way);
            }

            return data;
        }

        private static SectionPart Wall(double thick = 200, double left = 15, double right = 20, double height = 3600)
        {
            var part = new SectionPart { Id = "w", Kind = SolidKinds.Wall, TypeId = "t", Code = "T", MaterialId = "brick", Width = thick, Height = height };
            part.SetLayer(SectionSides.Left, left);
            part.SetLayer(SectionSides.Right, right);
            return part;
        }

        private static SectionPart Hole(string symbol, double height, double sill, double top = 100, double bottom = 0) => new SectionPart
        {
            Id = "h", Kind = SectionHoleKinds.Opening, Width = 1200, Height = height,
            Hole = new SectionHole { Symbol = symbol, Sill = sill, LintelTop = top, LintelBottom = bottom },
        };

        private static SectionPart Niche(double depth = 100) => new SectionPart
        {
            Id = "n", Kind = SectionHoleKinds.Niche, Width = 600, Height = 600, Hole = new SectionHole { Depth = depth, Sill = 900, LintelTop = 100 },
        };

        private static SectionWallSet Set(Func<Vector2, Vector2> move, SectionPart? wall = null, double height = 3600)
        {
            var set = new SectionWallSet();
            wall ??= Wall(height: height);
            set.Put(WallKey, wall, SectionShapes.Rect(0, wall.Width, 0, height).Select(move).ToList());
            return set;
        }

        private static List<Vector2> At(Func<Vector2, Vector2> move, double x0, double x1, double y0, double y1) =>
            new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) }.Select(move).ToList();

        private static void Same(IReadOnlyList<Vector2> expected, IReadOnlyList<Vector2> actual) =>
            Assert.True(SectionShapes.Same(expected, actual, 1e-3), string.Join(" ", actual) + " ≠ " + string.Join(" ", expected));

        private static void HasStrip(SectionWallChange wall, IReadOnlyList<Vector2> corners)
        {
            List<List<Vector2>?> strips = wall.Part.Layers.Select(l => SectionShapes.Layer(SolidKinds.Wall, wall.Outline, l)).ToList();
            Assert.Contains(strips, s => s != null && corners.All(c => s.Any(p => p.IsEqualTo(c, 1e-3))));
        }

        [Theory]
        [MemberData(nameof(EveryWay))]
        public void Window_SplitsTheWall_KeepsPlasterUpToTheFinishedEdge(string way)
        {
            Func<Vector2, Vector2> move = Ways[way];
            SectionWallSet set = Set(move);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900, bottom: 100), At(move, 0, 200, 900, 2300), adapt: true);
            Same(At(move, -15, 220, 900, 2300), outline); // ô = mặt hoàn thiện
            Assert.Equal((235, 15, 215), (hole.Hole!.Depth, hole.Hole.Bed!.Core0, hole.Hole.Bed.Core1));
            Assert.Equal((20, 900, 1300), (hole.Hole.Bed.Coat, hole.Hole.Bed.Below, hole.Hole.Bed.Above));
            Assert.Equal(900, set.SillOf(hole, outline));
            Assert.True(set.Stands(hole, outline));

            List<SectionWallChange> changes = set.Changes(out List<int> erased);
            Assert.Empty(erased);
            Assert.Equal(new[] { -1, WallKey }, changes.Select(c => c.Key).OrderBy(k => k));
            Assert.All(changes, c => Assert.Equal((WallKey, 2, "brick", 200), (c.From, c.Part.Layers.Count, c.Part.MaterialId, c.Part.Width)));
            SectionWallChange upper = changes.Single(c => c.Key == WallKey), lower = changes.Single(c => c.Key == -1); // tường cũ ở lại mảnh lớn hơn
            Same(At(move, 0, 200, 0, 780), lower.Outline); // 900 − vữa bọc 20 − đà 100
            Same(At(move, 0, 200, 2420, 3600), upper.Outline);
            Assert.Equal((780, 1180), (lower.Part.Height, upper.Part.Height));
            HasStrip(lower, At(move, -15, 0, 0, 900)); // vữa mặt tường chạy qua đà tới đúng mép ô
            HasStrip(lower, At(move, 200, 220, 0, 900));
            HasStrip(upper, At(move, -15, 0, 2300, 3600));
            HasStrip(upper, At(move, 200, 220, 2300, 3600));
            Assert.Equal((15, 20), (upper.Part.LayerAt(SectionSides.Left), upper.Part.LayerAt(SectionSides.Right))); // mặt trái vẫn là mặt trái
        }

        /// <summary>Bảng nhỏ hỏi trước khi đổi cả cột tường: cửa, tường nét thấy, tường đã lấy ra không phải tường cắt.</summary>
        [Fact]
        public void IsWall_OnlyForCutWallsStillInTheSet()
        {
            SectionWallSet set = Set(p => p);
            set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), At(p => p, 0, 200, 900, 2300), adapt: true);
            SectionPart seen = Wall();
            seen.View = DrawViews.Elevation;
            set.Put(7, seen, SectionShapes.Rect(5000, 8000, 0, 3600));
            Assert.Equal((true, false, false, false), (set.IsWall(WallKey), set.IsWall(HoleKey), set.IsWall(7), set.IsWall(99)));
            set.Remove(WallKey);
            Assert.False(set.IsWall(WallKey));
        }

        [Theory]
        [MemberData(nameof(EveryWay))]
        public void TakingTheWindowAway_LeavesTheWallAsItWas(string way)
        {
            Func<Vector2, Vector2> move = Ways[way];
            SectionWallSet set = Set(move);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900, bottom: 100), At(move, 0, 200, 900, 2300), adapt: true);
            Assert.True(set.Heal(HoleKey, hole, outline));
            Assert.Empty(set.Changes(out List<int> erased)); // y như cũ: không ghi gì
            Assert.Empty(erased);
        }

        /// <summary>Đọc lại từ bản vẽ (hai mảnh riêng) rồi mới xóa cửa: một tường liền, vữa liền, mảnh thừa bỏ.</summary>
        [Theory]
        [MemberData(nameof(EveryWay))]
        public void HealingFromTheDrawing_JoinsTwoPieces(string way)
        {
            Func<Vector2, Vector2> move = Ways[way];
            SectionWallSet first = Set(move);
            (SectionPart hole, List<Vector2> outline) = first.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900, bottom: 100), At(move, 0, 200, 900, 2300), adapt: true);
            var drawing = new SectionWallSet();
            foreach (SectionWallChange change in first.Changes(out _))
            {
                drawing.Put(change.Key > 0 ? change.Key : 2, change.Part, change.Outline);
            }

            drawing.Put(HoleKey, hole, outline);
            Assert.True(drawing.Stands(hole, outline));
            Assert.True(drawing.Heal(HoleKey, hole, outline));
            SectionWallChange whole = Assert.Single(drawing.Changes(out List<int> erased));
            Assert.Equal((WallKey, 2), (whole.Key, Assert.Single(erased)));
            Same(At(move, 0, 200, 0, 3600), whole.Outline);
            Assert.Equal(2, whole.Part.Layers.Count);
            Assert.All(whole.Part.Layers, l => Assert.Equal((0, 0, 0), (l.Edge, l.Start, l.End)));
        }

        [Fact]
        public void Door_StandsOnTheFloor_OnlyTheWallAboveIsLeft()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart door, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Door1, 2200, 0), SectionShapes.Rect(0, 200, 0, 2200), adapt: true);
            SectionWallChange upper = Assert.Single(set.Changes(out List<int> erased));
            Assert.Empty(erased);
            Assert.Equal(WallKey, upper.Key);
            Same(SectionShapes.Rect(0, 200, 2320, 3600), upper.Outline);
            HasStrip(upper, SectionShapes.Rect(-15, 0, 2200, 3600));
            Assert.True(set.Heal(HoleKey, door, outline));
            Assert.Empty(set.Changes(out _));
        }

        /// <summary>Cửa ngay dưới dầm: lanh tô chiếm hết phần trên, tường không còn mảnh nào; xóa cửa vẫn có lại tường.</summary>
        [Fact]
        public void Door_UnderABeam_TakesTheWholeWall_AndGivesItBack()
        {
            SectionWallSet set = Set(p => p, height: 2320);
            (SectionPart door, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Door1, 2200, 0), SectionShapes.Rect(0, 200, 0, 2200), adapt: true);
            Assert.Empty(set.Changes(out List<int> erased));
            Assert.Equal(new[] { WallKey }, erased);
            Assert.Equal(2, door.Hole!.Bed!.Coats!.Count); // vữa hai bên lanh tô: cửa giữ hộ
            Assert.Contains(SectionHoles.Bits(door, outline), b => b.Key == SectionHoles.CoatPrefix + "2" && b.Points.Max(p => p.Y) == 2320);
            Assert.Equal("T", door.Hole.Bed.Wall!.Code);

            var drawing = new SectionWallSet();
            drawing.Put(HoleKey, door, outline);
            Assert.True(drawing.Stands(door, outline));
            Assert.True(drawing.Heal(HoleKey, door, outline));
            SectionWallChange wall = Assert.Single(drawing.Changes(out _));
            Assert.Equal((-1, -1, "brick"), (wall.Key, wall.From, wall.Part.MaterialId));
            Same(SectionShapes.Rect(0, 200, 0, 2320), wall.Outline);
            Assert.Equal((15, 20), (wall.Part.LayerAt(SectionSides.Left), wall.Part.LayerAt(SectionSides.Right)));
        }

        [Theory]
        [MemberData(nameof(EveryWay))]
        public void Niche_BitesOneFace_AndComesBack(string way)
        {
            Func<Vector2, Vector2> move = Ways[way];
            SectionWallSet set = Set(move);
            var mouthRight = new[] { new Vector2(200, 900), new Vector2(100, 900), new Vector2(100, 1500), new Vector2(200, 1500) }.Select(move).ToList();
            (SectionPart niche, List<Vector2> outline) = set.Cut(HoleKey, Niche(), mouthRight, adapt: true);
            Same(new[] { new Vector2(220, 900), new Vector2(120, 900), new Vector2(120, 1500), new Vector2(220, 1500) }.Select(move).ToList(), outline); // sâu tính từ mặt hoàn thiện
            Assert.Equal((20, 100, false), (niche.Hole!.Bed!.Core0, niche.Hole.Bed.Core1, niche.Hole.Bed.Through));
            SectionWallChange wall = Assert.Single(set.Changes(out List<int> erased));
            Assert.Empty(erased);
            Assert.Equal((WallKey, 8, 200, 3600), (wall.Key, wall.Outline.Count, wall.Part.Width, wall.Part.Height));
            Assert.Equal(200 * 3600 - (80 * 700), Math.Abs(Polyline2.SignedArea(wall.Outline)), 1);
            Assert.True(SectionShapes.Measure(SolidKinds.Wall, wall.Outline).IsNotched);
            Assert.Equal(new[] { SectionSides.Left, SectionSides.Right, SectionSides.Right }, wall.Part.Layers.Select(l => l.Side).OrderBy(s => s));
            HasStrip(wall, At(move, -15, 0, 0, 3600)); // lưng hốc: vữa còn nguyên
            HasStrip(wall, At(move, 200, 220, 0, 900));
            HasStrip(wall, At(move, 200, 220, 1500, 3600));

            var drawing = new SectionWallSet();
            drawing.Put(WallKey, wall.Part, wall.Outline);
            Assert.True(drawing.Stands(niche, outline));
            Assert.True(drawing.Heal(HoleKey, niche, outline));
            wall = Assert.Single(drawing.Changes(out _));
            Same(At(move, 0, 200, 0, 3600), wall.Outline);
            Assert.Equal(2, wall.Part.Layers.Count);
        }

        [Fact]
        public void Niche_DeeperThanTheWall_GoesThrough()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart niche, _) = set.Cut(HoleKey, Niche(300), SectionShapes.Rect(-15, 285, 900, 1500), adapt: true);
            Assert.True(niche.Hole!.Bed!.Through);
            Assert.Equal(2, set.Changes(out _).Count);
        }

        [Fact]
        public void Niche_ShallowerThanThePlaster_LeavesTheWall()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart niche, _) = set.Cut(HoleKey, Niche(10), SectionShapes.Rect(-15, -5, 900, 1500), adapt: true);
            Assert.Null(niche.Hole!.Bed);
            Assert.Empty(set.Changes(out _));
        }

        /// <summary>Dời, chép cả cụm tường + cửa: chỗ mới đã đúng, không khoét thêm. Người dùng dời riêng một mảnh: không liền bừa.</summary>
        [Fact]
        public void MovedTogether_IsLeftAlone_ButATornWallIsNotHealed()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            List<SectionWallChange> pieces = set.Changes(out _);
            var shift = new Vector2(4000, 150);
            var moved = new SectionWallSet();
            var torn = new SectionWallSet();
            for (int i = 0; i < pieces.Count; i++)
            {
                moved.Put(i + 1, pieces[i].Part, pieces[i].Outline.Select(p => p + shift).ToList());
                torn.Put(i + 1, pieces[i].Part, pieces[i].Outline.Select(p => i == 0 ? p + new Vector2(30, 0) : p).ToList());
            }

            Assert.True(moved.Stands(hole, outline.Select(p => p + shift).ToList()));
            Assert.False(moved.Stands(hole, outline));
            Assert.False(torn.Stands(hole, outline));
            Assert.False(torn.Heal(HoleKey, hole, outline));
            Assert.Empty(torn.Changes(out List<int> erased));
            Assert.Empty(erased);
        }

        /// <summary>Cửa đứng riêng chưa có tường: kéo tường qua thì tường tự hở, cửa nhận bề dày tường.</summary>
        [Fact]
        public void WallDrawnThroughAStandingOpening_OpensUp()
        {
            var set = new SectionWallSet();
            (SectionPart alone, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(20, 180, 900, 2300), adapt: true);
            Assert.Null(alone.Hole!.Bed);
            Same(SectionShapes.Rect(20, 180, 900, 2300), outline);
            Assert.True(set.Stands(alone, outline));

            set.Put(WallKey, Wall(), SectionShapes.Rect(0, 200, 0, 3600));
            Assert.False(set.Stands(alone, outline));
            SectionHoleChange hole = Assert.Single(set.Take(WallKey));
            Same(SectionShapes.Rect(-15, 220, 900, 2300), hole.Outline);
            Assert.NotNull(hole.Part.Hole!.Bed);
            Assert.Equal(2, set.Changes(out _).Count);
            Assert.Empty(set.Take(WallKey));
        }

        /// <summary>Đổi bề dày ở một mảnh = đổi cả tường: liền, đổi, khoét lại hai ô theo bề dày mới.</summary>
        [Fact]
        public void ChangingOnePiece_ChangesTheWholeWall_AndItsOpenings()
        {
            SectionWallSet set = Set(p => p);
            set.Cut(HoleKey, Hole(DoorSymbol.Window, 600, 2400), SectionShapes.Rect(0, 200, 2400, 3000), adapt: true);
            set.Cut(HoleKey + 1, Hole(DoorSymbol.Door1, 2000, 0), SectionShapes.Rect(0, 200, 0, 2000), adapt: true);
            List<SectionWallChange> pieces = set.Changes(out _);
            Assert.Equal(2, pieces.Count);

            var drawing = new SectionWallSet();
            for (int i = 0; i < pieces.Count; i++)
            {
                drawing.Put(i + 1, pieces[i].Part, pieces[i].Outline);
            }

            foreach (KeyValuePair<int, (SectionPart Part, List<Vector2> Outline)> hole in set.Holes)
            {
                drawing.Put(hole.Key, hole.Value.Part, hole.Value.Outline);
            }

            Assert.Equal(2400, drawing.SillOf(set.Holes[HoleKey].Part, set.Holes[HoleKey].Outline)); // qua cả ô cửa đi ở dưới
            int calls = 0;
            (SectionPart, List<Vector2>?) Thin(SectionPart part, List<Vector2> ring)
            {
                calls++;
                Assert.Equal((200, 3600, 4), (part.Width, part.Height, ring.Count));
                part.Width = 100;
                return (part, SectionShapes.ResizeRect(ring, 100, null, 0, false));
            }

            List<SectionHoleChange> holes = drawing.EditWall(1, Thin);
            Assert.Equal(2, holes.Count);
            Assert.All(holes, h => Assert.Equal(135, h.Part.Hole!.Depth));
            Assert.All(holes, h => Assert.Equal((35, 170), (h.Outline.Min(p => p.X), h.Outline.Max(p => p.X))));
            Assert.Empty(drawing.EditWall(2, Thin)); // mảnh kia cùng cột: đã đổi rồi
            Assert.Equal(1, calls);
            List<SectionWallChange> thin = drawing.Changes(out List<int> erased);
            Assert.Empty(erased);
            Assert.Equal(new[] { 1, 2 }, thin.Select(c => c.Key).OrderBy(k => k)); // hai mảnh cũ, sửa tại chỗ
            Assert.All(thin, c => Assert.Equal(100, c.Part.Width));
        }

        [Fact]
        public void ColumnAt_FindsTheWallUnderTheCursor_WithItsOpenings()
        {
            SectionWallSet set = Set(p => p);
            set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            Assert.Null(set.ColumnAt(new Vector2(400, 1000), 50));
            SectionColumn column = set.ColumnAt(new Vector2(250, 3000), 50)!;
            Assert.Equal((0, 200, -15, 220), (column.X0, column.X1, column.Face0, column.Face1));
            Assert.Equal((0, 3600), (column.Bottom, column.Top)); // đi qua chỗ cửa sổ
            Assert.Equal((900, 2300), Assert.Single(column.Taken));
        }

        [Fact]
        public void HasWall_SeesTheWallAroundItsOpenings()
        {
            SectionWallSet set = Set(p => p);
            Assert.True(set.HasWall(SectionShapes.Rect(0, 200, 0, 3600)));
            set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            Assert.True(set.HasWall(SectionShapes.Rect(0, 200, 0, 3600)));
            Assert.False(set.HasWall(SectionShapes.Rect(0, 100, 0, 3600)));
            Assert.False(set.HasWall(SectionShapes.Rect(0, 200, 0, 3900)));
        }

        /// <summary>Đầu tường xiên theo bản thang: khoét cửa xong đầu xiên còn nguyên.</summary>
        [Fact]
        public void SlopedTop_SurvivesCuttingAndHealing()
        {
            var ring = new List<Vector2> { new Vector2(0, 0), new Vector2(200, 0), new Vector2(200, 3000), new Vector2(0, 2800) };
            var set = new SectionWallSet();
            set.Put(WallKey, Wall(height: 3000), ring);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Door1, 2200, 0), SectionShapes.Rect(0, 200, 0, 2200), adapt: true);
            Assert.InRange(hole.Hole!.Bed!.Above, 600, 640); // chỗ thấp nhất
            SectionWallChange upper = Assert.Single(set.Changes(out _));
            Same(new List<Vector2> { new Vector2(0, 2320), new Vector2(200, 2320), new Vector2(200, 3000), new Vector2(0, 2800) }, upper.Outline);
            Assert.True(set.Heal(HoleKey, hole, outline));
            Assert.Empty(set.Changes(out _));
        }

        [Fact]
        public void ElevationOpenings_NeverTouchWalls()
        {
            SectionWallSet set = Set(p => p);
            SectionPart hole = Hole(DoorSymbol.Window, 1400, 900);
            hole.View = DrawViews.Elevation;
            (SectionPart part, List<Vector2> outline) = set.Cut(HoleKey, hole, SectionShapes.Rect(-500, 700, 900, 2300), adapt: true);
            Assert.Null(part.Hole!.Bed);
            Assert.True(set.Stands(part, outline));
            Assert.Empty(set.Changes(out _));
        }

        /// <summary>Kéo cửa lên 300 trong cùng tường: chỗ cũ liền, chỗ mới hở, cao đáy cộng thêm; xê ngang vài mm thì giữ nguyên.</summary>
        [Fact]
        public void MovedAlongTheWall_TheSillFollows()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            hole.Hole!.Sill = 4500; // tính từ sàn khác, không phải chân tường
            List<Vector2> next = outline.Select(p => p + new Vector2(6, 300)).ToList();
            SectionHoleChange change = Assert.Single(set.Move(new[] { new SectionHoleMove(HoleKey, hole, next, hole, outline) }));
            (SectionPart moved, List<Vector2> shape) = (change.Part, change.Outline);
            Same(next, shape);
            Assert.Equal(4800, moved.Hole!.Sill);
            Assert.Equal((9, 209), (moved.Hole.Bed!.Core0, moved.Hole.Bed.Core1));
            Assert.Equal(new[] { 1180d, 2720d }, set.Changes(out _).Select(c => c.Outline.Min(p => p.Y) == 0 ? c.Outline.Max(p => p.Y) : c.Outline.Min(p => p.Y)).OrderBy(y => y));
        }

        /// <summary>Kéo cửa sang tường khác mỏng hơn: tường cũ liền lại, cửa theo bề dày và chân tường mới.</summary>
        [Fact]
        public void MovedToAnotherWall_TakesItsThickness()
        {
            SectionWallSet set = Set(p => p);
            set.Put(2, Wall(100, 15, 15), SectionShapes.Rect(3000, 3100, 500, 3600));
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            SectionHoleChange change = Assert.Single(set.Move(new[] { new SectionHoleMove(HoleKey, hole, outline.Select(p => p + new Vector2(2950, 700)).ToList(), hole, outline) }));
            (SectionPart moved, List<Vector2> shape) = (change.Part, change.Outline);
            Same(SectionShapes.Rect(2985, 3115, 1600, 3000), shape);
            Assert.Equal((1100, 130), (moved.Hole!.Sill, moved.Hole.Depth));
            List<SectionWallChange> changes = set.Changes(out List<int> erased);
            Assert.Empty(erased);
            Assert.Equal(new[] { 2, 2 }, changes.Select(c => c.From)); // tường cũ y như trước nên không ghi
        }

        [Fact]
        public void MovedOffTheWall_StandsAlone_AndTheWallCloses()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            SectionHoleChange change = Assert.Single(set.Move(new[] { new SectionHoleMove(HoleKey, hole, outline.Select(p => p + new Vector2(900, 0)).ToList(), hole, outline) }));
            (SectionPart moved, List<Vector2> shape) = (change.Part, change.Outline);
            Same(outline.Select(p => p + new Vector2(900, 0)).ToList(), shape);
            Assert.Null(moved.Hole!.Bed);
            Assert.Equal(900, moved.Hole.Sill);
            Assert.Empty(set.Changes(out _));
        }

        /// <summary>Hai cửa sổ chồng nhau dời một lượt: liền cả hai chỗ cũ rồi mới khoét — tường không bị rách.</summary>
        [Fact]
        public void TwoOpeningsMovedTogether_LeaveACleanWall()
        {
            SectionWallSet set = Set(p => p, height: 7000);
            (SectionPart low, List<Vector2> lowAt) = set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            (SectionPart high, List<Vector2> highAt) = set.Cut(HoleKey + 1, Hole(DoorSymbol.Window, 1400, 2600), SectionShapes.Rect(0, 200, 2600, 4000), adapt: true);
            var up = new Vector2(0, 1200);
            List<SectionHoleChange> moved = set.Move(new[]
            {
                new SectionHoleMove(HoleKey, low, lowAt.Select(p => p + up).ToList(), low, lowAt),
                new SectionHoleMove(HoleKey + 1, high, highAt.Select(p => p + up).ToList(), high, highAt),
            });
            Assert.Equal(new[] { 2100d, 3800 }, moved.Select(m => m.Part.Hole!.Sill));
            List<SectionWallChange> pieces = set.Changes(out _);
            Assert.Equal(new[] { 0d, 2080, 3620, 3780, 5320, 7000 }, pieces.SelectMany(c => new[] { c.Outline.Min(p => p.Y), c.Outline.Max(p => p.Y) }).OrderBy(y => y));
            Assert.All(moved, m => Assert.True(set.Stands(m.Part, m.Outline)));
        }

        /// <summary>Hốc nhận từ hình chữ nhật có sẵn: miệng là cạnh nằm trên mặt tường.</summary>
        [Fact]
        public void NicheFromLines_OpensAtTheWallFace()
        {
            SectionWallSet set = Set(p => p);
            List<Vector2> left = SectionShapes.Rect(-15, 85, 900, 1500), right = SectionShapes.Rect(120, 220, 900, 1500);
            Assert.Equal(new Vector2(-15, 900), set.Faced(Niche(), left)[0]);
            Assert.Equal(new Vector2(220, 900), set.Faced(Niche(), right)[0]);
        }

        [Fact]
        public void WallTurnedIntoAnElevation_LetsGoOfItsOpenings()
        {
            SectionWallSet set = Set(p => p);
            set.Cut(HoleKey, Hole(DoorSymbol.Window, 1400, 900), SectionShapes.Rect(0, 200, 900, 2300), adapt: true);
            SectionHoleChange hole = Assert.Single(set.EditWall(WallKey, (part, ring) =>
            {
                part.View = DrawViews.Elevation;
                return (part, null);
            }));
            Assert.Null(hole.Part.Hole!.Bed);
            SectionWallChange wall = Assert.Single(set.Changes(out _));
            Assert.Equal((4, DrawViews.Elevation), (wall.Outline.Count, wall.Part.View));
        }

        /// <summary>Cao hơn / thấp xuống tại chỗ (gõ số trên bảng nhỏ): tường hở theo.</summary>
        [Fact]
        public void ResizedInPlace_TheWallFollows()
        {
            SectionWallSet set = Set(p => p);
            (SectionPart hole, List<Vector2> outline) = set.Cut(HoleKey, Hole(DoorSymbol.Door1, 2200, 0), SectionShapes.Rect(0, 200, 0, 2200), adapt: true);
            SectionPart taller = hole.Clone();
            taller.Height = 2600;
            SectionHoleChange change = Assert.Single(set.Move(new[] { new SectionHoleMove(HoleKey, taller, SectionPartEdits.Outline(hole, taller, outline)!, hole, outline) }));
            (SectionPart next, List<Vector2> shape) = (change.Part, change.Outline);
            Same(SectionShapes.Rect(-15, 220, 0, 2600), shape);
            Assert.Equal(0, next.Hole!.Sill);
            Same(SectionShapes.Rect(0, 200, 2720, 3600), Assert.Single(set.Changes(out _)).Outline);
        }

        /// <summary>Cửa đã dời tay trong bề dày tường: sang tường khác vẫn cách mặt chừng đó, trừ khi thân thò ra ngoài tường mỏng.</summary>
        [Theory]
        [InlineData(200, 150, 150.0)]
        [InlineData(200, -20, -20.0)] // cùng bề dày: cố ý thò ra ngoài thì vẫn thò
        [InlineData(300, 150, 150.0)]
        [InlineData(100, 60, 60.0)]
        [InlineData(100, 150, null)]
        [InlineData(100, -20, null)]
        public void HandPlacedBody_StaysThatFarFromTheFace_UnlessItWouldStickOut(double core, double offset, double? kept)
        {
            SectionWallSet set = Set(p => p, Wall(core));
            SectionPart door = Hole(DoorSymbol.Window, 1400, 900);
            door.Hole!.Offset = offset;
            (SectionPart part, List<Vector2> shape) = set.Fit(door, SectionShapes.Rect(-20, 215, 900, 2300), adapt: true);
            Assert.NotNull(part.Hole!.Bed);
            Same(SectionShapes.Rect(-15, core + 20, 900, 2300), shape);
            Assert.Equal(kept, part.Hole.Offset);
        }
    }
}
