using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    /// <summary>Nét đứt cho hình xem trước tạm.</summary>
    public class DashesTests
    {
        [Fact]
        public void Straight_Line_Alternates_Dash_And_Gap()
        {
            List<Segment2> dashes = Dashes.Split(new[] { new Vector2(0, 0), new Vector2(100, 0) }, false, 10, 5);

            Assert.Equal(7, dashes.Count); // 0–10, 15–25, … 90–100
            Assert.Equal(15, dashes[1].Start.X, 6);
            Assert.Equal(100, dashes.Last().End.X, 6);
        }

        [Fact]
        public void Pattern_Continues_Around_Corner_And_Closes()
        {
            var square = new[] { new Vector2(0, 0), new Vector2(12, 0), new Vector2(12, 12), new Vector2(0, 12) };
            List<Segment2> dashes = Dashes.Split(square, true, 10, 5);

            Assert.Equal(12, dashes[1].Start.X, 6);            // nét thứ hai bắt đầu sau khe 5: 2 trên cạnh 1 + 3 trên cạnh 2
            Assert.Equal(3, dashes[1].Start.Y, 6);
            Assert.True(dashes.Sum(d => d.Length) <= 48 * 10.0 / 15 + 10);
        }

        [Fact]
        public void Too_Many_Dashes_Are_Coarsened()
        {
            List<Segment2> dashes = Dashes.Split(new[] { new Vector2(0, 0), new Vector2(1e6, 0) }, false, 1, 1);

            Assert.InRange(dashes.Count, 1, Dashes.MaxDashes + 1);
        }
    }
}
