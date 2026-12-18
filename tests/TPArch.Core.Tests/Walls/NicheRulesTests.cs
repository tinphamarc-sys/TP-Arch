using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Hốc tường (spec docs/specs/walls/niche.md): luật hình, đặt, gắn vào tường, khoét mặt bằng, mặt cắt / mặt đứng triển khai.</summary>
    public class NicheRulesTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static WallNiche Rect(double width = 600, double depth = 100, double sill = 900, double height = 600)
        {
            WallNiche niche = WallNiche.CreateNew();
            niche.Width = width;
            niche.Depth = depth;
            niche.Sill = sill;
            niche.Height = height;
            return niche;
        }

        /// <summary>Tường thẳng tim y = −100, dày 200, đi theo +x: mặt trái (phía +y) y = 0, mặt phải y = −200.</summary>
        private static Wall WallAlongX(double x0 = -100, double x1 = 4100, double y = -100, double thickness = 200)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y), new WallVertex(x1, y) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = 0;
            wall.Height = 3300;
            return wall;
        }

        /// <summary>Hốc trên mặt y = 0 của <see cref="WallAlongX"/>, miệng x = <paramref name="from"/> → <paramref name="to"/>, khoét về −y.</summary>
        private static PlacedNiche OnTopFace(WallNiche niche, double from, double to)
        {
            niche.Width = to - from;
            return new PlacedNiche(niche, P(to, 0), P(-1, 0)); // hướng −x → phía trong (bên trái) = −y
        }

        [Fact]
        public void Rectangle_Outline_Opens_At_The_Mouth()
        {
            List<Vector2> outline = NicheRules.Outline(Rect(600, 100));

            Assert.Equal(new[] { P(0, 0), P(0, 100), P(600, 100), P(600, 0) }, outline);
        }

        [Fact]
        public void Depth_At_Least_Thickness_Is_Through()
        {
            WallNiche niche = Rect(600, 220);
            niche.Thickness = 200;

            Assert.True(NicheRules.Through(niche, 200));
            Assert.False(NicheRules.Through(niche, 0)); // bề dày chưa biết → không xuyên
            Assert.Equal(new[] { P(0, 0), P(0, 200), P(600, 200), P(600, 0) }, NicheRules.Outline(niche));
        }

        [Fact]
        public void Plan_Has_Mask_Cut_And_Closed_Seen()
        {
            NichePlan plan = NicheRules.Plan(Rect(600, 100));

            Assert.Equal(4, plan.Seen.Count); // polyline kín nét thấy (đóng ở miệng)
            Assert.Single(plan.Cut);
            Assert.Equal(4, plan.Cut[0].Count); // hai má + đáy, hở miệng
            Assert.Contains(plan.Mask, p => p.Y < 0); // che quá mặt tường
        }

        [Fact]
        public void Through_Plan_Cuts_Only_The_Jambs_And_Masks_Both_Faces()
        {
            WallNiche niche = Rect(600, 300);
            niche.Thickness = 200;

            NichePlan plan = NicheRules.Plan(niche);

            Assert.Equal(2, plan.Cut.Count);
            Assert.All(plan.Cut, c => Assert.Equal(2, c.Count));
            Assert.Contains(plan.Mask, p => p.Y < 0);
            Assert.Contains(plan.Mask, p => p.Y > 200);
            Assert.Equal(200, plan.Seen.Max(p => p.Y), 6);
        }

        [Fact]
        public void Set_Top_Keeps_Sill()
        {
            WallNiche niche = Rect(sill: 900, height: 600);

            NicheRules.SetTop(niche, 1800);

            Assert.Equal(900, niche.Sill);
            Assert.Equal(900, niche.Height);
        }

        [Fact]
        public void Normalize_Reads_Free_Size_From_Shape()
        {
            WallNiche niche = Rect();
            niche.Shape = new List<NichePoint> { new NichePoint(0, 0), new NichePoint(100, 150), new NichePoint(400, 150), new NichePoint(500, 0) };

            NicheRules.Normalize(niche);

            Assert.True(niche.IsFree);
            Assert.Equal(500, niche.Width);
            Assert.Equal(150, niche.Depth);
            Assert.Equal(150, NicheRules.DepthAt(niche, 250), 6);
            Assert.Equal(75, NicheRules.DepthAt(niche, 50), 6);
            Assert.Equal(0, NicheRules.DepthAt(niche, 600));
        }

        [Fact]
        public void Frame_From_Two_Points_And_Probe_Keeps_Inside_On_The_Left()
        {
            var frame = NicheRules.Frame(P(0, 0), P(600, 0), P(300, -120));

            Assert.NotNull(frame);
            Assert.Equal(600, frame!.Value.Width, 6);
            Assert.Equal(120, frame.Value.Depth, 6);
            Assert.True(frame.Value.Dir.PerpendicularLeft().Dot(P(0, -1)) > 0.99); // trong tường = phía −y
            Assert.Null(NicheRules.Frame(P(0, 0), P(1, 0), P(0, 50)));
        }

        [Fact]
        public void From_Chain_Turns_Shape_Inward_And_Rejects_Flat()
        {
            var result = NicheRules.FromChain(new[] { P(0, 0), P(100, -150), P(400, -150), P(500, 0) });

            Assert.NotNull(result);
            Assert.All(result!.Value.Shape, p => Assert.True(p.Y >= 0));
            Assert.Equal(150, result.Value.Shape.Max(p => p.Y), 6);
            Assert.Null(NicheRules.FromChain(new[] { P(0, 0), P(250, 0), P(500, 0) }));
        }

        [Fact]
        public void Chain_Joins_Pieces_In_Any_Order_And_Rejects_Gaps()
        {
            var pieces = new List<IReadOnlyList<Vector2>>
            {
                new[] { P(400, -150), P(500, 0) },
                new[] { P(0, 0), P(100, -150) },
                new[] { P(400, -150), P(100, -150) }, // ngược chiều
            };

            List<Vector2>? chain = NicheRules.Chain(pieces);

            Assert.NotNull(chain);
            Assert.Equal(4, chain!.Count);
            Assert.Null(NicheRules.Chain(new List<IReadOnlyList<Vector2>> { new[] { P(0, 0), P(10, 0) }, new[] { P(50, 0), P(60, 0) } }));
        }

        [Fact]
        public void Slide_Snaps_To_Middle_And_Clamps_To_Face()
        {
            Assert.Equal((1700, true), NicheRules.Slide(4000, 2050, 600));
            Assert.Equal((0, false), NicheRules.Slide(4000, 100, 600));
            Assert.Equal((3400, false), NicheRules.Slide(4000, 3990, 600));
            Assert.Equal((-50, true), NicheRules.Slide(500, 100, 600)); // mặt ngắn hơn hốc → giữa mặt
        }

        [Fact]
        public void Place_Cuts_Away_From_Cursor_And_Flips()
        {
            var face = new Segment2(P(0, 0), P(4000, 0));

            (Vector2 origin, Vector2 dir, bool centered) = NicheRules.Place(face, P(1000, 300), 600, flip: false);
            Assert.False(centered);
            Assert.True(dir.PerpendicularLeft().Dot(P(0, -1)) > 0.99); // con trỏ phía +y → khoét về −y
            Assert.Equal(700, Math.Min(origin.X, origin.X + (dir.X * 600)), 6);

            (_, Vector2 flipped, _) = NicheRules.Place(face, P(1000, 300), 600, flip: true);
            Assert.True(flipped.PerpendicularLeft().Dot(P(0, 1)) > 0.99);
        }

        [Fact]
        public void Opposite_Finds_The_Other_Face_Line()
        {
            var lines = new[]
            {
                new Segment2(P(-1000, -200), P(5000, -200)), // mặt kia, dày 200
                new Segment2(P(-1000, -900), P(5000, -900)), // xa quá
                new Segment2(P(0, -100), P(0, -300)),        // vuông góc
            };

            Assert.Equal(200, NicheRules.Opposite(P(1000, 0), P(1600, 0), P(0, -1), lines), 6);
            Assert.Equal(0, NicheRules.Opposite(P(1000, 0), P(1600, 0), P(0, 1), lines)); // phía kia không có nét
        }

        [Fact]
        public void Block_Name_By_Shape()
        {
            Assert.Equal("TPA_HOC_600x100", NicheRules.BlockName(Rect(600, 100)));
            WallNiche through = Rect(600, 250);
            through.Thickness = 200;
            Assert.Equal("TPA_HOC_600x200_XUYEN", NicheRules.BlockName(through));
            WallNiche free = Rect();
            free.Shape = new List<NichePoint> { new NichePoint(0, 0), new NichePoint(0, 100), new NichePoint(500, 0) };
            Assert.StartsWith("TPA_HOC_TD_", NicheRules.BlockName(free));
            Assert.True(Core.Interop.ToolBlockNames.IsTool(NicheRules.BlockName(free)));
        }

        [Fact]
        public void Attribute_Values_Carry_Sizes()
        {
            WallNiche niche = Rect(600, 100, 900, 600);
            niche.Name = "H1";

            Dictionary<string, string> values = NicheRules.AttributeValues(niche);

            Assert.Equal("600", values["RONG"]);
            Assert.Equal("100", values["SAU"]);
            Assert.Equal("900", values["BAU"]);
            Assert.Equal("600", values["CAO"]);
            Assert.Equal("H1", values["MA"]);
            Assert.Equal(NicheRules.AttributeTags.Select(t => t.Tag).OrderBy(t => t), values.Keys.OrderBy(k => k));
        }

        [Fact]
        public void Attach_Hosts_Niche_On_The_Matching_Face()
        {
            Wall wall = WallAlongX();
            int count = NicheRules.Attach(new[] { wall }, new[] { OnTopFace(Rect(), 1000, 1600) });

            Assert.Equal(1, count);
            WallNicheHost host = Assert.Single(wall.Niches!);
            Assert.True(host.Left);
            Assert.Equal(1100, host.From, 6); // trạm tính từ đầu tường x = −100
            Assert.Equal(1700, host.To, 6);
            Assert.Equal(200, host.Niche.Thickness, 6);
        }

        [Fact]
        public void Attach_Skips_Niche_Facing_Out_Of_The_Wall_Or_Far_Away()
        {
            Wall wall = WallAlongX();
            var outward = new PlacedNiche(Rect(), P(1000, 0), P(1, 0)); // khoét về +y = ra ngoài tường
            var far = new PlacedNiche(Rect(), P(1600, 500), P(-1, 0));

            Assert.Equal(0, NicheRules.Attach(new[] { wall }, new[] { outward, far }));
            Assert.Null(wall.Niches);
        }

        [Fact]
        public void Wall_Geometry_Notches_Face_And_Hatch()
        {
            Wall plain = WallAlongX();
            Wall notched = WallAlongX();
            NicheRules.Attach(new[] { notched }, new[] { OnTopFace(Rect(600, 100), 1000, 1600) });

            WallShape before = WallGeometry.Compute(plain);
            WallShape after = WallGeometry.Compute(notched);

            double Area(WallShape s) => s.HatchRegions.Sum(r => Math.Abs(Polyline2.SignedArea(r[0].ToList())) - r.Skip(1).Sum(h => Math.Abs(Polyline2.SignedArea(h.ToList()))));
            Assert.Equal(Area(before) - (600 * 100), Area(after), 0);
            Assert.Single(after.NicheOutlines);
            // Nét mặt trái bị cắt ở miệng hốc: không đoạn nào của mặt y = 0 đi qua x = 1300.
            Assert.DoesNotContain(after.LeftEdgePieces.SelectMany(p => Polyline2.Segments(p.Points.ToList(), p.Closed)),
                s => Math.Abs(s.Start.Y) < 1e-6 && Math.Abs(s.End.Y) < 1e-6 && Math.Min(s.Start.X, s.End.X) < 1300 && Math.Max(s.Start.X, s.End.X) > 1300);
        }

        [Fact]
        public void Through_Niche_Removes_Both_Faces()
        {
            Wall wall = WallAlongX();
            NicheRules.Attach(new[] { wall }, new[] { OnTopFace(Rect(600, 300), 1000, 1600) });

            WallShape shape = WallGeometry.Compute(wall);

            IEnumerable<Segment2> Face(List<WallPiece> pieces, double y) =>
                pieces.SelectMany(p => Polyline2.Segments(p.Points.ToList(), p.Closed)).Where(s => Math.Abs(s.Start.Y - y) < 1e-6 && Math.Abs(s.End.Y - y) < 1e-6);
            Assert.DoesNotContain(Face(shape.LeftEdgePieces, 0), s => Math.Min(s.Start.X, s.End.X) < 1300 && Math.Max(s.Start.X, s.End.X) > 1300);
            Assert.DoesNotContain(Face(shape.RightEdgePieces, -200), s => Math.Min(s.Start.X, s.End.X) < 1300 && Math.Max(s.Start.X, s.End.X) > 1300);
        }

        [Fact]
        public void Cut_At_Reports_Depth_Inside_The_Mouth_Only()
        {
            Wall wall = WallAlongX();
            NicheRules.Attach(new[] { wall }, new[] { OnTopFace(Rect(600, 100), 1000, 1600) });

            NicheCutHit hit = Assert.Single(NicheRules.CutAt(wall, P(1300, -100)));
            Assert.Equal(100, hit.Depth, 6);
            Assert.Empty(NicheRules.CutAt(wall, P(2000, -100)));
        }

        [Fact]
        public void Volume_Is_Area_Times_Height()
        {
            Assert.Equal(600.0 * 100 * 600, NicheRules.Volume(Rect(600, 100, 900, 600), 200), 3);
            Assert.Equal(600.0 * 200 * 600, NicheRules.Volume(Rect(600, 300, 900, 600), 200), 3); // xuyên: kẹp trong bề dày
        }

        [Fact]
        public void Storage_Round_Trips()
        {
            WallNiche niche = Rect();
            niche.Name = "H2";
            niche.Shape = new List<NichePoint> { new NichePoint(0, 0), new NichePoint(0, 80), new NichePoint(300, 0) };

            WallNiche back = NicheStorage.Serializer.Unwrap(NicheStorage.Serializer.Wrap(niche));

            Assert.Equal("H2", back.Name);
            Assert.Equal(3, back.Shape!.Count);
            Assert.True(back.LintelTop);
            Assert.False(back.LintelBottom);
        }

        // ---------- Hình triển khai phòng ----------

        /// <summary>Phòng 4000 × 3000, tường 200 tim lệch 100 ra ngoài; hốc rộng 2000 (x 1000 → 3000) ở tường dưới, mở vào phòng.</summary>
        private static RoomDeployInput RoomWithNiche(out WallNiche niche)
        {
            var room = new Room { Id = "r1", Number = "P1", Name = "Phòng ngủ", CeilingHeight = 2800 };
            room.Boundary = new List<RoomVertex> { new RoomVertex(0, 0), new RoomVertex(4000, 0), new RoomVertex(4000, 3000), new RoomVertex(0, 3000) };
            var walls = new List<Wall>
            {
                WallAlongX(), WallAlongX(-100, 4100, 3100), WallAlong(4100, -100, 4100, 3100), WallAlong(-100, 3100, -100, -100),
            };
            niche = Rect(2000, 100, 900, 600);
            NicheRules.Attach(walls, new[] { OnTopFace(niche, 1000, 3000) });
            return new RoomDeployInput
            {
                Room = room,
                Walls = walls,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3300,
                WallMargin = 200,
            };
        }

        private static Wall WallAlong(double x0, double y0, double x1, double y1)
        {
            Wall wall = WallAlongX();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            return wall;
        }

        [Fact]
        public void Room_Openings_Include_Niche_Facing_The_Room()
        {
            RoomDeployInput input = RoomWithNiche(out WallNiche niche);

            RoomOpening opening = Assert.Single(input.Openings, o => o.Niche);
            Assert.Equal(niche.Id, opening.OpeningId);
            Assert.Equal(2000, opening.Width, 3);
            Assert.Equal(900, opening.Bottom, 3);
            Assert.Equal(1500, opening.Top, 3);
        }

        [Fact]
        public void Deploy_Plan_Section_And_Seen_Wall_Show_The_Niche()
        {
            RoomDeployInput input = RoomWithNiche(out WallNiche niche);

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false });

            RoomViewDrawing plan = drawing.Views.Single(v => v.Kind == RoomViewDrawing.PlanKind);
            Assert.Contains(plan.Polylines, p => p.Closed && p.Kind == DeployStroke.Visible && p.Source.Kind == RoomDeployRules.NicheSourceKind && p.Source.Id == niche.Id);

            List<RoomViewDrawing> sections = drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            // Tường thấy (mặt cắt nhìn về tường có hốc): khung hốc = polyline kín nét thấy.
            Assert.Contains(sections, v => v.Polylines.Any(p => p.Closed && p.Kind == DeployStroke.Visible && p.Source.Kind == RoomDeployRules.NicheSourceKind
                && Math.Abs(p.Points.Max(q => q.X) - p.Points.Min(q => q.X) - 2000) < 1 && Math.Abs(p.Points.Max(q => q.Y) - p.Points.Min(q => q.Y) - 600) < 1));
            // Mặt cắt cắt ngang qua hốc: mặt bên của hốc = polyline kín nét thấy (người dùng 18/12) + lanh tô trên hốc.
            List<RoomViewDrawing> cuts = sections.Where(v => v.Polylines.Any(p => p.Source.Kind == RoomDeployRules.LintelSourceKind && p.Source.Id == niche.Id)
                || v.Lines.Any(l => l.Source.Kind == RoomDeployRules.LintelSourceKind && l.Source.Id == niche.Id)).ToList();
            Assert.NotEmpty(cuts);
            foreach (RoomViewDrawing cut in cuts)
            {
                DeployPolyline side = Assert.Single(cut.Polylines, p => p.Closed && p.Kind == DeployStroke.Visible && p.Source.Kind == RoomDeployRules.NicheSourceKind);
                Assert.Equal(600, side.Points.Max(q => q.Y) - side.Points.Min(q => q.Y), 0);
                Assert.Equal(100, side.Points.Max(q => q.X) - side.Points.Min(q => q.X), 0);
            }
        }
    }
}
