using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridBubbleTests
    {
        [Fact]
        public void Sizes_At_1_100_Match_User_Sample()
        {
            Assert.Equal(700, 2 * GridBubble.InnerRadius * 100, 6);
            Assert.Equal(800, 2 * GridBubble.OuterRadius * 100, 6);
            Assert.Equal(350, GridBubble.TextHeight * 100, 6);
            Assert.Equal(500, GridBubble.Reach(100), 6);
            Assert.Equal(0.8, GridBubble.WidthFactor);
            Assert.Equal("Arial", GridBubble.TextStyle);
        }

        [Fact]
        public void Reach_Falls_Back_To_Paper_Size_When_Scale_Is_Not_Positive()
        {
            Assert.Equal(GridBubble.TickRadius, GridBubble.Reach(0), 6);
        }

        [Fact]
        public void Ticks_Run_From_Inner_Ring_To_Tick_Radius_On_Four_Axes()
        {
            List<Segment2> ticks = GridBubble.Ticks();

            Assert.Equal(4, ticks.Count);
            Assert.All(ticks, t => Assert.Equal(GridBubble.InnerRadius, t.Start.Length, 9));
            Assert.All(ticks, t => Assert.Equal(GridBubble.TickRadius, t.End.Length, 9));
            Assert.Contains(ticks, t => t.End.DistanceTo(new Vector2(0, GridBubble.TickRadius)) < 1e-9);
            Assert.Contains(ticks, t => t.End.DistanceTo(new Vector2(-GridBubble.TickRadius, 0)) < 1e-9);
        }

        [Theory]
        [InlineData(1, 0, 0)]
        [InlineData(0, 1, 0)]
        [InlineData(-1, 0, 0)]
        [InlineData(0, -1, 0)]
        [InlineData(1, 1, 45)]
        [InlineData(1, -1, 45)]
        [InlineData(0.8660254, 0.5, 30)]
        [InlineData(0.5, 0.8660254, -30)]
        public void Rotation_Aligns_A_Tick_With_The_Axis_Within_45_Degrees(double x, double y, double expectedDegrees)
        {
            double rotation = GridBubble.Rotation(new Vector2(x, y));

            Assert.Equal(expectedDegrees, rotation * 180 / Math.PI, 4);
        }

        [Fact]
        public void Rotation_Of_Zero_Direction_Is_Zero()
        {
            Assert.Equal(0, GridBubble.Rotation(new Vector2(0, 0)));
        }

        [Fact]
        public void BlockName_Has_Prefix_Not_Mistaken_For_Axis_Block_And_Depends_On_Text_Layer()
        {
            string name = GridBubble.BlockName("A_Text");

            Assert.StartsWith(GridBubble.BlockPrefix, name);
            Assert.False(name.StartsWith(GridAxisObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase));
            Assert.Equal(name, GridBubble.BlockName("A_Text"));
            Assert.NotEqual(name, GridBubble.BlockName("CHU"));
        }

        [Fact]
        public void BimId_Round_Trips_Axis_Id_And_End()
        {
            string axisBimId = GridAxisObjects.BimId("grid1", "axisA");

            string start = GridBubble.BimId(axisBimId, GridAxisObjects.NameTag);
            string end = GridBubble.BimId(axisBimId, "ten_2");

            Assert.True(GridBubble.TryParseBimId(start, out string parsedAxis, out string parsedEnd));
            Assert.Equal(axisBimId, parsedAxis);
            Assert.Equal(GridAxisObjects.NameTag, parsedEnd);
            Assert.True(GridBubble.TryParseBimId(end, out _, out string parsedEnd2));
            Assert.Equal(GridAxisObjects.EndNameTag, parsedEnd2);
            Assert.False(GridBubble.TryParseBimId(axisBimId, out _, out _));
            Assert.False(GridBubble.TryParseBimId(null, out _, out _));
        }

        [Fact]
        public void BubbleRef_Round_Trips_And_Normalizes_End()
        {
            DataEnvelope envelope = GridBubble.Serializer.Wrap(new GridBubbleRef { Grid = "g", Axis = "a", End = "ten_2" });

            Assert.True(GridBubble.IsBubble(envelope));
            Assert.False(GridAxisObjects.IsAxis(envelope));
            GridBubbleRef back = GridBubble.Serializer.Unwrap(envelope);
            Assert.Equal("g", back.Grid);
            Assert.Equal("a", back.Axis);
            Assert.Equal(GridAxisObjects.EndNameTag, back.End);
        }

        [Fact]
        public void Deploy_Bubble_Symbol_Is_Paper_Size_Scaled_By_View_Scale()
        {
            TPArch.Core.Project.DeploySymbol symbol = TPArch.Core.Project.DeploySymbol.GridBubble(new Vector2(10, 20), " A ", 50);

            Assert.Equal(TPArch.Core.Project.DeploySymbolKinds.GridBubble, symbol.Kind);
            Assert.Equal(50, symbol.Scale);
            Assert.Equal(2, symbol.Circles.Count);
            Assert.Equal(4, symbol.Lines.Count);
            Assert.Equal("A", symbol.Value(GridAxisObjects.NameTag));
            (Vector2 min, Vector2 max) = symbol.ScaledBounds();
            Assert.Equal(-GridBubble.TickRadius * 50, min.X, 6);
            Assert.Equal(GridBubble.TickRadius * 50, max.Y, 6);
        }

        [Fact]
        public void AxisRef_Keeps_Bubble_Handles_And_Old_Data_Has_None()
        {
            var data = new GridAxisRef { Grid = "g", Axis = "a" };
            data.Bubbles[GridAxisObjects.NameTag] = 42;

            GridAxisRef back = GridAxisObjects.Serializer.Unwrap(GridAxisObjects.Serializer.Wrap(data));
            GridAxisRef old = GridAxisObjects.Serializer.Unwrap(new DataEnvelope(GridAxisObjects.DataType, 1, "{\"grid\":\"g\",\"axis\":\"a\"}"));

            Assert.Equal(42, back.Bubbles["ten"]);
            Assert.Empty(old.Bubbles);
        }
    }
}
