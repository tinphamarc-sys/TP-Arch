using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Tests.Grids;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    /// <summary>G5b: dầm cong (bulge), nhịp cung của lưới, khối lượng / vật che / mặt cắt.</summary>
    public class BeamCurveTests
    {
        private const double R = 5000;

        private static BeamType T220x400 => ComponentFixtures.Beams()[1];

        /// <summary>Dầm cong 90° tâm (0, 0) từ (5000, 0) ngược chiều kim tới (0, 5000).</summary>
        private static Beam Quarter(double offset = 0) =>
            BeamRules.Create(T220x400, new Vector2(R, 0), new Vector2(0, R), offset, "C1", Math.Tan(Math.PI / 8));

        [Fact]
        public void Curved_Beam_Has_Arc_Length_And_Middle()
        {
            Beam beam = Quarter();
            Assert.True(beam.IsCurved);
            Assert.Equal(Math.PI / 2 * R, BeamRules.AxisLength(beam), 6);
            Assert.Equal(Math.PI / 2 * R, BeamRules.ClearLength(beam, Array.Empty<IReadOnlyList<Vector2>>()), 6);

            (Vector2 middle, Vector2 direction) = BeamRules.Middle(beam);
            Assert.Equal(R / Math.Sqrt(2), middle.X, 6);
            Assert.Equal(R / Math.Sqrt(2), middle.Y, 6);
            Assert.Equal(-1 / Math.Sqrt(2), direction.X, 6); // tiếp tuyến ngược chiều kim
        }

        [Fact]
        public void Curved_Beam_Outline_Pieces_And_Edges_Follow_The_Arc()
        {
            Beam beam = Quarter();
            List<Vector2> outline = BeamRules.Outline(beam);
            Assert.Equal(Math.PI / 4 * ((5110 * 5110) - (4890 * 4890)) / 1e6, ArcFit.Area(outline) / 1e6, 4);

            int count = BeamRules.ChordCount(beam);
            Assert.True(count > 10);
            Assert.Equal(count, BeamRules.Pieces(beam).Count);
            Assert.All(BeamRules.Pieces(beam), p => Assert.Equal(4, p.Count));

            List<Segment2> edges = BeamRules.Edges(beam);
            Assert.Equal((2 * count) + 2, edges.Count);
            Assert.Equal(5110, edges[0].Start.Length, 6); // mép phải (phía ngoài cung)
            Assert.Equal(220, edges[count].Length, 6);    // nắp cuối hướng tâm
        }

        [Fact]
        public void Offset_Moves_Curved_Axis_Toward_Center()
        {
            Beam beam = Quarter(100); // lệch trái = về phía tâm
            Assert.Equal(Math.PI / 2 * 4900, BeamRules.AxisLength(beam), 6);
            Assert.All(BeamRules.AxisPoints(beam, beam.Offset), p => Assert.Equal(4900, p.Length, 6));
        }

        [Fact]
        public void Column_At_Start_Shortens_Clear_Length()
        {
            Beam beam = Quarter();
            var column = new List<Vector2> { new Vector2(R - 200, -200), new Vector2(R + 200, -200), new Vector2(R + 200, 200), new Vector2(R - 200, 200) };
            double clear = BeamRules.ClearLength(beam, new[] { (IReadOnlyList<Vector2>)column });
            Assert.Equal((Math.PI / 2 * R) - 200, clear, 0);
        }

        [Fact]
        public void Visible_Edges_Hide_Behind_Curved_Beam()
        {
            // Dầm thẳng đâm vào mặt trong dầm cong (giao chữ T): phần nằm trong thân dầm cong bị che.
            Beam curved = Quarter();
            Beam straight = BeamRules.Create(T220x400, new Vector2(0, 0), new Vector2(R / Math.Sqrt(2), R / Math.Sqrt(2)), 0, "B1");
            List<Segment2> visible = BeamRules.VisibleEdges(straight, BeamRules.Pieces(curved));
            Assert.All(visible, s => Assert.True(Math.Max(s.Start.Length, s.End.Length) <= 4890 + 2));
        }

        [Fact]
        public void Grid_Spans_Include_Arc_Spans_With_Bulge()
        {
            GridSystem system = GridTestData.Fan();
            List<GridSpan> spans = BeamRules.GridSpans(new PlacedGrid(system, 0, 0, 0));
            List<GridSpan> arcs = spans.Where(s => Math.Abs(s.Bulge) > 1e-9).ToList();
            Assert.NotEmpty(arcs);

            GridSpan span = arcs[0];
            Beam beam = BeamRules.Create(T220x400, span.Start, span.End, 0, span.Name, span.Bulge);
            BeamRules.Attach(beam, span);
            Assert.NotNull(beam.Host);

            Curve2 curve = GridLayout.Compute(system).Spans.First(s => s.Curve.IsArc && s.Curve.Start.DistanceTo(span.Start) < 1e-6).Curve;
            Assert.Equal(curve.Length, BeamRules.AxisLength(beam), 3);
            Assert.True(curve.DistanceTo(BeamRules.Middle(beam).Point) < 1e-3);
        }

        [Fact]
        public void Bulge_Round_Trips_And_Old_Data_Is_Straight()
        {
            Beam back = JsonCodec.Deserialize<Beam>(JsonCodec.Serialize(Quarter()));
            Assert.Equal(Math.Tan(Math.PI / 8), back.Bulge, 12);

            Beam straight = BeamRules.Create(T220x400, Vector2.Zero, new Vector2(4000, 0), 0, "B1");
            Assert.DoesNotContain("bulge", JsonCodec.Serialize(straight));
            Assert.False(JsonCodec.Deserialize<Beam>(JsonCodec.Serialize(straight)).IsCurved);
        }

        [Fact]
        public void Section_Solid_Of_Curved_Beam_Is_The_Arc_Band()
        {
            SectionSolid solid = SectionSolids.FromBeam(Quarter());
            Assert.Equal(BeamRules.Outline(Quarter()).Count, solid.Footprint.Count);

            // Mặt cắt ngang y = 2000 cắt dầm cong một lần (bề rộng theo phương cắt > 220).
            SectionDrawing drawing = SectionCutter.Build(new Vector2(-1000, 2000), new Vector2(7000, 2000), true, new[] { solid });
            SectionRect cut = Assert.Single(drawing.Cuts);
            Assert.InRange(cut.Width, 220, 300);
        }

        [Fact]
        public void Schedule_Measures_Curved_Beam_By_Arc()
        {
            List<BeamMeasure> measures = ComponentScheduleRules.Beams(new[] { Quarter() }, Array.Empty<Column>(), Array.Empty<Slab>());
            Assert.Equal(Math.PI / 2 * R, Assert.Single(measures).ClearLength, 6);
        }
    }
}
