using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Chặng X3 chuẩn hóa xref: block cửa đối tác → ô cửa trên tường tool + kiểu cửa (mã chung dự án). Hình block = block D1_plan trong file mẫu của người dùng.</summary>
    public class XrefDoorsTests
    {
        private static readonly double QuarterBulge = Math.Tan(Math.PI / 8);

        /// <summary>Block D1_plan (file ABC_MB_T1_XREF): khuôn 0..800 trong tường dày 100 (y 0..100), cánh mở + cung tâm (40, 100) bán kính 720 ra phía +y.</summary>
        private static List<DoorSampleShape> D1Plan(Func<Vector2, Vector2> map, bool mirrored = false)
        {
            DoorSampleShape Poly(bool closed, params double[] xy)
            {
                var points = new List<BulgePoint>();
                for (int i = 0; i + 1 < xy.Length; i += 2)
                {
                    points.Add(new BulgePoint(map(new Vector2(xy[i], xy[i + 1])), 0));
                }

                return DoorSampleShape.Curve(points, closed);
            }

            double bulge = mirrored ? -QuarterBulge : QuarterBulge;
            return new List<DoorSampleShape>
            {
                Poly(true, 50, 65, 40, 65, 40, 100, 0, 100, 0, 0, 50, 0),
                Poly(true, 800, 100, 760, 100, 760, 65, 750, 65, 750, 0, 800, 0),
                Poly(true, 40, 820, 40, 720, 52.5, 720, 52.5, 730, 62.5, 730, 62.5, 720, 75, 720, 75, 820),
                Poly(false, 40, 720, 40, 200),
                Poly(false, 75, 200, 75, 720),
                Poly(false, 40, 100, 760, 100),
                DoorSampleShape.Curve(new[] { new BulgePoint(map(new Vector2(760, 100)), bulge), new BulgePoint(map(new Vector2(40, 820)), 0) }, false),
            };
        }

        private static Wall Straight(double x0, double y0, double x1, double y1, double thickness)
        {
            Wall wall = Wall.CreateNew();
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            return wall;
        }

        [Fact]
        public void Door_Block_On_A_Wall_Gives_The_Opening_Hinge_And_Swing()
        {
            var walls = new List<Wall> { Straight(0, 2000, 5000, 2000, 200), Straight(0, 50, 5000, 50, 100) };

            XrefDoorPlacement? placed = XrefDoors.Locate(walls, D1Plan(p => p + new Vector2(1000, 0)));

            Assert.NotNull(placed);
            Assert.Equal(1, placed!.Wall);
            Assert.Equal(800, placed.Width, 3);
            Assert.Equal(1400, placed.Station, 3);
            Assert.Equal(OpeningHinge.Start, placed.Hinge);
            Assert.Equal(OpeningSwing.Left, placed.Swing);
            Assert.True(placed.Frame.Origin.DistanceTo(new Vector2(1000, 100)) < 1e-6);
        }

        [Fact]
        public void Door_Three_Millimetres_From_The_Wall_End_Snaps_Flush()
        {
            // Đối tác bắt điểm lệch: tường bắt đầu ở x 997, cửa ở 1000..1800 → ô khít đầu tường, rộng 800 (16/12, spec deploy-precision mục 3).
            var walls = new List<Wall> { Straight(997, 50, 5000, 50, 100) };

            XrefDoorPlacement placed = XrefDoors.Locate(walls, D1Plan(p => p + new Vector2(1000, 0)))!;

            Assert.Equal(800, placed.Width, 3);
            Assert.Equal(400, placed.Station, 3);
        }

        [Fact]
        public void Reversed_Wall_Flips_Hinge_And_Swing_But_Not_The_Place()
        {
            var walls = new List<Wall> { Straight(5000, 50, 0, 50, 100) };

            XrefDoorPlacement placed = XrefDoors.Locate(walls, D1Plan(p => p + new Vector2(1000, 0)))!;

            Assert.Equal(3600, placed.Station, 3);
            Assert.Equal(OpeningHinge.End, placed.Hinge);
            Assert.Equal(OpeningSwing.Right, placed.Swing);
        }

        [Fact]
        public void Rotated_And_Mirrored_Block_On_A_Vertical_Wall()
        {
            // Xoay 90°: (x, y) → (−y, x), chèn tại (3000, 0) → khuôn x 2900..3000, ô cửa y 0..800, phía mở −x. Lật thêm (sx = −1): ô cửa y −800..0.
            var walls = new List<Wall> { Straight(2950, -2000, 2950, 3000, 100) };

            XrefDoorPlacement rotated = XrefDoors.Locate(walls, D1Plan(p => new Vector2(3000 - p.Y, p.X)))!;
            XrefDoorPlacement mirrored = XrefDoors.Locate(walls, D1Plan(p => new Vector2(3000 - p.Y, -p.X), mirrored: true))!;

            Assert.Equal(2400, rotated.Station, 3);
            Assert.Equal(OpeningHinge.Start, rotated.Hinge);
            Assert.Equal(OpeningSwing.Left, rotated.Swing);
            Assert.Equal(1600, mirrored.Station, 3);
            Assert.Equal(OpeningHinge.End, mirrored.Hinge);
            Assert.Equal(OpeningSwing.Left, mirrored.Swing);
            Assert.True(mirrored.Frame.Mirrored != rotated.Frame.Mirrored);
        }

        [Fact]
        public void Block_Away_From_Walls_Or_Too_Narrow_Is_Not_A_Door()
        {
            var walls = new List<Wall> { Straight(0, 50, 5000, 50, 100) };

            Assert.Null(XrefDoors.Locate(walls, D1Plan(p => p + new Vector2(1000, 3000))));
            Assert.Null(XrefDoors.Locate(walls, new List<DoorSampleShape>
            {
                DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(100, 0), 0), new BulgePoint(new Vector2(150, 100), 0) }, false),
            }));
        }

        [Fact]
        public void Block_Shape_Becomes_The_Plan_Sample_In_The_Opening_Frame()
        {
            var walls = new List<Wall> { Straight(0, 50, 5000, 50, 100) };
            List<DoorSampleShape> shapes = D1Plan(p => new Vector2(4000 - p.X, 100 - p.Y)); // xoay 180°: phía mở −y
            XrefDoorPlacement placed = XrefDoors.Locate(walls, shapes)!;

            DoorSample sample = DoorSamples.FromPlanFrame(shapes, placed.Frame)!;

            Assert.Equal(OpeningSwing.Right, placed.Swing);
            Assert.Equal(DoorViewKind.Plan, sample.View);
            Assert.Equal(800, sample.Width, 3);
            Assert.Equal(100, sample.Depth, 3);
            Assert.Equal(720, sample.Height, 3);
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(sample.Shapes);
            Assert.Equal(0, min.X, 3);
            Assert.Equal(800, max.X, 3);
            Assert.Equal(DoorSymbol.Door1, XrefDoors.SymbolFor(XrefDoorKind.Door, sample));
        }

        [Fact]
        public void Window_Set_In_The_Middle_Of_The_Wall_Gets_A_Tight_Sample_And_The_Center_Placement()
        {
            // Ảnh người dùng 02/12: cửa sổ đối tác nằm giữa tường 200 → bấm Phía mở / Giữa / Phía kia không đổi (khoảng trống mặt tường → khung bị tính vào bề sâu mẫu).
            var walls = new List<Wall> { Straight(0, 100, 5000, 100, 200) };
            DoorSampleShape Box(double x0, double y0, double x1, double y1) => DoorSampleShape.Curve(new[]
            {
                new BulgePoint(new Vector2(x0, y0), 0), new BulgePoint(new Vector2(x1, y0), 0), new BulgePoint(new Vector2(x1, y1), 0), new BulgePoint(new Vector2(x0, y1), 0),
            }, true);
            var shapes = new List<DoorSampleShape> { Box(1000, 80, 1900, 120), Box(1000, 95, 1900, 105) };
            XrefDoorPlacement placed = XrefDoors.Locate(walls, shapes)!;

            DoorSample sample = DoorSamples.FromPlanFrame(shapes, placed.Frame, out string placement)!;

            Assert.Equal(DoorDepthPlacement.Center, placement);
            Assert.Equal(40, sample.Depth, 3);
            // Giữa = đúng chỗ block gốc; Phía kia = sát mặt bên kia (dời được).
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(DoorSamples.PlanShapes(sample, placed.Frame, placement));
            Assert.Equal(-120, min.Y, 3);
            Assert.Equal(-80, max.Y, 3);
            (Vector2 otherMin, _) = DoorSamples.Bounds(DoorSamples.PlanShapes(sample, placed.Frame, DoorDepthPlacement.Other));
            Assert.Equal(-200, otherMin.Y, 3);
        }

        [Fact]
        public void Same_Block_Same_Width_Reuses_The_Code_Other_Sizes_And_Blocks_Get_New_Codes()
        {
            List<DoorType> types = DoorTypeRules.Defaults(null); // D1, D2, DT, S1, L1
            var settings = new XrefNormalizeSettings();
            var d1 = new XrefDoorMap { Block = "D1_plan", Kind = XrefDoorKind.Door, Height = 2200 };
            var win = new XrefDoorMap { Block = "D2b_acd", Kind = XrefDoorKind.Window, Height = 1400, Sill = 900 };
            settings.Doors.Add(d1);
            settings.Doors.Add(win);

            DoorType a = XrefDoors.TypeFor(d1, types, 799.6, null, null, out bool createdA);
            DoorType again = XrefDoors.TypeFor(d1, types, 800, null, null, out bool createdAgain);
            DoorType wider = XrefDoors.TypeFor(d1, types, 900, null, null, out _);
            DoorType window = XrefDoors.TypeFor(win, types, 1600, null, null, out _);

            Assert.True(createdA);
            Assert.False(createdAgain);
            Assert.Same(a, again);
            Assert.Equal("D3", a.Code);
            Assert.Equal("D4", wider.Code);
            Assert.Equal("S2", window.Code);
            Assert.Equal(900, window.SillHeight);
            Assert.Equal(1400, window.Height);
            Assert.Equal(DoorSymbol.Window, window.Symbol);
            Assert.Empty(DoorTypeRules.Validate(types));

            // File tổng nhớ mẫu → tầng khác (bộ kiểu chép về) dùng lại đúng mã; JSON giữ nguyên.
            var json = JsonCodec.Serialize(settings);
            XrefNormalizeSettings back = JsonCodec.Deserialize<XrefNormalizeSettings>(json);
            XrefDoorMap again2 = XrefDoors.Find(back.Doors, "d1_PLAN")!;
            Assert.Equal(a.Id, XrefDoors.TypeFor(again2, types, 800, null, null, out bool createdOther).Id);
            Assert.False(createdOther);
        }

        [Fact]
        public void Deleted_Type_Gets_A_New_Code_Never_A_Used_One()
        {
            var types = new List<DoorType>();
            var map = new XrefDoorMap { Block = "X", Kind = XrefDoorKind.Door };
            DoorType first = XrefDoors.TypeFor(map, types, 800, null, null, out _);
            types.Add(new DoorType { Id = "other", Code = "D7" });
            types.Remove(first);

            DoorType second = XrefDoors.TypeFor(map, types, 800, null, null, out bool created);

            Assert.True(created);
            Assert.Equal("D8", second.Code);
            Assert.Single(map.Sizes);
            Assert.Equal(second.Id, map.Sizes[0].TypeId);
        }

        [Fact]
        public void Door_In_The_Gap_Between_Two_Walls_Joins_Them_Then_Sits_On_The_Joined_Wall()
        {
            // Bước Tường không nối qua khe (điểm chèn block 2C ACTION cách hình cửa ~2 m): tường 0..1000 và 1800..5000 (vẽ ngược), cửa khe 1000..1800.
            Wall left = Straight(0, 50, 1000, 50, 100);
            Wall right = Straight(5000, 50, 1800, 50, 100);
            right.Openings.Add(new WallOpening { Id = "o", Station = 1000, Width = 900 }); // cửa có sẵn ở x = 4000
            var walls = new List<Wall> { Straight(0, 3000, 5000, 3000, 200), left, right };
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(1000, 0));
            Assert.Null(XrefDoors.Locate(walls, door));

            (int kept, int removed, Wall merged) = XrefDoors.BridgeGap(walls, door)!.Value;
            walls[kept] = merged;
            walls[removed] = new Wall();
            XrefDoorPlacement placed = XrefDoors.Locate(walls, door)!;

            Assert.Equal(1, kept);
            Assert.Equal(2, removed);
            Assert.Equal(left.Id, merged.Id);
            Assert.Equal(2, merged.Path.Count);
            Assert.Equal(5000, merged.Path[1].X, 3);
            Assert.Equal(4000, merged.Openings.Single().Station, 3);
            Assert.Equal(1, placed.Wall);
            Assert.Equal(1400, placed.Station, 3);
            Assert.Equal(800, placed.Width, 3);
        }

        [Fact]
        public void Door_Between_Walls_Of_Different_Thickness_Extends_The_Wall_Holding_It()
        {
            // Thử file thật 01/12: cửa sổ giữa tường 200 (dưới) và vách 100 lệch về một phía (trên) — không gộp được, kéo tường 200 qua khe tới đầu vách, cửa đặt trên đó.
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(1000, 0));
            Wall thick = Straight(0, 50, 1000, 50, 200);
            Wall thin = Straight(1800, 0, 5000, 0, 100);
            var walls = new List<Wall> { thick, thin };

            (int kept, int removed, Wall extended) = XrefDoors.BridgeGap(walls, door)!.Value;
            walls[kept] = extended;

            Assert.Equal(0, kept);
            Assert.Equal(-1, removed);
            Assert.Equal(thick.Id, extended.Id);
            Assert.Equal(1800, extended.Path[1].X, 3);
            Assert.Equal(1400, XrefDoors.Locate(walls, door)!.Station, 3);
            Assert.Null(XrefDoors.BridgeGap(new List<Wall> { thick, Straight(1800, 400, 5000, 400, 100) }, door)); // hai dải không chồng nhau → không nối
        }

        [Fact]
        public void Window_Between_Two_Slightly_Kinked_Slanted_Walls_Extends_The_Wall_Holding_It()
        {
            // Ảnh 7 (02/12, lượt 5): đối tác vẽ tường xiên từng đoạn lệch nhau ~0,6°, cửa sổ ở khe giữa hai đoạn → trước không nối (đòi thẳng hàng tuyệt đối), cửa sổ bị bỏ.
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(2050, -100));
            Wall first = Straight(0, 0, 2000, 0, 200);
            Wall second = Straight(2900, 10, 5900, 40, 200);
            var walls = new List<Wall> { first, second };

            (int kept, int removed, Wall extended) = XrefDoors.BridgeGap(walls, door)!.Value;
            walls[kept] = extended;

            Assert.Equal(0, kept);
            Assert.Equal(-1, removed); // kéo thẳng tường chứa cửa tới đầu tường kia — ô cửa nằm gọn một đoạn thẳng
            Assert.Equal(2, extended.Path.Count);
            Assert.Equal(2900, extended.Path[1].X, 3);
            Assert.Equal(0, extended.Path[1].Y, 3);
            Assert.Equal(2450, XrefDoors.Locate(walls, door)!.Station, 3);
        }

        [Fact]
        public void Opening_Across_A_Bend_Of_The_Wall_Does_Not_Fit()
        {
            // Thử AutoCAD 02/12 (lượt 5): ô cửa chạm đỉnh gãy của tường gãy khúc → WallValidator chặn cả lệnh Cửa. Giờ: không vừa → giữ block, báo.
            Wall bent = Straight(0, 0, 2000, 0, 200);
            bent.Path.Add(new WallVertex(2000, 3000));
            var frame = new DoorPlanFrame(Vector2.Zero, Vector2.UnitX, Vector2.UnitY, 800, 200);

            Assert.True(XrefDoors.FitsSegment(bent, new XrefDoorPlacement(0, 1000, 800, OpeningHinge.Start, OpeningSwing.Left, frame)));
            Assert.False(XrefDoors.FitsSegment(bent, new XrefDoorPlacement(0, 1900, 800, OpeningHinge.Start, OpeningSwing.Left, frame)));
        }

        [Fact]
        public void Same_Block_And_Width_With_A_Different_Plan_Depth_Gets_Its_Own_Type()
        {
            // Thử AutoCAD 02/12 (lượt 5): cửa 920 khuôn sát mặt kia tường 200 (mẫu sâu 200) và cửa 920 khuôn đầy tường 100 (sâu 100) cùng block → trước chung kiểu D5, cửa sau
            // lấy mẫu của cửa trước → khuôn lệch ra ngoài tường.
            var map = new XrefDoorMap { Block = "D1_plan", Kind = XrefDoorKind.Door, Height = 2200 };
            var types = new List<DoorType>();
            DoorSample Plan(double depth) => new DoorSample { View = DoorViewKind.Plan, Width = 920, Height = 800, Depth = depth, Shapes = new List<DoorSampleShape>() };

            DoorType deep = XrefDoors.TypeFor(map, types, 920, Plan(200), null, out bool createdDeep);
            DoorType flush = XrefDoors.TypeFor(map, types, 920, Plan(100.4), null, out bool createdFlush);
            DoorType again = XrefDoors.TypeFor(map, types, 920, Plan(100.1), null, out bool createdAgain);

            Assert.True(createdDeep && createdFlush && !createdAgain);
            Assert.NotEqual(deep.Id, flush.Id);
            Assert.NotEqual(deep.Code, flush.Code);
            Assert.Equal(flush.Id, again.Id);
            Assert.Equal(2, map.Sizes.Count);
        }

        [Fact]
        public void Gap_With_Another_Wall_Inside_Is_Not_Bridged_Over()
        {
            // Thử file 02/12 (lượt 5): trước kéo tường xiên qua cả mấy đoạn tường lệch hướng tới tường thẳng hàng cách 3,4 m.
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(1000, -100));
            var walls = new List<Wall> { Straight(0, 0, 1000, 0, 200), Straight(2000, -400, 2150, 400, 100), Straight(4000, 0, 7000, 0, 200) };

            Assert.Null(XrefDoors.BridgeGap(walls, door));
        }

        [Fact]
        public void Window_Between_A_Wall_End_And_A_Free_Wall_Extends_The_Wall_Over_It()
        {
            // Ảnh 7: cửa sổ trên cùng nằm giữa đầu tường xiên và đoạn tường vẽ côn sát cột (tường vùng tự do) → kéo tường tới hết cửa sổ.
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(1000, -100));
            Wall free = Straight(1800, 0, 2600, 0, 200);
            WallFree.Apply(free, new[] { new Vector2(1800, -100), new Vector2(2600, -100), new Vector2(2600, 100), new Vector2(1800, 100) });
            var walls = new List<Wall> { Straight(0, 0, 1000, 0, 200), free };

            (int kept, int removed, Wall extended) = XrefDoors.BridgeGap(walls, door)!.Value;

            Assert.Equal(0, kept);
            Assert.Equal(-1, removed);
            Assert.Equal(1800, extended.Path[1].X, 3);
            walls[kept] = extended;
            Assert.Equal(1400, XrefDoors.Locate(walls, door)!.Station, 3);

            // Cửa sổ lẻ (rộng 797,6 → làm tròn 798, nhô quá đầu tường 0,4 mm — thử AutoCAD 02/12): ô dịch vào trong, vừa đoạn tường.
            List<DoorSampleShape> odd = D1Plan(p => new Vector2(1000 + (p.X * 0.997), p.Y - 100));
            var walls2 = new List<Wall> { Straight(0, 0, 1000, 0, 200), free };
            (int k2, int _, Wall longer) = XrefDoors.BridgeGap(walls2, odd)!.Value;
            walls2[k2] = longer;
            XrefDoorPlacement place = XrefDoors.Locate(walls2, odd)!;
            Assert.True(XrefDoors.FitsSegment(longer, place), $"{place.Start} … {place.End} / {longer.Path[1].X}");
        }

        [Fact]
        public void Gap_Without_Door_Lines_Is_Not_Bridged()
        {
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(1000, 0));

            Assert.Null(XrefDoors.BridgeGap(new List<Wall> { Straight(0, 50, 1000, 50, 100), Straight(1800, 50, 5000, 50, 100) }, D1Plan(p => p + new Vector2(1000, 2000))));
            Assert.Null(XrefDoors.BridgeGap(new List<Wall> { Straight(0, 50, 1000, 50, 100), Straight(4800, 50, 8000, 50, 100) }, door)); // khe 3800 > 3500
        }

        [Fact]
        public void Existing_Opening_Blocks_A_Second_Door_At_The_Same_Place()
        {
            Wall wall = Straight(0, 50, 5000, 50, 100);
            wall.Openings.Add(new WallOpening { Id = "o", Station = 1400, Width = 800 });

            Assert.True(XrefDoors.Overlaps(wall, 1000, 1800));
            Assert.False(XrefDoors.Overlaps(wall, 1800, 2600));
        }

        [Fact]
        public void Old_Settings_Without_Doors_Still_Load()
        {
            XrefNormalizeSettings back = JsonCodec.Deserialize<XrefNormalizeSettings>("{\"entries\":[]}");

            Assert.NotNull(back.Doors);
            Assert.Empty(back.Doors);
            Assert.Equal(XrefDoorKind.Window, XrefDoorKind.Guess("CUA SO 1", "A-WIN"));
            Assert.Equal("L", XrefDoorKind.Prefix(XrefDoorKind.Hole));
        }

        [Fact]
        public void Loose_Frame_Lines_Inside_A_Placed_Opening_Are_Recognised()
        {
            // Nét khung cửa sổ của đối tác vẽ rời (ngoài block) trong ô cửa vừa đặt → xóa; nét chạy ra ngoài ô cửa / ngoài bề dày tường → giữ.
            Wall wall = Straight(0, 50, 5000, 50, 100);
            var place = new XrefDoorPlacement(0, 1400, 800, OpeningHinge.Start, OpeningSwing.Left, new DoorPlanFrame(new Vector2(1000, 100), new Vector2(1, 0), new Vector2(0, 1), 800, 100));

            Assert.True(XrefDoors.InsideOpening(wall, place, new[] { new Vector2(1000, 0), new Vector2(1000, 100) }));
            Assert.True(XrefDoors.InsideOpening(wall, place, new[] { new Vector2(1010, 50), new Vector2(1790, 50) }));
            Assert.False(XrefDoors.InsideOpening(wall, place, new[] { new Vector2(1000, 50), new Vector2(2500, 50) }));
            Assert.False(XrefDoors.InsideOpening(wall, place, new[] { new Vector2(1200, 50), new Vector2(1200, 400) }));
        }

        [Fact]
        public void Bridge_Takes_The_Nearest_Wall_Across_The_Gap_Not_A_Farther_Offset_One()
        {
            // Ảnh thử 02/12: cửa 2C ACTION trong khe giữa tường dưới (x 0..1000) và đoạn tường gãy khúc (1800..2600, CÙNG tim); tường trên lệch tim 100 bắt đầu ở 2600.
            // Trước: duyệt gặp tường trên trước → kéo tường dưới tới 2600 chồng lên đoạn gãy khúc (hai nét tim chồng nhau).
            List<DoorSampleShape> door = D1Plan(p => p + new Vector2(1000, 0));
            Wall lower = Straight(0, 50, 1000, 50, 100);
            Wall upper = Straight(2600, 150, 5000, 150, 100);
            Wall jog = Straight(1800, 50.063, 2600, 50.063, 100);
            var walls = new List<Wall> { lower, upper, jog };

            (int kept, int removed, Wall merged) = XrefDoors.BridgeGap(walls, door)!.Value;

            Assert.Equal(0, kept);
            Assert.Equal(2, removed); // gộp với đoạn ngay sau khe
            Assert.Equal(2600, merged.Path[merged.Path.Count - 1].X, 3);
        }

        [Fact]
        public void Face_Lines_Across_An_Opening_Are_Seen_Lines_Not_Frame()
        {
            // Ảnh thử 02/12: cửa sổ 100 ở nửa ngoài tường 200 (y 0..200); đối tác kẻ nét mặt trong (y = 200) qua ô cửa → giữ thành nét thấy, không xóa.
            Wall wall = Straight(0, 100, 5000, 100, 200);

            Assert.True(XrefDoors.OnFace(wall, new[] { new Vector2(1000, 200), new Vector2(1800, 200) }));
            Assert.True(XrefDoors.OnFace(wall, new[] { new Vector2(1000, 0.5), new Vector2(1800, 0.5) }));
            Assert.False(XrefDoors.OnFace(wall, new[] { new Vector2(1000, 100), new Vector2(1800, 100) })); // kính giữa tường
            Assert.False(XrefDoors.OnFace(wall, new[] { new Vector2(1000, 0), new Vector2(1000, 200) }));  // nét ngang qua bề dày
        }

        [Fact]
        public void Opening_Edges_Land_On_The_Whole_Millimetre_Grid_Of_The_Walls()
        {
            // Người dùng 02/12: dim tạm cửa 382,2 → 382. Tường mặt trên / dưới ở …,749 → gốc Y 0,749; tường đứng mặt ở …,24 → gốc X 0,24.
            Wall wall = Straight(110249.24, 100.749, 115249.24, 100.749, 200);
            Wall post = Straight(110349.24, 0.749, 110349.24, 3000.749, 200);
            (double gx, double gy) = XrefDoors.GridOrigin(new[] { wall, post });
            Assert.Equal(0.24, gx, 6);
            Assert.Equal(0.749, gy, 6);

            var place = new XrefDoorPlacement(0, 1382.4, 800.2, OpeningHinge.Start, OpeningSwing.Left, new DoorPlanFrame(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), 800, 200));
            XrefDoorPlacement rounded = XrefDoors.RoundToGrid(wall, place, gx, gy);

            Assert.Equal(800, rounded.Width, 6);
            double edge = 110249.24 + rounded.Start;
            Assert.Equal(Math.Round(edge - 0.24), edge - 0.24, 6);
            Assert.True(Math.Abs(rounded.Start - place.Start) <= 0.5 + 1e-9);
        }
    }
}
