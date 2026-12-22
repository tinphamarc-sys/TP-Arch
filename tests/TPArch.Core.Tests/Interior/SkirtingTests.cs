using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Tests.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Len chân tường (spec docs/specs/interior/skirting.md, người dùng chốt 21/12): dùng chung chỉ trần, theo SÀN, cắt ở cửa đi, thay len cũ trên triển khai.</summary>
    public class SkirtingTests
    {
        private static MoldingProfile L(string code) => SkirtingProfiles.BuiltIn.First(p => p.Code == code);

        private static readonly List<Vector2> RoomCcw = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };

        private static bool Near(double a, double b, double tol = 1e-6) => Math.Abs(a - b) <= tol;

        private static CeilingMolding Len(string code = "L3") => CeilingMolding.Create(L(code), MoldingKinds.Plan, MoldingPlaces.Floor);

        [Fact]
        public void Built_In_Profiles_Match_Spec()
        {
            Assert.Equal(new[] { "L1", "L2", "L3", "L4", "L5" }, SkirtingProfiles.BuiltIn.Select(p => p.Code));
            var sizes = new Dictionary<string, (double W, double H)> { ["L1"] = (12, 100), ["L2"] = (18, 120), ["L3"] = (10, 100), ["L4"] = (15, 80), ["L5"] = (10, 60) };
            foreach (MoldingProfile p in SkirtingProfiles.BuiltIn)
            {
                Assert.Equal(sizes[p.Code].W, p.Width, 6);
                Assert.Equal(sizes[p.Code].H, p.Height, 6);
                Assert.True(p.Points.Count >= 4);
                Assert.Equal(0, p.Points[0].X);
                Assert.Equal(0, p.Points[0].Y); // đỉnh đầu = góc sàn – tường
                Assert.Contains(p.Material, MoldingPlaces.MaterialChips(MoldingPlaces.Floor));
            }

            Assert.Equal(new[] { "Gỗ", "Gạch", "Nhựa", "Nhôm" }, MoldingPlaces.MaterialChips(MoldingPlaces.Floor));
            Assert.Equal(new[] { "PU", "Thạch cao", "Gỗ" }, MoldingPlaces.MaterialChips(MoldingPlaces.Ceiling));
        }

        [Fact]
        public void Create_Floor_Defaults_To_Finish_Floor_And_Round_Trips()
        {
            CeilingMolding len = Len();
            Assert.True(len.IsFloor);
            Assert.Equal(0, len.Elevation);
            Assert.Equal(1, len.Away);

            CeilingMolding ceiling = CeilingMolding.Create(MoldingProfiles.BuiltIn[0], MoldingKinds.Plan);
            Assert.False(ceiling.IsFloor);
            Assert.Equal(MoldingRules.DefaultElevation, ceiling.Elevation);
            Assert.Equal(-1, ceiling.Away);

            len.Continuous = true;
            DataEnvelope envelope = MoldingStorage.Serializer.Wrap(len);
            CeilingMolding back = MoldingStorage.Serializer.Unwrap(envelope);
            Assert.True(back.IsFloor);
            Assert.True(back.Continuous);
            Assert.Equal(0, back.Elevation);

            // Chỉ trần cũ (không có ô "place") vẫn là chỉ trần.
            CeilingMolding old = MoldingStorage.Serializer.Unwrap(MoldingStorage.Serializer.Wrap(ceiling));
            Assert.False(old.IsFloor);
            Assert.Equal(MoldingPlaces.Ceiling, old.Place);
        }

        [Fact]
        public void Library_Uses_Floor_Codes()
        {
            List<MoldingProfile> all = MoldingLibraryRules.Merge(new[] { new MoldingProfile { Code = "L1", Points = L("L3").Points }, new MoldingProfile { Code = "L7", Points = L("L3").Points } },
                MoldingPlaces.Floor);
            Assert.Equal(new[] { "L1", "L2", "L3", "L4", "L5", "L7" }, all.Select(p => p.Code));
            Assert.All(all.Take(5), p => Assert.Equal(MoldingLibraryRules.ToolSet, p.Set));
            Assert.Equal("L8", MoldingLibraryRules.NextCode(all.Select(p => p.Code), MoldingPlaces.Floor));
            Assert.Equal("L1", MoldingLibraryRules.NextCode(null, MoldingPlaces.Floor));
            Assert.Equal("CT1", MoldingLibraryRules.NextCode(null));
            Assert.True(MoldingProfiles.IsBuiltIn("L2"));
            Assert.True(MoldingProfiles.IsBuiltIn("CT2"));
            Assert.False(MoldingProfiles.IsBuiltIn("L7"));
            Assert.Equal(new[] { "CT1", "CT2", "CT3", "CT4" }, MoldingLibraryRules.Merge(null).Select(p => p.Code));
        }

        [Fact]
        public void Section_Outline_Goes_Up_From_Floor()
        {
            List<Vector2> outline = MoldingRules.SectionOutline(MoldingRules.Scaled(Len("L1")), new Vector2(100, 500), false, 1);
            Assert.True(Near(outline.Min(p => p.Y), 500) && Near(outline.Max(p => p.Y), 600));
            Assert.True(Near(outline.Min(p => p.X), 100) && Near(outline.Max(p => p.X), 112));

            List<Vector2> down = MoldingRules.SectionOutline(MoldingRules.Scaled(Len("L1")), new Vector2(100, 500), true);
            Assert.True(Near(down.Max(p => p.Y), 500) && Near(down.Min(p => p.Y), 400) && Near(down.Min(p => p.X), 88)); // mặc định = chỉ trần (xuống)
        }

        [Fact]
        public void Run_On_Floor_Builds_Above_Floor_And_Hides_Lines_From_Above()
        {
            CeilingMolding len = CeilingMolding.Create(L("L3"), MoldingKinds.Run, MoldingPlaces.Floor);
            len.Run = MoldingRunRules.FromClicks(new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(2600, 0) }, null, MoldingEnds.Cut, MoldingEnds.Cut);
            MoldingRunShape shape = MoldingRunRules.Build(len);
            Assert.True(Near(shape.BottomA.Y, 100) && Near(shape.BottomB.Y, 100)); // mép xa sàn = đỉnh len
            Assert.All(shape.Cut, c => Assert.True(Near(c.Min(p => p.Y), 0) && Near(c.Max(p => p.Y), 100)));
            Assert.All(shape.Seen.SelectMany(s => s), p => Assert.True(p.Y >= -1e-6 && p.Y <= 100 + 1e-6));

            MoldingCover cover = MoldingRunRules.Cover(len)!.Value;
            Assert.Equal(1, cover.Away);
            // Nét cạnh tường thấy từ trần (2700) xuống sàn (0) → dừng ở đỉnh len.
            Vector2? cut = MoldingRunRules.TrimEnd(cover, new Vector2(1000, 0), new Vector2(1000, 2700));
            Assert.NotNull(cut);
            Assert.True(Near(cut!.Value.Y, 100) && Near(cut.Value.X, 1000));
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(3000, 0), new Vector2(3000, 2700))); // ngoài dải len
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(1000, 2700), new Vector2(1000, 0))); // đầu trên không nằm trong dải
            Assert.Null(MoldingRunRules.TrimEnd(cover, new Vector2(500, 50), new Vector2(900, 50))); // nét ngang trong dải
        }

        [Fact]
        public void Door_Gaps_Skip_Windows()
        {
            RoomDeployInput box = RoomDeployLayoutTests.Box();
            SkirtingGap gap = Assert.Single(SkirtingRules.DoorGaps(box.Walls)); // D1 (bậu 0); S1 bậu 900 = cửa sổ
            Assert.True(Near(Math.Min(gap.A.X, gap.B.X), 450) && Near(Math.Max(gap.A.X, gap.B.X), 1350));
            Assert.True(Near(gap.A.Y, -100) && Near(gap.Reach, 130));
        }

        [Fact]
        public void Cut_Stops_At_Door_Jambs()
        {
            List<SkirtingGap> gaps = SkirtingRules.DoorGaps(RoomDeployLayoutTests.Box().Walls);

            // Đi quanh phòng (P Phòng) → một khúc hở từ má cửa này vòng tới má cửa kia.
            SkirtingPiece piece = Assert.Single(SkirtingRules.Cut(RoomCcw, true, gaps));
            Assert.False(piece.Closed);
            Assert.True((piece.Points[0] - new Vector2(1350, 0)).Length < 1e-6);
            Assert.True((piece.Points[piece.Points.Count - 1] - new Vector2(450, 0)).Length < 1e-6);
            Assert.Equal(14000 - 900, Polyline2.Length(piece.Points, false), 6);

            // Bấm điểm qua cửa (đường hở) → hai khúc.
            List<SkirtingPiece> two = SkirtingRules.Cut(new[] { new Vector2(0, 0), new Vector2(4000, 0) }, false, gaps);
            Assert.Equal(2, two.Count);
            Assert.Equal(450, Polyline2.Length(two[0].Points, false), 6);
            Assert.Equal(2650, Polyline2.Length(two[1].Points, false), 6);

            // Tường trên chỉ có cửa sổ → không cắt; đường kín không qua cửa → giữ kín.
            Assert.Single(SkirtingRules.Cut(new[] { new Vector2(0, 3000), new Vector2(4000, 3000) }, false, gaps));
            SkirtingPiece whole = Assert.Single(SkirtingRules.Cut(RoomCcw, true, new List<SkirtingGap>()));
            Assert.True(whole.Closed);
            Assert.Equal(4, whole.Points.Count);

            // Mặt tường xa tường có cửa (ngoài tầm nửa dày tường) → không cắt.
            Assert.Single(SkirtingRules.Cut(new[] { new Vector2(0, 500), new Vector2(4000, 500) }, false, gaps));
        }

        [Fact]
        public void Bridge_Rejoins_Pieces_Across_Doors()
        {
            List<SkirtingGap> gaps = SkirtingRules.DoorGaps(RoomDeployLayoutTests.Box().Walls);
            SkirtingPiece loop = Assert.Single(SkirtingRules.Bridge(SkirtingRules.Cut(RoomCcw, true, gaps), 3000));
            Assert.True(loop.Closed);
            Assert.Equal(14000, Polyline2.Length(loop.Points, true), 6);
            Assert.Equal(4, loop.Points.Count); // đỉnh giữa cạnh (chỗ nối) bỏ

            List<SkirtingPiece> two = SkirtingRules.Cut(new[] { new Vector2(0, 0), new Vector2(4000, 0) }, false, gaps);
            two[1] = new SkirtingPiece(Enumerable.Reverse(two[1].Points).ToList(), false); // khúc vẽ ngược chiều
            SkirtingPiece line = Assert.Single(SkirtingRules.Bridge(two, 3000));
            Assert.False(line.Closed);
            Assert.Equal(4000, Polyline2.Length(line.Points, false), 6);
            Assert.Equal(2, line.Points.Count);

            Assert.Equal(2, SkirtingRules.Bridge(two, 500).Count); // khe rộng hơn giới hạn → giữ hai khúc
        }

        [Fact]
        public void Schedule_Measures_Along_Wall_And_Separates_Places()
        {
            CeilingMolding len = Len();
            List<Vector2> piece = SkirtingRules.Cut(RoomCcw, true, SkirtingRules.DoorGaps(RoomDeployLayoutTests.Box().Walls))[0].Points;
            double length = MoldingScheduleRules.PieceLength(len, piece, false);
            Assert.Equal(13100, length, 6);

            CeilingMolding ceiling = CeilingMolding.Create(MoldingProfiles.BuiltIn[1], MoldingKinds.Plan);
            var items = new[] { (len, length, "P1"), (ceiling, 14000.0, "P1") };
            MoldingScheduleRow row = Assert.Single(MoldingScheduleRules.Rows(items, MoldingPlaces.Floor));
            Assert.Equal("L3", row.Code);
            Assert.Equal("100×10", row.Size);
            Assert.Equal("CT2", Assert.Single(MoldingScheduleRules.Rows(items)).Code);

            TableSpec table = MoldingScheduleRules.Table(new[] { row }, new MoldingSchedule { Place = MoldingPlaces.Floor });
            Assert.Equal("THỐNG KÊ LEN CHÂN TƯỜNG", table.Title);
            Assert.Contains("CAO×DÀY", table.Heads);
            Assert.Equal("THỐNG KÊ CHỈ TRẦN", MoldingScheduleRules.Table(new[] { row }, new MoldingSchedule()).Title);
        }

        [Fact]
        public void Deploy_Section_Draws_Len_On_Floor_And_Keeps_Cornice()
        {
            RoomDeployInput input = RoomDeployLayoutTests.Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Room.CorniceHeight = 80;
            CeilingMolding len = Len();
            len.Elevation = input.Room.FloorElevation;
            len.RoomId = input.Room.Id;
            len.WallLeft = false; // phòng CCW: tường bên phải chiều đi
            foreach (SkirtingPiece piece in SkirtingRules.Cut(RoomCcw, true, SkirtingRules.DoorGaps(input.Walls)))
            {
                input.Moldings.Add(new DeployMolding(len, piece.Points, piece.Closed));
            }

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            foreach (RoomViewDrawing view in drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind))
            {
                // Nét thấy đỉnh len (L3 cao 100), layer Len.
                Assert.Contains(view.Lines, l => l.Source.Kind == DeployMoldingRules.SourceKind && l.Role == DeployLayers.Skirting && Near(l.Line.Start.Y, 100) && Near(l.Line.End.Y, 100));

                // Biên dạng cắt đi LÊN từ sàn, dày 10 cao 100.
                List<DeployPolyline> cuts = view.Polylines.Where(p => p.Source.Kind == DeployMoldingRules.SourceKind && p.Closed && p.Kind == DeployStroke.Cut).ToList();
                Assert.NotEmpty(cuts);
                Assert.All(cuts, p =>
                {
                    Assert.Equal(DeployLayers.Skirting, p.Role);
                    Assert.True(Near(p.Points.Min(q => q.Y), 0) && Near(p.Points.Max(q => q.Y), 100));
                    Assert.True(Near(p.Points.Max(q => q.X) - p.Points.Min(q => q.X), 10));
                });

                // Len không thay phào (phào chỉ bị chỉ trần thay).
                Assert.Contains(view.Strokes(), l => l.Source.Kind == DeployParts.WallFinish && Near(l.Line.Start.Y, 2720) && Near(l.Line.End.Y, 2720));
            }

            // Mắt "Len" ẩn len.
            var deploy = new RoomDeploy { AutoScale = false };
            Assert.True(deploy.SetPartHidden("A", RoomDeployRules.SkirtingPart, true));
            RoomViewDrawing a = RoomDeployRules.Build(input, deploy).Views.Single(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == "A");
            Assert.DoesNotContain(a.Strokes(), l => l.Source.Kind == DeployMoldingRules.SourceKind);

            // Mặt bằng: len nằm trùng nét mặt tường → không vẽ thêm nét (kể cả khi bật nét trần).
            deploy = new RoomDeploy { AutoScale = false };
            RoomViewDrawing plan = RoomDeployRules.Build(input, deploy).Views.First(v => v.Kind == RoomViewDrawing.PlanKind);
            deploy.SetPartHidden(plan.Key, RoomDeployRules.CeilingLinePart, true);
            plan = RoomDeployRules.Build(input, deploy).Views.First(v => v.Kind == RoomViewDrawing.PlanKind);
            Assert.DoesNotContain(plan.Polylines, p => p.Source.Kind == DeployMoldingRules.SourceKind);
        }

        [Fact]
        public void Picked_Outline_Above_Floor_Corner_Keeps_Upright_Profile()
        {
            // ⌖ lấy biên dạng len: polyline vẽ ĐỨNG trên sàn, góc sàn – tường dưới trái → Y biên dạng hướng lên, không lộn ngược (ảnh thử 22/12).
            var corner = new Vector2(1000, 0);
            List<Vector2> world = L("L4").Points.Select(p => corner + new Vector2(p.X, p.Y)).ToList();
            List<Vector2>? local = MoldingRules.Normalize(world, corner);
            Assert.NotNull(local);
            foreach (MoldingPoint p in L("L4").Points)
            {
                Assert.Contains(local!, q => Near(q.X, p.X, 0.01) && Near(q.Y, p.Y, 0.01));
            }

            // vẽ trên sàn rồi đặt lại trên mặt cắt: biên dạng mọc LÊN từ góc sàn
            List<Vector2> placed = MoldingRules.SectionOutline(MoldingRules.Scaled(L("L4"), 15, 80), corner, false, MoldingPlaces.Away(MoldingPlaces.Floor));
            Assert.True(placed.Min(p => p.Y) >= corner.Y - 1e-6);
            Assert.True(Near(placed.Max(p => p.Y), corner.Y + 80));
        }
    }
}
