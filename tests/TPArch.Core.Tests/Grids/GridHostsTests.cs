using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Cột / dầm / tường gắn lưới (host) + cột xoay theo trục tại nút — G2b.</summary>
    public class GridHostsTests
    {
        private static PlacedGrid Placed(GridSystem system) => new PlacedGrid(system, 0, 0, 0);

        [Fact]
        public void Column_At_Wing_Node_Turns_With_The_Wing()
        {
            GridSystem system = GridTestData.LWing();
            List<GridNode> nodes = ColumnRules.GridNodes(Placed(system));

            GridNode main = nodes.Single(n => n.Name == "2-B");
            Assert.Equal(0, main.Angle, 9); // khối chính: theo trục ngang như v1
            Assert.Equal(GridTestData.Id(system, "B"), main.AxisU);
            Assert.Equal(GridTestData.Id(system, "2"), main.AxisV);

            GridNode wing = nodes.Single(n => n.Name == "E-7");
            Assert.Equal(30, Angles.ToDegrees(wing.Angle), 6); // cánh: theo trục "ngang" của cánh (E, 30°)
            Assert.Equal(GridTestData.Id(system, "E"), wing.AxisU);
            Assert.True(wing.IsGridNode);
        }

        [Fact]
        public void Column_On_Fan_Faces_The_Center()
        {
            GridSystem system = GridTestData.Fan();
            GridLayoutResult layout = GridLayout.Compute(system);
            GridNode node = ColumnRules.GridNodes(Placed(system)).Single(n => n.AxisU == GridTestData.Id(system, "F") && n.AxisV == GridTestData.Id(system, "10"));

            Vector2 center = layout.Axis(GridTestData.Id(system, "F"))!.Curve.Center;
            Vector2 radial = (node.Point - center).Normalized();
            Assert.Equal(0, Math.Abs(Angles.Direction(node.Angle).Dot(radial)), 9); // cạnh B theo cung → cạnh H hướng tâm
        }

        [Fact]
        public void Attach_Stores_Node_Eccentricity_And_Turn()
        {
            GridSystem system = GridTestData.LWing();
            GridNode node = ColumnRules.GridNodes(Placed(system)).Single(n => n.Name == "E-7");
            Vector2 du = node.DirectionU * 110, dv = node.DirectionV * -55;
            Column column = ColumnRules.Create(ColumnRules.Defaults()[0], node.Point + du + dv, node.Angle + (Math.PI / 2), node.Name);

            ColumnRules.Attach(column, node);

            Assert.NotNull(column.Host);
            Assert.Equal(new[] { node.AxisU, node.AxisV }, column.Host!.Node);
            Assert.Equal(110, column.Host.Du, 6);
            Assert.Equal(-55, column.Host.Dv, 6);
            Assert.Equal(Math.PI / 2, column.Host.Turn, 9);
            Assert.Equal(0, column.Center.DistanceTo(GridHosts.Center(column.Host, node.Point, node.DirectionU, node.DirectionV)), 6);

            ColumnRules.Attach(column, new GridNode(new Vector2(1, 1), "cột", 0)); // điểm hút là tâm cột khác, không phải nút
            Assert.Null(column.Host);
        }

        [Fact]
        public void Skewed_Node_Decomposes_Along_Both_Axes()
        {
            GridNodeHost host = GridHosts.ForNode("a", "b", new Vector2(100, 100), new Vector2(1, 0), Angles.Direction(Angles.ToRadians(75)), 0,
                new Vector2(100, 100) + new Vector2(300, 0) + (Angles.Direction(Angles.ToRadians(75)) * 200), 0)!;
            Assert.Equal(300, host.Du, 6);
            Assert.Equal(200, host.Dv, 6);
            Assert.Null(GridHosts.ForNode("a", "b", Vector2.Zero, new Vector2(1, 0), new Vector2(-1, 0), 0, Vector2.Zero, 0)); // song song
        }

        [Fact]
        public void Beam_On_Span_Stores_Axis_And_Nodes_In_Drawing_Direction()
        {
            GridSystem system = GridTestData.Rectangle();
            List<GridSpan> spans = BeamRules.GridSpans(Placed(system));
            GridSpan span = spans.Single(s => s.Name == "A/1-2");
            Assert.NotNull(span.Host);
            Assert.Equal(GridTestData.Id(system, "A"), span.Host!.Axis);

            Beam forward = BeamRules.Create(BeamRules.Defaults()[0], span.Start, span.End, 50, span.Name);
            BeamRules.Attach(forward, BeamRules.SpanBetween(spans, forward.Start, forward.End));
            Assert.Equal(span.Host.From, forward.Host!.From);
            Assert.Equal(50, forward.Host.Offset, 9);

            Beam backward = BeamRules.Create(BeamRules.Defaults()[0], span.End, span.Start, 0, span.Name);
            BeamRules.Attach(backward, BeamRules.SpanBetween(spans, backward.Start, backward.End));
            Assert.Equal(span.Host.To, backward.Host!.From);

            BeamRules.Attach(backward, BeamRules.SpanBetween(spans, new Vector2(-500, -500), span.End));
            Assert.Null(backward.Host);
        }

        [Fact]
        public void Beam_Drawn_Node_To_Node_Across_Bays_Stores_Common_Axis()
        {
            GridSystem system = GridTestData.Rectangle();
            List<GridNode> nodes = ColumnRules.GridNodes(Placed(system));
            GridNode a1 = nodes.Single(n => n.Name == "1-A"), a3 = nodes.Single(n => n.Name == "3-A"), b2 = nodes.Single(n => n.Name == "2-B");
            Beam beam = BeamRules.Create(BeamRules.Defaults()[0], a1.Point, a3.Point, 0, "A/1-3");

            BeamRules.AttachBetween(beam, a1, a3);
            Assert.Equal(GridTestData.Id(system, "A"), beam.Host!.Axis);
            Assert.Contains(GridTestData.Id(system, "1"), beam.Host.From);
            Assert.Contains(GridTestData.Id(system, "3"), beam.Host.To);

            BeamRules.AttachBetween(beam, a1, b2); // chéo: không chung trục
            Assert.Null(beam.Host);
            BeamRules.AttachBetween(beam, a1, null);
            Assert.Null(beam.Host);
        }

        [Fact]
        public void Wall_Piece_Matches_Grid_Span()
        {
            GridSystem system = GridTestData.Rectangle();
            GridLayoutResult layout = GridLayout.Compute(system);
            GridSpanHost host = GridHosts.Match(layout.Spans, new Vector2(3600, 3000), new Vector2(3600, 0), 0, 1)!;

            Assert.Equal(GridTestData.Id(system, "2"), host.Axis);
            Assert.Contains(GridTestData.Id(system, "B"), host.From); // vẽ từ B xuống A: from = nút B-2
            Assert.Contains(GridTestData.Id(system, "A"), host.To);
            Assert.Null(GridHosts.Match(layout.Spans, new Vector2(3600, 0), new Vector2(3600, 6000), 0, 1)); // hai nhịp, không phải một
        }

        [Fact]
        public void Curved_Wall_Piece_Matches_Arc_Span()
        {
            GridSystem system = GridTestData.Fan();
            GridLayoutResult layout = GridLayout.Compute(system);
            LaidOutSpan arc = layout.Spans.First(s => s.Curve.IsArc);

            GridSpanHost host = GridHosts.Match(layout.Spans, arc.Curve.End, arc.Curve.Start, 0, 1, arc.Curve.PointAt(0.5))!; // G5: vẽ ngược chiều cung
            Assert.Equal(arc.AxisId, host.Axis);
            Assert.Equal(new[] { arc.To.A, arc.To.B }, host.From);
            Assert.Null(GridHosts.Match(layout.Spans, arc.Curve.Start, arc.Curve.End, 0, 1)); // không có điểm giữa: chỉ nhịp thẳng
        }

        [Fact]
        public void Host_Fields_Round_Trip_And_Old_Data_Reads_Unattached()
        {
            var column = new Column { Host = new GridNodeHost { Node = new List<string> { "a", "b" }, Du = 50 } };
            Column back = JsonCodec.Deserialize<Column>(JsonCodec.Serialize(column));
            Assert.Equal(new[] { "a", "b" }, back.Host!.Node);
            Assert.Equal(50, back.Host.Du);
            Assert.True(back.Host.IsValid);

            Assert.Null(JsonCodec.Deserialize<Column>("{\"id\":\"c1\",\"x\":1,\"y\":2}").Host);
            Assert.Null(JsonCodec.Deserialize<Beam>("{\"id\":\"b1\"}").Host);
            Wall wall = Wall.CreateNew();
            Assert.DoesNotContain("\"host\"", JsonCodec.Serialize(wall)); // chưa gắn → không ghi trường
            wall.Host = new GridSpanHost { Axis = "x", From = new List<string> { "a", "b" }, To = new List<string> { "a", "c" } };
            Assert.True(JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall)).Host!.IsValid);
        }
    }
}
