using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class PlanarMapTests
    {
        private static readonly Vector2[] Corners = { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2500), new Vector2(700, 6000) };

        private static List<(Vector2, Vector2)> Pairs(Func<Vector2, Vector2> map) => Corners.Select(p => (p, map(p))).ToList();

        [Theory]
        [InlineData(0, 1, false)]
        [InlineData(30, 1, false)]
        [InlineData(-120, 1.5, false)]
        [InlineData(0, 1, true)]
        [InlineData(75, 1, true)]
        [InlineData(180, 0.4, true)]
        public void Fit_Finds_The_Map_Back(double degrees, double factor, bool mirrored)
        {
            var map = new PlanarMap(new Vector2(100, 50), new Vector2(-3000, 900), degrees * Math.PI / 180, factor, mirrored);
            PlanarMap? found = PlanarMap.Fit(Pairs(map.Apply), 0.5);
            Assert.NotNull(found);
            Assert.Equal(mirrored, found!.Mirrored);
            Assert.Equal(factor, found.Factor, 6);
            foreach (Vector2 p in Corners.Concat(new[] { new Vector2(-9000, 12345) }))
            {
                Assert.True(found.Apply(p).DistanceTo(map.Apply(p)) < 0.001);
            }
        }

        [Fact]
        public void Fit_Refuses_What_Is_Not_One_Map()
        {
            List<(Vector2 From, Vector2 To)> pairs = Pairs(p => new Vector2(p.X + 600, p.Y));
            pairs[2] = (pairs[2].From, pairs[2].From); // một điểm đứng yên
            Assert.Null(PlanarMap.Fit(pairs, 0.5));
            Assert.Null(PlanarMap.Fit(pairs.Take(1).ToList(), 0.5));
            Assert.Null(PlanarMap.Fit(new List<(Vector2, Vector2)> { (Corners[0], Corners[1]), (Corners[0], Corners[1]) }, 0.5));
        }

        [Fact]
        public void Points_On_One_Line_Prefer_Not_Mirrored()
        {
            var pairs = new List<(Vector2, Vector2)> { (new Vector2(0, 0), new Vector2(0, 500)), (new Vector2(3000, 0), new Vector2(3000, 500)) };
            PlanarMap map = PlanarMap.Fit(pairs, 0.5)!;
            Assert.False(map.Mirrored);
            Assert.True(map.IsRigid());
            Assert.True(map.Apply(new Vector2(1000, 200)).DistanceTo(new Vector2(1000, 700)) < 1e-6);
        }

        [Fact]
        public void Angle_Follows_Turn_And_Mirror()
        {
            var turned = new PlanarMap(Vector2.Zero, Vector2.Zero, 0.3);
            Assert.Equal(0.8, turned.Angle(0.5), 9);
            var mirrored = new PlanarMap(Vector2.Zero, Vector2.Zero, 0.3, 1, true);
            Assert.Equal(-0.2, mirrored.Angle(0.5), 9);
            Vector2 d = mirrored.Apply(Angles.Direction(0.5));
            Assert.Equal(-0.2, d.Angle, 9);
        }
    }
}
