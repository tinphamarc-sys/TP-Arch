using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mặt bằng đã quét, đường cắt gãy, khối từ nét CAD (V6, spec docs/specs/ui/free-drawing.md "V6").</summary>
    public class PlanScanTests
    {
        private static List<BuildingLevel> Levels() => new List<BuildingLevel>
        {
            new BuildingLevel("Tầng 1", 0) { Id = "L1" },
            new BuildingLevel("Tầng 2", 3600) { Id = "L2" },
            new BuildingLevel("Tầng 3", 7200) { Id = "L3" },
        };

        [Fact]
        public void Create_Normalizes_Corners_And_Takes_Level_Cos_And_Name()
        {
            PlanScan scan = PlanScans.Create(new Vector2(500, 900), new Vector2(100, 200), new Vector2(150, 250), new PlanLevelChoice(Levels()[1], 3600));

            Assert.Equal(100, scan.MinX);
            Assert.Equal(200, scan.MinY);
            Assert.Equal(500, scan.MaxX);
            Assert.Equal(900, scan.MaxY);
            Assert.Equal("L2", scan.LevelId);
            Assert.Equal(3600, scan.Cos);
            Assert.Equal("Tầng 2", scan.Name);
            Assert.True(PlanScans.Contains(scan, new Vector2(500, 900)));
            Assert.False(PlanScans.Contains(scan, new Vector2(501, 900)));
        }

        [Fact]
        public void Typed_Cos_Has_No_Level_And_Is_Named_By_Cos()
        {
            PlanScan scan = PlanScans.Create(Vector2.Zero, new Vector2(10, 10), Vector2.Zero, new PlanLevelChoice(null, -450));

            Assert.Equal(string.Empty, scan.LevelId);
            Assert.Equal(-450, scan.Cos);
            Assert.Equal("Cos -0.450", scan.Name);
        }

        [Theory]
        [InlineData("", "L2", 3600)] // gợi ý = tầng chưa quét đầu tiên
        [InlineData("3", "L3", 7200)]
        [InlineData("1", "L1", 0)]
        [InlineData("+3300", "", 3300)]
        [InlineData("3.3", "", 3300)]
        [InlineData("-450", "", -450)]
        [InlineData("5000", "", 5000)] // ngoài 1…3 → cos mm
        public void Parse_Level_Answer(string text, string levelId, double cos)
        {
            PlanLevelChoice? choice = PlanScans.ParseLevel(text, Levels(), 1, out string error);

            Assert.NotNull(choice);
            Assert.Equal(string.Empty, error);
            Assert.Equal(levelId, choice!.Level?.Id ?? string.Empty);
            Assert.Equal(cos, choice.Cos, 3);
        }

        [Fact]
        public void Parse_Level_Rejects_Text()
        {
            Assert.Null(PlanScans.ParseLevel("abc", Levels(), 0, out string error));
            Assert.Contains("1–3", error);
        }

        [Fact]
        public void Next_Level_Is_Lowest_Not_Yet_Scanned()
        {
            List<BuildingLevel> levels = Levels();
            var scans = new List<PlanScan> { new PlanScan { LevelId = "L1" }, new PlanScan { LevelId = "L3" } };

            Assert.Equal(1, PlanScans.NextLevelIndex(levels, scans));
            Assert.Equal(0, PlanScans.NextLevelIndex(levels, new List<PlanScan>()));
            Assert.Equal(2, PlanScans.NextLevelIndex(levels, levels.Select(l => new PlanScan { LevelId = l.Id })));
            Assert.Equal(-1, PlanScans.NextLevelIndex(new List<BuildingLevel>(), scans));
        }

        [Fact]
        public void Cos_And_Name_Follow_Level_Table()
        {
            var scan = new PlanScan { LevelId = "L2", Cos = 3000, Name = "Cũ" };
            List<BuildingLevel> levels = Levels();

            Assert.Equal(3600, PlanScans.CosOf(scan, levels));
            Assert.Equal("Tầng 2", PlanScans.NameOf(scan, levels));
            Assert.Equal(3000, PlanScans.CosOf(scan, new List<BuildingLevel>())); // tầng đã xóa → cos đã lưu
        }

        [Fact]
        public void Offset_Moves_Through_Origins_And_Cut_Plan_Is_The_One_Clicked()
        {
            var a = new PlanScan { MinX = 0, MinY = 0, MaxX = 10000, MaxY = 10000, OriginX = 1000, OriginY = 1000 };
            var b = new PlanScan { MinX = 20000, MinY = 0, MaxX = 30000, MaxY = 10000, OriginX = 21000, OriginY = 1500 };

            Assert.Equal(new Vector2(20000, 500), PlanScans.Offset(a, b));
            Assert.Same(b, PlanScans.CutPlan(new[] { a, b }, new Vector2(25000, 5000)));
            Assert.Same(a, PlanScans.CutPlan(new[] { a, b }, new Vector2(-5000, 5000))); // ngoài mọi khung → mặt bằng đầu
        }

        [Fact]
        public void Cut_Plan_Of_A_Line_Started_Outside_Is_The_One_It_Crosses_And_An_Elevation_Line_Takes_The_Nearest()
        {
            var a = new PlanScan { MinX = 0, MinY = 0, MaxX = 10000, MaxY = 10000 };
            var b = new PlanScan { MinX = 20000, MinY = 0, MaxX = 30000, MaxY = 10000 };
            var plans = new[] { a, b };

            Assert.Same(b, PlanScans.CutPlan(plans, new[] { new Vector2(19000, 5000), new Vector2(31000, 5000) })); // bấm từ ngoài nhà
            Assert.Same(a, PlanScans.CutPlan(plans, new[] { new Vector2(9000, 5000), new Vector2(29000, 5000) })); // điểm đầu trên mặt bằng nào thì mặt bằng đó
            Assert.Same(b, PlanScans.CutPlan(plans, new[] { new Vector2(20000, -4000), new Vector2(30000, -4000) })); // đường nhìn đứng ngoài
            Assert.Null(PlanScans.CutPlan(new PlanScan[0], new[] { Vector2.Zero, new Vector2(1, 0) }));
        }

        [Fact]
        public void Moving_The_Whole_Plan_Takes_The_Scanned_Frame_Along()
        {
            var plan = new PlanScan { Id = "p", MinX = 0, MinY = 0, MaxX = 10000, MaxY = 8000, OriginX = 1000, OriginY = 1000, LevelId = "L2" };
            Func<Vector2, Vector2> map = p => p + new Vector2(50000, 0);
            var parts = new List<(Vector2, bool)> { (new Vector2(51000, 2000), true), (new Vector2(55000, 4000), true), (new Vector2(70000, 4000), false) };

            PlanScan? next = PlanScans.Follow(plan, map, parts, out bool copied);

            Assert.False(copied);
            Assert.Equal("p", next!.Id);
            Assert.Equal("L2", next.LevelId);
            Assert.Equal((50000, 0, 60000, 8000), (next.MinX, next.MinY, next.MaxX, next.MaxY));
            Assert.Equal(new Vector2(51000, 1000), next.Origin);
            Assert.Equal(0, plan.MinX); // khung cũ không bị sửa
        }

        [Fact]
        public void A_Small_Move_Of_The_Whole_Plan_Also_Counts_And_Moving_Only_The_Line_Does_Not()
        {
            var plan = new PlanScan { Id = "p", MinX = 0, MinY = 0, MaxX = 10000, MaxY = 8000, OriginX = 1000, OriginY = 1000 };
            Func<Vector2, Vector2> map = p => p + new Vector2(500, 0);
            Vector2[] at = { new Vector2(2000, 2000), new Vector2(5000, 4000), new Vector2(9000, 7000) };

            Assert.Equal(1500, PlanScans.Follow(plan, map, at.Select(p => (p, true)).ToList(), out bool copied)!.OriginX);
            Assert.False(copied);
            Assert.Null(PlanScans.Follow(plan, map, at.Select(p => (p, false)).ToList(), out _));
            Assert.Null(PlanScans.Follow(plan, map, at.Select((p, i) => (p, i == 0)).ToList(), out _)); // dời đường cắt cùng một món đồ
        }

        [Fact]
        public void Copying_The_Whole_Plan_Makes_A_Second_Scan_And_Turning_It_Keeps_The_House_Inside()
        {
            var plan = new PlanScan { Id = "p", MinX = 0, MinY = 0, MaxX = 10000, MaxY = 8000 };
            var parts = new List<(Vector2, bool)> { (new Vector2(1000, 2000), false), (new Vector2(5000, 4000), false), (new Vector2(51000, 2000), true), (new Vector2(55000, 4000), true) };

            PlanScan? next = PlanScans.Follow(plan, p => p + new Vector2(50000, 0), parts, out bool copied);

            Assert.True(copied);
            Assert.NotEqual("p", next!.Id);
            Assert.Equal(50000, next.MinX);

            PlanScan? turned = PlanScans.Follow(plan, p => new Vector2(-p.Y, p.X), new List<(Vector2, bool)> { (new Vector2(-4000, 5000), true) }, out copied);
            Assert.False(copied);
            Assert.Equal((-8000, 0, 0, 10000), (turned!.MinX, turned.MinY, turned.MaxX, turned.MaxY));
        }

        [Fact]
        public void Set_Round_Trips_Through_Envelope()
        {
            var set = new PlanScanSet();
            set.Items.Add(PlanScans.Create(Vector2.Zero, new Vector2(100, 100), new Vector2(5, 5), new PlanLevelChoice(Levels()[0], 0)));

            PlanScanSet back = PlanScans.Serializer.Unwrap(PlanScans.Serializer.Wrap(set));

            Assert.Single(back.Items);
            Assert.Equal(set.Items[0].Id, back.Items[0].Id);
            Assert.Equal(5, back.Items[0].OriginX);
        }

        // ---------- Đường cắt gãy ----------

        [Fact]
        public void Orthogonalize_Snaps_Steps_To_Parallel_And_Perpendicular()
        {
            List<Vector2> path = SectionPaths.Orthogonalize(new[]
            {
                new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4100, 2000), new Vector2(9000, 2300),
            });

            Assert.Equal(4, path.Count);
            Assert.Equal(new Vector2(4000, 2000), path[2]); // gần vuông góc → vuông góc
            Assert.Equal(new Vector2(9000, 2000), path[3]); // gần song song → song song (giữ thành phần dọc phương đầu)
        }

        [Fact]
        public void Orthogonalize_Drops_Backwards_Steps_And_Merges_Collinear()
        {
            List<Vector2> path = SectionPaths.Orthogonalize(new[]
            {
                new Vector2(0, 0), new Vector2(3000, 0), new Vector2(6000, 0), new Vector2(5000, 100),
            });

            Assert.Equal(new[] { new Vector2(0, 0), new Vector2(6000, 0) }, path);
        }

        [Fact]
        public void Legs_And_Equivalent_Line_Of_Stepped_Path()
        {
            var path = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2000), new Vector2(9000, 2000) };

            List<SectionLeg> legs = SectionPaths.Legs(path);
            (Vector2 start, Vector2 end) = SectionPaths.Equivalent(path);

            Assert.Equal(2, legs.Count);
            Assert.Equal(0, legs[0].From);
            Assert.Equal(4000, legs[0].To);
            Assert.Equal(4000, legs[1].From);
            Assert.Equal(9000, legs[1].To);
            Assert.Equal(9000, SectionPaths.Length(path));
            Assert.Equal(new Vector2(9000, 0), end);
            Assert.Equal(new[] { 4000.0 }, SectionPaths.Jogs(path));
            Assert.Equal(new[] { 5000.0 }, SectionPaths.JogXs(path, lookLeft: false));
        }

        [Fact]
        public void Stepped_Section_Cuts_Each_Wall_On_Its_Own_Leg()
        {
            // Tường A cắt ở đoạn 1 (y = 0), tường B chỉ nằm trên đường đoạn 2 (y = 2000) — đường thẳng không cắt được B.
            var wallA = new SectionSolid(SolidKinds.Wall, Rect(1900, -500, 2100, 500), 0, 3000);
            var wallB = new SectionSolid(SolidKinds.Wall, Rect(6900, 1500, 7100, 2500), 0, 3000);
            var path = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2000), new Vector2(9000, 2000) };

            SectionDrawing stepped = SectionPaths.Build(path, lookLeft: true, new[] { wallA, wallB });
            SectionDrawing straight = SectionCutter.Build(new Vector2(0, 0), new Vector2(9000, 0), true, new[] { wallA, wallB });

            Assert.Equal(2, stepped.Cuts.Count);
            Assert.Contains(stepped.Cuts, r => r.X0 == 1900 && r.X1 == 2100);
            Assert.Contains(stepped.Cuts, r => r.X0 == 6900 && r.X1 == 7100);
            Assert.Single(straight.Cuts);
        }

        [Fact]
        public void A_Wall_Behind_Both_Legs_Runs_On_Past_The_Jog()
        {
            var back = new SectionSolid(SolidKinds.Wall, Rect(1000, 5000, 8000, 5200), 0, 3000);
            var path = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2000), new Vector2(9000, 2000) };

            SectionDrawing drawing = SectionPaths.Build(path, lookLeft: true, new[] { back });

            Assert.Equal(new[] { 1000.0, 8000.0 }, drawing.Beyond.Where(s => Math.Abs(s.Start.X - s.End.X) < 1).Select(s => s.Start.X).OrderBy(x => x)); // chỗ gãy x = 4000 không có vạch
        }

        [Fact]
        public void Section_View_Stores_Stepped_Path_And_Equivalent_Line()
        {
            var view = new SectionView();
            var path = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2000), new Vector2(9000, 2000) };

            view.SetPath(path);
            SectionView back = SectionStorage.Sections.Unwrap(SectionStorage.Sections.Wrap(view));

            Assert.Equal(path, back.PathPoints);
            Assert.Equal(new Vector2(9000, 0), back.End);
            view.SetPath(new[] { new Vector2(1, 2), new Vector2(3, 4) });
            Assert.Empty(view.Path);
            Assert.Equal(new[] { new Vector2(1, 2), new Vector2(3, 4) }, view.PathPoints);
        }

        [Fact]
        public void Old_Section_Json_Without_Path_Reads_As_Straight()
        {
            var view = new SectionView { StartX = 0, StartY = 0, EndX = 100, EndY = 0 };
            string json = JsonCodec.Serialize(view).Replace(",\"path\":[]", string.Empty).Replace(",\"plans\":[]", string.Empty);

            SectionView back = JsonCodec.Deserialize<SectionView>(json);

            Assert.NotNull(back.Path);
            Assert.NotNull(back.PlanIds);
            Assert.Equal(2, back.PathPoints.Count);
        }

        [Fact]
        public void Local_Path_Round_Trips_Through_Rotation()
        {
            var path = new List<Vector2> { new Vector2(100, 100), new Vector2(100, 4100), new Vector2(-1900, 4100), new Vector2(-1900, 9100) };

            List<Vector2> local = SectionPaths.ToLocal(path);
            List<Vector2> world = SectionPaths.ToWorld(local, path[0], System.Math.PI / 2);

            Assert.Equal(new Vector2(4000, 0), local[1]);
            Assert.Equal(new Vector2(4000, 2000), local[2]);
            for (int i = 0; i < path.Count; i++)
            {
                Assert.True(path[i].DistanceTo(world[i]) < 1e-6);
            }
        }

        // ---------- Khối từ nét CAD ----------

        [Fact]
        public void Raw_Walls_Become_Thin_Regions_And_Door_Leaves_Only_Lintel()
        {
            // Phòng 4000 × 3000 tường dày 200 (mặt trong + mặt ngoài), một ô cửa đi ở tường dưới.
            var walls = new List<Segment2>();
            walls.AddRange(Polyline2.Segments(Rect(-200, -200, 4200, 3200), true));
            walls.AddRange(Polyline2.Segments(Rect(0, 0, 4000, 3000), true));
            // Cắt khe cửa x 1500…2400 trên cả hai mặt tường dưới, có nét má cửa.
            walls.RemoveAll(s => System.Math.Abs(s.Start.Y - s.End.Y) < 1 && (System.Math.Abs(s.Start.Y + 200) < 1 || System.Math.Abs(s.Start.Y) < 1));
            walls.Add(new Segment2(new Vector2(-200, -200), new Vector2(1500, -200)));
            walls.Add(new Segment2(new Vector2(2400, -200), new Vector2(4200, -200)));
            walls.Add(new Segment2(new Vector2(0, 0), new Vector2(1500, 0)));
            walls.Add(new Segment2(new Vector2(2400, 0), new Vector2(4000, 0)));
            walls.Add(new Segment2(new Vector2(1500, -200), new Vector2(1500, 0)));
            walls.Add(new Segment2(new Vector2(2400, -200), new Vector2(2400, 0)));
            var door = new PartnerOpening(Rect(1500, -250, 2400, 50));

            List<SectionSolid> solids = RawPlanSolids.Build(walls, new List<IReadOnlyList<Vector2>>(), new[] { (door, 0.0, 2200.0) },
                new Vector2(-1000, -1000), new Vector2(5000, 4000), 3600, 6900);

            Assert.DoesNotContain(solids, s => System.Math.Abs(Polyline2.SignedArea(s.Footprint)) > 4000 * 3000 * 0.5); // lòng phòng không phải tường
            Assert.Contains(solids, s => s.Bottom == 5800 && s.Top == 6900); // trên đầu cửa: 3600 + 2200 → 6900
            Assert.All(solids.Where(s => s.Bottom == 3600), s => Assert.Equal(6900, s.Top));

            SectionDrawing cut = SectionCutter.Build(new Vector2(-1000, 1500), new Vector2(5000, 1500), true, solids);
            Assert.Equal(2, cut.Cuts.Count); // cắt qua hai tường trái / phải
        }

        [Fact]
        public void PlanTitleLayout_ByBox_CentersBelowScan()
        {
            // Mặt bằng đã quét (V6): tên bản vẽ căn giữa dưới khung quét, cách 3 × chữ (như dưới lưới + bóng).
            PlanTitleLayout layout = ViewRules.PlanTitleLayout(new Vector2(-1000, -500), new Vector2(9000, 7500), 250, "MẶT BẰNG TẦNG 1", "TL 1:100");

            Assert.Equal(4000, layout.TitleCenter.X, 6);
            Assert.True(layout.TitleCenter.Y < -500 - (250 * 3));
            Assert.True(layout.ScaleCenter.Y < layout.Underline.Start.Y);
            Assert.Equal(500, layout.TitleHeight, 6);
        }

        private static List<Vector2> Rect(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
    }
}
