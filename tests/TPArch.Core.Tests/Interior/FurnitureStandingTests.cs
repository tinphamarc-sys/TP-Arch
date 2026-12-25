using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Đặt đồ thẳng lên mặt cắt / mặt đứng (spec ui/draw-any-view.md mục 11): đứng sàn, sát tường / cửa / đồ, mặt bên quay lưng vào tường, treo đúng cách sàn, chỗ trống theo con trỏ.</summary>
    public class FurnitureStandingTests
    {
        private static readonly FurnitureBox Bed = Face(1600, 1100);
        private static readonly FurnitureBox BedSide = new FurnitureBox(0, 0, 2000, 1100, 0);

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static FurnitureBox Face(double w, double h) => new FurnitureBox(-w / 2, 0, w / 2, h, 0);

        /// <summary>Phòng lọt lòng [200, 4000] × [0, 2800]; phòng bên phải [4200, 8000].</summary>
        private static SectionScene Section()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 8200, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 8200, 2800, 2900), true, SolidKinds.Slab);
            foreach (double x in new[] { 0.0, 4000, 8000 })
            {
                scene.AddShape(SectionShapes.Rect(x, x + 200, 0, 2800), true, SolidKinds.Wall);
            }

            return scene;
        }

        private static List<Vector2> Rect(double x0, double y0, double x1, double y1) => new List<Vector2> { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) };

        private static StandingRoom Room(SectionScene scene, Vector2 at, bool elevation = false, params List<Vector2>[] items) =>
            FurnitureStanding.RoomAt(scene, items, at, 100, elevation) ?? throw new InvalidOperationException("không thấy phòng");

        private static (int X0, int Y0, int X1, int Y1) Place(FurnitureBox box, FurnitureSpot spot)
        {
            List<Vector2> c = box.Corners(spot.Pose);
            return ((int)Math.Round(c.Min(p => p.X)), (int)Math.Round(c.Min(p => p.Y)), (int)Math.Round(c.Max(p => p.X)), (int)Math.Round(c.Max(p => p.Y)));
        }

        private static FurnitureSpot Solve(FurnitureBox box, Vector2 at, double elevation = 0, FurnitureView view = FurnitureView.Front, bool flipped = false, SectionScene? scene = null,
            FurnitureSnapOptions? options = null, bool facade = false, params List<Vector2>[] items) =>
            FurnitureStanding.Solve(FurnitureStanding.RoomAt(scene ?? Section(), items, at, 100, facade), box, elevation, view, flipped, at, options ?? new FurnitureSnapOptions());

        [Fact]
        public void StandsOnTheFloor_WhereverTheCursorIsInTheRoom()
        {
            FurnitureSpot spot = Solve(Bed, P(1800, 1900));
            Assert.Equal((1000, 0, 2600, 1100), Place(Bed, spot));
            Assert.True(spot.OnWall);
            Assert.Equal((800, 1400), ((int)spot.Span.StartClearance, (int)spot.Span.EndClearance)); // tới hai mặt tường hoàn thiện
            Assert.Equal(1100, spot.Front);
        }

        [Fact]
        public void StopsFlushAtBothWalls_AndSnapsToTheMiddle()
        {
            Assert.Equal((200, 0, 1800, 1100), Place(Bed, Solve(Bed, P(1030, 500))));
            Assert.Equal((2400, 0, 4000, 1100), Place(Bed, Solve(Bed, P(3900, 500))));
            FurnitureSpot middle = Solve(Bed, P(2060, 500));
            Assert.True(middle.Span.Centered);
            Assert.Equal((1300, 0, 2900, 1100), Place(Bed, middle));
        }

        [Fact]
        public void HangingItem_KeepsItsElevation_AndLinesUpWithTheItemBelow()
        {
            FurnitureBox mirror = Face(700, 900);
            Assert.Equal((1450, 1050, 2150, 1950), Place(mirror, Solve(mirror, P(1800, 300), 1050)));

            List<Vector2> basin = Rect(1500, 0, 2300, 850);
            FurnitureSpot over = Solve(mirror, P(1850, 300), 1050, items: basin);
            Assert.Equal((1550, 1050, 2250, 1950), Place(mirror, over)); // thẳng tim lavabo ở dưới, không bị nó đẩy ra
            Assert.NotNull(over.AlignFrom);
        }

        [Fact]
        public void BesideAnotherItem_OfTheSameHeight()
        {
            List<Vector2> wardrobe = Rect(200, 0, 2000, 2400);
            Assert.Equal((2000, 0, 3600, 1100), Place(Bed, Solve(Bed, P(1500, 500), items: wardrobe)));
            Assert.Equal((2000, 0, 3600, 1100), Place(Bed, Solve(Bed, P(2840, 500), items: wardrobe)));
        }

        [Fact]
        public void Side_TurnsItsBackToTheNearerWall_AndGoesFlush()
        {
            FurnitureSpot left = Solve(BedSide, P(1500, 500), view: FurnitureView.Side);
            Assert.False(left.Pose.Mirrored);
            Assert.Equal((200, 0, 2200, 1100), Place(BedSide, left));
            Assert.True(left.Sideways); // ô "rộng" trên dim là chiều SÂU của món

            FurnitureSpot right = Solve(BedSide, P(2900, 500), view: FurnitureView.Side);
            Assert.True(right.Pose.Mirrored);
            Assert.Equal((2000, 0, 4000, 1100), Place(BedSide, right));
        }

        [Fact]
        public void Side_Flipped_TurnsTheOtherWay_AndFollowsTheCursor()
        {
            FurnitureSpot spot = Solve(BedSide, P(1700, 500), view: FurnitureView.Side, flipped: true);
            Assert.True(spot.Pose.Mirrored);
            Assert.Equal((700, 0, 2700, 1100), Place(BedSide, spot));
        }

        [Fact]
        public void Side_AgainstTheWall_IsNotPushedByItemsOnThatWall()
        {
            List<Vector2> nightstand = Rect(200, 0, 600, 500); // nhìn từ bên hông: tab đứng cùng bức tường, nằm trước / sau giường
            Assert.Equal((200, 0, 2200, 1100), Place(BedSide, Solve(BedSide, P(800, 500), view: FurnitureView.Side, items: nightstand)));

            FurnitureBox chair = new FurnitureBox(0, 0, 500, 900, 0);
            Assert.Equal((2200, 0, 2700, 900), Place(chair, Solve(chair, P(2040, 500), view: FurnitureView.Side, items: Rect(200, 0, 2200, 1100)))); // xa tường: đứng cạnh món kia
        }

        [Theory]
        [InlineData(4060, 2400, 4000)] // nửa trái bề dày tường → phòng trái
        [InlineData(4150, 4200, 5800)] // nửa phải → phòng phải
        public void CursorInsideTheWall_UsesTheNearerRoom(double x, int x0, int x1)
        {
            (int a, int _, int b, int _) = Place(Bed, Solve(Bed, P(x, 1000)));
            Assert.Equal((x0, x1), (a, b));
        }

        [Fact]
        public void CursorInTheDoorwayOfACutWall_UsesTheNearerRoom()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 8200, -100, 0), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 8200, 2800, 2900), true, SolidKinds.Slab);
            scene.AddShape(SectionShapes.Rect(0, 200, 0, 2800), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(4000, 4200, 2200, 2800), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(4000, 4200, 0, 2200), true, SectionHoleKinds.Opening);
            scene.AddShape(SectionShapes.Rect(8000, 8200, 0, 2800), true, SolidKinds.Wall);
            StandingRoom room = Room(scene, P(4060, 1000));
            Assert.Equal((200, 4000), ((int)room.X0, (int)room.X1));
        }

        [Fact]
        public void Elevation_StopsAtTheDoor_ButHangsAboveIt()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 6000, 0, 3000), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(2000, 2900, 0, 2200), true, SectionHoleKinds.Opening);
            FurnitureBox wardrobe = Face(1800, 2400);
            Assert.Equal((2900, 0, 4700, 2400), Place(wardrobe, Solve(wardrobe, P(2700, 1500), scene: scene, facade: true))); // trỏ lên cửa: đứng sát má cửa phía gần hơn
            Assert.Equal((200, 0, 2000, 2400), Place(wardrobe, Solve(wardrobe, P(2100, 1500), scene: scene, facade: true)));

            FurnitureBox cooler = Face(900, 300);
            Assert.Equal((2000, 2400, 2900, 2700), Place(cooler, Solve(cooler, P(2440, 2500), 2400, scene: scene, facade: true)));
        }

        [Fact]
        public void WrongViewSwitch_StillFindsTheRoom()
        {
            var facade = new SectionScene();
            facade.AddShape(SectionShapes.Rect(0, 6000, 0, 3000), true, SolidKinds.Wall);
            Assert.Equal((0, 6000), ((int)Room(facade, P(3000, 1000)).X0, (int)Room(facade, P(3000, 1000)).X1)); // nút đang ở Mặt cắt, bấm lên hình mặt đứng
            Assert.Equal(200, Room(Section(), P(1000, 1000), true).X0);
        }

        [Fact]
        public void OnlyAFloorLine_IsEnough()
        {
            var scene = new SectionScene();
            scene.AddShape(new[] { P(0, 0), P(3000, 0) }, false);
            scene.AddShape(new[] { P(3000, 0), P(7000, 0) }, false); // hai khúc nối nhau
            scene.AddShape(new[] { P(2500, 750), P(3300, 750) }, false); // mặt bàn: ngắn, không phải sàn
            FurnitureSpot spot = Solve(Bed, P(3000, 1500), scene: scene);
            Assert.Equal((2200, 0, 3800, 1100), Place(Bed, spot));
            Assert.Null(Room(scene, P(3000, 1500)).Ceiling);
        }

        [Fact]
        public void NoFloor_OrFreeMode_PutsTheBottomMiddleAtTheCursor()
        {
            FurnitureSpot nowhere = Solve(Bed, P(500, 700), 900, scene: new SectionScene());
            Assert.False(nowhere.OnWall);
            Assert.Equal((-300, 700, 1300, 1800), Place(Bed, nowhere));

            var free = new FurnitureSnapOptions { SnapToWall = false };
            Assert.Equal((1000, 450, 2600, 1550), Place(Bed, Solve(Bed, P(1800, 450), options: free)));
            FurnitureSpot side = Solve(BedSide, P(3000, 450), view: FurnitureView.Side, options: free);
            Assert.True(side.Pose.Mirrored); // vẫn quay lưng về tường gần hơn
            Assert.Equal((2000, 450, 4000, 1550), Place(BedSide, side));
        }

        [Fact]
        public void TypedClearance_KeepsFaceAndFloor()
        {
            FurnitureSpot spot = Solve(BedSide, P(2900, 500), view: FurnitureView.Side);
            FurnitureSpot typed = FurnitureStanding.AtClearance(spot, BedSide, 0, 1000)!;
            Assert.Equal((1200, 0, 3200, 1100), Place(BedSide, typed));
            Assert.True(typed.Pose.Mirrored);
            Assert.Null(FurnitureStanding.AtClearance(spot, BedSide, 0, 2000)); // không vừa

            FurnitureBox mirror = Face(700, 900);
            Assert.Equal((500, 1050, 1200, 1950), Place(mirror, FurnitureStanding.AtClearance(Solve(mirror, P(1800, 300), 1050), mirror, 1050, 300)!));
        }

        [Fact]
        public void DimsOfAPlacedItem_ReachWallsFloorAndCeiling()
        {
            List<Vector2> picture = Rect(1500, 1400, 2300, 2000), sofa = Rect(1000, 0, 3100, 850);
            StandingRoom room = FurnitureStanding.RoomOf(Section(), new[] { sofa }, picture, false)!;
            Assert.Equal((0, 2800), ((int)room.Floor, (int)room.Ceiling!.Value));
            Assert.Equal(new[] { 1300.0, 1700, 800, 550 }, FurnitureDims.Around(room.Scene, picture).Select(d => d.Dim.Value)); // trái, phải, trên tới trần, dưới tới lưng sofa

            Assert.Equal(new[] { 800.0, 900, 1950 }, FurnitureDims.Around(FurnitureStanding.RoomOf(Section(), null, sofa, false)!.Scene, sofa).Select(d => d.Dim.Value)); // đứng sàn: không có số dưới
        }

        /// <summary>Kéo tay nắm giữa: tay lệch lên xuống một chút vẫn đứng trên sàn; lệch nhiều = nâng / hạ thật.</summary>
        [Theory]
        [InlineData(150, 0, -150.0)]     // lệch lên
        [InlineData(-200, 0, 200.0)]     // lún xuống dưới mặt sàn
        [InlineData(290, 0, -290.0)]
        [InlineData(310, 0, null)]       // nâng hẳn lên → theo con trỏ
        [InlineData(1400, 1500, 100.0)]  // đang treo cách sàn 1500 → giữ 1500
        [InlineData(1500, 1500, 0.0)]
        [InlineData(900, 1500, null)]    // hạ hẳn xuống
        [InlineData(80, 1500, -80.0)]    // hạ xuống gần sàn → đứng sàn
        [InlineData(260, 300, 40.0)]     // hai mức gần nhau: mức nào gần hơn thì về
        [InlineData(100, 300, -100.0)]
        public void DraggingKeepsTheFloor_UnlessItIsReallyLifted(double bottom, double lift, double? expected) =>
            Assert.Equal(expected, FurnitureStanding.KeepLevel(Section(), null, Rect(1000, bottom, 1600, bottom + 700), lift, 76, false));

        [Fact]
        public void DraggingKeepsTheFloor_InTheRoomUnderTheItem()
        {
            SectionScene scene = Section();
            scene.AddShape(SectionShapes.Rect(4200, 8000, 0, 100), true, SolidKinds.Slab); // sàn phòng bên phải cao hơn 100
            double? At(double x, double y, double reach, params List<Vector2>[] others) => FurnitureStanding.KeepLevel(scene, others, Rect(x, y, x + 1600, y + 1100), 0, reach, false);
            Assert.Equal(-60, At(1000, 60, 76));
            Assert.Equal(40, At(5000, 60, 76));
            Assert.Null(At(5000, 60, 0));                                                   // giữ Ctrl: không hút
            Assert.Null(At(1000, 80, 10));                                                  // phóng to: tầm hút hẹp theo (40 mm)
            Assert.Null(At(1000, 460, 76, Rect(1200, 0, 1700, 450)));                       // đang đặt lên tủ đầu giường
            Assert.Equal(-60, At(1000, 60, 76, Rect(1200, 0, 1700, 450)));                  // chỉ đi ngang qua tủ
            Assert.Equal(-60, At(1000, 60, 76, Rect(3000, 0, 3600, 60)));                   // món thấp ở chỗ khác
            Assert.Null(FurnitureStanding.KeepLevel(new SectionScene(), null, Rect(0, 60, 1600, 1160), 0, 76, false)); // chưa vẽ sàn
        }

        [Theory]
        [InlineData(FurnitureView.Plan, 1600, 2000, "1600×2000")]
        [InlineData(FurnitureView.Front, 1600, 2000, "1600×1100")]
        [InlineData(FurnitureView.Side, 1600, 2000, "2000×1100")]
        [InlineData(FurnitureView.Front, 1600, 0, "1600×1100")] // block của người dùng: chỉ có một hình, không có sâu
        [InlineData(FurnitureView.Side, 1600, 0, "1600×1100")]
        public void SizeText_SaysWhatTheFigureShows(FurnitureView view, double width, double depth, string expected) =>
            Assert.Equal(expected, new Furniture { View = view, Width = width, Depth = depth, Height = 1100 }.SizeText);

        [Fact]
        public void MiddleToWall_WorksForToiletsSeenFromTheFront()
        {
            FurnitureBox toilet = Face(400, 750);
            FurnitureSpot spot = Solve(toilet, P(640, 300), options: new FurnitureSnapOptions { Middle = 400 });
            Assert.True(spot.MiddleSnapped);
            Assert.Equal(400, Place(toilet, spot).X0);
        }
    }
}
