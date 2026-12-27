using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    /// <summary>STRETCH, tay nắm của dầm và sàn.</summary>
    public sealed class ComponentStretchTests
    {
        [Fact]
        public void Pulling_The_Far_End_Along_The_Beam_Only_Makes_It_Longer()
        {
            (Vector2 start, double turn, double factor) = ComponentStretch.Beam(new Vector2(0, 0), new Vector2(4000, 0), false, true, new Vector2(1000, 0))!.Value;

            Assert.Equal(0, start.X, 6);
            Assert.Equal(0, turn, 9);
            Assert.Equal(1.25, factor, 9);
        }

        [Fact]
        public void Pulling_The_Near_End_Sideways_Turns_The_Beam_Around_The_Far_End()
        {
            (Vector2 start, double turn, double factor) = ComponentStretch.Beam(new Vector2(0, 0), new Vector2(3000, 0), true, false, new Vector2(0, 3000))!.Value;

            Assert.Equal(3000, start.Y, 6);
            Assert.Equal(-Math.PI / 4, turn, 9);
            Assert.Equal(Math.Sqrt(2), factor, 9);
        }

        [Fact]
        public void Both_Ends_Move_As_One_And_A_Collapsed_Beam_Is_Refused()
        {
            (Vector2 start, double turn, double factor) = ComponentStretch.Beam(new Vector2(0, 0), new Vector2(3000, 0), true, true, new Vector2(10, 20))!.Value;

            Assert.Equal(new Vector2(10, 20), start);
            Assert.Equal(0, turn, 9);
            Assert.Equal(1, factor, 9);
            Assert.Null(ComponentStretch.Beam(new Vector2(0, 0), new Vector2(3000, 0), false, true, new Vector2(-3000, 0)));
        }

        [Fact]
        public void Slab_Corners_In_The_Window_Move_And_The_Rest_Stay()
        {
            var outline = new List<BulgePoint>
            {
                new BulgePoint(new Vector2(0, 0), 0), new BulgePoint(new Vector2(4000, 0), 0.2), new BulgePoint(new Vector2(4000, 3000), 0), new BulgePoint(new Vector2(0, 3000), 0),
            };

            List<BulgePoint> after = ComponentStretch.Slab(outline, new[] { 1, 2 }, new Vector2(500, 0));

            Assert.Equal(new double[] { 0, 4500, 4500, 0 }, after.Select(p => p.Point.X));
            Assert.Equal(0.2, after[1].Bulge, 9);
        }

        [Theory]
        [InlineData(new[] { 1, 2 }, new[] { 1 })] // hai góc bên phải → cạnh phải
        [InlineData(new[] { 0, 1 }, new[] { 0 })] // hai góc dưới → cạnh dưới
        [InlineData(new[] { 2 }, new[] { 1, 2 })] // một góc → hai cạnh kề
        [InlineData(new[] { 0, 1, 2 }, new[] { 0, 1 })]
        [InlineData(new[] { 0, 2 }, new int[0])] // hai góc chéo nhau: không rõ cạnh nào
        public void Column_Corners_In_The_Window_Carry_Their_Edges(int[] corners, int[] edges) => Assert.Equal(edges, ComponentStretch.SectionEdges(corners));

        [Fact]
        public void A_Column_Edge_Only_Follows_Across_Itself()
        {
            (Vector2 min, Vector2 max) = ComponentStretch.Section(new Vector2(-100, -100), new Vector2(100, 100), new[] { 1 }, new Vector2(150, 40))!.Value;

            Assert.Equal(new Vector2(-100, -100), min);
            Assert.Equal(new Vector2(250, 100), max);
        }

        [Fact]
        public void A_Column_Corner_Changes_Both_Sizes_And_The_Opposite_Corner_Stays()
        {
            (Vector2 min, Vector2 max) = ComponentStretch.Section(new Vector2(-100, -100), new Vector2(100, 100), ComponentStretch.SectionEdges(new[] { 0 }), new Vector2(-50, -20))!.Value;

            Assert.Equal(new Vector2(-150, -120), min);
            Assert.Equal(new Vector2(100, 100), max);
        }

        [Fact]
        public void A_Column_Cannot_Be_Pulled_Flat_Or_Inside_Out()
        {
            Assert.Null(ComponentStretch.Section(new Vector2(-100, -100), new Vector2(100, 100), new[] { 1 }, new Vector2(-195, 0)));
            Assert.Null(ComponentStretch.Section(new Vector2(-100, -100), new Vector2(100, 100), new[] { 3 }, new Vector2(400, 0)));
            Assert.Null(ComponentStretch.Round(new Vector2(-150, -150), new Vector2(150, 150), 1, new Vector2(-150, 0)));
        }

        [Fact]
        public void A_Free_Pull_Rounds_The_Size_It_Changes_And_Nothing_Else()
        {
            (Vector2 min, Vector2 max) = ComponentStretch.Section(new Vector2(-100, -112.5), new Vector2(100, 112.5), new[] { 3 }, new Vector2(-202.4, 0), 10)!.Value;

            Assert.Equal(new Vector2(-300, -112.5), min); // rộng 402,4 → 400, cạnh phải đứng yên
            Assert.Equal(new Vector2(100, 112.5), max);   // chiều kia 225 không đụng tới

            (Vector2 low, Vector2 high) = ComponentStretch.Round(new Vector2(-150, -150), new Vector2(150, 150), 1, new Vector2(26.3, 0), 10)!.Value;
            Assert.Equal(350, high.X - low.X, 6);
        }

        [Fact]
        public void A_Round_Column_Keeps_Its_Centre_And_Passes_Through_The_New_Point()
        {
            (Vector2 min, Vector2 max) = ComponentStretch.Round(new Vector2(-150, -150), new Vector2(150, 150), 2, new Vector2(0, 50))!.Value;

            Assert.Equal(new Vector2(-200, -200), min);
            Assert.Equal(new Vector2(200, 200), max);
        }
    }
}
