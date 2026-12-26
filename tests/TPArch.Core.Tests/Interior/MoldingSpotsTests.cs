using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    public class MoldingSpotsTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static CeilingMolding Item(string place) => CeilingMolding.Create(MoldingPlaces.BuiltIn(place)[0], MoldingKinds.Plan, place);

        private static SectionScene Room()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 5000, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 5000, 2800, 2900), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 200, 0, 2800), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(4000, 4200, 0, 2800), true, SolidKinds.Wall);
            return scene;
        }

        [Fact]
        public void MiddleOfTheRoom_OneClickIsTheWholeRun_CeilingUp_SkirtingDown()
        {
            MoldingSpot ceiling = MoldingSpots.Find(Room(), P(2000, 1400), Item(MoldingPlaces.Ceiling), 150, false)!;
            MoldingRun run = Assert.Single(ceiling.Runs);
            Assert.Equal((200, 4000, 2800), ((int)run.StartX, (int)run.EndX, (int)run.OriginY));
            Assert.Equal((MoldingEnds.Cut, MoldingEnds.Cut), (run.EndA, run.EndB));

            MoldingSpot floor = MoldingSpots.Find(Room(), P(2000, 1400), Item(MoldingPlaces.Floor), 150, false)!;
            Assert.Equal(0, Assert.Single(floor.Runs).OriginY);
        }

        [Fact]
        public void NearAWall_IsThatCorner_ProfileTurnedIntoTheRoom()
        {
            MoldingSpot left = MoldingSpots.Find(Room(), P(300, 1400), Item(MoldingPlaces.Ceiling), 150, false)!;
            Assert.False(left.IsWhole);
            Assert.False(left.Flip);
            Assert.Equal(P(200, 2800), left.Corner);
            MoldingSpot right = MoldingSpots.Find(Room(), P(3900, 1400), Item(MoldingPlaces.Ceiling), 150, false)!;
            Assert.True(right.Flip);
            Assert.Equal(P(4000, 2800), right.Corner);
        }

        [Fact]
        public void NarrowRoom_KeepsAMiddle()
        {
            Assert.True(MoldingSpots.Find(Room(), P(2000, 1400), Item(MoldingPlaces.Floor), 5000, false)!.IsWhole); // phóng rất xa: vẫn bấm được cả dải
        }

        [Fact]
        public void ElevationSkirting_StopsAtTheDoor_UnlessContinuous()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 6000, 0, 3000), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(1000, 1900, 0, 2200), true, SectionHoleKinds.Opening);
            CeilingMolding skirting = Item(MoldingPlaces.Floor);
            MoldingSpot spot = MoldingSpots.Find(scene, P(3000, 500), skirting, 100, true)!;
            Assert.Equal(new[] { (0, 1000), (1900, 6000) }, spot.Runs.Select(r => ((int)r.StartX, (int)r.EndX)));
            Assert.Equal(new[] { (MoldingEnds.Cut, MoldingEnds.Open), (MoldingEnds.Open, MoldingEnds.Cut) }, spot.Runs.Select(r => (r.EndA, r.EndB)));

            skirting.Continuous = true;
            Assert.Equal(6000, Assert.Single(MoldingSpots.Find(scene, P(3000, 500), skirting, 100, true)!.Runs).EndX);
        }

        [Fact]
        public void DoorInTheCutWall_TheEndIsSeenBehind()
        {
            SectionScene scene = Room();
            scene.AddShape(SectionShapes.Rect(-300, -100, 0, 2800), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(-100, 0, 0, 2100), true, SectionHoleKinds.Opening);
            var bay = new SectionBay(0, 200, 4000, true, false);
            MoldingRun run = Assert.Single(MoldingSpots.Runs(bay, Item(MoldingPlaces.Floor), MoldingEnds.Cut, MoldingEnds.Cut));
            Assert.Equal((MoldingEnds.Seen, MoldingEnds.Cut), (run.EndA, run.EndB));
        }

        [Fact]
        public void SnappedCorner_KeepsThePoint_AndTurnsIntoTheRoom()
        {
            CeilingMolding ceiling = Item(MoldingPlaces.Ceiling), floor = Item(MoldingPlaces.Floor);
            Assert.False(MoldingSpots.SideAt(Room(), P(200, 2800), ceiling, false));
            Assert.True(MoldingSpots.SideAt(Room(), P(4000, 2800), ceiling, false));
            Assert.True(MoldingSpots.SideAt(Room(), P(4000, 0), floor, false));
            Assert.Null(MoldingSpots.SideAt(Room(), P(2000, 2800), ceiling, false)); // giữa trần: không phải góc
            Assert.Null(MoldingSpots.SideAt(Room(), P(200, 1000), ceiling, false));
        }

        [Fact]
        public void EndOfARun_FindsTheWallFace()
        {
            Assert.Equal(4000, MoldingSpots.FaceNear(Room(), 200, 3920, 2800, Item(MoldingPlaces.Ceiling), 100, false));
            Assert.Null(MoldingSpots.FaceNear(Room(), 200, 3000, 2800, Item(MoldingPlaces.Ceiling), 100, false));
        }

        /// <summary>Phòng 0–3000 cao, tường phải lõi 4000–4200 trát 15 | 20 (lớp vữa là hình kín mỏng, không mang loại).</summary>
        private static SectionScene Coated()
        {
            SectionScene scene = Room();
            scene.AddShape(SectionShapes.Rect(3985, 4000, 0, 2800), true);
            scene.AddShape(SectionShapes.Rect(4200, 4220, 0, 2800), true);
            scene.AddShape(SectionShapes.Rect(8000, 8200, 0, 2800), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(4500, 8500, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(4500, 8500, 2800, 2900), true, SolidKinds.Slab);
            return scene;
        }

        [Theory]
        [InlineData(300, 3985, 3985)]
        [InlineData(300, 4000, 3985)] // nét lõi: lùi ra mặt vữa
        [InlineData(300, 4100, 3985)] // giữa bề dày tường
        [InlineData(300, 4220, 3985)] // quá sang mặt bên kia
        [InlineData(7000, 4200, 4220)] // đi từ phòng bên phải tới
        [InlineData(7000, 4000, 4220)]
        public void EndOfARun_OnAnyLineOfTheWall_StopsAtTheFinishedFace(double from, double x, double face)
        {
            foreach (string place in new[] { MoldingPlaces.Ceiling, MoldingPlaces.Floor })
            {
                double level = place == MoldingPlaces.Ceiling ? 2800 : 0;
                Assert.Equal(face, MoldingSpots.FaceNear(Coated(), from, x, level, Item(place), 0, false));
            }
        }

        [Fact]
        public void EndOfARun_OnAnElevation_StaysOnTheLineUnderTheCursor()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 6000, 0, 3000), true, SolidKinds.Wall); // cả mảng tường, không phải bề dày tường
            Assert.Null(MoldingSpots.FaceNear(scene, 0, 3000, 0, Item(MoldingPlaces.Floor), 100, true));
            Assert.Equal(6000, MoldingSpots.FaceNear(scene, 0, 5950, 0, Item(MoldingPlaces.Floor), 100, true));
        }

        [Fact]
        public void PointingIntoTheWall_IsTheCornerOnTheNearerSide()
        {
            CeilingMolding ceiling = Item(MoldingPlaces.Ceiling), floor = Item(MoldingPlaces.Floor);
            MoldingSpot left = MoldingSpots.Find(Coated(), P(4050, 1400), ceiling, 20, false)!, right = MoldingSpots.Find(Coated(), P(4190, 1400), floor, 20, false)!;
            Assert.Equal((P(3985, 2800), true, false), (left.Corner, left.Flip, left.IsWhole));
            Assert.Equal((P(4220, 0), false, false), (right.Corner, right.Flip, right.IsWhole));
            Assert.Equal(P(200, 2800), MoldingSpots.Find(Coated(), P(20, 1400), ceiling, 20, false)!.Corner); // mặt ngoài nhà không có phòng: lấy mặt trong
        }

        [Fact]
        public void PartnerDrawing_TwoLooseLines_AreAWall_NotANarrowRoom()
        {
            var scene = new SectionScene();
            foreach (double x in new double[] { 0, 200, 4000, 4200, 8000, 8200 })
            {
                scene.AddShape(new[] { P(x, 0), P(x, 2800) }, false);
            }

            foreach (double y in new double[] { 0, 2800 })
            {
                scene.AddShape(new[] { P(0, y), P(8200, y) }, false);
            }

            CeilingMolding ceiling = Item(MoldingPlaces.Ceiling);
            Assert.Equal((200, 4000), Span(MoldingSpots.Find(scene, P(2000, 1400), ceiling, 100, false)!));
            Assert.Equal((P(4000, 2800), true), Corner(MoldingSpots.Find(scene, P(4080, 1400), ceiling, 100, false)!));
            Assert.Equal((P(4200, 2800), false), Corner(MoldingSpots.Find(scene, P(4150, 1400), ceiling, 100, false)!));
            Assert.Equal((P(4000, 2800), true), Corner(MoldingSpots.Find(scene, P(4000, 1400), ceiling, 100, false)!)); // bắt trúng ngay nét mặt tường
        }

        [Fact]
        public void OnTheVeryEdgeOfAnElevation_IsThatCorner()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 6000, 0, 3000), true, SolidKinds.Wall);
            Assert.Equal((P(0, 3000), false), Corner(MoldingSpots.Find(scene, P(0, 1400), Item(MoldingPlaces.Ceiling), 100, true)!));
            Assert.Equal((P(6000, 3000), true), Corner(MoldingSpots.Find(scene, P(6000, 1400), Item(MoldingPlaces.Ceiling), 100, true)!));
        }

        [Fact]
        public void Snap_IsAPlace_OnlyAtEndsCrossingsAndPointsOffTheLines()
        {
            SectionScene scene = Coated();
            scene.AddShape(SectionShapes.Rect(1000, 1600, 0, 900), true); // tủ thấp
            Assert.True(MoldingSpots.IsPlace(scene, P(1000, 900), false)); // góc tủ
            Assert.False(MoldingSpots.IsPlace(scene, P(1000, 450), false)); // giữa hông tủ
            Assert.False(MoldingSpots.IsPlace(scene, P(2000, 2800), false)); // giữa nét trần
            Assert.True(MoldingSpots.IsPlace(scene, P(2500, 1700), false)); // tâm cung, điểm chèn: không nằm trên nét nào
            Assert.False(MoldingSpots.IsPlace(scene, P(4000, 1400), false)); // nét lõi tường
            Assert.False(MoldingSpots.IsPlace(scene, P(4000, 2800), false)); // đầu nét lõi tường: góc thật nằm ở mặt vữa
            Assert.False(MoldingSpots.IsPlace(scene, P(4200, 0), false));
            Assert.True(MoldingSpots.IsPlace(scene, P(4000, 2800), true)); // mặt đứng: đầu nét là góc thật
        }

        private static (Vector2 Corner, bool Flip) Corner(MoldingSpot spot)
        {
            Assert.False(spot.IsWhole);
            return (spot.Corner, spot.Flip);
        }

        private static (int From, int To) Span(MoldingSpot spot)
        {
            MoldingRun run = Assert.Single(spot.Runs);
            return ((int)run.StartX, (int)run.EndX);
        }

        [Fact]
        public void NothingAround_IsLeftToTheCursor()
        {
            Assert.Null(MoldingSpots.Find(new SectionScene(), P(0, 0), Item(MoldingPlaces.Ceiling), 100, false));
        }
    }
}
