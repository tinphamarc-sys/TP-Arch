using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Chuỗi dim theo nhóm song song (dim xiên, G2).</summary>
    public class GridDimsTests
    {
        [Fact]
        public void Rectangle_Has_One_Chain_Per_Group_Below_And_Left()
        {
            GridSystem system = GridTestData.Rectangle();
            List<GridDimChain> chains = GridDims.Chains(system, GridLayout.Compute(system), 500);

            Assert.Equal(2, chains.Count);
            GridDimChain vertical = chains[0];
            Assert.Equal(5, vertical.Points.Count);
            Assert.All(vertical.Points, p => Assert.Equal(-1000, p.Y, 6)); // đầu dưới thò 1500, lùi vào 500
            Assert.Equal(new[] { 0.0, 3600, 7200, 10800, 14400 }, vertical.Points.Select(p => System.Math.Round(p.X, 6)));
            Assert.Equal(1, vertical.DimDirection.X, 9);
            Assert.All(chains[1].Points, p => Assert.Equal(-1000, p.X, 6));
        }

        [Fact]
        public void Oblique_Group_Dims_Perpendicular_To_Its_Axes()
        {
            GridSystem system = GridTestData.LWing();
            GridDimChain wing = GridDims.Chains(system, GridLayout.Compute(system), 0).Single(c => c.GroupId == "wv");

            Assert.Equal(3, wing.Points.Count);
            Assert.Equal(0, wing.DimDirection.Dot(wing.AxisDirection), 9);
            Assert.Equal(4200, wing.Points[0].DistanceTo(wing.Points[1]), 6);
            Assert.Equal(8400, wing.Points[0].DistanceTo(wing.Points[2]), 6);
            Assert.DoesNotContain(GridDims.Chains(GridTestData.Fan(), GridLayout.Compute(GridTestData.Fan()), 0), c => c.GroupId == "fan");
        }
    }
}
