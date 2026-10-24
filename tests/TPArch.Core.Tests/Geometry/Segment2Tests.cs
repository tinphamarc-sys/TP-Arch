using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class Segment2Tests
    {
        private static readonly Segment2 Horizontal = new Segment2(new Vector2(0, 0), new Vector2(3000, 0));

        [Fact]
        public void Offset_Positive_Moves_Left()
        {
            Segment2 shifted = Horizontal.Offset(110);
            Assert.True(shifted.Start.IsEqualTo(new Vector2(0, 110)));
            Assert.True(shifted.End.IsEqualTo(new Vector2(3000, 110)));
        }

        [Fact]
        public void Offset_Negative_Moves_Right()
        {
            Segment2 shifted = Horizontal.Offset(-55);
            Assert.True(shifted.Start.IsEqualTo(new Vector2(0, -55)));
        }

        [Fact]
        public void Offset_Of_Diagonal_Keeps_Length()
        {
            var diagonal = new Segment2(new Vector2(0, 0), new Vector2(2000, 1500));
            Assert.Equal(diagonal.Length, diagonal.Offset(220).Length, 6);
        }

        [Fact]
        public void TryIntersectLines_Finds_Corner_Of_L_Shape()
        {
            var vertical = new Segment2(new Vector2(3000, -1000), new Vector2(3000, 2000));
            bool found = Horizontal.TryIntersectLines(vertical, out Vector2 point, out double tThis, out double tOther);

            Assert.True(found);
            Assert.True(point.IsEqualTo(new Vector2(3000, 0)));
            Assert.Equal(1.0, tThis, 9);
            Assert.Equal(1.0 / 3.0, tOther, 9);
        }

        [Fact]
        public void TryIntersectLines_Extends_Beyond_Segments()
        {
            var farVertical = new Segment2(new Vector2(5000, 100), new Vector2(5000, 900));
            Assert.True(Horizontal.TryIntersectLines(farVertical, out Vector2 point, out double tThis, out _));
            Assert.True(point.IsEqualTo(new Vector2(5000, 0)));
            Assert.True(tThis > 1);
        }

        [Fact]
        public void TryIntersectLines_Returns_False_For_Parallel()
        {
            Assert.False(Horizontal.TryIntersectLines(Horizontal.Offset(220), out _, out _, out _));
        }

        [Fact]
        public void DistanceTo_Clamps_To_Segment_Ends()
        {
            Assert.Equal(500, Horizontal.DistanceTo(new Vector2(1500, 500)), 9);
            Assert.Equal(1000, Horizontal.DistanceTo(new Vector2(-1000, 0)), 9);
        }
    }
}
