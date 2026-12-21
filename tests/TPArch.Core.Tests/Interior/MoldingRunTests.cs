using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Chỉ trần lượt 3 (21/12): chỉ nhiều điểm trên mặt cắt, che nét thấy cạnh tường, cung mịn trên mặt bằng / biên dạng.</summary>
    public class MoldingRunTests
    {
        private static MoldingProfile Ct1 => MoldingProfiles.BuiltIn.First(p => p.Code == "CT1");

        private static CeilingMolding RunMolding(params double[] xs)
        {
            CeilingMolding m = CeilingMolding.Create(Ct1, MoldingKinds.Run);
            m.Run = MoldingRunRules.FromClicks(xs.Select(x => new Vector2(x, 2700)).ToList(), null, MoldingEnds.Cut, MoldingEnds.Cut);
            return m;
        }

        [Fact]
        public void Run_Kind_Is_Not_Plan_And_Roundtrips()
        {
            CeilingMolding m = RunMolding(0, 1000, 1400, 2400);
            Assert.True(m.IsRun);
            Assert.False(m.IsPlan);
            DataEnvelope envelope = MoldingStorage.Serializer.Wrap(m);
            CeilingMolding back = MoldingStorage.Serializer.Unwrap(envelope);
            Assert.True(back.IsRun);
            Assert.Equal(new[] { 0.0, 1000, 1400, 2400 }, back.Run!.Stations);
            Assert.Equal(new[] { -1, 1 }, back.Run.Faces);
            Assert.NotSame(m.Run, m.Clone().Run);

            // Dữ liệu cũ (không có "run") đọc như trước.
            CeilingMolding plan = CeilingMolding.Create(Ct1, MoldingKinds.Plan);
            Assert.Null(MoldingStorage.Serializer.Unwrap(MoldingStorage.Serializer.Wrap(plan)).Run);
        }

        [Fact]
        public void From_Clicks_Keeps_One_Elevation_Skips_Duplicates_And_Reversal()
        {
            var clicks = new[] { new Vector2(500, 2700), new Vector2(500.2, 2650), new Vector2(300, 2600), new Vector2(200, 2710), new Vector2(350, 2700), new Vector2(0, 2700) };
            MoldingRun run = MoldingRunRules.FromClicks(clicks, null, MoldingEnds.Cut, MoldingEnds.Open)!;
            Assert.Equal(2700, run.OriginY);
            Assert.Equal(new[] { 0.0, -200, -300, -500 }, run.Stations);
            Assert.Equal(-1, run.Direction);
            Assert.Equal(new[] { -1, 1 }, run.Faces); // trụ lồi: gấp 1 về đoạn trước, gấp 2 về đoạn sau
            Assert.True(MoldingRunRules.IsValid(run));
            Assert.Null(MoldingRunRules.FromClicks(new[] { new Vector2(0, 0), new Vector2(0.5, 0) }, null, 0, 0));
        }

        [Fact]
        public void From_Clicks_Uses_Flipped_Faces()
        {
            var clicks = new[] { new Vector2(0, 0), new Vector2(100, 0), new Vector2(200, 0), new Vector2(300, 0) };
            MoldingRun run = MoldingRunRules.FromClicks(clicks, new[] { 1, 0 }, 0, 0)!;
            Assert.Equal(new[] { 1, 1 }, run.Faces);
        }

        [Fact]
        public void Extent_At_Depth_Follows_Profile()
        {
            List<Vector2> p = MoldingRules.Scaled(Ct1, 60, 80);
            Assert.Equal(60, MoldingRunRules.ExtentAt(p, 3), 6);
            Assert.Equal(60, MoldingRunRules.ExtentAt(p, 6), 6);
            Assert.Equal(6, MoldingRunRules.ExtentAt(p, 80), 6);
            Assert.Equal(12, MoldingRunRules.ExtentAt(p, 74), 6);
        }

        [Fact]
        public void Build_Run_Has_Cut_Ends_Seen_Steps_And_Fold_Silhouettes()
        {
            CeilingMolding m = RunMolding(0, 1000, 1400, 2400);
            MoldingRunShape shape = MoldingRunRules.Build(m);
            Assert.Equal(2, shape.Cut.Count);
            Assert.True(shape.Cut[0][1].IsEqualTo(new Vector2(60, 2700), 1e-6)); // đầu A chạy sang phải
            Assert.True(shape.Cut[1][1].IsEqualTo(new Vector2(2340, 2700), 1e-6)); // đầu B quay sang trái
            // Đáy chỉ = polyline mang dữ liệu, lùi vào đúng bề rộng biên dạng ở đáy (6) — không chồng cạnh đáy biên dạng cắt.
            Assert.True(shape.BottomA.IsEqualTo(new Vector2(6, 2620), 1e-6));
            Assert.True(shape.BottomB.IsEqualTo(new Vector2(2394, 2620), 1e-6));
            // Nét thấy ngang: nét đỉnh dán trần (chỉ vẽ ở chỗ trống vẫn kín hình — 21/12) + bậc 6 và 74 (đáy tách riêng), mỗi nét dừng ở biên dạng đầu chỉ.
            List<List<Vector2>> steps = shape.Seen.Where(s => s.Count == 2 && Math.Abs(s[0].Y - s[1].Y) < 1e-9).ToList();
            List<double> drops = MoldingRunRules.Drops(m);
            Assert.Equal(new[] { 2700.0 }.Concat(drops.Take(drops.Count - 1).Select(d => 2700 - d)), steps.Select(s => s[0].Y));
            Assert.True(steps[0][0].IsEqualTo(new Vector2(60, 2700), 1e-6) && steps[0][1].IsEqualTo(new Vector2(2340, 2700), 1e-6));
            Assert.Contains(steps, s => Math.Abs(s[0].Y - 2694) < 1e-6);
            Assert.Contains(steps, s => Math.Abs(s[0].Y - 2626) < 1e-6);
            Assert.Equal(60, steps[0][0].X, 6);
            Assert.Equal(2340, steps[0][1].X, 6);
            // Hai góc gấp = viền ngoài biên dạng (không cạnh dán trần / dán tường): góc 1 quay trái, góc 2 quay phải.
            List<List<Vector2>> folds = shape.Seen.Where(s => s.Count > 2).ToList();
            Assert.Equal(2, folds.Count);
            Assert.True(folds[0][0].IsEqualTo(new Vector2(940, 2700), 1e-6));
            Assert.True(folds[0][folds[0].Count - 1].IsEqualTo(new Vector2(1000, 2620), 1e-6));
            Assert.True(folds[1][0].IsEqualTo(new Vector2(1460, 2700), 1e-6));
        }

        [Fact]
        public void Build_Run_Seen_And_Open_Ends()
        {
            CeilingMolding m = RunMolding(0, 1000);
            m.Run!.EndA = MoldingEnds.Seen;
            m.Run.EndB = MoldingEnds.Open;
            MoldingRunShape shape = MoldingRunRules.Build(m);
            Assert.Empty(shape.Cut);
            Assert.Contains(shape.Seen, s => s.Count == 2 && s[0].IsEqualTo(new Vector2(1000, 2700), 1e-6) && s[1].IsEqualTo(new Vector2(1000, 2620), 1e-6));
            Assert.True(shape.BottomB.IsEqualTo(new Vector2(1000, 2620), 1e-6)); // đầu cụt: đáy chạy tới nét đứng
            // Nét đỉnh: đầu thấy dừng ở viền biên dạng, đầu cụt chạy tới nét đứng.
            Assert.Contains(shape.Seen, s => s.Count == 2 && s[0].IsEqualTo(new Vector2(60, 2700), 1e-6) && s[1].IsEqualTo(new Vector2(1000, 2700), 1e-6));
            Assert.True(shape.BottomA.IsEqualTo(new Vector2(6, 2620), 1e-6));
            Assert.Equal(MoldingEnds.Seen, MoldingEnds.Next(MoldingEnds.Cut));
            Assert.Equal(MoldingEnds.Cut, MoldingEnds.Next(MoldingEnds.Open));
        }

        [Fact]
        public void Resync_Move_Shifts_Origin_And_Grip_Keeps_Folds()
        {
            CeilingMolding m = RunMolding(0, 1000, 1400, 2400);
            MoldingRunShape shape = MoldingRunRules.Build(m);
            var move = new Vector2(500, -300);
            MoldingRun moved = MoldingRunRules.Resync(m.Run!, shape.BottomA, shape.BottomB, shape.BottomA + move, shape.BottomB + move);
            Assert.Equal(500, moved.OriginX, 6);
            Assert.Equal(2400, moved.OriginY, 6);
            Assert.Equal(m.Run!.Stations, moved.Stations);

            // Kéo grip đầu A sang phải 200: góc gấp giữ chỗ cũ, đầu B không đổi.
            MoldingRun gripA = MoldingRunRules.Resync(m.Run, shape.BottomA, shape.BottomB, shape.BottomA + new Vector2(200, 0), shape.BottomB);
            Assert.Equal(200, gripA.OriginX, 6);
            Assert.Equal(new[] { 0.0, 800, 1200, 2200 }, gripA.Stations.Select(s => Math.Round(s, 6)));

            // Kéo đầu B ra 300.
            MoldingRun gripB = MoldingRunRules.Resync(m.Run, shape.BottomA, shape.BottomB, shape.BottomA, shape.BottomB + new Vector2(300, 0));
            Assert.Equal(2700, gripB.Stations[3], 6);
        }

        [Fact]
        public void Trim_End_Hides_Seen_Wall_Edge_Behind_Molding()
        {
            CeilingMolding m = RunMolding(0, 1000, 1400, 2400);
            MoldingCover cover = MoldingRunRules.Cover(m)!.Value;
            // Nét cạnh trụ ở x = 1000 từ 1500 lên trần → dừng ở đáy chỉ 2620.
            Vector2? cut = MoldingRunRules.TrimEnd(cover, new Vector2(1000, 2700), new Vector2(1000, 1500));
            Assert.True(cut!.Value.IsEqualTo(new Vector2(1000, 2620), 1e-6));
            // Nét ở chính đầu chỉ (mặt tường cắt) / ngoài dải / nằm ngang / phía trên trần → giữ nguyên.
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(0, 2700), new Vector2(0, 1500)));
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(2600, 2700), new Vector2(2600, 1500)));
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(500, 2650), new Vector2(900, 2650)));
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(1000, 2850), new Vector2(1000, 1500)));
            Assert.Null(MoldingRunRules.Cover(CeilingMolding.Create(Ct1, MoldingKinds.Section)));
        }

        [Fact]
        public void Deploy_Hide_Behind_Trims_Only_Seen_Lines()
        {
            var lines = new List<DeployLine>
            {
                new DeployLine(new Segment2(new Vector2(1000, 1500), new Vector2(1000, 2700)), DeployStroke.Visible),
                new DeployLine(new Segment2(new Vector2(1200, 2700), new Vector2(1200, 1500)), DeployStroke.Cut),
                new DeployLine(new Segment2(new Vector2(1300, 2700), new Vector2(1300, 1500)), DeployStroke.Thin, new DeploySource(DeployMoldingRules.SourceKind, "x")),
            };
            int count = DeployMoldingRules.HideBehind(lines, new MoldingCover(0, 2400, 2620, 2700));
            Assert.Equal(1, count);
            Assert.True(lines[0].Line.End.IsEqualTo(new Vector2(1000, 2620), 1e-6));
            Assert.Equal(2700, lines[1].Line.Start.Y, 6);
        }

        [Fact]
        public void Dense_And_Smooth_Roundtrip_A_Bulge_Arc()
        {
            // Nửa đường tròn R = 500 (bulge 1) rồi đoạn thẳng.
            var poly = new[] { new BulgePoint(new Vector2(0, 0), 1), new BulgePoint(new Vector2(1000, 0), 0), new BulgePoint(new Vector2(1000, -500), 0) };
            List<Vector2> dense = MoldingRules.Dense(poly, false);
            Assert.True(dense.Count > 50);
            Assert.All(dense.Take(dense.Count - 1), p => Assert.InRange(p.DistanceTo(new Vector2(500, 0)), 499.99, 500.0001));
            List<BulgePoint> back = MoldingRules.Smooth(dense, false);
            Assert.True(back.Count <= 5); // nửa vòng → ≤ 2 cung + đoạn thẳng
            Assert.Contains(back, b => Math.Abs(b.Bulge) > 0.1);
        }

        [Fact]
        public void Plan_Lines_On_Arc_Wall_Have_No_Radial_Lines_But_Keep_Real_Corners()
        {
            // Tường: thẳng 0→1000, cung 90° R = 1000 (tâm (1000, 1000)), rồi thẳng lên.
            var wall = new List<BulgePoint>
            {
                new BulgePoint(new Vector2(0, 0), 0),
                new BulgePoint(new Vector2(1000, 0), Math.Tan(Math.PI / 8)),
                new BulgePoint(new Vector2(2000, 1000), 0),
                new BulgePoint(new Vector2(2000, 2000), 0),
                new BulgePoint(new Vector2(1500, 2000), 0), // góc vuông thật
            };
            List<Vector2> path = MoldingRules.Dense(wall, false);
            List<Vector2> edge = MoldingRules.EdgeFromWall(path, false, false, 60, false);
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, false, false, 60, new List<double> { 30, 60 }, false);
            // Không nét bán kính ở điểm dây cung: chỉ 2 đầu + 1 góc vuông thật.
            Assert.Equal(3, lines.Count(l => !l.Rib));
            // Mép + gân ghi ra là cung đồng tâm (bulge), không phải chuỗi dây cung.
            List<BulgePoint> smoothEdge = MoldingRules.Smooth(edge, false);
            Assert.True(smoothEdge.Count <= 8);
            Assert.Contains(smoothEdge, b => Math.Abs(b.Bulge) > 0.05);
            MoldingLine rib = lines.First(l => l.Rib);
            Assert.True(MoldingRules.Smooth(rib.Points, false).Count <= 8);
        }

        [Fact]
        public void Smoothed_Profiles_Keep_Corner_Ceiling_And_Wall_Vertices()
        {
            // Bộ ghi lấy hệ toạ độ biên dạng mặt cắt từ đỉnh 0, 1, cuối của polyline đã ghi bằng cung — ba đỉnh đó phải giữ nguyên.
            foreach (MoldingProfile p in MoldingProfiles.BuiltIn)
            {
                List<Vector2> raw = MoldingRules.Scaled(p, p.Width, p.Height);
                List<BulgePoint> fit = MoldingRules.Smooth(raw, true);
                Assert.True(fit[0].Point.IsEqualTo(raw[0], 1e-9), p.Code);
                Assert.True(fit[1].Point.IsEqualTo(raw[1], 1e-9), p.Code);
                Assert.True(fit[fit.Count - 1].Point.IsEqualTo(raw[raw.Count - 1], 1e-9), p.Code);
            }
        }

        [Fact]
        public void Built_In_Ct1_Is_A_True_Radius()
        {
            List<BulgePoint> fit = MoldingRules.Smooth(MoldingRules.Scaled(Ct1, 60, 80), true);
            Assert.Contains(fit, b => Math.Abs(b.Bulge) > 0.1); // cung R42 nhận lại thành cung thật
            Assert.True(fit.Count < 15);
        }
        [Fact]
        public void Library_Sets_Are_Subfolders_And_Filter_By_Set_Search_Chips()
        {
            string folder = Path.Combine(Path.GetTempPath(), "tpa-molding-" + Guid.NewGuid().ToString("N"));
            try
            {
                MoldingProfile mine = MoldingProfiles.BuiltIn[1].Clone();
                mine.Code = "CT5";
                mine.Name = "Bậc gỗ";
                mine.Material = "Gỗ sồi";
                mine.Set = string.Empty;
                MoldingLibraryStore.Write(folder, mine);
                Assert.Equal("Catalog A", MoldingLibraryStore.CreateSet(folder, "Catalog A"));
                MoldingProfile cat = mine.Clone();
                cat.Code = "A-01";
                cat.Name = "Phào thạch cao";
                cat.Material = "Thạch cao";
                cat.Set = "Catalog A";
                MoldingLibraryStore.Write(folder, cat);

                Assert.Equal(new[] { "Catalog A" }, MoldingLibraryStore.Sets(folder));
                List<MoldingProfile> all = MoldingLibraryStore.All(folder);
                Assert.Equal(MoldingLibraryRules.ToolSet, all.First(p => p.Code == "CT1").Set);
                Assert.Equal(string.Empty, all.First(p => p.Code == "CT5").Set);
                Assert.Equal("Catalog A", all.First(p => p.Code == "A-01").Set);
                Assert.Equal("Mẫu tool", MoldingLibraryRules.SetLabel(MoldingLibraryRules.ToolSet));
                Assert.Equal("Của tôi", MoldingLibraryRules.SetLabel(string.Empty));

                Assert.Equal(new[] { "A-01" }, MoldingLibraryRules.Filter(all, "Catalog A", null, false, null, null).Select(p => p.Code));
                Assert.Equal(new[] { "A-01" }, MoldingLibraryRules.Filter(all, MoldingLibraryRules.AllSets, "thach cao", false, null, new[] { "Thạch cao" })
                    .Where(p => p.Set != MoldingLibraryRules.ToolSet).Select(p => p.Code));
                Assert.Equal(new[] { "CT5" }, MoldingLibraryRules.Filter(all, MoldingLibraryRules.AllSets, null, false, null, new[] { "Gỗ" }).Select(p => p.Code));
                List<string> favs = MoldingLibraryRules.ToggleFavorite(null, "CT3");
                Assert.Equal(new[] { "CT3" }, MoldingLibraryRules.Filter(all, MoldingLibraryRules.AllSets, null, true, favs, null).Select(p => p.Code));
                Assert.Empty(MoldingLibraryRules.ToggleFavorite(favs, "ct3"));

                // Xóa / lấy lại hình tìm đúng file trong bộ.
                cat.Name = "Đổi tên";
                MoldingLibraryStore.Write(folder, cat);
                Assert.Equal("Đổi tên", MoldingLibraryStore.ReadUser(folder).First(p => p.Code == "A-01").Name);
                Assert.True(MoldingLibraryStore.Delete(folder, "A-01"));
                Assert.DoesNotContain(MoldingLibraryStore.ReadUser(folder), p => p.Code == "A-01");
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }
    }
}
