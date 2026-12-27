using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionBaysTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        /// <summary>Hai sàn (mặt 0 và 3600, dày 100), hai tường lõi 200 trát 15 | 20 quanh phòng rộng 4120 → 6885.</summary>
        private static SectionScene Room(bool door = false)
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 9000, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 9000, 3500, 3600), true, SolidKinds.Slab);
            foreach (double x in new[] { 4000.0, 7000 })
            {
                double foot = door && x == 4000 ? 2200 : 0;
                scene.AddShape(SectionShapes.Rect(x - 100, x + 100, foot, 3500), true, SolidKinds.Wall);
                scene.AddShape(SectionShapes.Rect(x - 115, x - 100, foot, 3500), true);
                scene.AddShape(SectionShapes.Rect(x + 100, x + 120, foot, 3500), true);
            }

            if (door)
            {
                scene.AddShape(SectionShapes.Rect(3885, 4120, 0, 2200), true, SectionHoleKinds.Opening);
            }

            return scene;
        }

        private static void Holds(SectionBay? bay, double level, double x0, double x1)
        {
            Assert.NotNull(bay);
            Assert.Equal(level, bay!.Level, 6);
            Assert.Equal(x0, bay.X0, 6);
            Assert.Equal(x1, bay.X1, 6);
        }

        [Fact]
        public void Room_IsBetweenTheFinishedFaces_FloorBelowAndCeilingAbove()
        {
            SectionScene scene = Room();
            Holds(SectionBays.Find(scene, P(5000, 1500), 1, 30, 100, false), 3500, 4120, 6885);
            Holds(SectionBays.Find(scene, P(5000, 1500), -1, 30, 100, false), 0, 4120, 6885);
            Holds(SectionBays.Find(scene, P(5000, -60), -1, 30, 100, false), 0, 4120, 6885); // con trỏ lấn xuống sàn một chút
        }

        [Fact]
        public void InsideAWall_ASlab_OrOutside_IsNoRoom()
        {
            SectionScene scene = Room();
            Assert.Null(SectionBays.Find(scene, P(4000, 1500), 1, 30, 100, false));
            Assert.Null(SectionBays.Find(scene, P(1000, 1500), 1, 30, 100, false)); // không có tường bên trái
            Assert.Null(SectionBays.Find(scene, P(5000, 9000), 1, 30, 100, false));
        }

        [Fact]
        public void DoorInTheCutWall_TheRoomStillEndsAtItsFace_MarkedOpen()
        {
            SectionScene scene = Room(door: true);
            SectionBay floor = SectionBays.Find(scene, P(5000, 1500), -1, 30, 100, false)!;
            Holds(floor, 0, 4120, 6885);
            Assert.True(floor.OpenLeft);
            Assert.False(floor.OpenRight);
            SectionBay ceiling = SectionBays.Find(scene, P(5000, 1500), 1, 30, 100, false)!;
            Assert.False(ceiling.OpenLeft); // trên lanh tô vẫn là tường
        }

        [Fact]
        public void SuspendedCeilingLine_Counts_ButLinesSeenBehindDoNot()
        {
            SectionScene scene = Room();
            scene.AddShape(new[] { P(5200, 0), P(5200, 2200), P(6100, 2200), P(6100, 0) }, false); // cửa thấy ở tường sau
            Holds(SectionBays.Find(scene, P(5600, 1500), 1, 30, 100, false), 3500, 4120, 6885);
            scene.AddShape(new[] { P(4120, 2700), P(6885, 2700) }, false); // trần thạch cao vẽ bằng LINE
            Holds(SectionBays.Find(scene, P(5600, 1500), 1, 30, 100, false), 2700, 4120, 6885);
            Holds(SectionBays.Find(scene, P(5600, 3000), 1, 30, 100, false), 3500, 4120, 6885); // trong hộp trần thì là đáy sàn
        }

        [Fact]
        public void DoorSeenBehind_IsAGapInTheFloor_AWindowOrAHangingCabinetIsNot()
        {
            SectionScene scene = Room();
            foreach (double x in new[] { 5200.0, 5240, 6060, 6100 }) // cửa vẽ bằng LINE rời, có khuôn 40
            {
                scene.AddShape(new[] { P(x, 0), P(x, x > 5210 && x < 6090 ? 2160 : 2200) }, false);
            }

            scene.AddShape(new[] { P(5200, 2200), P(6100, 2200) }, false);
            scene.AddShape(new[] { P(5240, 2160), P(6060, 2160) }, false);
            scene.AddShape(SectionShapes.Rect(6300, 6700, 900, 2300), true); // cửa sổ
            scene.AddShape(SectionShapes.Rect(4120, 4700, 1500, 2200), true); // tủ treo
            foreach (double x in new[] { 4500.0, 5600, 6500 })
            {
                SectionBay bay = SectionBays.Find(scene, P(x, 700), -1, 30, 100, false)!;
                Holds(bay, 0, 4120, 6885);
                SectionGap gap = Assert.Single(bay.Gaps);
                Assert.Equal((5200, 6100), ((int)gap.From, (int)gap.To));
            }
        }

        [Fact]
        public void CabinetAgainstTheWall_IsAGap_AndItsTopIsNotTheFloor()
        {
            SectionScene scene = Room();
            scene.AddShape(SectionShapes.Rect(4120, 5900, 0, 860), true); // tủ bếp dưới, thấy ở phía sau
            SectionBay bay = SectionBays.Find(scene, P(5000, 1500), -1, 30, 100, false)!;
            Holds(bay, 0, 4120, 6885);
            SectionGap gap = Assert.Single(bay.Gaps);
            Assert.Equal((4120, 5900), ((int)gap.From, (int)gap.To));
        }

        [Fact]
        public void SteppedCeiling_LowerRingRunsWallToWall_RaisedMiddleBetweenItsRisers()
        {
            SectionScene scene = Room();
            scene.AddShape(new[] { P(4120, 2600), P(4700, 2600), P(4700, 2800), P(6300, 2800), P(6300, 2600), P(6885, 2600) }, false);
            Holds(SectionBays.Find(scene, P(4400, 1500), 1, 30, 100, false), 2600, 4120, 6885);
            Holds(SectionBays.Find(scene, P(5500, 1500), 1, 30, 100, false), 2800, 4700, 6300);
            Holds(SectionBays.Find(scene, P(5500, 1500), -1, 30, 100, false), 0, 4120, 6885);
        }

        [Fact]
        public void NoCeiling_FloorStillHasItsWalls()
        {
            var scene = new SectionScene(); // sân thượng: chỉ có sàn và hai lan can
            scene.AddShape(SectionShapes.Rect(0, 5000, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 100, 0, 1100), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(4900, 5000, 0, 1100), true, SolidKinds.Wall);
            Holds(SectionBays.Find(scene, P(2000, 500), -1, 30, 100, false), 0, 100, 4900);
            Assert.Null(SectionBays.Find(scene, P(2000, 500), 1, 30, 100, false));
        }

        [Fact]
        public void RoomDrawnAsOnePolyline_IsARoom_ASmallShapeIsNot()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 4000, 0, 2700), true);
            Holds(SectionBays.Find(scene, P(2000, 1000), 1, 30, 100, false), 2700, 0, 4000);
            scene.AddShape(SectionShapes.Rect(1800, 2200, 0, 900), true); // hộc tủ
            Holds(SectionBays.Find(scene, P(2000, 500), 1, 30, 100, false), 2700, 0, 4000);
        }

        [Fact]
        public void Elevation_IsTheWholeWall_DoorsAtTheFloorAreGaps_WindowsAreNot()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 6000, 0, 3000), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(1000, 1900, 0, 2200), true, SectionHoleKinds.Opening);
            scene.AddShape(SectionShapes.Rect(3000, 4200, 900, 2300), true, SectionHoleKinds.Opening);
            foreach (double x in new[] { 500.0, 1500, 3500 }) // cạnh cửa, trong cửa, dưới cửa sổ
            {
                SectionBay bay = SectionBays.Find(scene, P(x, 400), -1, 30, 100, true)!;
                Holds(bay, 0, 0, 6000);
                SectionGap gap = Assert.Single(bay.Gaps);
                Assert.Equal(1000, gap.From);
                Assert.Equal(1900, gap.To);
            }

            SectionBay top = SectionBays.Find(scene, P(3500, 400), 1, 30, 100, true)!;
            Holds(top, 3000, 0, 6000);
            Assert.Empty(top.Gaps);
        }

        [Fact]
        public void RemovedShapes_AreForgotten()
        {
            SectionScene scene = Room();
            int line = scene.AddShape(new[] { P(4120, 2700), P(6885, 2700) }, false);
            scene.Remove(line);
            Holds(SectionBays.Find(scene, P(5600, 1500), 1, 30, 100, false), 3500, 4120, 6885);
        }
    }
}
