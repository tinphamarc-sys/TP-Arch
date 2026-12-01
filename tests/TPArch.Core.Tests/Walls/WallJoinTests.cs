using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Trim giao tường L / T / X / nối thẳng (spec docs/specs/walls/wall-joins.md, mục "Ca kiểm thử").</summary>
    public class WallJoinTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());
            wall.Id = id;
            return wall;
        }

        /// <summary>Tính giao rồi gán vào từng tường (như lệnh Trim giao).</summary>
        private static WallJoinResult Join(params Wall[] walls)
        {
            WallJoinResult result = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = result.Joins[wall.Id];
            }

            return result;
        }

        private static (double From, double To) Range(Wall wall, double offset, bool finish = false)
        {
            var layout = new WallLayout(wall);
            return (layout.StartStation(offset, finish), layout.EndStation(offset, finish));
        }

        [Fact]
        public void Corner_L_Primary_Extends_Secondary_Stems()
        {
            Wall a = Line("a", 0, 0, 5000, 0, 200);
            Wall b = Line("b", 5000, 0, 5000, 4000, 200);

            WallJoinResult result = Join(a, b);

            Assert.Equal(1, result.Corners);
            Assert.Equal(EndJoinKind.Extend, a.Joins.End!.Kind);
            Assert.Equal(EndJoinKind.Stem, b.Joins.Start!.Kind);
            Assert.Equal(5100, Range(a, 100).To, 6);
            Assert.Equal(5100, Range(a, -100).To, 6);
            Assert.Equal(100, Range(b, 100).From, 6);
            LineGap gap = Assert.Single(a.Joins.Gaps);
            Assert.Equal(LineKind.Left, gap.Line);
            Assert.Equal(4900, gap.From, 6);
            Assert.Equal(5100, gap.To, 6);
            Assert.Equal(5100, WallQuantities.Compute(a).Length, 6);
            Assert.Equal(3900, WallQuantities.Compute(b).Length, 6);
        }

        [Fact]
        public void Corner_Draws_Union_Outline()
        {
            Wall a = Line("a", 0, 0, 5000, 0, 200);
            Wall b = Line("b", 5000, 0, 5000, 4000, 200);
            Join(a, b);

            WallShape sa = WallGeometry.Compute(a);
            WallShape sb = WallGeometry.Compute(b);

            Assert.Equal(2, sa.EndCaps.Count);               // nắp đầu hở x = 0 + nắp góc (mặt ngoài) x = 5100
            Assert.Contains(sa.EndCaps, c => Math.Abs(c.Start.X - 5100) < 1e-6 && Math.Abs(c.End.X - 5100) < 1e-6);
            Assert.Single(sb.EndCaps);                       // B chỉ còn nắp đầu y = 4000
            Assert.Contains(sa.RightEdgePieces, p => Math.Abs(p.Points.Last().X - 5100) < 1e-6);
            Assert.Contains(sa.LeftEdgePieces, p => Math.Abs(p.Points.Last().X - 4900) < 1e-6);
            Assert.Equal((5100.0 * 200) + (3900.0 * 200), sa.PlanArea + sb.PlanArea, 3);
        }

        [Fact]
        public void Tee_Stem_Stops_At_Near_Face_And_Opens_Through_Wall()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            Wall w = Line("w", 3000, 0, 3000, 3000, 100);

            WallJoinResult result = Join(o, w);

            Assert.Equal(1, result.Tees);
            Assert.Equal(EndJoinKind.Stem, w.Joins.Start!.Kind);
            Assert.Null(o.Joins.Start);
            Assert.Equal(100, Range(w, 50).From, 6);
            LineGap gap = Assert.Single(o.Joins.Gaps);
            Assert.Equal(LineKind.Left, gap.Line);
            Assert.Equal(2950, gap.From, 6);
            Assert.Equal(3050, gap.To, 6);
            Assert.Equal(2900, WallQuantities.Compute(w).Length, 6);
            Assert.Equal(2, WallGeometry.Compute(o).LeftEdgePieces.Count);
            Assert.Single(WallGeometry.Compute(w).EndCaps);  // không có nắp ở chân thân phụ
        }

        [Fact]
        public void Tee_With_Finishes_Stops_Finish_At_Finish_Line()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            o.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            Wall w = Line("w", 3000, 0, 3000, 3000, 100);
            w.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            w.Finishes.Right = new WallFinish(FinishType.Inner, 15, true, 0);

            Join(o, w);

            Assert.Equal(115, Range(w, 65, finish: true).From, 6);
            Assert.Equal(115, Range(w, -65, finish: true).From, 6);
            LineGap finishGap = o.Joins.Gaps.Single(g => g.Line == LineKind.LeftFinish);
            Assert.Equal(2935, finishGap.From, 6);
            Assert.Equal(3065, finishGap.To, 6);
        }

        [Fact]
        public void Cross_X_Opens_Both_And_Secondary_Skips_Hatch()
        {
            Wall a = Line("a", 0, 0, 6000, 0, 200);
            Wall b = Line("b", 3000, -2000, 3000, 2000, 100);

            WallJoinResult result = Join(a, b);

            Assert.Equal(1, result.Crosses);
            Assert.Equal(2, a.Joins.Gaps.Count);
            Assert.All(a.Joins.Gaps, g => Assert.Equal((2950.0, 3050.0), (Math.Round(g.From, 6), Math.Round(g.To, 6))));
            Assert.All(b.Joins.Gaps, g => Assert.Equal((1900.0, 2100.0), (Math.Round(g.From, 6), Math.Round(g.To, 6))));
            Assert.Empty(a.Joins.HatchGaps);
            Assert.Single(b.Joins.HatchGaps);
            Assert.Equal(3800, WallQuantities.Compute(b).Length, 6);
            Assert.Equal(6000, WallQuantities.Compute(a).Length, 6);
            Assert.Equal(2, WallGeometry.Compute(b).HatchRegions.Count);
            Assert.Single(WallGeometry.Compute(a).HatchRegions);
        }

        [Fact]
        public void Straight_Butt_Joins_Without_Caps()
        {
            Wall a = Line("a", 0, 0, 3000, 0, 200);
            Wall b = Line("b", 3000, 0, 6000, 0, 200);

            WallJoinResult result = Join(a, b);

            Assert.Equal(1, result.Butts);
            Assert.Equal(EndJoinKind.Butt, a.Joins.End!.Kind);
            Assert.Equal(EndJoinKind.Butt, b.Joins.Start!.Kind);
            Assert.Equal(3000, Range(a, 100).To, 6);
            Assert.Single(WallGeometry.Compute(a).EndCaps);
            Assert.Single(WallGeometry.Compute(b).EndCaps);
        }

        [Fact]
        public void Tee_Node_Of_Three_Ends_Butts_Straight_Pair_And_Stems_Third()
        {
            // Lưới trục chia đoạn: hai đoạn thẳng hàng + một đoạn vuông góc gặp nhau tại (3000, 0).
            Wall w1 = Line("w1", 0, 0, 3000, 0, 200);
            Wall w3 = Line("w3", 3000, 0, 6000, 0, 200);
            Wall w2 = Line("w2", 3000, 0, 3000, 3000, 100);

            WallJoinResult result = Join(w1, w3, w2);

            Assert.Equal(1, result.Butts);
            Assert.Equal(1, result.Tees);
            Assert.Equal(0, result.Corners);
            Assert.Equal(EndJoinKind.Butt, w1.Joins.End!.Kind);
            Assert.Equal(EndJoinKind.Stem, w2.Joins.Start!.Kind);
            Assert.Equal(2950, w1.Joins.Gaps.Single().From, 6);   // hở phần của W1 …
            Assert.Equal(50, w3.Joins.Gaps.Single().To, 6);       // … và phần của W3
            double area = new[] { w1, w3, w2 }.Sum(w => WallGeometry.Compute(w).PlanArea);
            Assert.Equal((6000.0 * 200) + (2900.0 * 100), area, 3);
        }

        [Fact]
        public void Cross_Node_Of_Four_Ends_Has_One_Through_Pair()
        {
            Wall a = Line("a", 0, 0, 3000, 0, 200);
            Wall b = Line("b", 3000, 0, 6000, 0, 200);
            Wall c = Line("c", 3000, -3000, 3000, 0, 200);
            Wall d = Line("d", 3000, 0, 3000, 3000, 200);

            WallJoinResult result = Join(a, b, c, d);

            Assert.Equal(1, result.Butts);
            Assert.Equal(2, result.Tees);
            Assert.Equal(2900, Range(c, 100).To, 6);
            Assert.Equal(100, Range(d, 100).From, 6);
            Assert.Equal(2, a.Joins.Gaps.Count);
            Assert.Equal(2, b.Joins.Gaps.Count);
            double area = new[] { a, b, c, d }.Sum(w => WallGeometry.Compute(w).PlanArea);
            Assert.Equal((6000.0 * 200) + (2 * 2900.0 * 200), area, 3);
        }

        [Theory]
        [InlineData(0)]   // hai vách chạm tim tường liền
        [InlineData(100)] // hai vách chạm hai mặt tường liền
        public void Two_Stems_From_Opposite_Sides_Do_Not_Butt_Through_Wall(double reach)
        {
            // Vách phòng trên + vách phòng dưới cùng chỗ trên một tường ngang liền (người dùng báo 27/10: hatch chéo X, nét đứt).
            Wall h = Line("h", 0, 0, 6000, 0, 200);
            Wall v1 = Line("v1", 3000, 3000, 3000, reach, 200);
            Wall v2 = Line("v2", 3000, -3000, 3000, -reach, 200);

            WallJoinResult result = Join(h, v1, v2);

            Assert.Equal(0, result.Butts);
            Assert.Equal(2, result.Tees);
            Assert.Equal(EndJoinKind.Stem, v1.Joins.End!.Kind);
            Assert.Equal(EndJoinKind.Stem, v2.Joins.End!.Kind);
            Assert.Equal(2900, Range(v1, 100).To, 6);           // vách trên dừng ở mặt trên tường ngang (cách tim 100)
            Assert.Equal(2900, Range(v2, 100).To, 6);           // vách dưới dừng ở mặt dưới
            Assert.Contains(h.Joins.Gaps, g => g.Line == LineKind.Left && Math.Abs(g.From - 2900) < 1e-6 && Math.Abs(g.To - 3100) < 1e-6);
            Assert.Contains(h.Joins.Gaps, g => g.Line == LineKind.Right && Math.Abs(g.From - 2900) < 1e-6 && Math.Abs(g.To - 3100) < 1e-6);
            Assert.Empty(h.Joins.HatchGaps);
        }

        [Fact]
        public void Free_End_Plaster_Wraps_The_End()
        {
            Wall w = Line("w", 0, 0, 3000, 0, 200);
            w.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            w.Finishes.Right = new WallFinish(FinishType.Inner, 20, true, 0);
            Wall single = Line("s", 0, 2000, 3000, 2000, 200);
            single.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);

            Assert.Equal(-20, Range(w, 115, finish: true).From, 6);   // nét trát kéo qua đầu lõi = lớp trát dày nhất
            Assert.Equal(3020, Range(w, -120, finish: true).To, 6);
            Assert.Equal(0, Range(w, 100).From, 6);                    // lõi không đổi

            WallShape shape = WallGeometry.Compute(w);
            Assert.Equal(2, shape.FinishCaps.Count);                   // nắp trát hai đầu, nối nét trát trái ↔ phải
            Assert.Contains(shape.FinishCaps, c => Math.Abs(c.Segment.Start.X + 20) < 1e-6 && Math.Abs(c.Segment.End.X + 20) < 1e-6);

            WallShape one = WallGeometry.Compute(single);
            Assert.Equal(4, one.FinishCaps.Count);                     // mặt không trát: thêm đoạn mép nối tới nắp trát mỗi đầu
        }

        [Fact]
        public void End_Coat_Can_Be_Turned_Off_Per_End()
        {
            Wall w = Line("w", 0, 0, 3000, 0, 200);
            w.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            w.Finishes.Right = new WallFinish(FinishType.Inner, 20, true, 0);
            w.NoStartCoat = true;

            Assert.Equal(0, Range(w, 115, finish: true).From, 6);      // đầu tắt bọc: nét trát dừng bằng đầu lõi
            Assert.Equal(3020, Range(w, -120, finish: true).To, 6);    // đầu kia vẫn bọc

            WallShape shape = WallGeometry.Compute(w);
            Assert.Single(shape.FinishCaps, c => Math.Abs(c.Segment.Start.X - 3020) < 1e-6);      // nắp trát đầu cuối
            Assert.Equal(2, shape.FinishCaps.Count(c => Math.Abs(c.Segment.Start.X) < 1e-6
                && Math.Abs(c.Segment.End.X) < 1e-6));                                                  // đầu tắt: hai nét khép dải trát bằng đầu lõi
        }

        [Fact]
        public void Door_Jamb_Is_Wrapped_With_Plaster_Unless_Turned_Off()
        {
            Wall w = Line("w", 0, 0, 3000, 0, 200);
            w.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            w.Finishes.Right = new WallFinish(FinishType.Inner, 20, true, 0);
            var door = new WallOpening { Id = "d", Station = 1500, Width = 900 };   // mép cửa 1050 … 1950
            w.Openings.Add(door);

            WallShape shape = WallGeometry.Compute(w);
            Assert.Contains(shape.Jambs, j => Math.Abs(j.Start.X - 1030) < 1e-6);                  // lõi lùi 20 (lớp trát dày nhất)
            Assert.Contains(shape.Jambs, j => Math.Abs(j.Start.X - 1970) < 1e-6);
            Assert.Equal(2, shape.FinishCaps.Count(c => Math.Abs(c.Segment.Start.X - 1050) < 1e-6 || Math.Abs(c.Segment.Start.X - 1950) < 1e-6));
            Assert.All(shape.LeftEdgePieces, p => Assert.DoesNotContain(p.Points, q => q.X > 1030 + 1e-6 && q.X < 1970 - 1e-6));
            Assert.Contains(shape.LeftFinishPieces, p => p.Points.Any(q => Math.Abs(q.X - 1050) < 1e-6));   // nét trát tới đúng mép cửa

            door.NoJambCoat = true;
            WallShape off = WallGeometry.Compute(w);
            Assert.Contains(off.Jambs, j => Math.Abs(j.Start.X - 1050) < 1e-6);                     // tắt: lõi cắt đúng mép cửa như cũ
            Assert.DoesNotContain(off.FinishCaps, c => Math.Abs(c.Segment.Start.X - 1050) < 1e-6);
        }

        [Fact]
        public void Reverse_Split_And_Merge_Keep_End_Coat_On_The_Right_End()
        {
            Wall w = Line("w", 0, 0, 3000, 0, 200);
            w.NoStartCoat = true;
            WallTransform.ReversePath(w);
            Assert.False(w.NoStartCoat);
            Assert.True(w.NoEndCoat);                                    // đầu (0,0) giờ là điểm cuối

            Wall s = Line("s", 0, 0, 3000, 0, 200);
            s.NoStartCoat = true;
            s.NoEndCoat = true;
            WallSplitResult split = WallSplit.AtPoints(s, new Vector2(1500, 0), null);
            Assert.Equal(2, split.Pieces.Count);
            Wall first = split.Pieces.OrderBy(p => p.Points[0].X).First();
            Wall last = split.Pieces.OrderBy(p => p.Points[0].X).Last();
            Assert.True(first.NoStartCoat);
            Assert.False(first.NoEndCoat);                               // chỗ cắt: mặc định bọc
            Assert.False(last.NoStartCoat);
            Assert.True(last.NoEndCoat);

            WallEditResult merged = WallMerge.Merge(first, last);
            Assert.True(merged.Wall!.NoStartCoat);
            Assert.True(merged.Wall.NoEndCoat);
        }

        [Fact]
        public void Far_Walls_Do_Not_Join()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            Wall w = Line("w", 3000, 400, 3000, 3000, 100);

            WallJoinResult result = Join(o, w);

            Assert.Equal(0, result.Total);
            Assert.True(o.Joins.IsEmpty);
            Assert.True(w.Joins.IsEmpty);
        }

        [Fact]
        public void NoJoin_Wall_Is_Ignored_Both_Ways()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            Wall w = Line("w", 3000, 0, 3000, 3000, 100);
            w.NoJoin = true;

            WallJoinResult result = Join(o, w);

            Assert.Equal(0, result.Total);
            Assert.True(o.Joins.IsEmpty);
        }

        [Fact]
        public void Opening_On_Junction_Is_Rejected()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            Wall w = Line("w", 3000, 0, 3000, 3000, 100);
            Join(o, w);

            o.Openings.Add(new OpeningTemplate { Width = 900 }.CreateOpening(3000, OpeningHinge.Start, OpeningSwing.Left));

            Assert.Contains(WallValidator.Validate(o), e => e.Contains("chỗ giao"));
        }

        [Fact]
        public void Segment_Limits_Follow_Stem_End()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            Wall w = Line("w", 3000, 0, 3000, 3000, 100);
            Join(o, w);

            Assert.Equal(100, WallGeometry.SegmentLimits(w)[0].Lo, 6);
        }

        [Fact]
        public void Joins_Roundtrip_Json_And_Legacy_Wall_Has_Empty_Joins()
        {
            Wall a = Line("a", 0, 0, 5000, 0, 200);
            Wall b = Line("b", 5000, 0, 5000, 4000, 200);
            Join(a, b);

            Wall back = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(a));

            Assert.True(back.Joins.SameAs(a.Joins));
            Wall legacy = JsonCodec.Deserialize<Wall>("{\"id\":\"x\",\"thickness\":200}");
            Assert.NotNull(legacy.Joins);
            Assert.True(legacy.Joins.IsEmpty);
        }

        [Fact]
        public void Mirror_Reverse_Keeps_Openings_And_Joins_In_Place()
        {
            Wall o = Line("o", 0, 0, 6000, 0, 200);
            Wall w = Line("w", 3000, 0, 3000, 3000, 100);
            Join(o, w);
            o.Openings.Add(new OpeningTemplate { Width = 900 }.CreateOpening(1000, OpeningHinge.Start, OpeningSwing.Left));

            // Đối xứng qua trục x = 3000: đường vẽ lật thành (6000,0)→(0,0); Core đảo lại để mép trái đúng phía.
            WallTransform.Apply(o, p => new Vector2(6000 - p.X, p.Y), mirrored: true);

            Assert.Equal(0, o.Path[0].X, 6);
            Assert.Equal(6000, o.Path[1].X, 6);
            WallOpening opening = o.Openings.Single();
            Assert.Equal(5000, opening.Station, 6);          // cửa ở x = 1000 → ảnh ở x = 5000
            Assert.Equal(OpeningHinge.End, opening.Hinge);
            LineGap gap = Assert.Single(o.Joins.Gaps);
            Assert.Equal(2950, gap.From, 6);
            Assert.Equal(3050, gap.To, 6);
        }

        [Fact]
        public void Recompute_Is_Stable()
        {
            Wall a = Line("a", 0, 0, 5000, 0, 200);
            Wall b = Line("b", 5000, 0, 5000, 4000, 200);
            Wall c = Line("c", 2500, 0, 2500, 4000, 100);
            Join(a, b, c);
            var first = new[] { a, b, c }.Select(w => w.Joins.Clone()).ToList();

            WallJoinResult again = WallJoiner.Compute(new[] { a, b, c });

            Assert.True(again.Joins["a"].SameAs(first[0]));
            Assert.True(again.Joins["b"].SameAs(first[1]));
            Assert.True(again.Joins["c"].SameAs(first[2]));
        }

        private static Wall Bent(string id, double thickness, params Vector2[] points)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(points, false, NewSettings());
            wall.Id = id;
            return wall;
        }

        /// <summary>Mảnh mép (trái / phải) có đoạn thẳng đi qua cả hai điểm (đi liền, không đứt).</summary>
        private static bool Covers(IEnumerable<WallPiece> pieces, Vector2 a, Vector2 b) =>
            pieces.Any(p => Enumerable.Range(0, p.Points.Count - 1).Any(i =>
            {
                var s = new Segment2(p.Points[i], p.Points[i + 1]);
                return s.DistanceTo(a) < 1 && s.DistanceTo(b) < 1;
            }));

        [Fact]
        public void Stem_Into_Bend_Corner_Keeps_Outer_Face_Of_Next_Segment()
        {
            // Ảnh 29/10: tường gấp khúc ngang → xuống (góc ở 0,0), tường trên đi xuống chạm ĐÚNG góc → mép ngoài nhánh dọc bị mất một khúc dưới góc.
            Wall bent = Bent("bent", 200, P(5000, 0), P(0, 0), P(0, -4000));
            Wall upper = Line("upper", 0, 4000, 0, 0, 200);

            Join(bent, upper);
            WallShape shape = WallGeometry.Compute(bent);

            Assert.True(Covers(shape.RightEdgePieces, P(-100, 100), P(-100, -500)));   // mép ngoài nhánh dọc liền từ góc xuống
            Assert.False(Covers(shape.RightEdgePieces, P(50, 100), P(-50, 100)));       // mặt trên hở dưới chân tường trên
            Assert.True(Covers(shape.RightEdgePieces, P(5000, 100), P(100, 100)));

            // Ngược lại: tường gấp khúc xuống → phải, tường dưới chạm góc từ dưới lên.
            Wall gamma = Bent("gamma", 200, P(0, 4000), P(0, 0), P(5000, 0));
            Wall lower = Line("lower", 0, 0, 0, -4000, 200);
            Join(gamma, lower);
            WallShape second = WallGeometry.Compute(gamma);
            Assert.True(Covers(second.RightEdgePieces, P(-100, 500), P(-100, -100)));
            Assert.False(Covers(second.RightEdgePieces, P(-50, -100), P(50, -100)));
        }

        [Fact]
        public void Stem_Across_Collinear_Vertex_Opens_Both_Segments()
        {
            Wall wall = Bent("v", 200, P(0, 4000), P(0, 0), P(0, -4000)); // đỉnh thẳng hàng ngay chỗ thân phụ chạm
            Wall stem = Line("h", 5000, 0, 0, 0, 200);

            Join(wall, stem);
            WallShape shape = WallGeometry.Compute(wall);

            Assert.False(Covers(shape.LeftEdgePieces, P(100, 50), P(100, -50)));
            Assert.True(Covers(shape.LeftEdgePieces, P(100, 4000), P(100, 100)));
            Assert.True(Covers(shape.LeftEdgePieces, P(100, -100), P(100, -4000)));
        }

        [Fact]
        public void Collinear_Pair_Butts_Through_Wall_That_Only_Reaches_Far_Face()
        {
            // Ảnh 29/10 "tường không nối vào nhau": tường dọc vẽ tới đúng mặt dưới (góc ngoài) của hai tường ngang thẳng hàng → trước coi là tường liền xuyên qua,
            // không cho hai tường ngang nối thẳng. Nay hai tường ngang nối thẳng, tường dọc là thân phụ chữ T.
            Wall vertical = Line("v", 0, 4000, 0, -55, 110);
            Wall right = Line("r", 0, 0, 5000, 0, 110);
            Wall left = Line("l", -4000, 0, 0, 0, 110);

            WallJoinResult result = Join(vertical, right, left);

            Assert.Equal(1, result.Butts);
            Assert.Equal(1, result.Tees);
            Assert.Equal(EndJoinKind.Stem, vertical.Joins.End!.Kind);
            Assert.Equal(EndJoinKind.Butt, left.Joins.End!.Kind);
        }

        [Fact]
        public void Invalid_And_Switched_Off_Walls_Are_Reported()
        {
            Wall off = Line("off", 0, 0, 5000, 0, 200);
            off.NoJoin = true;
            Wall bad = Line("bad", 0, 0, 0, 4000, 200);
            bad.Thickness = 0;

            WallJoinResult result = Join(off, bad);

            Assert.Contains("off", result.Off);
            Assert.True(result.Invalid.ContainsKey("bad"));
        }

        [Theory]
        [InlineData("a", "b")]
        [InlineData("b", "a")]
        public void Short_Wall_Corner_Joins_Its_Near_End_Only(string shortId, string longId)
        {
            // Thử file thật 01/12: tường ngắn 300 dày 200 góc L với tường dài — đầu XA (cách 300 < tổng bề dày 400) bị nối góc trước → mất một nhánh.
            Wall bar = Line(shortId, 0, 1100, 300, 1100, 200);
            Wall post = Line(longId, 300, 0, 300, 1100, 200);

            WallJoinResult result = Join(bar, post);

            Assert.Equal(1, result.Corners);
            Assert.Null(bar.Joins.Start);
            Assert.NotNull(bar.Joins.End);
            Assert.NotNull(post.Joins.End);
            Assert.Null(post.Joins.Start);
            Assert.True(WallGeometry.Compute(bar).PlanArea > 200 * 199);
        }

        [Fact]
        public void Stem_Close_To_The_End_Of_A_Long_Wall_Is_A_Tee_Not_A_Corner()
        {
            // File thật 01/12: vách hộp kỹ thuật chạm tim tường biên cách đầu tường 250 (< tổng bề dày 300) → trước bị ghép góc L, tường biên cụt mất 250.
            Wall edge = Line("a", 0, 0, 0, 5000, 200);
            Wall stem = Line("b", 0, 250, 3000, 250, 100);

            WallJoinResult result = Join(edge, stem);

            Assert.Equal(0, result.Corners);
            Assert.Null(edge.Joins.Start);
            Assert.Equal(EndJoinKind.Stem, stem.Joins.Start!.Kind);
            Assert.Equal(0, Range(edge, 100).From, 6);
        }

        [Theory]
        [InlineData("a", "b", "c")]
        [InlineData("c", "b", "a")]
        public void Jogged_Wall_At_A_Partition_Is_Corner_Plus_Tee_With_No_Gap(string upperId, string partitionId, string lowerId)
        {
            // Ảnh 01/12: tường 200 đối tác vẽ GÃY KHÚC lệch 100 ngay chỗ vách 100 chạm vào. Trên: x 100..300 từ tim vách (y 50) lên; vách y 0..100 từ trái tới tim tường
            // trên (x 200); dưới: x 0..200 tới tim vách. Trước: hai đoạn 200 "nối thẳng" lệch tim → hở hai mẩu 50 × 100. Giờ: trên + vách = góc L, dưới = chân chữ T vào vách.
            Wall upper = Line(upperId, 200, 50, 200, 1400, 200);
            Wall partition = Line(partitionId, -3000, 50, 200, 50, 100);
            Wall lower = Line(lowerId, 100, -800, 100, 50, 200);

            WallJoinResult result = Join(upper, partition, lower);

            Assert.Equal(0, result.Butts);
            Assert.Equal(1, result.Corners);
            List<WallRegion> regions = WallRegions.Build(new[] { upper, partition, lower }.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
            WallRegion region = Assert.Single(regions);
            Assert.Single(region.Loops); // không lỗ (hai thân chồng nhau)
            // Phủ kín hình đối tác: vách y 0..100 tới x 300, tường trên x 100..300 từ y 0, tường dưới x 0..200 tới y 0.
            foreach (Vector2 p in new[] { P(150, 75), P(250, 25), P(250, 75), P(50, -10), P(150, -10), P(-100, 50) })
            {
                Assert.True(PolygonClip.Contains(region.Outer.Points, p), $"hở tại {p}");
            }

            Assert.Equal((3300 * 100) + (200 * 1300) + (200 * 800), Math.Abs(Polyline2.SignedArea(region.Outer.Points)), 0);
        }
    }
}
