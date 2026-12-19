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
            Assert.DoesNotContain(plan.Mask, p => p.Y < -1e-9); // vùng che vừa khít — không lòi ra ngoài mặt tường (người dùng 18/12)
            Assert.Equal(plan.Seen, plan.Mask);
        }

        [Fact]
        public void Through_Plan_Cuts_Only_The_Jambs_And_Masks_Both_Faces()
        {
            WallNiche niche = Rect(600, 300);
            niche.Thickness = 200;

            NichePlan plan = NicheRules.Plan(niche);

            Assert.Equal(2, plan.Cut.Count);
            Assert.All(plan.Cut, c => Assert.Equal(2, c.Count));
            Assert.DoesNotContain(plan.Mask, p => p.Y < -1e-9 || p.Y > 200 + 1e-9); // vừa khít bề dày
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
        public void World_Outline_Reads_Back_As_The_Same_Niche()
        {
            WallNiche data = Rect(600, 100, 900, 600);
            var placed = new PlacedNiche(data, P(1000, 0), P(-1, 0));
            List<Vector2> outline = NicheRules.WorldOutline(placed);

            (Vector2 origin, Vector2 dir, WallNiche read) = NicheRules.FromOutline(outline, data)!.Value;

            Assert.Equal(P(1000, 0), origin);
            Assert.Equal(-1, dir.X, 6);
            Assert.False(read.IsFree);
            Assert.Equal(600, read.Width, 6);
            Assert.Equal(100, read.Depth, 6);
            Assert.Equal(900, read.Sill); // thông số ngoài hình giữ từ dữ liệu
            Assert.True(NicheRules.SameOutline(outline, NicheRules.WorldOutline(new PlacedNiche(read, origin, dir))));
        }

        [Fact]
        public void From_Outline_Follows_Move_Mirror_And_Grip_Edits()
        {
            WallNiche data = Rect(600, 100);
            List<Vector2> outline = NicheRules.WorldOutline(new PlacedNiche(data, P(0, 0), P(1, 0))); // (0,0) (0,100) (600,100) (600,0)

            // MIRROR qua trục x: đỉnh đảo chiều quay — vẫn là hốc 600 × 100, khoét về −y.
            List<Vector2> mirrored = outline.Select(p => P(p.X, -p.Y)).ToList();
            (Vector2 mo, Vector2 md, WallNiche m) = NicheRules.FromOutline(mirrored, data)!.Value;
            Assert.Equal(600, m.Width, 6);
            Assert.Equal(100, m.Depth, 6);
            Assert.True(md.PerpendicularLeft().Y < 0);
            Assert.True(mo.X == 0 || mo.X == 600);

            // Kéo grip một đỉnh đáy → hốc tự do (hình theo người dùng).
            List<Vector2> dragged = outline.ToList();
            dragged[2] = P(600, 160);
            WallNiche free = NicheRules.FromOutline(dragged, data)!.Value.Niche;
            Assert.True(free.IsFree);
            Assert.Equal(160, free.Depth, 6);

            // Polyline khép bằng đỉnh trùng đỉnh đầu vẫn đọc được; hình dẹt → null.
            Assert.NotNull(NicheRules.FromOutline(outline.Concat(new[] { outline[0] }).ToList(), data));
            Assert.Null(NicheRules.FromOutline(new[] { P(0, 0), P(300, 0), P(600, 0) }, data));
        }

        [Fact]
        public void Through_Niche_Keeps_Typed_Depth_While_Outline_Equals_Thickness()
        {
            WallNiche data = Rect(600, 300);
            data.Thickness = 200;
            List<Vector2> outline = NicheRules.WorldOutline(new PlacedNiche(data, P(0, 0), P(1, 0)));

            WallNiche read = NicheRules.FromOutline(outline, data)!.Value.Niche;

            Assert.Equal(200, outline.Max(p => p.Y), 6);
            Assert.Equal(300, read.Depth, 6); // số người dùng gõ (≥ bề dày) không bị đổi thành 200
        }

        [Fact]
        public void Cad_Gaps_And_Cuts()
        {
            var plain = new PlacedNiche(Rect(600, 100), P(0, 0), P(1, 0)); // vào tường về +y
            Assert.Single(NicheRules.CadGaps(plain));
            List<List<Vector2>> cuts = NicheRules.CadCuts(plain);
            Assert.Single(cuts);
            Assert.Equal(new[] { P(0, 0), P(0, 100), P(600, 100), P(600, 0) }, cuts[0]);

            WallNiche through = Rect(600, 250);
            through.Thickness = 200;
            var placed = new PlacedNiche(through, P(0, 0), P(1, 0));
            List<Segment2> gaps = NicheRules.CadGaps(placed);
            Assert.Equal(2, gaps.Count);
            Assert.Equal(200, gaps[1].Start.Y, 6); // mặt kia
            Assert.Equal(2, NicheRules.CadCuts(placed).Count); // hai má
        }

        [Fact]
        public void Join_Pieces_Bridges_The_Old_Gap_In_Any_Direction()
        {
            var left = new List<(Vector2, double)> { (P(-500, 0), 0), (P(0, 0), 0) };
            var right = new List<(Vector2, double)> { (P(1000, 0), 0), (P(600, 0), 0) }; // ngược chiều

            List<(Vector2 Point, double Bulge)> joined = NicheRules.JoinPieces(left, right, P(0, 0), P(600, 0))!;

            Assert.Equal(new[] { P(-500, 0), P(1000, 0) }, joined.Select(v => v.Point)); // thẳng hàng → một đoạn
            Assert.Null(NicheRules.JoinPieces(left, right, P(5, 5), P(600, 0)));

            var bent = new List<(Vector2, double)> { (P(-500, 500), 0), (P(-500, 0), 0), (P(-50, 0), 0) }; // góc tường
            List<(Vector2 Point, double Bulge)> corner = NicheRules.JoinPieces(bent, right, P(-50, 0), P(600, 0))!;
            Assert.Equal(new[] { P(-500, 500), P(-500, 0), P(1000, 0) }, corner.Select(v => v.Point));
        }

        [Fact]
        public void Reverse_Moves_And_Negates_Bulges()
        {
            var chain = new List<(Vector2, double)> { (P(0, 0), 0.5), (P(10, 0), 0), (P(20, 0), 0) };

            List<(Vector2 Point, double Bulge)> back = NicheRules.Reverse(chain);

            Assert.Equal(new[] { P(20, 0), P(10, 0), P(0, 0) }, back.Select(v => v.Point));
            Assert.Equal(new[] { 0.0, -0.5, 0.0 }, back.Select(v => v.Bulge));
        }

        [Fact]
        public void Slide_Rounds_The_Near_Clearance_To_The_Step()
        {
            (double start, bool centered) = NicheRules.Slide(4000, 703, 600, 10);
            Assert.False(centered);
            Assert.Equal(400, start, 6); // 403 → 400 (nách đầu gần hơn)

            (double end, _) = NicheRules.Slide(4000, 3297, 600, 10);
            Assert.Equal(4000 - 600 - 400, end, 6); // làm tròn theo nách cuối
        }

        [Fact]
        public void Clearances_And_Typed_Clearance()
        {
            var face = new Segment2(P(0, 0), P(4000, 0));
            (double before, double after) = NicheRules.Clearances(face, P(1600, 0), P(-1, 0), 600); // miệng 1000 → 1600 (hướng ngược mặt)
            Assert.Equal(1000, before, 6);
            Assert.Equal(2400, after, 6);

            Assert.Equal(500, NicheRules.AtClearance(4000, 600, 500, fromStart: true)!.Value, 6);
            Assert.Equal(4000 - 600 - 500, NicheRules.AtClearance(4000, 600, 500, fromStart: false)!.Value, 6);
            Assert.Null(NicheRules.AtClearance(4000, 600, 3500, fromStart: true)); // không vừa
            Assert.Null(NicheRules.AtClearance(4000, 600, -20, fromStart: true));

            (Vector2 origin, Vector2 dir) = NicheRules.Orient(face, 1000, 600, P(0, -1)); // vào tường về −y
            Assert.Equal(P(1600, 0), origin);
            Assert.Equal(-1, dir.X, 6);
        }

        [Fact]
        public void On_Wall_Matches_Tool_Wall_Faces_Only()
        {
            Wall wall = WallAlongX();
            Assert.True(NicheRules.OnWall(new[] { wall }, OnTopFace(Rect(), 1000, 1600)));
            Assert.False(NicheRules.OnWall(new[] { wall }, new PlacedNiche(Rect(), P(1000, 500), P(1, 0))));
            Assert.Null(wall.Niches); // chỉ hỏi, không gắn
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

        /// <summary><see cref="WallAlongX"/> có vữa 15 hai mặt: mặt lõi y = 0 / −200, mặt hoàn thiện y = 15 / −215.</summary>
        private static Wall PlasteredWall()
        {
            Wall wall = WallAlongX();
            wall.Finishes = new WallFinishes
            {
                Left = new WallFinish(FinishType.Inner, 15, true, 0),
                Right = new WallFinish(FinishType.Inner, 15, true, 0),
                Top = WallFinish.None(),
                Bottom = WallFinish.None(),
            };
            return wall;
        }

        private static PlacedNiche OnFace(WallNiche niche, double from, double to, double y)
        {
            niche.Width = to - from;
            return new PlacedNiche(niche, P(to, y), P(-1, 0));
        }

        [Fact]
        public void Plastered_Wall_Hosts_Niche_On_The_Finished_Face()
        {
            Wall wall = PlasteredWall();
            NicheRules.Attach(new[] { wall }, new[] { OnFace(Rect(600, 100), 1000, 1600, 15) });

            WallNicheHost host = Assert.Single(wall.Niches!);
            Assert.Equal(0, host.Realign, 6);
            Assert.Null(host.Realigned);
            Assert.Equal(230, host.Niche.Thickness, 6); // 200 lõi + 2 × 15 vữa
            List<Vector2> outline = NicheRules.HostOutline(new WallLayout(wall), host);
            Assert.Equal(15, outline[0].Y, 6); // miệng hốc trên mặt vữa — không lùi vào mặt lõi
            Assert.Equal(15, outline[outline.Count - 1].Y, 6);
            Assert.Equal(-85, outline.Min(p => p.Y), 6); // sâu 100 tính từ mặt hoàn thiện
        }

        [Fact]
        public void Plastered_Wall_Through_Niche_Needs_Finished_Thickness()
        {
            Wall wall = PlasteredWall();
            NicheRules.Attach(new[] { wall }, new[] { OnFace(Rect(600, 200), 1000, 1600, 15) });
            var layout = new WallLayout(wall);

            Assert.False(NicheRules.HostThrough(layout, Assert.Single(wall.Niches!)));

            Wall through = PlasteredWall();
            NicheRules.Attach(new[] { through }, new[] { OnFace(Rect(600, 230), 1000, 1600, 15) });
            List<Vector2> outline = NicheRules.HostOutline(layout, Assert.Single(through.Niches!));
            Assert.True(NicheRules.HostThrough(layout, through.Niches![0]));
            Assert.Equal(15, outline.Max(p => p.Y), 6);
            Assert.Equal(-215, outline.Min(p => p.Y), 6);
        }

        [Fact]
        public void Niche_Drawn_On_The_Core_Face_Is_Realigned_To_The_Finished_Face()
        {
            Wall wall = PlasteredWall();
            NicheRules.Attach(new[] { wall }, new[] { OnFace(Rect(600, 100), 1000, 1600, 0) });

            WallNicheHost host = Assert.Single(wall.Niches!);
            Assert.Equal(15, host.Realign, 6);
            Assert.Equal(115, host.Niche.Depth, 6); // đáy hốc giữ chỗ cũ (y = −100)
            List<Vector2> outline = NicheRules.HostOutline(new WallLayout(wall), host);
            Assert.Equal(15, outline[0].Y, 6);
            Assert.Equal(-100, outline.Min(p => p.Y), 6);

            // Polyline hốc ghi lại: miệng dời ra y = 15, cùng handle, bề dày hoàn thiện.
            PlacedNiche realigned = host.Realigned!;
            Assert.NotNull(realigned);
            List<Vector2> world = NicheRules.WorldOutline(realigned);
            Assert.Equal(15, world[0].Y, 6);
            Assert.Equal(-100, world.Min(p => p.Y), 6);
            Assert.Equal(230, realigned.Niche.Thickness, 6);
        }

        [Fact]
        public void Old_Through_Niche_On_Core_Stays_Through_After_Realign()
        {
            Wall wall = PlasteredWall();
            NicheRules.Attach(new[] { wall }, new[] { OnFace(Rect(600, 200), 1000, 1600, 0) });

            WallNicheHost host = Assert.Single(wall.Niches!);
            Assert.Equal(230, host.Niche.Depth, 6);
            Assert.True(NicheRules.HostThrough(new WallLayout(wall), host));
        }

        [Fact]
        public void Shift_Mouth_Adds_Short_Sides_To_Free_Shape()
        {
            WallNiche free = Rect(600, 100);
            free.Shape = new List<NichePoint> { new NichePoint(0, 0), new NichePoint(300, 80), new NichePoint(600, 0) };

            WallNiche moved = NicheRules.ShiftMouth(free, 15, 200, 230);

            Assert.Equal(new[] { 0.0, 15, 95, 15, 0 }, moved.Shape!.Select(p => p.Y).ToArray());
            Assert.Equal(new[] { 0.0, 0, 300, 600, 600 }, moved.Shape!.Select(p => p.X).ToArray());
            Assert.Equal(100, free.Shape[1].Y + 20, 6); // bản gốc không đổi
        }

        [Fact]
        public void Finished_Faces_Follow_The_Plaster()
        {
            var faces = NicheRules.FinishedFaces(PlasteredWall());

            Assert.NotNull(faces);
            Assert.All(faces!.Value.Left, p => Assert.Equal(15, p.Y, 6));
            Assert.All(faces.Value.Right, p => Assert.Equal(-215, p.Y, 6));
            Assert.Equal(230, faces.Value.Thickness, 6);
            Assert.Null(NicheRules.FinishedFaces(null!));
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

        private static List<SectionSolid> WallSolidsWithNiche()
        {
            Wall wall = WallAlongX();
            NicheRules.Attach(new[] { wall }, new[] { OnTopFace(Rect(600, 100, 900, 600), 1000, 1600) });
            return SectionSolids.FromWallWithNiches(wall);
        }

        [Fact]
        public void Building_Section_Through_Niche_Notches_The_Cut_And_Shows_The_Mouth()
        {
            // Đường cắt x = 1300 đi từ y = 1000 xuống y = −1000: trạm s = 1000 − y → mặt có hốc (y = 0) ở s = 1000, đáy hốc s = 1100, mặt kia s = 1200.
            SectionDrawing drawing = SectionCutter.Build(P(1300, 1000), P(1300, -1000), lookLeft: true, WallSolidsWithNiche());

            Assert.Contains(drawing.Cuts, r => Math.Abs(r.X0 - 1000) < 1 && Math.Abs(r.X1 - 1100) < 1 && Math.Abs(r.Y1 - 900) < 1); // dưới bậu
            Assert.Contains(drawing.Cuts, r => Math.Abs(r.X0 - 1000) < 1 && Math.Abs(r.Y0 - 1500) < 1); // trên đỉnh hốc
            Assert.DoesNotContain(drawing.Cuts, r => r.X0 < 1099 && r.Y0 < 1400 && r.Y1 > 1000); // lòng hốc không tô
            Assert.Contains(drawing.CutOutline, s => Math.Abs(s.Start.X - 1100) < 1 && Math.Abs(s.End.X - 1100) < 1
                && Math.Abs(Math.Min(s.Start.Y, s.End.Y) - 900) < 1 && Math.Abs(Math.Max(s.Start.Y, s.End.Y) - 1500) < 1); // đáy hốc
            Assert.DoesNotContain(drawing.CutOutline, s => Math.Abs(s.Start.X - 1100) < 1 && Math.Abs(s.End.X - 1100) < 1 && Math.Min(s.Start.Y, s.End.Y) < 800); // không vạch trong
            Assert.Contains(drawing.Beyond, s => Math.Abs(s.Start.X - 1000) < 1 && Math.Abs(s.End.X - 1000) < 1
                && Math.Abs(Math.Max(s.Start.Y, s.End.Y) - Math.Min(s.Start.Y, s.End.Y) - 600) < 2); // nét thấy miệng hốc (mặt bên hốc)
        }

        [Fact]
        public void Building_Elevation_Shows_Niche_Frame_Only_From_Its_Side()
        {
            // Nhìn từ phía +y về tường (n = −y): thấy miệng hốc → khung hốc x 1000 → 1600, cao 900 → 1500.
            SectionDrawing front = SectionCutter.Build(P(0, 1000), P(4000, 1000), lookLeft: false, WallSolidsWithNiche(), cut: false);
            double x0 = SectionRules.DrawingX(1000, 4000, false), x1 = SectionRules.DrawingX(1600, 4000, false);
            Assert.Contains(front.Beyond, s => Math.Abs(s.Start.X - s.End.X) < 1e-6 && Math.Abs(s.Start.X - x0) < 1
                && Math.Abs(Math.Min(s.Start.Y, s.End.Y) - 900) < 1 && Math.Abs(Math.Max(s.Start.Y, s.End.Y) - 1500) < 1);
            Assert.Contains(front.Beyond, s => Math.Abs(s.Start.X - s.End.X) < 1e-6 && Math.Abs(s.Start.X - x1) < 1);

            // Phía sau (hốc không xuyên): không thấy hốc.
            SectionDrawing back = SectionCutter.Build(P(0, -1000), P(4000, -1000), lookLeft: true, WallSolidsWithNiche(), cut: false);
            Assert.DoesNotContain(back.Beyond, s => Math.Abs(s.Start.X - s.End.X) < 1e-6 && Math.Abs(s.Start.X - 1000) < 1);
        }
    }
}
