using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Đọc nét trục trên màn hình so với hình đã ghi: dời / xoay / lật / phóng, kéo đầu, gãy khúc, cung.</summary>
    public class GridAxisLineTests
    {
        private static List<BulgePoint> Points(params double[] values)
        {
            var result = new List<BulgePoint>();
            for (int i = 0; i + 2 < values.Length; i += 3)
            {
                result.Add(new BulgePoint(new Vector2(values[i], values[i + 1]), values[i + 2]));
            }

            return result;
        }

        private static readonly List<BulgePoint> Drawn = Points(0, 0, 0, 0, 9000, 0);

        [Fact]
        public void Unchanged_Line_Has_Pairs_But_No_Map()
        {
            GridAxisLine line = GridAxisLine.Read(Drawn, false, Points(0.2, 0, 0, 0, 9000.3, 0), false)!;
            Assert.False(line.Changed);
            Assert.Null(line.Map);
            Assert.Equal(2, line.Pairs!.Count);
        }

        [Fact]
        public void Move_Rotate_And_Scale_Are_Read_As_One_Map()
        {
            Assert.True(GridAxisLine.Read(Drawn, false, Points(500, 700, 0, 500, 9700, 0), false)!.Rigid);
            Assert.True(GridAxisLine.Read(Drawn, false, Points(0, 0, 0, 9000, 0, 0), false)!.Rigid);
            GridAxisLine bigger = GridAxisLine.Read(Drawn, false, Points(0, 0, 0, 0, 13500, 0), false)!;
            Assert.False(bigger.Rigid);
            Assert.Equal(1.5, bigger.Map!.Factor, 9);
        }

        [Fact]
        public void Bent_Line_Has_Ends_Only()
        {
            GridAxisLine bent = GridAxisLine.Read(Drawn, false, Points(0, 0, 0, 0, 5000, 0, 800, 9000, 0), false)!;
            Assert.True(bent.Changed);
            Assert.Null(bent.Pairs);
            Assert.Null(bent.Now);
            Assert.Null(bent.Map);
            Assert.Equal(800, bent.End.X, 6);
            Assert.Null(GridAxisLine.Read(new List<BulgePoint>(), false, Drawn, false));
        }

        [Fact]
        public void Mirrored_Arc_Is_Not_A_Rotated_Arc()
        {
            List<BulgePoint> arc = Points(0, 0, 0.5, 6000, 0, 0);
            GridAxisLine flipped = GridAxisLine.Read(arc, false, Points(0, 0, -0.5, 6000, 0, 0), false)!; // MIRROR qua chính dây cung
            Assert.True(flipped.Changed);
            Assert.True(flipped.Map!.Mirrored);
            Assert.True(flipped.Now!.IsArc);

            GridAxisLine flat = GridAxisLine.Read(arc, false, Points(0, 0, 0.3, 6000, 0, 0), false)!; // kéo grip giữa cung
            Assert.True(flat.Changed);
            Assert.Null(flat.Map);
            Assert.NotNull(flat.Now);
        }

        [Fact]
        public void Trailing_Bulge_Of_An_Open_Line_Means_Nothing()
        {
            Assert.False(GridAxisLine.Read(Drawn, false, Points(0, 0, 0, 0, 9000, 0.7), false)!.Changed);
        }

        [Fact]
        public void Full_Circle_Survives()
        {
            Curve2 circle = Curve2.Arc(new Vector2(100, 200), 3000, 0, 2 * Math.PI);
            List<BulgePoint> drawn = GridAxisPolyline.Of(circle, out bool closed);
            Assert.True(closed);
            var moved = new List<BulgePoint>();
            foreach (BulgePoint p in drawn)
            {
                moved.Add(new BulgePoint(p.Point + new Vector2(1000, 0), p.Bulge));
            }

            GridAxisLine line = GridAxisLine.Read(drawn, true, moved, true)!;
            Assert.True(line.Rigid);
            Assert.Equal(1100, line.Now!.Center.X, 6);
            Assert.Equal(3000, line.Now.Radius, 6);
            Curve2 through = GridAxisLine.Through(circle, p => p * 2)!;
            Assert.Equal(6000, through.Radius, 6);
        }

        [Fact]
        public void Same_Ignores_Direction()
        {
            Curve2 a = Curve2.Line(new Vector2(0, 0), new Vector2(0, 9000)), b = Curve2.Line(new Vector2(0, 9000), new Vector2(0, 0));
            Assert.True(GridAxisLine.Same(a, b));
            Assert.False(GridAxisLine.Same(a, Curve2.Line(new Vector2(0, 0), new Vector2(0, 9001))));
            Assert.False(GridAxisLine.Same(a, Curve2.Arc(new Vector2(0, 4500), 4500, 0, Math.PI)));
        }

        [Fact]
        public void Bad_Arguments_Are_Reported()
        {
            Assert.Throws<ArgumentNullException>(() => GridAxisLine.Of(null!, p => p));
            Assert.Throws<ArgumentNullException>(() => GridAxisLine.Of(Curve2.Line(Vector2.Zero, new Vector2(1, 0)), null!));
            Assert.Null(GridAxisLine.Through(Curve2.Line(Vector2.Zero, new Vector2(1000, 0)), p => Vector2.Zero));
        }
    }
}
