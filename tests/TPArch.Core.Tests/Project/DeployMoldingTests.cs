using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Chỉ trần Phòng trên bộ triển khai phòng (CT3, spec interior/ceiling-molding.md): thay phào, nét thấy + biên dạng cắt trên mặt cắt, mép + gân trên mặt bằng.</summary>
    public class DeployMoldingTests
    {
        private static MoldingProfile Ct2 => MoldingProfiles.BuiltIn.First(p => p.Code == "CT2");

        private static readonly List<Vector2> RoomCcw = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };

        private static DeployMolding AroundRoom(double elevation = 2800)
        {
            CeilingMolding m = CeilingMolding.Create(Ct2, MoldingKinds.Plan);
            m.Elevation = elevation;
            m.RoomId = "r1";
            m.WallLeft = false; // phòng CCW: tường bên phải chiều mép
            List<Vector2> edge = MoldingRules.EdgeFromWall(RoomCcw, true, m.WallLeft, m.Width, m.SquareEnds);
            return new DeployMolding(m, edge, true);
        }

        private static bool Near(double a, double b, double tol = 1e-6) => Math.Abs(a - b) <= tol;

        [Fact]
        public void Wall_Path_Recovers_Room_Outline()
        {
            DeployMolding item = AroundRoom();
            List<Vector2> wall = item.WallPath();
            Assert.Equal(4, wall.Count);
            foreach (Vector2 p in RoomCcw)
            {
                Assert.Contains(wall, q => (q - p).Length < 1e-6);
            }

            Assert.All(item.Edge, p => Assert.True(p.X > 39 && p.X < 3961 && p.Y > 39 && p.Y < 2961));
        }

        [Fact]
        public void Seen_Drops_Are_Horizontal_Steps_Plus_Bottom()
        {
            Assert.Equal(new[] { 10.0, 25, 45, 60 }, DeployMoldingRules.SeenDrops(AroundRoom().Molding).Select(d => Math.Round(d, 3)));

            CeilingMolding outline = AroundRoom().Molding;
            outline.OutlineOnly = true;
            Assert.Equal(new[] { 60.0 }, DeployMoldingRules.SeenDrops(outline));
        }

        [Fact]
        public void Seen_Spans_Only_Wall_In_Front_Facing_Viewer()
        {
            // Đường cắt y = 1500 nhìn về +y (tường trên): chỉ đoạn tường trên (0 → 4000) nhìn thấy; tường hai bên song song hướng nhìn, tường dưới sau lưng.
            var spans = DeployMoldingRules.SeenSpans(new[] { AroundRoom() }, new Vector2(0, 1500), new Vector2(1, 0), new Vector2(0, 1));
            Assert.Single(spans);
            Assert.True(Near(spans[0].S0, 0) && Near(spans[0].S1, 4000));
        }

        [Fact]
        public void Seen_Span_Of_Slanted_Wall_Is_Clipped_At_Cut_Line()
        {
            // Tường xiên từ (0, 0) lên (2000, 2000), chỉ phía dưới phải (nhìn về +y thấy mặt chỉ); đường cắt y = 1000 → chỉ nửa trên.
            CeilingMolding m = CeilingMolding.Create(Ct2, MoldingKinds.Plan);
            m.WallLeft = true;
            m.SquareEnds = true;
            List<Vector2> wall = new List<Vector2> { new Vector2(0, 0), new Vector2(2000, 2000) };
            var item = new DeployMolding(m, MoldingRules.EdgeFromWall(wall, false, true, m.Width, true), false);

            var spans = DeployMoldingRules.SeenSpans(new[] { item }, new Vector2(0, 1000), new Vector2(1, 0), new Vector2(0, 1));
            Assert.Single(spans);
            Assert.True(Near(spans[0].S0, 1000, 1e-3) && Near(spans[0].S1, 2000, 1e-3));
        }

        [Fact]
        public void Cuts_Hit_Side_Walls_With_Direction_Into_Room()
        {
            List<MoldingCut> cuts = DeployMoldingRules.Cuts(new[] { AroundRoom() }, new Vector2(0, 1500), new Vector2(1, 0), new Vector2(0, 1));
            Assert.Equal(2, cuts.Count);
            MoldingCut left = cuts.Single(c => Near(c.Station, 0));
            MoldingCut right = cuts.Single(c => Near(c.Station, 4000));
            Assert.True(left.TowardPlusU);
            Assert.False(right.TowardPlusU);
            Assert.All(cuts, c => Assert.True(Near(c.Stretch, 1)));
        }

        [Fact]
        public void Cut_Of_Slanted_Wall_Stretches_Width()
        {
            CeilingMolding m = CeilingMolding.Create(Ct2, MoldingKinds.Plan);
            m.WallLeft = false;
            m.SquareEnds = true;
            List<Vector2> wall = new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 2000) };
            var item = new DeployMolding(m, MoldingRules.EdgeFromWall(wall, false, false, m.Width, true), false);

            MoldingCut cut = Assert.Single(DeployMoldingRules.Cuts(new[] { item }, new Vector2(0, 1000), new Vector2(1, 0), new Vector2(0, 1)));
            Assert.True(Near(cut.Station, 500, 1e-6));
            Assert.False(cut.TowardPlusU); // tường bên phải chiều (1, 2) → chỉ bên trái = về −x
            Assert.True(Near(cut.Stretch, Math.Sqrt(5) / 2, 1e-6)); // 1 / cos góc giữa pháp tuyến tường và đường cắt

            List<Vector2> outline = DeployMoldingRules.CutOutline(m, 100, 2800, false, cut.Stretch);
            Assert.True(Near(outline.Min(p => p.X), 100 - (40 * cut.Stretch), 1e-6));
            Assert.True(Near(outline.Max(p => p.X), 100));
            Assert.True(Near(outline.Min(p => p.Y), 2740) && Near(outline.Max(p => p.Y), 2800));
        }

        [Fact]
        public void Section_Draws_Molding_Instead_Of_Cornice()
        {
            RoomDeployInput input = RoomDeployLayoutTests.Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Room.CorniceHeight = 80;
            input.Moldings.Add(AroundRoom());

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });
            foreach (RoomViewDrawing view in drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind))
            {
                List<DeployLine> strokes = view.Strokes().ToList();

                // Không còn phào dải chiều cao (2800 − 80).
                Assert.DoesNotContain(strokes, l => l.Source.Kind == DeployParts.WallFinish && Near(l.Line.Start.Y, 2720) && Near(l.Line.End.Y, 2720));

                // Nét thấy ngang mỗi bậc biên dạng, layer Phào.
                foreach (double y in new[] { 2790.0, 2775, 2755, 2740 })
                {
                    Assert.Contains(view.Lines, l => l.Source.Kind == DeployMoldingRules.SourceKind && l.Role == DeployLayers.Cornice && Near(l.Line.Start.Y, y) && Near(l.Line.End.Y, y)
                        && l.Line.Length > 2900);
                }

                // Hai biên dạng cắt kín ở hai tường bên, rộng 40, cao 60, chạy vào trong phòng.
                List<DeployPolyline> cuts = view.Polylines.Where(p => p.Source.Kind == DeployMoldingRules.SourceKind && p.Closed && p.Kind == DeployStroke.Cut).ToList();
                Assert.Equal(2, cuts.Count);
                Assert.All(cuts, p =>
                {
                    Assert.Equal(DeployLayers.Cornice, p.Role);
                    Assert.True(Near(p.Points.Max(q => q.X) - p.Points.Min(q => q.X), 40) && Near(p.Points.Max(q => q.Y) - p.Points.Min(q => q.Y), 60));
                    Assert.True(Near(p.Points.Max(q => q.Y), 2800));
                });
                double mid = (cuts[0].Points.Average(q => q.X) + cuts[1].Points.Average(q => q.X)) / 2;
                double left = cuts.Min(p => p.Points.Min(q => q.X));
                DeployPolyline leftCut = cuts.Single(p => Near(p.Points.Min(q => q.X), left));
                Assert.True(leftCut.Points.Average(q => q.X) < mid);
            }
        }

        [Fact]
        public void Section_Hides_Molding_With_Cornice_Part()
        {
            RoomDeployInput input = RoomDeployLayoutTests.Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Moldings.Add(AroundRoom());
            var deploy = new RoomDeploy { AutoScale = false };
            Assert.True(deploy.SetPartHidden("A", RoomDeployRules.CornicePart, true));

            RoomViewDrawing a = RoomDeployRules.Build(input, deploy).Views.Single(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == "A");
            Assert.DoesNotContain(a.Strokes(), l => l.Source.Kind == DeployMoldingRules.SourceKind);
        }

        [Fact]
        public void Section_Without_Moldings_Keeps_Cornice()
        {
            RoomDeployInput input = RoomDeployLayoutTests.Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Room.CorniceHeight = 80;

            RoomViewDrawing a = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.Single(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == "A");
            Assert.Contains(a.Strokes(), l => l.Source.Kind == DeployParts.WallFinish && Near(l.Line.Start.Y, 2720) && Near(l.Line.End.Y, 2720));
            Assert.DoesNotContain(a.Strokes(), l => l.Source.Kind == DeployMoldingRules.SourceKind);
        }

        [Fact]
        public void Plan_Shows_Molding_With_Ceiling_Lines()
        {
            RoomDeployInput input = RoomDeployLayoutTests.Box();
            Assert.True(RoomRules.FillConstruction(input.Room, new ConstructionSettings()));
            input.Moldings.Add(AroundRoom());

            RoomViewDrawing plan = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views.First(v => v.Kind == RoomViewDrawing.PlanKind);
            Assert.DoesNotContain(plan.Polylines, p => p.Source.Kind == DeployMoldingRules.SourceKind); // mặt bằng thường: nét trần tắt sẵn

            var deploy = new RoomDeploy { AutoScale = false };
            deploy.SetPartHidden(plan.Key, RoomDeployRules.CeilingLinePart, true); // bật mắt "Nét trần"
            plan = RoomDeployRules.Build(input, deploy).Views.First(v => v.Kind == RoomViewDrawing.PlanKind);
            List<DeployPolyline> lines = plan.Polylines.Where(p => p.Source.Kind == DeployMoldingRules.SourceKind).ToList();
            Assert.Equal(4, lines.Count(p => p.Closed)); // mép + 3 gân (CT2: 8, 18, 30 + mép 40)
            Assert.All(lines, p => Assert.Equal(DeployLayers.Cornice, p.Role));
        }
    }
}
