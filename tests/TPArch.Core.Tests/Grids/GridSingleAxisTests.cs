using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridSingleAxisTests
    {
        [Fact]
        public void First_Axis_Vertical_Gets_Number_Horizontal_Gets_Letter()
        {
            var empty = new GridSystem();
            Assert.Equal("1", GridSingleAxis.Name(empty, new Vector2(0, 0), new Vector2(200, 9000)));
            Assert.Equal("A", GridSingleAxis.Name(empty, new Vector2(0, 0), new Vector2(9000, 300)));
        }

        [Fact]
        public void Axis_Keeps_Clicked_Points_And_Points_Right_Or_Up()
        {
            GridTableResult result = GridSingleAxis.Add(new GridSystem(), new Vector2(1000, 9000), new Vector2(1000, 0));
            Assert.True(result.Ok, string.Join(" ", result.Errors));
            LaidOutAxis axis = new PlacedGrid(result.System, 0, 0, 0).Layout().Axes.Single();
            Assert.Equal("1", axis.Name);
            Assert.True(axis.Curve.Start.DistanceTo(new Vector2(1000, 0)) < 1e-6);
            Assert.True(axis.Curve.End.DistanceTo(new Vector2(1000, 9000)) < 1e-6);

            (Vector2 s, Vector2 e) = GridSingleAxis.Orient(new Vector2(5000, 0), new Vector2(0, 0));
            Assert.Equal(new Vector2(0, 0), s);
            Assert.Equal(new Vector2(5000, 0), e);
        }

        [Fact]
        public void Next_Axes_Continue_The_Name_Of_Parallel_Axes()
        {
            GridSystem system = GridSingleAxis.Add(new GridSystem(), new Vector2(0, 0), new Vector2(0, 9000)).System;
            system = GridSingleAxis.Add(system, new Vector2(4000, 0), new Vector2(4000, 9000)).System;
            system = GridSingleAxis.Add(system, new Vector2(-1000, 500), new Vector2(9000, 500)).System;
            system = GridSingleAxis.Add(system, new Vector2(-1000, 6000), new Vector2(9000, 6000)).System;
            Assert.Equal(new[] { "1", "2", "A", "B" }, system.Axes.Select(a => a.Name).ToArray());
        }

        [Fact]
        public void Parallel_To_Lettered_Axis_Gets_Letter_Even_When_Steep()
        {
            // Lưới xoay: trục chữ gần đứng → trục mới cùng phương vẫn là chữ.
            var system = new GridSystem();
            system.Axes.Add(new GridAxisDef { Name = "A", Line = new List<double> { 0, 0, 100, 9000 } });
            Assert.Equal("B", GridSingleAxis.Name(system, new Vector2(3000, 0), new Vector2(3100, 9000)));
        }

        [Fact]
        public void Host_Is_Grid_Whose_Box_Holds_A_Clicked_Point()
        {
            PlacedGrid near = new PlacedGrid(GridSingleAxis.Add(new GridSystem(), new Vector2(0, 0), new Vector2(0, 9000)).System, 0, 0, 0);
            PlacedGrid far = new PlacedGrid(GridSingleAxis.Add(new GridSystem(), new Vector2(0, 0), new Vector2(0, 9000)).System, 100000, 0, 0);
            var grids = new List<PlacedGrid> { far, near };
            Assert.Equal(1, GridSingleAxis.Host(grids, new Vector2(500, 2000), new Vector2(5000, 2000), 1000));
            Assert.Equal(0, GridSingleAxis.Host(grids, new Vector2(100800, 2000), new Vector2(104000, 2000), 1000));
            Assert.Equal(-1, GridSingleAxis.Host(grids, new Vector2(30000, 0), new Vector2(30000, 5000), 1000));
        }
    }
}
