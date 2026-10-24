using System;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class Vector2Tests
    {
        [Fact]
        public void Length_Of_3_4_Is_5()
        {
            Assert.Equal(5.0, new Vector2(3, 4).Length, 9);
        }

        [Fact]
        public void Normalized_Has_Unit_Length()
        {
            Vector2 v = new Vector2(1200, -350).Normalized();
            Assert.Equal(1.0, v.Length, 9);
        }

        [Fact]
        public void Normalized_Zero_Vector_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => Vector2.Zero.Normalized());
        }

        [Fact]
        public void PerpendicularLeft_Rotates_Plus_90_Degrees()
        {
            Vector2 left = Vector2.UnitX.PerpendicularLeft();
            Assert.True(left.IsEqualTo(Vector2.UnitY));
        }

        [Fact]
        public void Cross_Is_Positive_When_Other_Is_On_The_Left()
        {
            Assert.True(Vector2.UnitX.Cross(Vector2.UnitY) > 0);
            Assert.True(Vector2.UnitX.Cross(-Vector2.UnitY) < 0);
        }

        [Fact]
        public void IsEqualTo_Uses_Tolerance()
        {
            var a = new Vector2(1000, 1000);
            var b = new Vector2(1000.00001, 1000);
            Assert.True(a.IsEqualTo(b));
            Assert.False(a.IsEqualTo(new Vector2(1000.1, 1000)));
        }

        [Fact]
        public void ToString_Is_Culture_Invariant()
        {
            Assert.Equal("(1200.5, -3)", new Vector2(1200.5, -3).ToString());
        }
    }
}
