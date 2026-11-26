using System;
using System.Collections.Generic;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridStackingTests
    {
        private static PlacedGrid At(double x, double y, double angle = 0, double scale = 0) =>
            new PlacedGrid(GridTestData.Rectangle(), x, y, angle) { Scale = scale };

        [Fact]
        public void Same_Origin_Angle_And_Scale_Is_Same_Place()
        {
            Assert.True(GridStacking.SamePlace(At(-4500, 13700), At(-4500.4, 13700)));
            Assert.True(GridStacking.SamePlace(At(0, 0, 0), At(0, 0, 2 * Math.PI)));
            Assert.False(GridStacking.SamePlace(At(0, 0), At(30000, 0)));
            Assert.False(GridStacking.SamePlace(At(0, 0, 0), At(0, 0, Math.PI / 2)));
            Assert.False(GridStacking.SamePlace(At(0, 0, 0, 100), At(0, 0, 0, 50)));
        }

        [Fact]
        public void Clusters_Group_Only_Stacked_Placements()
        {
            var placed = new List<PlacedGrid> { At(0, 0), At(30000, 0), At(0, 0), At(0, 0), At(30000, 0), At(60000, 0) };

            List<List<int>> clusters = GridStacking.Clusters(placed);

            Assert.Equal(2, clusters.Count);
            Assert.Equal(new[] { 0, 2, 3 }, clusters[0]);
            Assert.Equal(new[] { 1, 4 }, clusters[1]);
            Assert.True(GridStacking.AnyAt(placed, At(60000, 0)));
            Assert.False(GridStacking.AnyAt(placed, At(90000, 0)));
        }

        [Fact]
        public void Keeper_Prefers_Plan_Then_Other_References_Then_Oldest()
        {
            var handles = new List<long> { 0x50, 0x20, 0x90 };

            Assert.Equal(2, GridStacking.Keeper(handles, new HashSet<long> { 0x90 }, new HashSet<long> { 0x20 }));
            Assert.Equal(1, GridStacking.Keeper(handles, new HashSet<long>(), new HashSet<long> { 0x20, 0x50 }));
            Assert.Equal(1, GridStacking.Keeper(handles, new HashSet<long>(), new HashSet<long>()));
        }
    }
}
