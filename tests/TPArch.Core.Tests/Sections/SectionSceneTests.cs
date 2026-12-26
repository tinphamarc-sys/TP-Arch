using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionSceneTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        [Fact]
        public void ClosedShape_KnowsItsTopAndUnderside_WhicheverWayItWasDrawn()
        {
            foreach (bool clockwise in new[] { false, true })
            {
                var points = SectionShapes.Rect(0, 5000, 3180, 3300);
                if (clockwise)
                {
                    points.Reverse();
                }

                var scene = new SectionScene();
                scene.AddShape(points, true, SolidKinds.Slab);
                Assert.Equal(3180, scene.Up(1000, 0, 0, 9000, e => e.Facing < 0)!.Value.At);
                Assert.Equal(3300, scene.Up(1000, 0, 0, 9000, e => e.Facing > 0)!.Value.At);
                Assert.Equal(3300, scene.Down(1000, 5000, 0, 9000)!.Value.At);
            }
        }

        [Fact]
        public void Search_RespectsGapReachAndSpan()
        {
            var scene = new SectionScene();
            scene.Add(new SectionEdge(new Segment2(P(0, 1000), P(2000, 1000)), 1));
            Assert.NotNull(scene.Up(500, 0, 0, 1000));
            Assert.Null(scene.Up(500, 0, 0, 999));
            Assert.Null(scene.Up(500, 0, 1001, 5000));
            Assert.Null(scene.Up(2500, 0, 0, 5000));
            Assert.Null(scene.Down(500, 0, 0, 5000));
            Assert.Null(scene.Right(-10, 1000, 0, 5000)); // nét ngang không phải mặt đứng
        }

        [Fact]
        public void SlopedEdge_IsReadAtTheColumn()
        {
            var scene = new SectionScene();
            scene.Add(new SectionEdge(new Segment2(P(0, 3000), P(10000, 4000)), 1));
            Assert.Equal(3250, scene.Up(2500, 0, 0, 9000)!.Value.At, 6);
        }

        [Fact]
        public void SideSearch_FindsUprightEdgesAtTheHeight()
        {
            var scene = new SectionScene();
            scene.AddShape(SectionShapes.Rect(0, 200, 0, 3000), true, SolidKinds.Wall);
            scene.AddShape(SectionShapes.Rect(4000, 4200, 0, 3000), true, SolidKinds.Wall);
            Assert.Equal(200, scene.Left(1500, 1000, 0, 9000)!.Value.At);
            Assert.Equal(4000, scene.Right(1500, 1000, 0, 9000)!.Value.At);
            Assert.Null(scene.Right(1500, 3500, 0, 9000));
        }

        [Fact]
        public void RemovedShape_IsNoLongerFound()
        {
            var scene = new SectionScene();
            int slab = scene.AddShape(SectionShapes.Rect(0, 5000, 3180, 3300), true, SolidKinds.Slab);
            int other = scene.AddShape(SectionShapes.Rect(0, 5000, 6480, 6600), true, SolidKinds.Slab);
            Assert.NotEqual(slab, other);
            scene.Remove(slab);
            Assert.Equal(6480, scene.Up(1000, 0, 0, 9000)!.Value.At);
        }

        [Fact]
        public void FarCoordinates_Work()
        {
            var scene = new SectionScene();
            const double far = 4_000_000;
            scene.AddShape(SectionShapes.Rect(far, far + 5000, far, far + 120), true, SolidKinds.Slab);
            Assert.Equal(far + 120, scene.Down(far + 100, far + 1000, 0, 9000)!.Value.At, 6);
        }
    }
}
