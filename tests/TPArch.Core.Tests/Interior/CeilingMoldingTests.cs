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
    public class CeilingMoldingTests
    {
        private static MoldingProfile Ct1 => MoldingProfiles.BuiltIn.First(p => p.Code == "CT1");

        private static MoldingProfile Ct2 => MoldingProfiles.BuiltIn.First(p => p.Code == "CT2");

        [Fact]
        public void BuiltIn_Profiles_Start_At_Corner_And_Run_Along_Ceiling()
        {
            Assert.Equal(new[] { "CT1", "CT2", "CT3", "CT4" }, MoldingProfiles.BuiltIn.Select(p => p.Code));
            foreach (MoldingProfile p in MoldingProfiles.BuiltIn)
            {
                Assert.Equal(0, p.Points[0].X, 6);
                Assert.Equal(0, p.Points[0].Y, 6);
                Assert.Equal(0, p.Points[1].Y, 6); // cạnh tì trần
                Assert.Equal(0, p.Points[p.Points.Count - 1].X, 6); // cạnh tì tường
            }

            Assert.Equal(60, Ct1.Width, 6);
            Assert.Equal(80, Ct1.Height, 6);
        }

        [Fact]
        public void Ribs_Are_Vertical_Steps_Plus_Edge()
        {
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(Ct1, 60, 80), 60, false);
            Assert.Equal(new[] { 6.0, 12, 54, 60 }, ribs.Select(r => Math.Round(r, 3)));
        }

        [Fact]
        public void Ribs_Outline_Only_Is_Edge()
        {
            Assert.Equal(new[] { 40.0 }, MoldingRules.Ribs(MoldingRules.Scaled(Ct2, 40, 60), 40, true));
        }

        [Fact]
        public void Ribs_Follow_Scale()
        {
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(Ct2, 80, 120), 80, false);
            Assert.Equal(new[] { 16.0, 36, 60, 80 }, ribs.Select(r => Math.Round(r, 3)));
        }

        [Fact]
        public void Resize_Locked_Keeps_Ratio()
        {
            (double w, double h) = MoldingRules.Resize(60, 80, 90, null, true);
            Assert.Equal(90, w, 6);
            Assert.Equal(120, h, 6);
            (w, h) = MoldingRules.Resize(60, 80, null, 40, true);
            Assert.Equal(30, w, 6);
            Assert.Equal(40, h, 6);
        }

        [Fact]
        public void Resize_Free_Changes_One_Side_And_Clamps()
        {
            (double w, double h) = MoldingRules.Resize(60, 80, 90, null, false);
            Assert.Equal(90, w, 6);
            Assert.Equal(80, h, 6);
            (w, _) = MoldingRules.Resize(60, 80, 1, null, false);
            Assert.Equal(MoldingRules.MinSize, w, 6);
        }

        [Fact]
        public void Edge_From_Wall_Offsets_Into_Room_And_Trims_Miter_Ends()
        {
            // Mặt tường chạy +X, tường phía trên (TRÁI chiều đi) → chỉ ở dưới.
            var wall = new[] { new Vector2(0, 0), new Vector2(1000, 0) };
            List<Vector2> edge = MoldingRules.EdgeFromWall(wall, false, true, 60, false);
            Assert.True(edge[0].IsEqualTo(new Vector2(60, -60), 1e-6));
            Assert.True(edge[1].IsEqualTo(new Vector2(940, -60), 1e-6));
            List<Vector2> square = MoldingRules.EdgeFromWall(wall, false, true, 60, true);
            Assert.True(square[0].IsEqualTo(new Vector2(0, -60), 1e-6));
        }

        [Fact]
        public void Wall_Path_Inverts_Edge_From_Wall()
        {
            var wall = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 800) };
            foreach (bool square in new[] { false, true })
            {
                List<Vector2> edge = MoldingRules.EdgeFromWall(wall, false, false, 60, square);
                List<Vector2> back = MoldingRules.WallPath(edge, false, false, 60, square);
                Assert.Equal(wall.Length, back.Count);
                for (int i = 0; i < wall.Length; i++)
                {
                    Assert.True(back[i].IsEqualTo(wall[i], 1e-6));
                }
            }
        }

        [Fact]
        public void Plan_Lines_Ribs_Reach_Wall_Ends_At_45_Degrees()
        {
            var wall = new[] { new Vector2(0, 0), new Vector2(1000, 0) };
            List<Vector2> edge = MoldingRules.EdgeFromWall(wall, false, true, 60, false);
            List<double> ribs = MoldingRules.Ribs(MoldingRules.Scaled(Ct1, 60, 80), 60, false);
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, false, true, 60, ribs, false);
            // 3 gân trong (6, 12, 54) + 2 đầu chỉ; không vẽ mặt tường.
            Assert.Equal(3, lines.Count(l => l.Rib));
            Assert.Equal(2, lines.Count(l => !l.Rib));
            MoldingLine rib6 = lines.First(l => l.Rib && Math.Abs(l.Points[0].Y - -6) < 1e-6);
            Assert.True(rib6.Points[0].IsEqualTo(new Vector2(6, -6), 1e-6));
            Assert.True(rib6.Points[1].IsEqualTo(new Vector2(994, -6), 1e-6));
            MoldingLine cap = lines.First(l => !l.Rib);
            Assert.True(cap.Points[0].IsEqualTo(new Vector2(60, -60), 1e-6));
            Assert.True(cap.Points[1].IsEqualTo(new Vector2(0, 0), 1e-6)); // đầu vát chạm đúng đầu đường mặt tường
            Assert.DoesNotContain(lines, l => l.Points.All(p => Math.Abs(p.Y) < 1e-6)); // không nét trùng mặt tường
        }

        [Fact]
        public void Plan_Lines_Back_Line_Closes_Free_Molding_To_Cap_And_Miter_Ends()
        {
            // Chỉ vẽ ở chỗ trống (không nét tường): nét lưng chỉ ở mặt tường nối đúng đầu nét vát đầu chỉ / nét vát góc (ảnh 21/12 "thiếu nét").
            var wall = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, -800) };
            List<Vector2> edge = MoldingRules.EdgeFromWall(wall, false, true, 60, false);
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, false, true, 60, new List<double> { 30, 60 }, false, back: true);
            MoldingLine back = lines.Single(l => !l.Rib && l.Points.Count == 3);
            Assert.True(back.Points[0].IsEqualTo(new Vector2(0, 0), 1e-6));
            Assert.True(back.Points[1].IsEqualTo(new Vector2(1000, 0), 1e-6));
            Assert.True(back.Points[2].IsEqualTo(new Vector2(1000, -800), 1e-6));
            Assert.Contains(lines, l => !l.Rib && l.Points.Count == 2 && l.Points[1].IsEqualTo(new Vector2(1000, 0), 1e-6)); // nét vát góc chạm lưng chỉ
            Assert.Equal(lines.Count - 1, MoldingRules.PlanLines(edge, false, true, 60, new List<double> { 30, 60 }, false).Count); // triển khai: không nét lưng
        }

        [Fact]
        public void Plan_Lines_Closed_Room_Has_Miter_At_Each_Corner_No_Caps()
        {
            // Phòng 4000 × 3000 ngược chiều kim đồng hồ: trong phòng ở TRÁI → tường ở PHẢI.
            var room = new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };
            List<Vector2> edge = MoldingRules.EdgeFromWall(room, true, false, 60, false);
            Assert.True(edge[0].IsEqualTo(new Vector2(60, 60), 1e-6));
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, true, false, 60, new List<double> { 54, 60 }, false);
            Assert.Single(lines, l => l.Rib);
            Assert.Equal(4, lines.Count(l => !l.Rib));
            Assert.Contains(lines, l => !l.Rib && l.Points[0].IsEqualTo(new Vector2(60, 60), 1e-6) && l.Points[1].IsEqualTo(new Vector2(0, 0), 1e-6));
        }

        [Fact]
        public void Plan_Lines_Square_Ends_Are_Perpendicular()
        {
            var wall = new[] { new Vector2(0, 0), new Vector2(1000, 0) };
            List<Vector2> edge = MoldingRules.EdgeFromWall(wall, false, true, 60, true);
            List<MoldingLine> lines = MoldingRules.PlanLines(edge, false, true, 60, new List<double> { 30, 60 }, true);
            MoldingLine cap = lines.First(l => !l.Rib);
            Assert.Equal(cap.Points[0].X, cap.Points[1].X, 6);
        }

        [Fact]
        public void Section_Outline_And_Frame_Roundtrip_With_Mirror_And_Scale()
        {
            List<Vector2> local = MoldingRules.Scaled(Ct1, 60, 80);
            List<Vector2> world = MoldingRules.SectionOutline(local, new Vector2(1000, 3000), true);
            Assert.True(world[1].IsEqualTo(new Vector2(940, 3000), 1e-6));
            var frame = MoldingRules.SectionFrame(world, local);
            Assert.NotNull(frame);
            Assert.True(frame!.Value.Origin.IsEqualTo(new Vector2(1000, 3000), 1e-6));
            Assert.True(frame.Value.AxisX.IsEqualTo(new Vector2(-1, 0), 1e-6));
            Assert.True(frame.Value.AxisY.IsEqualTo(new Vector2(0, -1), 1e-6));

            // Người dùng SCALE ×2 quanh góc → trục dài 2.
            List<Vector2> scaled = world.Select(p => new Vector2(1000 + ((p.X - 1000) * 2), 3000 + ((p.Y - 3000) * 2))).ToList();
            var big = MoldingRules.SectionFrame(scaled, local)!.Value;
            Assert.Equal(2, big.AxisX.Length, 6);
            List<Vector2> placed = MoldingRules.Place(MoldingRules.Scaled(Ct1, 120, 160), big.Origin, big.AxisX, big.AxisY);
            Assert.True(placed[1].IsEqualTo(scaled[1], 1e-6));
        }

        [Fact]
        public void Normalize_Picked_Outline_Uses_Corner_Side()
        {
            // Người dùng vẽ CT2 ở góc trái trên của mặt cắt (tường bên trái x = 500, trần y = 2700), chỉ chạy sang phải.
            List<Vector2> world = MoldingRules.SectionOutline(MoldingRules.Scaled(Ct2, 40, 60), new Vector2(500, 2700), false);
            world.Reverse(); // vẽ ngược chiều
            List<Vector2>? local = MoldingRules.Normalize(world, new Vector2(502, 2698));
            Assert.NotNull(local);
            Assert.True(local![0].IsEqualTo(Vector2.Zero, 1e-6));
            Assert.Equal(0, local[1].Y, 6); // đi dọc trần trước
            Assert.Equal(40, local.Max(p => p.X), 6);
            Assert.Equal(60, local.Max(p => p.Y), 6);

            // Góc phải trên (chỉ chạy sang trái) → cùng biên dạng.
            List<Vector2> right = MoldingRules.SectionOutline(MoldingRules.Scaled(Ct2, 40, 60), new Vector2(3000, 2700), true);
            List<Vector2>? fromRight = MoldingRules.Normalize(right, new Vector2(3000, 2700));
            Assert.Equal(local.Count, fromRight!.Count);
            Assert.Equal(40, fromRight.Max(p => p.X), 6);
        }

        [Fact]
        public void Normalize_Rejects_Tiny_Or_Degenerate()
        {
            Assert.Null(MoldingRules.Normalize(new[] { new Vector2(0, 0), new Vector2(1, 0) }, Vector2.Zero));
            Assert.Null(MoldingRules.Normalize(new[] { new Vector2(0, 0), new Vector2(2, 0), new Vector2(0, -2) }, Vector2.Zero));
        }

        [Theory]
        [InlineData("+2.700", 2700)]
        [InlineData("2,9", 2900)]
        [InlineData("2850", 2850)]
        [InlineData("-0.450", -450)]
        public void Parse_Elevation(string text, double mm) => Assert.Equal(mm, MoldingRules.ParseElevation(text)!.Value, 6);

        [Fact]
        public void Parse_Elevation_Rejects_Garbage() => Assert.Null(MoldingRules.ParseElevation("abc"));

        [Fact]
        public void Elevation_Text_Is_Meters() => Assert.Equal("+2.700", MoldingRules.ElevationText(2700));

        [Fact]
        public void Room_Ceiling_Elevation_Adds_Zone_Raise()
        {
            var room = new Room { LevelElevation = 3600, FloorOffset = -20, CeilingHeight = 2700 };
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 100), new Vector2(0, 100) }, 200) };
            Assert.Equal(6280, MoldingRules.RoomCeilingElevation(room), 6);
            Assert.Equal(6480, MoldingRules.RoomCeilingElevation(room, new Vector2(50, 50)), 6);
            Assert.Equal(6280, MoldingRules.RoomCeilingElevation(room, new Vector2(500, 50)), 6);
        }

        [Fact]
        public void Molding_Roundtrips_Through_Envelope()
        {
            CeilingMolding molding = CeilingMolding.Create(Ct1, MoldingKinds.Plan);
            molding.Elevation = 2900;
            molding.WallLeft = true;
            molding.UnitPrice = 120000;
            DataEnvelope envelope = MoldingStorage.Serializer.Wrap(molding);
            Assert.True(MoldingStorage.IsMolding(envelope));
            CeilingMolding back = MoldingStorage.Serializer.Unwrap(envelope);
            Assert.Equal(molding.Id, back.Id);
            Assert.Equal(2900, back.Elevation);
            Assert.True(back.WallLeft);
            Assert.Equal(120000, back.UnitPrice);
            Assert.Equal(Ct1.Points.Count, back.Profile.Points.Count);
            Assert.True(back.IsPlan);
            Assert.False(back.InRoom);
        }

        [Fact]
        public void Library_Merge_Next_Code_Recent_And_Transpose()
        {
            var mine = Ct2.Clone();
            mine.Code = "CT7";
            var clash = Ct2.Clone();
            clash.Code = "ct1";
            List<MoldingProfile> all = MoldingLibraryRules.Merge(new[] { mine, clash });
            Assert.Equal(new[] { "CT1", "CT2", "CT3", "CT4", "CT7" }, all.Select(p => p.Code));
            Assert.Equal("CT8", MoldingLibraryRules.NextCode(all.Select(p => p.Code)));
            List<string> recent = MoldingLibraryRules.Touch(new[] { "CT1", "CT3" }, "CT7");
            Assert.Equal(new[] { "CT7", "CT1", "CT3" }, recent);
            Assert.Equal(new[] { "CT7", "CT1", "CT3", "CT2" }, MoldingLibraryRules.Recent(all, recent, 4).Select(p => p.Code));

            MoldingProfile t = MoldingLibraryRules.Transpose(Ct1);
            Assert.Equal(80, t.Width, 6);
            Assert.Equal(60, t.Height, 6);
            Assert.Equal(0, t.Points[0].X, 6);
            Assert.Equal(0, t.Points[0].Y, 6);
            Assert.Equal(0, t.Points[1].Y, 6);
        }

        [Fact]
        public void Library_Store_Write_Read_Rename_Delete()
        {
            string folder = Path.Combine(Path.GetTempPath(), "tpa-molding-" + Guid.NewGuid().ToString("N"));
            try
            {
                var mine = Ct2.Clone();
                mine.Code = "CT5";
                mine.Name = "Gỗ cong";
                Assert.Equal("CT5", MoldingLibraryStore.Write(folder, mine));
                Assert.Null(MoldingLibraryStore.Write(folder, Ct1)); // mẫu tool không ghi
                Assert.Equal(new[] { "CT1", "CT2", "CT3", "CT4", "CT5" }, MoldingLibraryStore.All(folder).Select(p => p.Code));

                var renamed = mine.Clone();
                renamed.Code = "CT9";
                Assert.True(MoldingLibraryStore.Rename(folder, "CT5", renamed));
                Assert.Equal(new[] { "CT9" }, MoldingLibraryStore.ReadUser(folder).Select(p => p.Code));
                Assert.Equal("Gỗ cong", MoldingLibraryStore.ReadUser(folder)[0].Name);

                Assert.False(MoldingLibraryStore.Delete(folder, "CT1"));
                Assert.True(MoldingLibraryStore.Delete(folder, "CT9"));
                Assert.Empty(MoldingLibraryStore.ReadUser(folder));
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
