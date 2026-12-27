using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionShapesTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static List<Vector2> Turned(IEnumerable<Vector2> points, double degrees)
        {
            double a = degrees * Math.PI / 180;
            return points.Select(p => P((p.X * Math.Cos(a)) - (p.Y * Math.Sin(a)) + 700, (p.X * Math.Sin(a)) + (p.Y * Math.Cos(a)) - 300)).ToList();
        }

        private static List<Vector2> Mirrored(IEnumerable<Vector2> points) => points.Select(p => P(-p.X, p.Y)).ToList();

        [Fact]
        public void Rect_KeepsCornerOrder_WhicheverWayItWasDragged()
        {
            List<Vector2> expected = new List<Vector2> { P(0, 0), P(200, 0), P(200, 3000), P(0, 3000) };
            Assert.Equal(expected, SectionShapes.Rect(200, 0, 3000, 0));
            Assert.Equal(expected, SectionShapes.Rect(0, 200, 0, 3000));
        }

        [Theory]
        [InlineData(5000, 120, SolidKinds.Slab)]
        [InlineData(220, 500, SolidKinds.Beam)]
        [InlineData(1200, 400, SolidKinds.Slab)]
        [InlineData(800, 600, SolidKinds.Beam)]
        [InlineData(300, 3300, SolidKinds.Column)]
        public void GuessKind_ReadsPlainCadShapes(double width, double height, string expected) =>
            Assert.Equal(expected, SectionShapes.GuessKind(SectionShapes.Rect(0, width, 0, height)));

        /// <summary>Đầu tường kéo xiên theo bản thang: vữa vẫn áp đúng hai mặt.</summary>
        [Fact]
        public void Layer_FollowsAWallWithASlopedTop()
        {
            var wall = new List<Vector2> { P(0, 0), P(200, 0), P(200, 3000), P(0, 2600) };
            Assert.Equal(new[] { P(200, 0), P(200, 3000), P(215, 3000), P(215, 0) }, SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Right, 15));
            Assert.Equal(new[] { P(0, 2600), P(0, 0), P(-15, 0), P(-15, 2600) }, SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Left, 15));
            wall.Add(P(-100, 1200));
            Assert.Null(SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Left, 15));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Band_LiesUnderTheClickedLine_FromEitherSide(bool rightToLeft)
        {
            var path = new List<Vector2> { P(0, 3300), P(5000, 3300) };
            if (rightToLeft)
            {
                path.Reverse();
            }

            Assert.Equal(new[] { P(0, 3300), P(5000, 3300), P(5000, 3180), P(0, 3180) }, SectionShapes.Band(path, 120));
        }

        [Fact]
        public void Band_CanLieOnTopOfTheClickedLine()
        {
            Assert.Equal(new[] { P(0, 120), P(5000, 120), P(5000, 0), P(0, 0) }, SectionShapes.Band(new[] { P(0, 0), P(5000, 0) }, 120, onTop: false));
        }

        [Fact]
        public void Band_NeedsTwoPointsAndAThickness()
        {
            Assert.Null(SectionShapes.Band(new[] { P(0, 0) }, 120));
            Assert.Null(SectionShapes.Band(new[] { P(0, 0), P(0, 0) }, 120));
            Assert.Null(SectionShapes.Band(new[] { P(0, 0), P(100, 0) }, 0));
        }

        [Fact]
        public void Band_WithAStep_KeepsThicknessInTheRiser()
        {
            // Sàn vệ sinh hạ 50: mặt dưới hạ theo, thành đứng cũng dày 120.
            List<Vector2> band = SectionShapes.Band(new[] { P(0, 0), P(3000, 0), P(3000, -50), P(5000, -50) }, 120)!;
            Assert.Equal(new[] { P(0, 0), P(3000, 0), P(3000, -50), P(5000, -50), P(5000, -170), P(2880, -170), P(2880, -120), P(0, -120) }, band);
        }

        [Fact]
        public void Band_WithANarrowCurb_KeepsAFlatUnderside()
        {
            // Gờ 100 cao 200 ở giữa sàn: mặt dưới chạy thẳng, không tự cắt.
            List<Vector2> band = SectionShapes.Band(new[] { P(0, 0), P(1000, 0), P(1000, 200), P(1100, 200), P(1100, 0), P(3000, 0) }, 120)!;
            Assert.Equal(-120, band.Min(p => p.Y), 6);
            Assert.Equal(8, band.Count);
            Assert.Equal(new[] { P(3000, -120), P(0, -120) }, band.Skip(6));
        }

        [Fact]
        public void Measure_ReadsARotatedRectangle()
        {
            SectionMeasure m = SectionShapes.Measure(SolidKinds.Beam, Turned(SectionShapes.Rect(0, 200, 0, 400), 33));
            Assert.True(m.IsRect);
            Assert.Equal(200, m.Width, 6);
            Assert.Equal(400, m.Height, 6);
            Assert.False(m.IsFree);
        }

        [Fact]
        public void Measure_ReadsABand_AfterRotateAndMirror()
        {
            List<Vector2> band = SectionShapes.Band(new[] { P(0, 0), P(3000, 0), P(3000, -50), P(5000, -50) }, 120)!;
            foreach (List<Vector2> shape in new[] { band, Turned(band, 90), Mirrored(band), Turned(Mirrored(band), 20) })
            {
                SectionMeasure m = SectionShapes.Measure(SolidKinds.Slab, shape);
                Assert.True(m.IsBand);
                Assert.Equal(120, m.Thickness, 6);
                Assert.Equal(4, m.TopCount);
                Assert.Equal(5050, m.Length, 6);
            }
        }

        /// <summary>Nét kín người dùng tự vẽ (N Từ nét): bắt đầu từ góc nào, đi chiều nào, thừa đỉnh giữa cạnh cũng nhận đúng trái / phải, trên / dưới.</summary>
        [Fact]
        public void Arrange_ReadsAnyRectangle_AsBottomLeftFirst()
        {
            List<Vector2> expected = SectionShapes.Rect(0, 200, 0, 3000);
            for (int start = 0; start < 4; start++)
            {
                List<Vector2> turned = Enumerable.Range(0, 4).Select(i => expected[(start + i) % 4]).ToList();
                Assert.Equal(expected, SectionShapes.Arrange(SolidKinds.Wall, turned));
                turned.Reverse();
                Assert.Equal(expected, SectionShapes.Arrange(SolidKinds.Wall, turned));
            }

            Assert.Equal(expected, SectionShapes.Arrange(SolidKinds.Column, new[] { P(200, 3000), P(200, 1200), P(200, 0), P(0, 0), P(0, 3000), P(100, 3000) }));
            List<Vector2> sloped = new List<Vector2> { P(0, 0), P(200, 0), P(200, 3000), P(0, 2600) };
            Assert.Equal(sloped, SectionShapes.Arrange(SolidKinds.Wall, new[] { sloped[2], sloped[1], sloped[0], sloped[3] }));
        }

        [Fact]
        public void Arrange_ReadsASlab_WithItsTopFirst()
        {
            List<Vector2> flat = SectionShapes.Band(new[] { P(0, 0), P(5000, 0) }, 120)!;
            List<Vector2> stepped = SectionShapes.Band(new[] { P(0, 0), P(3000, 0), P(3000, -50), P(5000, -50) }, 120)!;
            foreach (List<Vector2> slab in new[] { flat, stepped })
            {
                int n = slab.Count;
                for (int start = 0; start < n; start++)
                {
                    List<Vector2> turned = Enumerable.Range(0, n).Select(i => slab[(start + i) % n]).ToList();
                    Assert.Equal(slab, SectionShapes.Arrange(SolidKinds.Slab, turned));
                    turned.Reverse();
                    Assert.Equal(slab, SectionShapes.Arrange(SolidKinds.Slab, turned));
                }
            }
        }

        [Fact]
        public void Arrange_KeepsFreeShapes()
        {
            var free = new List<Vector2> { P(0, 0), P(1000, 0), P(1000, 400), P(600, 700), P(0, 400) };
            Assert.Equal(free, SectionShapes.Arrange(SolidKinds.Slab, free));
            Assert.Equal(free, SectionShapes.Arrange(SolidKinds.Beam, free));
            Assert.Empty(SectionShapes.Arrange(SolidKinds.Beam, Array.Empty<Vector2>()));
        }

        [Fact]
        public void Measure_AStretchedShapeIsFree()
        {
            var shape = new List<Vector2> { P(0, 0), P(200, 0), P(260, 3000), P(0, 3000) };
            Assert.True(SectionShapes.Measure(SolidKinds.Wall, shape).IsFree);
            Assert.True(SectionShapes.Measure(SolidKinds.Slab, new[] { P(0, 0), P(5000, 0), P(5000, -300), P(0, -120) }).IsFree);
            Assert.True(SectionShapes.Measure(SolidKinds.Slab, Array.Empty<Vector2>()).IsFree);
        }

        [Fact]
        public void ResizeRect_KeepsTheEdgeOfTheAlignment()
        {
            List<Vector2> rect = SectionShapes.Rect(0, 200, 0, 3000);
            Assert.Equal(SectionShapes.Rect(-50, 250, 0, 3000), SectionShapes.ResizeRect(rect, 300, null, 0, false));
            Assert.Equal(SectionShapes.Rect(0, 300, 0, 3000), SectionShapes.ResizeRect(rect, 300, null, -1, false));
            Assert.Equal(SectionShapes.Rect(-100, 200, 0, 3000), SectionShapes.ResizeRect(rect, 300, null, 1, false));
            Assert.Equal(SectionShapes.Rect(0, 200, 0, 2800), SectionShapes.ResizeRect(rect, null, 2800, 0, false));
            Assert.Equal(SectionShapes.Rect(0, 200, 200, 3000), SectionShapes.ResizeRect(rect, null, 2800, 0, true));
        }

        [Fact]
        public void ResizeRect_FollowsTheRotation()
        {
            List<Vector2> rect = Turned(SectionShapes.Rect(0, 200, 0, 400), 30);
            Assert.True(SectionShapes.Same(Turned(SectionShapes.Rect(0, 200, -100, 400), 30), SectionShapes.ResizeRect(rect, null, 500, 0, true)));
        }

        [Fact]
        public void ResizeBand_KeepsTheTop()
        {
            List<Vector2> band = SectionShapes.Band(new[] { P(0, 0), P(5000, 0) }, 120)!;
            Assert.Equal(new[] { P(0, 0), P(5000, 0), P(5000, -150), P(0, -150) }, SectionShapes.ResizeBand(band, 150));
            Assert.True(SectionShapes.Same(Mirrored(SectionShapes.ResizeBand(band, 150)!), SectionShapes.ResizeBand(Mirrored(band), 150)));
            Assert.Null(SectionShapes.ResizeBand(SectionShapes.Rect(0, 100, 0, 200), -5));
        }

        [Fact]
        public void Layer_LiesOutsideEachSide()
        {
            List<Vector2> wall = SectionShapes.Rect(0, 200, 0, 3000);
            Assert.True(SameBox(SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Left, 15)!, -15, 0, 0, 3000));
            Assert.True(SameBox(SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Right, 15)!, 200, 0, 215, 3000));
            Assert.True(SameBox(SectionShapes.Layer(SolidKinds.Beam, wall, SectionSides.Bottom, 15)!, 0, -15, 200, 0));
            List<Vector2> slab = SectionShapes.Band(new[] { P(0, 0), P(5000, 0) }, 120)!;
            Assert.True(SameBox(SectionShapes.Layer(SolidKinds.Slab, slab, SectionSides.Top, 50)!, 0, 0, 5000, 50));
            Assert.True(SameBox(SectionShapes.Layer(SolidKinds.Slab, slab, SectionSides.Bottom, 15)!, 0, -135, 5000, -120));
        }

        [Fact]
        public void Layer_StaysOutside_WhenTheShapeIsMirrored()
        {
            List<Vector2> wall = Mirrored(SectionShapes.Rect(0, 200, 0, 3000));
            List<Vector2> left = SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Left, 15)!;
            Assert.Equal(15, left.Max(p => p.X), 6); // mặt "trái" đi theo hình sang bên phải
            Assert.Equal(0, left.Min(p => p.X), 6);
        }

        [Fact]
        public void AttachedLayer_KnowsMovedOrEditedLayers()
        {
            List<Vector2> wall = SectionShapes.Rect(0, 200, 0, 3000), layer = SectionShapes.Layer(SolidKinds.Wall, wall, SectionSides.Left, 15)!;
            Assert.Equal(15, SectionShapes.AttachedLayer(SolidKinds.Wall, wall, SectionSides.Left, layer)!.Thickness, 6);
            Assert.Equal(15, SectionShapes.AttachedLayer(SolidKinds.Wall, Turned(wall, 12), SectionSides.Left, Turned(layer, 12))!.Thickness, 3);
            Assert.Null(SectionShapes.AttachedLayer(SolidKinds.Wall, wall, SectionSides.Left, layer.Select(p => P(p.X - 20, p.Y)).ToList()));
            Assert.Null(SectionShapes.AttachedLayer(SolidKinds.Wall, wall, SectionSides.Left, new List<Vector2>(layer) { [2] = P(-15, 2500) }));
        }

        /// <summary>Biên hatch sau MIRROR, hoặc do AutoCAD ghi lại: vẫn bốn góc đó, khác đỉnh đầu và chiều đi.</summary>
        [Fact]
        public void SameCorners_IgnoresStartAndDirection()
        {
            List<Vector2> ring = SectionShapes.Rect(0, 2765, 3240, 3500);
            Assert.True(SectionShapes.SameCorners(ring, ring.Skip(2).Concat(ring.Take(2)).Reverse().ToList()));
            Assert.True(SectionShapes.SameCorners(ring, ring.Select(p => P(p.X + 0.2, p.Y)).ToList(), 0.5));
            Assert.False(SectionShapes.SameCorners(ring, ring.Select(p => P(p.X + 5, p.Y)).ToList()));
            Assert.False(SectionShapes.SameCorners(ring, ring.Take(3).ToList()));
            Assert.False(SectionShapes.SameCorners(ring, null));
        }

        private static bool SameBox(IReadOnlyList<Vector2> points, double x0, double y0, double x1, double y1) =>
            points.Count == 4 && Math.Abs(points.Min(p => p.X) - x0) < 1e-6 && Math.Abs(points.Min(p => p.Y) - y0) < 1e-6
            && Math.Abs(points.Max(p => p.X) - x1) < 1e-6 && Math.Abs(points.Max(p => p.Y) - y1) < 1e-6;

        [Fact]
        public void Motion_IsFound_WhateverTheUserDidToTheWholeShape()
        {
            var was = new[] { new Vector2(0, 0), new Vector2(3000, 0), new Vector2(3000, 10), new Vector2(500, 10), new Vector2(500, 40), new Vector2(0, 40) };
            var dot = new Vector2(700, 90);
            double c = Math.Cos(0.3), s = Math.Sin(0.3);
            foreach (Func<Vector2, Vector2> move in new Func<Vector2, Vector2>[]
            {
                p => p + new Vector2(100, -250),
                p => new Vector2((p.X * c) - (p.Y * s) + 9000, (p.X * s) + (p.Y * c)),
                p => new Vector2(5000 - p.X, p.Y),
                p => p * 2.5,
                p => new Vector2(-p.Y, -p.X) * 0.5,
            })
            {
                Func<Vector2, Vector2>? found = SectionShapes.Motion(was, was.Select(move).ToList());
                Assert.NotNull(found);
                Assert.True(found!(dot).DistanceTo(move(dot)) < 1e-6);
            }

            Assert.Null(SectionShapes.Motion(was, was.Select(p => p.X > 1000 ? p + new Vector2(300, 0) : p).ToList())); // kéo giãn: đổi dáng
            Assert.Null(SectionShapes.Motion(was, was.Skip(1).ToList()));
            Assert.Null(SectionShapes.Motion(null, was));
        }

        /// <summary>STRETCH quét cả nét bao lẫn nét phụ thì nét phụ vẫn là của tool; người dùng kéo riêng nó thì thôi.</summary>
        [Fact]
        public void WentAlong_TellsAStretchOfBoth_FromAPieceDraggedAway()
        {
            List<Vector2> was = SectionShapes.Rect(0, 3000, 0, 10), piece = SectionShapes.Rect(2400, 3000, 40, 300);
            List<Vector2> By(List<Vector2> ring, Func<Vector2, bool> inside, Vector2 by) => ring.Select(p => inside(p) ? p + by : p).ToList();
            List<Vector2> now = By(was, p => p.X > 2500, new Vector2(-300, 0));
            Assert.True(SectionShapes.WentAlong(was, now, piece, By(piece, p => p.X > 2500, new Vector2(-300, 0))));  // đỉnh trong khung chọn dời theo
            Assert.True(SectionShapes.WentAlong(was, now, piece, By(piece, _ => true, new Vector2(-300, 0))));        // AutoCAD dời nguyên mảng hatch
            Assert.True(SectionShapes.WentAlong(was, now, piece, piece));
            Assert.False(SectionShapes.WentAlong(was, now, piece, By(piece, _ => true, new Vector2(-300, 50))));
            Assert.False(SectionShapes.WentAlong(was, was, piece, By(piece, _ => true, new Vector2(-300, 0))));       // nét bao đứng yên: người dùng kéo riêng
            Assert.False(SectionShapes.WentAlong(was, now, piece, piece.Take(3).ToList()));

            // Xoay cả cụm.
            Vector2 Turn(Vector2 p) => new Vector2(-p.Y, p.X);
            Assert.True(SectionShapes.WentAlong(was, was.Select(Turn).ToList(), piece, piece.Select(Turn).ToList()));
        }
    }
}
