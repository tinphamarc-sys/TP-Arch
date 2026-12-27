using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;
using TPArch.Core.Walls;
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

        /// <summary>Hình tự do — dốc, tam giác, vòm, giật cấp có phần giữa cong — vẽ từ góc nào, chiều nào thì mặt trên vẫn là mặt trên: khung xương không chui xuống dưới trần.</summary>
        [Theory]
        [InlineData("dốc")]
        [InlineData("tam giác")]
        [InlineData("vòm")]
        [InlineData("võng")]
        [InlineData("giữa cong")]
        public void Arrange_FreeShapes_KnowTheirUpSide_FromAnyVertexAndDirection(string shape)
        {
            List<BulgePoint> drawn = shape switch
            {
                "dốc" => Straight(P(0, 0), P(2000, 0), P(2000, 300), P(0, 10)),
                "tam giác" => Straight(P(0, 0), P(2000, 0), P(2000, 300)),
                "vòm" => Vault(200),
                "võng" => Vault(-200),
                _ => SectionCeilings.Outline(Step(), T).Select(p => new BulgePoint(p, p.DistanceTo(P(2315, 110)) < 0.01 ? 0.15 : 0)).ToList(),
            };
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Step() };
            foreach (List<BulgePoint> way in new[] { drawn, RawDoorCuts.Reverse(drawn, closed: true) })
            {
                for (int i = 0; i < drawn.Count; i++)
                {
                    List<BulgePoint> arranged = SectionCeilings.Arrange(way.Skip(i).Concat(way.Take(i)).ToList());
                    Assert.Equal(Text(drawn), Text(arranged));
                    List<Vector2> frame = SectionCeilings.Bits(part, arranged).Single(b => b.Key == SectionCeilings.Frame).Points, board = SectionCeilings.Flat(arranged);
                    Assert.Equal(board.Max(p => p.Y) + 30, frame.Max(p => p.Y), 1);
                    Assert.True(frame[0].X < frame[frame.Count - 1].X);
                }
            }

            static List<BulgePoint> Straight(params Vector2[] points) => points.Select(p => new BulgePoint(p, 0)).ToList();
            static string Text(IEnumerable<BulgePoint> loop) => string.Concat(loop.Select(p => FormattableString.Invariant($" {p.Point.X:0.##},{p.Point.Y:0.##},{p.Bulge + 0.0:0.###}")));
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

        /// <summary>Trần áp mái: một LINE xiên là đủ. Tấm dày 10 đo vuông góc, hai đầu cắt đứng cho khít tường, vẽ từ bên nào cũng vậy.</summary>
        [Fact]
        public void FromPath_TakesASlope()
        {
            foreach (bool back in new[] { false, true })
            {
                List<BulgePoint> path = Points(P(1120, 3000), P(1920, 3600)); // dốc 3-4-5
                List<BulgePoint> ring = SectionCeilings.FromPath(back ? RawDoorCuts.Reverse(path) : path, T)!;
                Assert.True(SectionShapes.Same(new[] { P(1120, 3000), P(1920, 3600), P(1920, 3612.5), P(1120, 3012.5) }, ring.Select(p => p.Point).ToList(), 1e-6));
                Assert.All(ring, p => Assert.Equal(0, p.Bulge));
            }
        }

        /// <summary>Trần vòm: một ARC là đủ. Mặt trên là cung đồng tâm, hai đầu vẫn đứng.</summary>
        [Theory]
        [InlineData(138)]
        [InlineData(-138)]
        [InlineData(1000)]
        [InlineData(1382.5)]
        public void FromPath_TakesAnArc(double rise)
        {
            List<BulgePoint> path = new List<BulgePoint> { new BulgePoint(P(0, 0), -rise / 1382.5), new BulgePoint(P(2765, 0), 0.7) }; // bulge đỉnh cuối của nét hở là số rác
            double radius = ((1382.5 * 1382.5) + (rise * rise)) / (2 * Math.Abs(rise));
            Vector2 center = P(1382.5, rise - (Math.Sign(rise) * radius));
            foreach (List<BulgePoint> way in new[] { path, RawDoorCuts.Reverse(path) })
            {
                List<BulgePoint> ring = SectionCeilings.FromPath(way, T)!;
                Assert.Equal(4, ring.Count);
                Assert.True(SectionShapes.Same(new[] { P(0, 0), P(2765, 0) }, ring.Take(2).Select(p => p.Point).ToList(), 1e-6));
                Assert.Equal((-rise / 1382.5, 0.0, 0.0), (ring[0].Bulge, ring[1].Bulge, ring[3].Bulge + 0.0));
                Assert.Equal((2765, 0), (ring[2].Point.X, ring[3].Point.X));
                List<Vector2> top = DoorSamples.Flatten(new[] { ring[2], ring[3] }, closed: false, 0.01);
                Assert.InRange(top.Count, 5, 1000);
                Assert.All(top, p => Assert.Equal(radius + (Math.Sign(rise) * T), p.DistanceTo(center), 0.001));
            }
        }

        /// <summary>Nét gãy có cả khúc bằng, khúc dốc, tấm đứng, khúc cong: một tấm dày đều, khung xương nằm trên; nét đứng sát tường bỏ đi.</summary>
        [Fact]
        public void FromPath_TakesALineOfAnyShape()
        {
            var path = new List<BulgePoint>
            {
                new BulgePoint(P(0, 200), 0), new BulgePoint(P(0, 0), 0), new BulgePoint(P(600, 0), 0), new BulgePoint(P(600, 0), 0), new BulgePoint(P(1000, 100), 0), new BulgePoint(P(1000, 250), -0.1),
                new BulgePoint(P(2200, 250), 0), new BulgePoint(P(2200, 100), 0), new BulgePoint(P(2800, 0), 0),
            };
            List<BulgePoint> ring = SectionCeilings.FromPath(path, T)!;
            Assert.Equal(P(0, 0), ring[0].Point);
            Assert.True(Polyline2.SignedArea(SectionCeilings.Flat(ring)) > 0);
            Assert.Equal(Text(ring), Text(SectionCeilings.Arrange(ring))); // đã đúng thứ tự quy ước
            Assert.Equal(P(990, 250), P(Math.Round(ring.Min(p => Math.Abs(p.Point.X - 990) < 1 ? p.Point.X : 9999)), 250)); // tấm đứng lùi về phía thấp
            List<Vector2> under = DoorSamples.Flatten(ring.Take(7).ToList(), closed: false, 0.1), top = DoorSamples.Flatten(ring.Skip(7).ToList(), closed: false, 0.1);
            Assert.All(top, p => Assert.InRange(Polyline2.Segments(under, false).Min(s => s.DistanceTo(p)), 9.8, 14.2)); // góc ngoài xa nhất là chéo của ô 10 × 10

            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Ceiling = Of(new[] { 2800d }) };
            part.Ceiling!.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 2800, 900) };
            List<SectionBit> bits = SectionCeilings.Bits(part, ring);
            Assert.Equal(new[] { "frame", "hanger.1", "hanger.2", "hanger.3" }, bits.Select(b => b.Key));
            Assert.InRange(bits[0].Points.Max(p => p.Y) - top.Max(p => p.Y), 29.7, 30.3);

            static string Text(IEnumerable<BulgePoint> loop) => string.Concat(loop.Select(p => FormattableString.Invariant($" {p.Point.X:0.##},{p.Point.Y:0.##},{p.Bulge + 0.0:0.###}")));
        }

        /// <summary>Vòm võng nửa vòng tròn: mặt trên không tới được đường đứng ở đầu nét, đầu tấm cắt vuông góc.</summary>
        [Fact]
        public void FromPath_DeepSag_EndsSquare()
        {
            List<BulgePoint> ring = SectionCeilings.FromPath(new List<BulgePoint> { new BulgePoint(P(0, 0), 1), new BulgePoint(P(2000, 0), 0) }, T)!;
            Assert.True(SectionShapes.Same(new[] { P(0, 0), P(2000, 0), P(1990, 0), P(10, 0) }, ring.Select(p => p.Point).ToList(), 1e-6));
            Assert.Equal(-1, ring[2].Bulge, 6);
        }

        [Fact]
        public void FromPath_StillReadsLevelLines_AndRefusesLinesThatTurnBack()
        {
            Assert.Equal(SectionCeilings.FromPath(new[] { P(0, 0), P(600, 0), P(600, 100), P(2000, 100) }, T), SectionCeilings.FromPath(Points(P(0, 0), P(600, 0), P(600, 100), P(2000, 100)), T)!.Select(p => p.Point));
            Assert.Null(SectionCeilings.FromPath(Points(P(0, 0), P(2000, 100), P(500, 200), P(3000, 300)), T));  // chạy lùi
            Assert.Null(SectionCeilings.FromPath(Points(P(0, 0), P(1000, 100), P(1000, 600), P(1000, 100), P(2000, 0)), T)); // gấp đôi lại
            Assert.Null(SectionCeilings.FromPath(new List<BulgePoint> { new BulgePoint(P(0, 0), -2), new BulgePoint(P(2000, 0), 0) }, T)); // cung quá nửa vòng tròn
            Assert.Null(SectionCeilings.FromPath(Points(P(0, 0), P(0, 1000)), T));
            Assert.Null(SectionCeilings.FromPath(Points(P(0, 0)), T));
        }

        private static List<BulgePoint> Points(params Vector2[] points) => points.Select(p => new BulgePoint(p, 0)).ToList();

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
