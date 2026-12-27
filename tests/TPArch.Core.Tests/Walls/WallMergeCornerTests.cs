using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Gộp tường + bo / vát góc tường (spec docs/specs/walls/wall-split.md).</summary>
    public class WallMergeCornerTests
    {
        private static Wall Path(string justification, params (double X, double Y)[] points)
        {
            Wall wall = Straight(1000, 200, justification);
            wall.Path = points.Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.TypeId = "T200";
            return wall;
        }

        private static WallOpening Door(string name, double station, string swing = OpeningSwing.Left) =>
            new WallOpening { Id = Guid.NewGuid().ToString("D"), Name = name, Station = station, Width = 900, Height = 2200, Swing = swing };

        private static void AssertVertex(double x, double y, WallVertex v) => Assert.True(Math.Abs(v.X - x) < 0.01 && Math.Abs(v.Y - y) < 0.01, $"({v.X}, {v.Y}) ≠ ({x}, {y})");

        [Fact]
        public void MergeAll_Joins_Chain_In_Any_Order_And_Skips_Loose_Walls()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall c = Path(WallJustification.Left, (6000, 0), (9000, 0));
            Wall b = Path(WallJustification.Left, (3000, 0), (6000, 0));
            Wall loose = Path(WallJustification.Left, (0, 5000), (2000, 5000));

            JoinAllResult result = WallMerge.MergeAll(new[] { a, c, b, loose });

            Assert.True(result.Ok, result.Error);
            Assert.Equal(a.Id, result.Wall!.Id);
            Assert.Equal(new[] { b.Id, c.Id }.OrderBy(x => x), result.Joined.OrderBy(x => x));
            Assert.Equal(1, result.Skipped);
            Assert.Equal(9000, result.Wall.Path.Max(v => v.X), 3);
            Assert.False(WallMerge.MergeAll(new[] { a, loose }).Ok);
        }

        [Fact]
        public void Collinear_Walls_Merge_Into_One_Straight_Wall()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall b = Path(WallJustification.Left, (3000, 0), (7000, 0));
            b.Openings.Add(Door("D1", 1000));

            WallEditResult result = WallMerge.Merge(a, b);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(2, result.Wall!.Path.Count);
            AssertVertex(0, 0, result.Wall.Path[0]);
            AssertVertex(7000, 0, result.Wall.Path[1]);
            Assert.Equal(a.Id, result.Wall.Id);
            Assert.Equal(4000, Assert.Single(result.Wall.Openings).Station, 3);
        }

        [Fact]
        public void Opposite_Wall_Is_Reversed_Keeping_Its_Side_And_Door_Swing()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall b = Path(WallJustification.Right, (7000, 0), (3000, 0)); // cùng phía thân tường (dưới) nhưng vẽ ngược
            b.Openings.Add(Door("D1", 1000, OpeningSwing.Left)); // tâm (6000, 0)

            WallEditResult result = WallMerge.Merge(a, b);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(WallJustification.Left, result.Wall!.Justification);
            WallOpening door = Assert.Single(result.Wall.Openings);
            Assert.Equal(6000, door.Station, 3);
            Assert.Equal(OpeningSwing.Right, door.Swing);
        }

        [Fact]
        public void Merge_Refuses_Other_Side_Type_Or_Gap()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Assert.False(WallMerge.Merge(a, Path(WallJustification.Left, (7000, 0), (3000, 0))).Ok); // thân tường khác phía
            Wall other = Path(WallJustification.Left, (3000, 0), (6000, 0));
            other.TypeId = "T100";
            Assert.False(WallMerge.Merge(a, other).Ok);
            Assert.False(WallMerge.Merge(a, Path(WallJustification.Left, (3100, 0), (6000, 0))).Ok);
        }

        [Fact]
        public void L_Walls_Merge_And_Two_Halves_Close_The_Loop()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (5000, 0));
            Wall b = Path(WallJustification.Left, (5000, 0), (5000, 4000));
            WallEditResult l = WallMerge.Merge(a, b);
            Assert.Equal(3, l.Wall!.Path.Count);
            Assert.False(l.Wall.Closed);

            Wall c = Path(WallJustification.Left, (0, 0), (5000, 0), (5000, 5000));
            Wall d = Path(WallJustification.Left, (5000, 5000), (0, 5000), (0, 0));
            WallEditResult loop = WallMerge.Merge(c, d);
            Assert.True(loop.Ok, loop.Error);
            Assert.True(loop.Wall!.Closed);
            Assert.Equal(4, loop.Wall.Path.Count);
        }

        /// <summary>Tách phòng thành bốn tường rồi gộp lại: đường vẽ có cạnh theo mặt tường, có cạnh theo tim (tường nhận / trả cửa đọc lại từ nét tim) → vẫn thành đúng phòng cũ.</summary>
        [Theory]
        [InlineData(WallJustification.Right)]
        [InlineData(WallJustification.Left)]
        [InlineData(WallJustification.Center)]
        public void Four_Edges_Of_A_Room_Merge_Back_Into_The_Same_Room(string justification)
        {
            Wall room = Path(justification, (0, 0), (5000, 0), (5000, 4000), (0, 4000));
            room.Closed = true;
            room.Openings.Add(Door("D1", 1500));
            List<Wall> edges = WallSplit.Explode(room).Pieces;
            Assert.Equal(4, edges.Count);
            double middle = room.CenterOffset;
            foreach (Wall edge in new[] { edges[0], edges[2] })
            {
                var line = new Segment2(new Vector2(edge.Path[0].X, edge.Path[0].Y), new Vector2(edge.Path[1].X, edge.Path[1].Y)).Offset(middle);
                edge.Path = new List<WallVertex> { new WallVertex(line.Start.X, line.Start.Y), new WallVertex(line.End.X, line.End.Y) };
                edge.Justification = WallJustification.Center;
                edge.AxisOffset = 0;
            }

            foreach (int root in new[] { 0, 1, 2, 3 })
            {
                JoinAllResult result = WallMerge.MergeAll(new[] { edges[root] }.Concat(edges.Where((_, i) => i != root)).ToList());

                Assert.True(result.Ok, result.Error);
                Assert.Equal(3, result.Joined.Count);
                Wall merged = result.Wall!;
                Assert.True(merged.Closed);
                Assert.Equal(4, merged.Path.Count);
                List<Vector2> center = Polyline2.Offset(merged.Points, true, merged.CenterOffset, 1000), before = Polyline2.Offset(room.Points, true, middle, 1000);
                Assert.All(before, p => Assert.Contains(center, q => q.DistanceTo(p) < 0.01));
                Vector2 door = WallGripRules.PointAtStation(WallGripRules.FrameOf(merged), Assert.Single(merged.Openings).Station, merged.CenterOffset)!.Value;
                Assert.True(door.DistanceTo(new Vector2(1500, middle)) < 0.01, door.ToString());
            }
        }

        /// <summary>Hai tường vẽ hụt / lố nhau quanh một góc, theo đủ mọi mép: trên bản vẽ là một góc L liền thì gộp được, hình y nguyên; không liền thì từ chối.</summary>
        [Fact]
        public void MergeAll_Takes_Exactly_The_Corners_The_Drawing_Shows_And_Keeps_The_Outline()
        {
            string[] edges = { WallJustification.Left, WallJustification.Center, WallJustification.Right };
            double[] gaps = { -230, -190, -60, 0, 60, 110, 190, 230 };
            int merged = 0, refused = 0;
            foreach (string one in edges)
            {
                foreach (string two in edges)
                {
                    foreach (double dx in gaps)
                    {
                        foreach (double dy in gaps)
                        {
                            foreach (bool back in new[] { false, true })
                            {
                                Wall a = Path(one, (0, 0), (5000, 0));
                                Wall b = back ? Path(two, (5000 + dx, 4000), (5000 + dx, dy)) : Path(two, (5000 + dx, dy), (5000 + dx, 4000));
                                WallJoinResult joins = WallJoiner.Compute(new[] { a, b });
                                a.Joins = joins.Joins[a.Id];
                                b.Joins = joins.Joins[b.Id];
                                List<WallRegion> before = WallRegions.Build(new[] { a, b }.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
                                JoinAllResult result = WallMerge.MergeAll(new[] { a, b });
                                string label = $"{one} {two} {dx} {dy} {back}";
                                Assert.True((joins.Corners == 1) == result.Ok, label + " " + result.Error);
                                if (!result.Ok)
                                {
                                    refused++;
                                    continue;
                                }

                                merged++;
                                WallRegion after = Assert.Single(WallRegions.Build(new[] { WallRegions.PieceOf(result.Wall!, WallGeometry.Compute(result.Wall!)) }));
                                WallRegion whole = Assert.Single(before);
                                Assert.True(Math.Abs(Polyline2.SignedArea(whole.Outer.Points)) - Math.Abs(Polyline2.SignedArea(after.Outer.Points)) < 1, label);
                                Assert.All(after.Outer.Points, p => Assert.True(whole.Outer.Points.Any(q => q.DistanceTo(p) < 0.01), label + " " + p));
                            }
                        }
                    }
                }
            }

            Assert.True(merged > 200 && refused > 200, $"{merged} / {refused}");
        }

        /// <summary>Phòng bốn tường, mỗi tường vẽ theo một mép bất kỳ, chiều bất kỳ, hụt hoặc lố góc vài chục mm: gộp từ tường nào cũng ra một phòng kín, hình y nguyên.</summary>
        [Fact]
        public void MergeAll_Closes_A_Room_Drawn_Edge_By_Edge_In_Any_Way()
        {
            string[] edges = { WallJustification.Left, WallJustification.Center, WallJustification.Right };
            Vector2[] corners = { new Vector2(0, 0), new Vector2(5000, 0), new Vector2(5000, 4000), new Vector2(0, 4000) };
            int rooms = 0;
            for (int mix = 0; mix < 81 * 16; mix++)
            {
                var room = new List<Wall>();
                for (int i = 0, m = mix; i < 4; i++)
                {
                    Vector2 from = corners[i], to = corners[(i + 1) % 4], along = (to - from) * (1 / (to - from).Length);
                    double gap = ((mix + i) % 3 - 1) * 40;
                    from -= along * gap;
                    to += along * (gap / 2);
                    bool back = (mix / 81 >> i & 1) == 1;
                    (Vector2 one, Vector2 two) = back ? (to, from) : (from, to);
                    room.Add(Path(edges[m % 3], (one.X, one.Y), (two.X, two.Y)));
                    m /= 3;
                }

                WallJoinResult joins = WallJoiner.Compute(room);
                if (joins.Corners != 4)
                {
                    continue; // bản vẽ không liền cả bốn góc
                }

                rooms++;
                foreach (Wall wall in room)
                {
                    wall.Joins = joins.Joins[wall.Id];
                }

                WallRegion whole = Assert.Single(WallRegions.Build(room.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w)))));
                foreach (int root in new[] { mix % 4, (mix + 1) % 4 })
                {
                    JoinAllResult result = WallMerge.MergeAll(new[] { room[root] }.Concat(room.Where((_, i) => i != root).Reverse()).ToList());
                    Assert.True(result.Ok && result.Joined.Count == 3 && result.Wall!.Closed, $"{mix} {root} {result.Error} {result.Joined.Count}");
                    WallRegion after = Assert.Single(WallRegions.Build(new[] { WallRegions.PieceOf(result.Wall!, WallGeometry.Compute(result.Wall!)) }));
                    Assert.Equal(whole.Loops.Count, after.Loops.Count);
                    Assert.All(after.Loops.SelectMany(l => l.Points), p => Assert.True(whole.Loops.SelectMany(l => l.Points).Any(q => q.DistanceTo(p) < 0.01), $"{mix} {root} {p}"));
                }
            }

            Assert.True(rooms > 500, rooms.ToString());
        }

        [Fact]
        public void MergeAll_Draws_Both_Paths_To_The_Corner_The_Bodies_Already_Share()
        {
            Wall a = Path(WallJustification.Center, (0, 0), (5000, 0));
            Wall b = Path(WallJustification.Center, (5100, 100), (5100, 4000)); // đầu b dừng ở mặt trên tường a: trên bản vẽ đã là góc L

            Assert.False(WallMerge.Merge(a, b).Ok);
            Wall merged = WallMerge.MergeAll(new[] { a, b }).Wall!;

            Assert.Equal(3, merged.Path.Count);
            AssertVertex(5100, 0, merged.Path[1]);
            AssertVertex(5100, 4000, merged.Path[2]);
        }

        [Fact]
        public void MergeAll_Joins_In_Line_Walls_Drawn_Along_Different_Edges_And_Keeps_The_Body()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall b = Path(WallJustification.Center, (3000, a.CenterOffset), (7000, a.CenterOffset));

            Wall merged = WallMerge.MergeAll(new[] { a, b }).Wall!;

            Assert.Equal(WallJustification.Left, merged.Justification);
            Assert.Equal(2, merged.Path.Count);
            AssertVertex(0, 0, merged.Path[0]);
            AssertVertex(7000, 0, merged.Path[1]);
        }

        [Fact]
        public void MergeAll_Leaves_Gaps_Tees_And_Side_By_Side_Walls_Alone()
        {
            Wall a = Path(WallJustification.Center, (0, 0), (5000, 0));
            Assert.False(WallMerge.MergeAll(new[] { a, Path(WallJustification.Center, (5100, 0), (8000, 0)) }).Ok); // hở 100 trên cùng một đường
            Assert.False(WallMerge.MergeAll(new[] { a, Path(WallJustification.Center, (2500, 100), (2500, 4000)) }).Ok); // chữ T
            Assert.False(WallMerge.MergeAll(new[] { a, Path(WallJustification.Center, (5600, 100), (5600, 4000)) }).Ok); // góc hở quá một bề dày
            Assert.False(WallMerge.MergeAll(new[] { a, Path(WallJustification.Center, (5000, 200), (9000, 200)) }).Ok); // song song, thân kề nhau
        }

        [Theory]
        [InlineData(WallJustification.Left, 1000)]   // đường vẽ = mặt trong (rẽ trái, mép trái)
        [InlineData(WallJustification.Right, 1200)]  // đường vẽ = mặt ngoài → bán kính đường vẽ = 1000 + 200
        [InlineData(WallJustification.Center, 1100)]
        public void Fillet_Uses_Inner_Face_Radius(string justification, double cut)
        {
            Wall wall = Path(justification, (0, 0), (5000, 0), (5000, 5000));
            WallEditResult result = WallCorner.Fillet(wall, 1, 1000);

            Assert.True(result.Ok, result.Error);
            List<WallVertex> path = result.Wall!.Path;
            Assert.Equal(4, path.Count);
            AssertVertex(5000 - cut, 0, path[1]);
            AssertVertex(5000, cut, path[2]);
            Assert.Equal(Math.Tan(Math.PI / 8), path[1].Bulge, 6); // rẽ trái 90° → cung 90° ngược chiều kim
            WallArc arc = WallPath.ArcOf(path[1], path[2])!;
            Assert.Equal(cut, arc.Radius, 3);
        }

        [Theory]
        [InlineData(WallJustification.Left, 600)]
        [InlineData(WallJustification.Right, 1000)] // 600 + 2 × 200 / sin 90°
        public void Chamfer_Uses_Inner_Face_Distance(string justification, double cut)
        {
            Wall wall = Path(justification, (0, 0), (5000, 0), (5000, 5000));
            WallEditResult result = WallCorner.Chamfer(wall, 1, 600);

            Assert.True(result.Ok, result.Error);
            AssertVertex(5000 - cut, 0, result.Wall!.Path[1]);
            AssertVertex(5000, cut, result.Wall.Path[2]);
            Assert.Equal(0, result.Wall.Path[1].Bulge);
        }

        [Fact]
        public void Corner_Too_Big_Or_Not_A_Corner_Is_Refused_And_Doors_Stay()
        {
            Wall wall = Path(WallJustification.Left, (0, 0), (5000, 0), (5000, 2000));
            Assert.False(WallCorner.Fillet(wall, 1, 3000).Ok);
            Assert.False(WallCorner.Fillet(wall, 0, 500).Ok);
            Assert.Equal(3, WallCorner.Fillet(wall, 1, 0).Wall!.Path.Count); // R = 0: góc vuông, giữ nguyên

            wall.Openings.Add(Door("D1", 2000));
            wall.Openings.Add(Door("D2", 4800));
            WallEditResult result = WallCorner.Chamfer(wall, 1, 500);
            Assert.True(result.Ok, result.Error);
            Assert.Equal(2000, result.Wall!.Openings[0].Station, 3);
            Assert.Contains(result.Notes, n => n.Contains("D2"));
            Assert.Equal(1, WallCorner.NearestCorner(wall, new Vector2(4800, 300), out double d));
            Assert.True(d < 400);
        }
    }
}
