using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class CeilingRulesTests
    {
        // Phòng 4000 × 3000 (CCW), cao trần 2800.
        private static Room MakeRoom()
        {
            var room = new Room { CeilingHeight = 2800 };
            room.Boundary.AddRange(new[] { new RoomVertex(0, 0), new RoomVertex(4000, 0), new RoomVertex(4000, 3000), new RoomVertex(0, 3000) });
            return room;
        }

        private static bool Has(IReadOnlyList<Vector2> points, double x, double y) => points.Any(p => p.DistanceTo(new Vector2(x, y)) < 1e-6);

        [Fact]
        public void NewZone_Insets_Room_600_Then_Nests_Inside_Innermost()
        {
            Room room = MakeRoom();
            CeilingZone first = CeilingRules.NewZone(room)!;
            Assert.Equal(CeilingRules.DefaultRaise, first.Raise);
            Assert.True(first.Cove);
            Assert.True(Has(first.Points, 600, 600) && Has(first.Points, 3400, 2400));

            room.CeilingZones = new List<CeilingZone> { first };
            CeilingZone second = CeilingRules.NewZone(room)!;
            Assert.Equal(200, second.Raise); // cấp lồng cao hơn 100
            Assert.True(Has(second.Points, 1200, 1200) && Has(second.Points, 2800, 1800));
            Assert.True(CeilingRules.Inside(second, first));
            room.CeilingZones.Add(second);
            Assert.Equal(100, CeilingRules.ParentRaise(room, second));

            // Còn 1600 × 600: lùi 600 / 400 không được → lùi 300 vẫn không (600 < 2 × 300 + …) → 200.
            CeilingZone third = CeilingRules.NewZone(room)!;
            Assert.True(Has(third.Points, 1400, 1400));
        }

        [Fact]
        public void NewZone_Uses_Finish_Insets_And_Returns_Null_When_Too_Small()
        {
            CeilingZone zone = CeilingRules.NewZone(MakeRoom(), i => 15)!;
            Assert.True(Has(zone.Points, 615, 615));

            Room tiny = new Room();
            tiny.Boundary.AddRange(new[] { new RoomVertex(0, 0), new RoomVertex(300, 0), new RoomVertex(300, 300), new RoomVertex(0, 300) });
            Assert.Null(CeilingRules.NewZone(tiny));
        }

        [Fact]
        public void WindowRuns_Follow_Walls_With_Windows_Only()
        {
            var openings = new[]
            {
                new RoomOpening { A = new Vector2(1500, 3100), B = new Vector2(2700, 3100), Sill = 900 }, // cửa sổ cạnh trên
                new RoomOpening { A = new Vector2(1000, -100), B = new Vector2(1900, -100), Sill = 0 }, // cửa đi cạnh dưới
            };

            RoomRun run = Assert.Single(CeilingRules.WindowRuns(MakeRoom().Points, openings));
            Assert.Equal(3000, run.Ay, 6);
            Assert.Equal(3000, run.By, 6);
            Assert.Equal(4000, Math.Abs(run.Bx - run.Ax), 6);

            RoomRun picked = CeilingRules.EdgeRun(MakeRoom().Points, new Vector2(3950, 1500))!;
            Assert.Equal(4000, picked.Ax, 6);
            Assert.Equal(4000, picked.Bx, 6);
        }

        [Fact]
        public void Profile_Has_Steps_And_Curtain_Pocket()
        {
            Room room = MakeRoom();
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(600, 600), new Vector2(3400, 600), new Vector2(3400, 2400), new Vector2(600, 2400) }, 100) };
            room.CurtainRuns = new List<RoomRun> { new RoomRun(new Vector2(4000, 3000), new Vector2(0, 3000)) };

            List<(double S0, double S1, double Raise)> across = CeilingRules.Profile(room, null, new Vector2(0, 1500), new Vector2(1, 0), 0, 4000);
            Assert.Equal(3, across.Count);
            Assert.Equal((0.0, 600.0, 0.0), (Math.Round(across[0].S0), Math.Round(across[0].S1), across[0].Raise));
            Assert.Equal((600.0, 3400.0, 100.0), (Math.Round(across[1].S0), Math.Round(across[1].S1), across[1].Raise));
            Assert.Equal(0, across[2].Raise);

            // Đường cắt dọc x = 2000 đi lên: qua giật cấp rồi khe rèm (rộng 200 sâu 150) sát tường trên.
            List<(double S0, double S1, double Raise)> along = CeilingRules.Profile(room, null, new Vector2(2000, 0), new Vector2(0, 1), 0, 3000);
            Assert.Equal(150, along[along.Count - 1].Raise);
            Assert.Equal(2800, along[along.Count - 1].S0, 6);

            Assert.Single(CeilingRules.Profile(MakeRoom(), null, new Vector2(0, 1500), new Vector2(1, 0), 0, 4000)); // trần phẳng: một khoảng
        }

        [Fact]
        public void Shelves_Run_Inside_Zone_Edge_With_Lip_At_Inner_End()
        {
            Room room = MakeRoom();
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(600, 600), new Vector2(3400, 600), new Vector2(3400, 2400), new Vector2(600, 2400) }, 100) };

            List<(double S0, double S1, double Raise, double LipS)> shelves = CeilingRules.Shelves(room, new Vector2(0, 1500), new Vector2(1, 0), 0, 4000);

            Assert.Equal(2, shelves.Count);
            Assert.Contains(shelves, s => Math.Abs(s.S0 - 600) < 1e-6 && Math.Abs(s.S1 - 750) < 1e-6 && Math.Abs(s.LipS - 750) < 1e-6 && s.Raise == 0);
            Assert.Contains(shelves, s => Math.Abs(s.S0 - 3250) < 1e-6 && Math.Abs(s.LipS - 3250) < 1e-6);

            room.CeilingZones[0].NoCove = true;
            Assert.Empty(CeilingRules.Shelves(room, new Vector2(0, 1500), new Vector2(1, 0), 0, 4000));
        }

        [Fact]
        public void Seen_Edges_Show_Far_Face_Top_Only_When_Facing_Viewer()
        {
            Room room = MakeRoom();
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(600, 600), new Vector2(3400, 600), new Vector2(3400, 2400), new Vector2(600, 2400) }, 100) };

            // Cắt ở y = 300 nhìn lên (+y): mép gần (y 600) chỉ thấy góc dưới; mép xa (y 2400) quay mặt về người nhìn → thấy cả mép trên.
            List<(double S0, double S1, double Raise)> seen = CeilingRules.SeenEdges(room, null, new Vector2(0, 300), new Vector2(1, 0), new Vector2(0, 1), 0, 4000);

            Assert.Single(seen, s => s.Raise == 0); // góc dưới hai mép cùng cao, cùng trạm → một nét (không nét trùng)
            (double s0, double s1, double raise) top = Assert.Single(seen, s => s.Raise == 100);
            Assert.Equal(600, top.s0, 6);
            Assert.Equal(3400, top.s1, 6);
        }

        [Fact]
        public void FromPolygons_Keeps_Raise_Of_Edited_Zone_And_Nests_New_Ones()
        {
            var old = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(600, 600), new Vector2(3400, 600), new Vector2(3400, 2400), new Vector2(600, 2400) }, 250, cove: false) };
            var polygons = new List<IReadOnlyList<Vector2>>
            {
                new[] { new Vector2(500, 600), new Vector2(3400, 600), new Vector2(3400, 2400), new Vector2(500, 2400) }, // grip kéo cạnh trái
                new[] { new Vector2(1500, 1200), new Vector2(2500, 1200), new Vector2(2500, 1800), new Vector2(1500, 1800) }, // vẽ thêm bên trong
            };

            List<CeilingZone> zones = CeilingRules.FromPolygons(old, polygons);

            Assert.Equal(2, zones.Count);
            CeilingZone edited = zones.Single(z => Has(z.Points, 500, 600));
            Assert.Equal(250, edited.Raise);
            Assert.False(edited.Cove);
            Assert.Equal(350, zones.Single(z => Has(z.Points, 1500, 1200)).Raise);
            Assert.False(CeilingRules.SameZones(old, zones));
            Assert.True(CeilingRules.SameZones(zones, zones.Select(z => z.Map(p => p)).ToList()));
        }

        [Fact]
        public void SameLines_Ignores_Direction()
        {
            var a = new List<CeilingLine> { new CeilingLine(new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 500) }) };
            var b = new List<CeilingLine> { new CeilingLine(new[] { new Vector2(1000, 500), new Vector2(1000, 0.5), new Vector2(0, 0) }) };
            Assert.True(CeilingRules.SameLines(a, b));
            Assert.False(CeilingRules.SameLines(a, null));
        }

        [Fact]
        public void Pockets_Include_Led_Strip_Around_Center_Line()
        {
            Room room = MakeRoom();
            room.LedLines = new List<CeilingLine> { new CeilingLine(new[] { new Vector2(1000, 1500), new Vector2(3000, 1500) }) };
            (List<Vector2> polygon, double depth) = Assert.Single(CeilingRules.Pockets(room));
            Assert.Equal(CeilingRules.DefaultLedDepth, depth);
            Assert.True(PolygonClip.Contains(polygon, new Vector2(2000, 1520)));
            Assert.False(PolygonClip.Contains(polygon, new Vector2(2000, 1530)));
        }

        [Fact]
        public void Apply_Panel_Patches_Edit_Ceiling_Features()
        {
            Room room = MakeRoom();
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { Kind = DeployParts.Ceiling, AddZone = true }));
            Assert.Single(room.CeilingZones!);
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { ZoneIndex = 0, ZoneRaise = -80 })); // đảo: giữa thấp
            Assert.Equal(-80, room.CeilingZones![0].Raise);
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { ZoneIndex = 0, ZoneCove = false }));
            Assert.False(room.CeilingZones[0].Cove);
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { ZoneIndex = 0, RemoveZone = true }));
            Assert.Null(room.CeilingZones);

            var window = new RoomOpening { A = new Vector2(1500, 3100), B = new Vector2(2700, 3100), Sill = 900 };
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { AddCurtain = true }, null, new[] { window }));
            Assert.Single(room.CurtainRuns!);
            Assert.False(DeployParts.Apply(room, new DeployPartPatch { AddCurtain = true }, null, null)); // không cửa sổ, không bấm → không đổi
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { AddCurtain = true, CurtainAt = new Vector2(10, 1500) }));
            Assert.Equal(2, room.CurtainRuns!.Count);
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CurtainWidth = 250, LedDepth = 40 }));
            Assert.Equal(250, CeilingRules.CurtainWidth(room));
            Assert.Equal(40, CeilingRules.LedDepth(room));
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { AddLed = new List<Vector2> { new Vector2(0, 0), new Vector2(100, 0) } }));
            Assert.Single(room.LedLines!);
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { ClearLed = true, RemoveCurtain = true }));
            Assert.Null(room.LedLines);
            Assert.Null(room.CurtainRuns);
        }

        [Fact]
        public void Drawn_Polygon_Takes_The_Height_Typed_While_Drawing()
        {
            // Cao gõ lúc vẽ bằng nút Giật cấp (spec "Vẽ nét trần bằng PLINE" câu 5): vùng mới đúng số, vùng cũ giữ nguyên.
            Room room = MakeRoom();
            var old = new List<CeilingZone> { CeilingRules.NewZone(room)! };
            var polygons = new List<IReadOnlyList<Vector2>>
            {
                old[0].Points,
                new List<Vector2> { new Vector2(1000, 1000), new Vector2(2000, 1000), new Vector2(2000, 1800), new Vector2(1000, 1800) },
            };

            List<CeilingZone> zones = CeilingRules.FromPolygons(old, polygons, new double?[] { null, -150 });

            Assert.Equal(2, zones.Count);
            Assert.Contains(zones, z => z.Raise == CeilingRules.DefaultRaise);
            Assert.Contains(zones, z => z.Raise == -150);
        }

        [Fact]
        public void Hand_Drawn_Curtain_Box_Counts_As_Feature_And_Cuts_The_Profile()
        {
            Room room = MakeRoom();
            room.CurtainSlots = new List<CeilingLine>
            {
                new CeilingLine(new[] { new Vector2(1000, 1000), new Vector2(3000, 1000), new Vector2(3000, 1250), new Vector2(1000, 1250) }),
            };

            Assert.True(CeilingRules.HasFeatures(room));
            Assert.Equal(CeilingRules.DefaultCurtainDepth, Assert.Single(CeilingRules.Pockets(room)).Depth);

            // Đường cắt dọc X qua giữa khe: từ 1000 tới 3000 cao lên bằng chiều sâu khe.
            var profile = CeilingRules.Profile(room, null, new Vector2(0, 1100), new Vector2(1, 0), 0, 4000);
            Assert.Contains(profile, p => Math.Abs(p.S0 - 1000) < 1e-6 && Math.Abs(p.S1 - 3000) < 1e-6 && Math.Abs(p.Raise - CeilingRules.DefaultCurtainDepth) < 1e-6);

            Assert.True(CeilingRules.SameLines(room.CurtainSlots, room.Clone().CurtainSlots));
            Assert.True(DeployParts.Apply(room, new DeployPartPatch { RemoveCurtain = true }));
            Assert.Null(room.CurtainSlots);
        }

        [Fact]
        public void Led_Outline_Shows_True_Width_For_Open_And_Closed_Paths()
        {
            List<List<Vector2>> open = CeilingRules.LedOutline(new[] { new Vector2(0, 0), new Vector2(1000, 0) }, 50);
            List<Vector2> box = Assert.Single(open); // một vòng bao: hai mép + hai đầu
            Assert.Equal(4, box.Count);
            Assert.True(Has(box, 0, 25) && Has(box, 1000, 25) && Has(box, 1000, -25) && Has(box, 0, -25));

            var rect = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 600), new Vector2(0, 600), new Vector2(0, 0) };
            List<List<Vector2>> loops = CeilingRules.LedOutline(rect, 100);
            Assert.Equal(2, loops.Count);
            Assert.Contains(loops, l => Has(l, 50, 50) && Has(l, 950, 550));
            Assert.Contains(loops, l => Has(l, -50, -50) && Has(l, 1050, 650));
        }

        [Fact]
        public void Led_Stations_Mark_Each_Crossing_With_Slot_Height()
        {
            Room room = MakeRoom();
            room.LedLines = new List<CeilingLine>
            {
                new CeilingLine(new[] { new Vector2(1000, 500), new Vector2(3000, 500), new Vector2(3000, 2500), new Vector2(1000, 2500), new Vector2(1000, 500) }),
            };

            // Đường cắt dọc X qua giữa khung chữ nhật → cắt ngang hai cạnh đứng.
            var stations = CeilingRules.LedStations(room, null, new Vector2(0, 1500), new Vector2(1, 0), 0, 4000);

            Assert.Equal(2, stations.Count);
            Assert.Contains(stations, s => Math.Abs(s.S - 1000) < 1e-6 && Math.Abs(s.Raise - CeilingRules.DefaultLedDepth) < 1e-6);
            Assert.Contains(stations, s => Math.Abs(s.S - 3000) < 1e-6);
        }

        [Fact]
        public void Curtain_Width_Resizes_Drawn_Rectangle_Keeping_Wall_Side()
        {
            // Khung khe 200 × 2000 sát tường trái (cách 15): đổi rộng 100 → cạnh sát tường đứng yên.
            Room room = MakeRoom();
            room.CurtainWidth = 100; // số trên bảng trùng số mới — khung vẫn phải đổi
            room.CurtainSlots = new List<CeilingLine>
            {
                new CeilingLine(new[] { new Vector2(15, 500), new Vector2(215, 500), new Vector2(215, 2500), new Vector2(15, 2500) }),
            };
            Assert.Equal(200, CeilingRules.SlotWidth(room.CurtainSlots[0])!.Value, 6);

            Assert.True(DeployParts.Apply(room, new DeployPartPatch { CurtainWidth = 100 }));

            IReadOnlyList<Vector2> slot = room.CurtainSlots[0].Points;
            Assert.True(Has(slot, 15, 500) && Has(slot, 115, 500) && Has(slot, 115, 2500) && Has(slot, 15, 2500));

            var triangle = new CeilingLine(new[] { new Vector2(0, 0), new Vector2(500, 0), new Vector2(0, 500) });
            Assert.Null(CeilingRules.SlotWidth(triangle));
            Assert.False(CeilingRules.ResizeSlot(triangle, room.Points, 100));
        }

        [Fact]
        public void Seen_Edges_Of_A_Curved_Zone_Merge_Into_One_Run()
        {
            // Vùng tròn (nhiều dây cung) phía sau đường cắt → nét thấy gộp thành một đoạn mỗi cao độ, không phải hàng chục đoạn vụn.
            Room room = MakeRoom();
            var circle = Enumerable.Range(0, 72).Select(i => new Vector2(2000 + (800 * Math.Cos(i * Math.PI / 36)), 1500 + (800 * Math.Sin(i * Math.PI / 36))));
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(circle, 100, false) };

            var seen = CeilingRules.SeenEdges(room, null, new Vector2(0, 100), new Vector2(1, 0), new Vector2(0, 1), 0, 4000);

            Assert.True(seen.Count <= 2, $"{seen.Count} đoạn");
        }

        [Fact]
        public void Room_Round_Trips_Ceiling_Features()
        {
            Room room = MakeRoom();
            room.CeilingZones = new List<CeilingZone> { CeilingRules.NewZone(room)! };
            room.LedLines = new List<CeilingLine> { new CeilingLine(new[] { new Vector2(0, 0), new Vector2(10, 0) }) };
            room.CurtainDepth = 120;

            Room copy = room.Clone();

            Assert.True(CeilingRules.SameZones(room.CeilingZones, copy.CeilingZones));
            Assert.True(CeilingRules.SameLines(room.LedLines, copy.LedLines));
            Assert.Equal(120, CeilingRules.CurtainDepth(copy));
            Assert.Null(MakeRoom().Clone().CeilingZones);
        }
    }
}
