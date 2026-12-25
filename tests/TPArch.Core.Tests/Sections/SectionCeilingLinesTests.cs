using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;
using Xunit;
using static TPArch.Core.Tests.Sections.SectionCeilingsTests;

namespace TPArch.Core.Tests.Sections
{
    /// <summary>Từ khóa N: nét người dùng hoặc đối tác vẽ sẵn thành trần của tool.</summary>
    public class SectionCeilingLinesTests
    {
        private const double T = 10;

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        /// <summary>Người dùng vẽ vòng kín bắt đầu ở đỉnh nào, đi chiều nào cũng ra đúng một trần.</summary>
        [Theory]
        [InlineData(SectionCeilingKinds.Flat)]
        [InlineData(SectionCeilingKinds.Step)]
        [InlineData(SectionCeilingKinds.Curtain)]
        [InlineData(SectionCeilingKinds.Led)]
        public void Arrange_ReadsAClosedShape_FromAnyVertexAndDirection(string shape)
        {
            SectionCeiling ceiling = SectionCeilings.Fill(SectionCeilings.Template(shape), shape, T, 2765, 900)!;
            List<Vector2> drawn = SectionCeilings.Outline(ceiling, T).Select(p => p + P(1120, 3200)).ToList();
            foreach (IEnumerable<Vector2> way in new[] { drawn, Enumerable.Reverse(drawn) })
            {
                for (int i = 0; i < drawn.Count; i++)
                {
                    Assert.Equal(drawn, SectionCeilings.Arrange(way.Skip(i).Concat(way.Take(i)).ToList()));
                }
            }

            Assert.Equal(drawn, SectionShapes.Arrange(SectionCeilingKinds.Ceiling, Enumerable.Reverse(drawn).ToList()));
        }

        [Fact]
        public void Arrange_LeavesOtherShapesAlone()
        {
            var wedge = new List<Vector2> { P(0, 0), P(2000, 0), P(2000, 300), P(0, 10) };
            Assert.Null(SectionCeilings.Arrange(wedge));
            Assert.Equal(wedge, SectionShapes.Arrange(SectionCeilingKinds.Ceiling, wedge));
        }

        [Fact]
        public void FromPath_TakesTheUndersideDrawnByHand()
        {
            var line = new List<Vector2> { P(1120, 3200), P(3885, 3200.4) }; // LINE vẽ tay lệch nửa ly
            Assert.Equal("2765^0", Read(SectionCeilings.FromPath(line, T)));
            Assert.Equal(P(1120, 3200), SectionCeilings.FromPath(line, T)![0]);

            var step = new List<Vector2> { P(3885, 3200), P(3285, 3200), P(3285, 3300), P(1720, 3300), P(1720, 3200), P(1120, 3200) }; // vẽ từ phải sang
            Assert.Equal("600^0 1565^100 600^0", Read(SectionCeilings.FromPath(step, T)));

            var slot = new List<Vector2> { P(1120, 3200), P(1120, 3350), P(1320, 3350), P(1320, 3200), P(3885, 3200) }; // có cả nét đứng sát tường
            Assert.Equal("200^150 2565^0", Read(SectionCeilings.FromPath(slot, T)));
            Assert.Equal(P(1120, 3350), SectionCeilings.FromPath(slot, T)![0]);

            static string Read(List<Vector2>? outline) => SectionCeilings.Read(outline) is (List<SectionCeilingSpan> spans, 10) ? Text(spans) : "—";
        }

        [Fact]
        public void FromPath_RefusesWhatIsNotACeiling()
        {
            Assert.Null(SectionCeilings.FromPath(new[] { P(0, 0), P(1000, 200) }, T));                    // xiên
            Assert.Null(SectionCeilings.FromPath(new[] { P(0, 0), P(0, 1000) }, T));                      // chỉ có nét đứng
            Assert.Null(SectionCeilings.FromPath(new[] { P(0, 0), P(2000, 0), P(2000, 100), P(500, 100), P(500, 200), P(3000, 200) }, T)); // chạy lùi
            Assert.Null(SectionCeilings.FromPath(new[] { P(0, 0) }, T));
        }
    }
}
