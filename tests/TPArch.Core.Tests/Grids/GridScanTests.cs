using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridScanTests
    {
        [Fact]
        public void Layers_Match_Ignoring_Case_Empty_List_Takes_All()
        {
            Assert.True(GridScan.Accepts(new[] { "XREF|A-GRID" }, "xref|a-grid"));
            Assert.False(GridScan.Accepts(new[] { "A-GRID" }, "A-WALL"));
            Assert.True(GridScan.Accepts(Array.Empty<string>(), "A-WALL"));
        }

        [Fact]
        public void Small_Full_Circles_Are_Bubbles_Arcs_Are_Not()
        {
            Assert.True(GridScan.IsBubble(Curve2.Arc(new Vector2(0, 0), 400, 0, 2 * Math.PI)));
            Assert.False(GridScan.IsBubble(Curve2.Arc(new Vector2(0, 0), 400, 0, Math.PI)));
            Assert.False(GridScan.IsBubble(Curve2.Arc(new Vector2(0, 0), 12000, 0, 2 * Math.PI)));
            Assert.False(GridScan.IsBubble(Curve2.Line(new Vector2(0, 0), new Vector2(0, 900))));
        }

        [Fact]
        public void Nested_Curve_Counts_When_Part_Of_It_Is_In_The_Window()
        {
            var window = new List<IReadOnlyList<Vector2>> { GridScan.Region(new[] { new Vector2(10000, 0), new Vector2(0, 8000) }) };
            Assert.True(GridScan.InRegions(Curve2.Line(new Vector2(5000, -3000), new Vector2(5000, 20000)), window)); // trục dài cắt qua khung
            Assert.True(GridScan.InRegions(Curve2.Line(new Vector2(2000, 2000), new Vector2(3000, 2000)), window));   // nằm trong
            Assert.False(GridScan.InRegions(Curve2.Line(new Vector2(30000, 0), new Vector2(30000, 9000)), window));  // tầng khác của xref
            Assert.True(GridScan.InRegions(Curve2.Line(new Vector2(30000, 0), new Vector2(30000, 9000)), null));      // bấm chọn cả bản chèn
        }
    }
}
