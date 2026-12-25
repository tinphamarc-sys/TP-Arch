using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>G5: tường cong — đường vẽ có bulge, khối lượng theo cung thật, cửa trên cung, lật, mặt đứng, tag.</summary>
    public class WallPathTests
    {
        private const double R = 5000;

        private static readonly double Quarter = Math.Tan(Math.PI / 8); // bulge cung 90°

        private static WallTemplate Template(double thickness = 200, string justification = WallJustification.Center) => new WallTemplate
        {
            Thickness = thickness,
            Justification = justification,
            ManualHeight = true,
            ManualHeightValue = 3000,
            Finishes = new WallFinishes(),
        };

        /// <summary>Cung 90° tâm (0, 0) bán kính 5000, từ (5000, 0) ngược chiều kim tới (0, 5000).</summary>
        private static Wall QuarterArc(double thickness = 200, string justification = WallJustification.Center) =>
            Template(thickness, justification).CreateWall(new[] { new WallVertex(R, 0, Quarter), new WallVertex(0, R) }, false, NewSettings());

        private static Wall Circle(double thickness = 200) =>
            Template(thickness).CreateWall(new[] { new WallVertex(R, 0, 1), new WallVertex(-R, 0, 1) }, true, NewSettings());

        [Fact]
        public void Points_Without_Bulge_Equal_Path()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center);
            Assert.Equal(new[] { P(0, 0), P(4500, 0) }, WallPath.Points(wall));
            Assert.False(WallPath.HasArcs(wall));
            Assert.Equal(new[] { 0 }, WallPath.SegmentSources(wall));
        }

        [Fact]
        public void ArcOf_Quarter_Has_Center_Radius_And_Sweep()
        {
            WallArc? arc = WallPath.ArcOf(new WallVertex(R, 0, Quarter), new WallVertex(0, R));
            Assert.NotNull(arc);
            Assert.Equal(0, arc!.Center.X, 6);
            Assert.Equal(0, arc.Center.Y, 6);
            Assert.Equal(R, arc.Radius, 6);
            Assert.Equal(Math.PI / 2, arc.Sweep, 9);
            Assert.Equal(1, arc.Turn);
        }

        [Fact]
        public void ArcOf_Negative_Bulge_Has_Center_On_Right()
        {
            WallArc? arc = WallPath.ArcOf(new WallVertex(0, R, -Quarter), new WallVertex(R, 0));
            Assert.Equal(0, arc!.Center.X, 6);
            Assert.Equal(0, arc.Center.Y, 6);
            Assert.Equal(-Math.PI / 2, arc.Sweep, 9);
        }

        [Fact]
        public void Densified_Points_Stay_Within_Sagitta()
        {
            Wall wall = QuarterArc();
            List<Vector2> points = WallPath.Points(wall);
            Assert.True(points.Count > 10);
            Assert.Equal(P(R, 0), points[0]);
            Assert.True(points[points.Count - 1].IsEqualTo(P(0, R)));
            foreach (Vector2 p in points)
            {
                Assert.Equal(R, p.Length, 6);
            }

            for (int i = 1; i < points.Count; i++)
            {
                double sagitta = R - ((points[i - 1] + points[i]) * 0.5).Length;
                Assert.InRange(sagitta, 0, WallPath.MaxSagitta + 1e-9);
            }

            Assert.All(WallPath.SegmentSources(wall), s => Assert.Equal(0, s));
            Assert.Single(WallPath.SegmentGroups(wall));
        }

        [Fact]
        public void Segment_Sources_Follow_Original_Segments()
        {
            // Thẳng 3000 → cung 90° (tiếp tuyến) → thẳng 2000.
            Wall wall = Template().CreateWall(new[]
            {
                new WallVertex(0, 0), new WallVertex(3000, 0, Quarter), new WallVertex(3000 + R, R), new WallVertex(3000 + R, R + 2000),
            }, false, NewSettings());

            List<(int First, int Last, int Source)> groups = WallPath.SegmentGroups(wall);
            Assert.Equal(new[] { 0, 1, 2 }, groups.Select(g => g.Source));
            Assert.Equal(groups[0].First, groups[0].Last);
            Assert.True(groups[1].Last > groups[1].First);
            Assert.Equal(groups[2].First, groups[2].Last);
            Assert.Equal(Polyline2.Segments(Polyline2.RemoveDuplicates(wall.Points, false), false).Count, WallPath.SegmentSources(wall).Count);
        }

        [Fact]
        public void Quantities_Of_Quarter_Arc_Match_Hand_Calculation()
        {
            Wall wall = QuarterArc();
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            wall.Finishes.Right = new WallFinish(FinishType.Outer, 15, true, 0);
            WallQuantities q = WallQuantities.Compute(wall);

            double length = Math.PI / 2 * R;
            Assert.Equal(length, q.Length, 2);
            Assert.Single(q.SegmentLengths);
            Assert.Equal(length * 200 * 3000 / 1e9, WallQuantities.ToCubicMeters(q.MasonryVolume), 6);

            // Quay trái: mặt trái ở phía tâm (bán kính 4900), mặt phải phía ngoài (5100).
            Assert.Equal(Math.PI / 2 * 4900, q.LeftFaceLength, 2);
            Assert.Equal(Math.PI / 2 * 5100, q.RightFaceLength, 2);
            Assert.Equal(Math.PI / 2 * 4900 * 3000 / 1e6, WallQuantities.ToSquareMeters(q.LeftFinishArea), 5);
            Assert.Equal(Math.PI / 2 * 5100 * 3000 / 1e6, WallQuantities.ToSquareMeters(q.RightFinishArea), 5);
        }

        [Fact]
        public void Quantities_Of_Left_Justified_Arc_Use_Center_Radius()
        {
            // Vẽ từ mặt trái: thân tường nằm bên phải đường vẽ → tim ở bán kính 5100.
            WallQuantities q = WallQuantities.Compute(QuarterArc(200, WallJustification.Left));
            Assert.Equal(Math.PI / 2 * 5100, q.Length, 1);
        }

        [Fact]
        public void Quantities_Of_Mixed_Path_List_Each_Original_Segment()
        {
            Wall wall = Template().CreateWall(new[]
            {
                new WallVertex(0, 0), new WallVertex(3000, 0, Quarter), new WallVertex(3000 + R, R),
            }, false, NewSettings());
            WallQuantities q = WallQuantities.Compute(wall);
            Assert.Equal(2, q.SegmentLengths.Count);
            Assert.Equal(3000, q.SegmentLengths[0], 6);
            Assert.Equal(Math.PI / 2 * R, q.SegmentLengths[1], 2);
            Assert.Equal(3000 + (Math.PI / 2 * R), q.Length, 2);
        }

        [Fact]
        public void Circle_Wall_Has_Full_Length_And_Ring_Area()
        {
            Wall wall = Circle();
            Assert.Empty(WallValidator.Validate(wall));
            WallQuantities q = WallQuantities.Compute(wall);
            Assert.Equal(2 * Math.PI * R, q.Length, 1);

            WallShape shape = WallGeometry.Compute(wall);
            Assert.Equal(2 * Math.PI * R * 200 / 1e6, WallQuantities.ToSquareMeters(shape.PlanArea), 3);
        }

        [Fact]
        public void Validator_Rejects_Radius_Smaller_Than_Thickness()
        {
            Wall wall = QuarterArc();
            wall.Path = new List<WallVertex> { new WallVertex(80, 0, Quarter), new WallVertex(0, 80) };
            Assert.Contains(WallValidator.Validate(wall), e => e.Contains("bán kính"));
        }

        [Fact]
        public void Opening_On_Arc_Is_Valid_With_Radial_Jambs()
        {
            Wall wall = QuarterArc();
            double total = Polyline2.Length(wall.Points, false);
            WallOpening door = WallOpening.CreateNew();
            door.Width = 900;
            door.Height = 2200;
            door.Station = total / 2;
            wall.Openings.Add(door);

            Assert.Empty(WallValidator.Validate(wall));
            WallShape shape = WallGeometry.Compute(wall, _ => TPArch.Core.Settings.DoorSymbol.Door1);
            Assert.Equal(2, shape.Jambs.Count);
            foreach (Segment2 jamb in shape.Jambs)
            {
                Assert.Equal(200, jamb.Length, 1);
                Assert.Equal(R, ((jamb.Start + jamb.End) * 0.5).Length, 0); // tâm má cửa trên tim
                Assert.True(Math.Abs(jamb.Direction.Cross(((jamb.Start + jamb.End) * 0.5).Normalized())) < 0.01); // má cửa hướng tâm
            }

            // Khoảng cách hai má cửa theo cung ≈ 900.
            double chord = ((shape.Jambs[0].Start + shape.Jambs[0].End) * 0.5).DistanceTo((shape.Jambs[1].Start + shape.Jambs[1].End) * 0.5);
            Assert.Equal(2 * R * Math.Sin(900 / (2 * R)), chord, 0);
            Assert.Single(shape.Symbols);
        }

        [Fact]
        public void Segment_Limits_Span_Whole_Arc()
        {
            Wall wall = QuarterArc();
            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, false), false);
            IReadOnlyList<(double Lo, double Hi)> limits = WallGeometry.SegmentLimits(wall);
            for (int k = 0; k < limits.Count; k++)
            {
                Assert.Equal(0, frame.SegmentStart(k) + limits[k].Lo, 3);
                Assert.Equal(frame.Total, frame.SegmentStart(k) + limits[k].Hi, 3);
            }
        }

        [Fact]
        public void Placement_Gap_On_Arc_Sees_Doors_In_Other_Chords()
        {
            Wall wall = QuarterArc();
            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, false), false);
            WallOpening door = WallOpening.CreateNew();
            door.Width = 900;
            door.Height = 2200;
            door.Station = 2000;
            wall.Openings.Add(door);

            Assert.True(OpeningPlacementSolver.TryGap(frame, WallGeometry.SegmentLimits(wall), wall.Openings, Array.Empty<double>(), 5000,
                out _, out double lower, out double upper, out WallOpening? blocking));
            Assert.Null(blocking);
            Assert.Equal(door.End, lower, 6);
            Assert.Equal(frame.Total, upper, 3);
        }

        [Fact]
        public void Mirror_Keeps_Arc_On_Mirrored_Side()
        {
            Wall wall = QuarterArc();
            Vector2 mid = WallPath.Points(wall)[WallPath.Points(wall).Count / 2];
            WallTransform.Apply(wall, p => new Vector2(-p.X, p.Y), mirrored: true);

            WallArc arc = WallPath.Arcs(wall).Single();
            Assert.Equal(0, arc.Center.X, 6);
            Assert.Equal(0, arc.Center.Y, 6);
            Assert.Equal(R, arc.Radius, 6);
            Assert.All(WallPath.Points(wall), p => Assert.Equal(R, p.Length, 6));
            Assert.Contains(WallPath.Points(wall), p => p.DistanceTo(new Vector2(-mid.X, mid.Y)) < 1);
            Assert.True(WallPath.Points(wall).All(p => p.X <= 1e-6)); // cung nằm bên x âm
        }

        [Fact]
        public void Reverse_Open_Path_Reverses_Densified_Points()
        {
            Wall wall = Template().CreateWall(new[]
            {
                new WallVertex(0, 0), new WallVertex(3000, 0, Quarter), new WallVertex(3000 + R, R),
            }, false, NewSettings());
            List<Vector2> before = WallPath.Points(wall);
            WallTransform.ReversePath(wall);
            List<Vector2> after = WallPath.Points(wall);
            before.Reverse();
            Assert.Equal(before.Count, after.Count);
            for (int i = 0; i < before.Count; i++)
            {
                Assert.True(before[i].DistanceTo(after[i]) < 1e-6);
            }
        }

        [Fact]
        public void Reverse_Closed_Path_Keeps_Same_Ring()
        {
            Wall wall = Template().CreateWall(new[]
            {
                new WallVertex(0, 0), new WallVertex(4000, 0, 0.3), new WallVertex(4000, 3000), new WallVertex(0, 3000),
            }, true, NewSettings());
            double area = Math.Abs(Polyline2.SignedArea(WallPath.Points(wall)));
            List<Vector2> before = WallPath.Points(wall);
            WallTransform.ReversePath(wall);
            List<Vector2> after = WallPath.Points(wall);
            Assert.Equal(area, Math.Abs(Polyline2.SignedArea(after)), 3);
            Assert.True(after.All(p => before.Any(q => q.DistanceTo(p) < 1e-6)));
        }

        [Fact]
        public void FromCurve_Converts_Arc_And_Full_Circle()
        {
            List<WallVertex> arc = WallPath.FromCurve(Curve2.Arc(P(0, 0), R, 0, Math.PI / 2), out bool open);
            Assert.False(open);
            Assert.Equal(2, arc.Count);
            Assert.Equal(Quarter, arc[0].Bulge, 9);

            List<WallVertex> ring = WallPath.FromCurve(Curve2.Arc(P(0, 0), R, 0, 2 * Math.PI), out bool closed);
            Assert.True(closed);
            Assert.Equal(new[] { 1.0, 1.0 }, ring.Select(v => v.Bulge));
        }

        [Fact]
        public void Curves_Offset_Arc_Radius_By_Turn()
        {
            Wall wall = QuarterArc();
            Curve2 inner = WallPath.Curves(wall, 100).Single();
            Assert.True(inner.IsArc);
            Assert.Equal(4900, inner.Radius, 6);
            Assert.Equal(Math.PI / 2, inner.Sweep, 9);
        }

        [Fact]
        public void Clean_Drops_Duplicate_Vertices_And_Last_Bulge()
        {
            List<WallVertex> clean = WallPath.Clean(new[]
            {
                new WallVertex(0, 0, 0.5), new WallVertex(0, 0, 0.2), new WallVertex(100, 0, 0.7),
            }, false);
            Assert.Equal(2, clean.Count);
            Assert.Equal(0.2, clean[0].Bulge);
            Assert.Equal(0, clean[1].Bulge);
        }

        [Fact]
        public void SplitCurves_Splits_Circle_And_Line_At_Crossings()
        {
            var curves = new List<Curve2> { Curve2.Arc(P(0, 0), R, 0, 2 * Math.PI), Curve2.Line(P(-6000, 0), P(6000, 0)) };
            List<Curve2> pieces = AxisSplitter.SplitCurves(curves);
            Assert.Equal(2, pieces.Count(p => p.IsArc));
            Assert.Equal(3, pieces.Count(p => !p.IsArc));
            Assert.Equal(2 * Math.PI * R, pieces.Where(p => p.IsArc).Sum(p => p.Length), 3);
        }

        [Fact]
        public void SplitCurves_Of_Lines_Equals_Split()
        {
            var lines = new List<Segment2> { new Segment2(P(0, 0), P(6000, 0)), new Segment2(P(3000, -1000), P(3000, 1000)) };
            List<Curve2> pieces = AxisSplitter.SplitCurves(lines.Select(Curve2.Line).ToList());
            Assert.Equal(AxisSplitter.Split(lines).Count, pieces.Count);
        }

        [Fact]
        public void Section_Solids_Of_Arc_Carry_Arc_Key()
        {
            List<SectionSolid> solids = SectionSolids.FromWall(QuarterArc());
            Assert.True(solids.Count > 10);
            Assert.All(solids, s => Assert.True(s.Curved));
            Assert.Single(solids.Select(s => s.Arc).Distinct());
            Assert.Equal(Enumerable.Range(0, solids.Count), solids.Select(s => s.Sequence));
            Assert.All(SectionSolids.FromWall(Straight(4000, 200, WallJustification.Center)), s => Assert.False(s.Curved));
        }

        [Fact]
        public void Elevation_Of_Arc_Has_No_Chord_Joints()
        {
            // Nhìn từ dưới lên (+y): chỉ hai nét đứng ở hai mép hình chiếu.
            SectionDrawing drawing = SectionCutter.Build(P(-1000, -10000), P(7000, -10000), true, SectionSolids.FromWall(QuarterArc()), cut: false);
            List<Segment2> vertical = drawing.Beyond.Where(s => Math.Abs(s.Start.X - s.End.X) < 1e-6).ToList();
            Assert.Equal(2, vertical.Count);
        }

        [Fact]
        public void Wall_Tags_Put_One_Tag_On_Arc()
        {
            List<TagPlacement> tags = AnnotationRules.WallTags(new[] { QuarterArc() }, _ => "T220", 250);
            TagPlacement tag = Assert.Single(tags);
            Assert.EndsWith(":a0", tag.SourceId);

            // Giữa cung: hướng 45°.
            double angle = Math.Atan2(tag.At.Y, tag.At.X);
            Assert.Equal(Math.PI / 4, angle, 1);
        }
    
        [Fact]
        public void Arc_Mid_Grip_Changes_Bulge_And_Keeps_Doors()
        {
            Wall wall = QuarterArc();
            (int segment, Vector2 mid) = Assert.Single(WallGripRules.ArcMids(wall));
            Assert.Equal(0, segment);
            Assert.Equal(R / Math.Sqrt(2), mid.X, 6);

            WallOpening door = WallOpening.CreateNew();
            door.Width = 900;
            door.Height = 2200;
            door.Station = 1500;
            wall.Openings.Add(door);
            Vector2 doorBefore = WallGripRules.PointAtStation(WallGripRules.FrameOf(wall), door.Station)!.Value;

            // Kéo điểm giữa ra xa hơn → cung phồng hơn, hai đầu đứng yên.
            Assert.True(WallGripRules.MoveArcMid(wall, 0, new Vector2(4000, 4000)));
            Assert.True(wall.Path[0].Bulge > Quarter);
            Assert.Equal(P(R, 0), new Vector2(wall.Path[0].X, wall.Path[0].Y));
            WallArc bent = WallPath.Arcs(wall).Single();
            Assert.Equal(bent.Radius, new Vector2(4000, 4000).DistanceTo(bent.Center), 6); // cung qua điểm kéo
            Vector2 doorAfter = WallGripRules.PointAtStation(WallGripRules.FrameOf(wall), door.Station)!.Value;
            Assert.True(doorAfter.DistanceTo(doorBefore) < 400); // cửa bám chỗ cũ (chiếu lên cung mới)

            // Kéo về đúng giữa dây cung → thành đoạn thẳng.
            WallGripRules.MoveArcMid(wall, 0, new Vector2(R / 2, R / 2));
            Assert.Equal(0, wall.Path[0].Bulge);
        }

        private static List<WallVertex> Path(params (double X, double Y)[] points) => points.Select(p => new WallVertex(p.X, p.Y)).ToList();

        [Fact]
        public void Clicking_The_First_Point_Again_Closes_The_Wall_With_A_Full_Corner()
        {
            List<WallVertex> path = WallPath.CloseLoop(Path((0, 0), (5000, 0), (5000, 4000), (0, 4000), (0, 0)), 200, out bool closed);

            Assert.True(closed);
            Assert.Equal(new[] { P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000) }, path.Select(v => new Vector2(v.X, v.Y)));
            WallShape shape = WallGeometry.Compute(Template().CreateWall(path, closed, NewSettings()));
            Assert.True(shape.Closed);
            Assert.Contains(shape.LeftEdge.Concat(shape.RightEdge), p => p.IsEqualTo(P(-100, -100))); // góc ngoài đủ ô vuông
            Assert.Contains(shape.LeftEdge.Concat(shape.RightEdge), p => p.IsEqualTo(P(100, 100)));
        }

        [Theory]
        [InlineData(0, 0, 0, 80)] // đoạn cuối dừng sớm
        [InlineData(0, 0, 0, -90)] // đoạn cuối quá tay
        [InlineData(120, 0, 0, 60)] // cả hai đầu đều hụt
        public void Ends_Within_The_Thickness_Meet_At_A_Corner(double startX, double startY, double endX, double endY)
        {
            List<WallVertex> path = WallPath.CloseLoop(Path((startX, startY), (5000, 0), (5000, 4000), (0, 4000), (endX, endY)), 200, out bool closed);

            Assert.True(closed);
            Assert.Equal(4, path.Count);
            Assert.True(new Vector2(path[0].X, path[0].Y).IsEqualTo(P(0, 0)));
        }

        [Fact]
        public void Loop_Started_In_The_Middle_Of_A_Side_Runs_On_Into_The_First_Segment()
        {
            List<WallVertex> path = WallPath.CloseLoop(
                Path((2000, 0), (5000, 0), (5000, 4000), (0, 4000), (0, 0), (1900, 0)), 200, out bool closed);

            Assert.True(closed);
            Assert.Equal(5, path.Count);
            Assert.Equal(0, path[4].X, 6);
        }

        [Fact]
        public void Real_Openings_And_Straight_Walls_Stay_Open()
        {
            WallPath.CloseLoop(Path((0, 0), (5000, 0), (5000, 4000), (0, 4000), (0, 900)), 200, out bool gap);
            WallPath.CloseLoop(Path((0, 0), (5000, 0), (5000, 4000), (0, 4000), (0, 80)), 0, out bool noJoin); // tắt tự trim giao: chỉ nhận điểm trùng
            WallPath.CloseLoop(Path((0, 0), (5000, 0), (0, 0)), 200, out bool back);
            WallPath.CloseLoop(Path((0, 0), (3000, 0), (5000, 0), (3000, 0), (0, 0)), 200, out bool retraced);
            WallPath.CloseLoop(Path((0, 0), (5000, 0), (5000, 4000), (2000, 60), (0, 60)), 200, out bool beside); // chạy sát song song đoạn đầu, ngược chiều

            Assert.False(gap);
            Assert.False(noJoin);
            Assert.False(back);
            Assert.False(retraced);
            Assert.False(beside);
        }

        [Fact]
        public void Loop_With_An_Arc_Closes_From_Three_Points()
        {
            List<WallVertex> path = WallPath.CloseLoop(new[] { new WallVertex(0, 0), new WallVertex(4000, 0, 1), new WallVertex(0, 0) }, 200, out bool closed);

            Assert.True(closed);
            Assert.Equal(2, path.Count);
            Assert.Equal(1, path[1].Bulge, 9);
        }
    }
}
