using System;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Bo góc đặc ở chỗ thân phụ chạm tường (CornerFill, 28/10).</summary>
    public class CornerFillTests
    {
        private static Wall Line(string id, double x0, double y0, double x1, double y1, double thickness)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());
            wall.Id = id;
            return wall;
        }

        private static void Join(params Wall[] walls)
        {
            WallJoinResult result = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = result.Joins[wall.Id];
            }
        }

        [Fact]
        public void Right_Angle_Fillet_Touches_Both_Faces_At_Radius()
        {
            CornerFillShape? shape = CornerFillGeometry.Compute(P(0, 0), P(0, -1), P(-1, 0), 300, chamfer: false);

            Assert.NotNull(shape);
            Assert.Equal(300, shape!.Distance, 6);
            Assert.Equal(0, shape.Edge[0].X, 6);
            Assert.Equal(-300, shape.Edge[0].Y, 6);
            Assert.Equal(-300, shape.Edge[shape.Edge.Count - 1].X, 6);
            Assert.Equal(0, shape.Edge[shape.Edge.Count - 1].Y, 6);
            Assert.All(shape.Edge, p => Assert.Equal(300, p.DistanceTo(P(-300, -300)), 6));   // tâm cung ở góc phòng
        }

        [Fact]
        public void Chamfer_And_Degenerate_Angles()
        {
            CornerFillShape? chamfer = CornerFillGeometry.Compute(P(0, 0), P(1, 0), P(0, 1), 200, chamfer: true);
            Assert.Equal(2, chamfer!.Edge.Count);
            Assert.Null(CornerFillGeometry.Compute(P(0, 0), P(1, 0), P(1, 0), 200, chamfer: false));   // song song
            Assert.Null(CornerFillGeometry.Compute(P(0, 0), P(1, 0), P(0, 1), 0, chamfer: false));
        }

        [Fact]
        public void Tee_Fill_Draws_Arc_Hatch_And_Opens_Host_Face()
        {
            Wall host = Line("h", 0, 0, 6000, 0, 200);       // mặt dưới y = −100
            Wall stem = Line("s", 3000, -3000, 3000, 0, 100);  // đi lên, mặt trái x = 2950
            stem.SetFill(atStart: false, left: true, new CornerFill(atStart: false, left: true, 300, chamfer: false));
            Join(host, stem);

            Assert.Equal(EndJoinKind.Stem, stem.Joins.End!.Kind);
            WallShape shape = WallGeometry.Compute(stem);

            // Mặt trái dừng ở điểm tiếp xúc (2950, −400), có thêm mép cung tới (2650, −100).
            Assert.Contains(shape.LeftEdgePieces, p => p.Points.Any(q => q.DistanceTo(P(2950, -400)) < 1e-6) && p.Points.All(q => q.Y <= -400 + 1e-6));
            Assert.Contains(shape.LeftEdgePieces, p => p.Points.First().DistanceTo(P(2950, -400)) < 1e-6 && p.Points.Last().DistanceTo(P(2650, -100)) < 1e-6);
            Assert.Contains(shape.HatchRegions, r => r[0].Any(q => q.DistanceTo(P(2950, -100)) < 1e-6) && r[0].Any(q => q.DistanceTo(P(2650, -100)) < 1e-6));

            // Tường chủ hở mặt dưới từ 2650 tới mép phải thân phụ 3050.
            Assert.Contains(host.Joins.Gaps, g => g.Line == LineKind.Right && Math.Abs(g.From - 2650) < 1e-6 && Math.Abs(g.To - 2950) < 1e-6);
            Assert.Contains(host.Joins.Gaps, g => g.Line == LineKind.Right && Math.Abs(g.To - 3050) < 1e-6);
        }

        [Fact]
        public void Hollow_Shell_Has_Concentric_Inner_Arc_Cutting_Both_Faces()
        {
            CornerFillShape? shape = CornerFillGeometry.Compute(P(0, 0), P(0, -1), P(-1, 0), 300, chamfer: false, shell: 100);
            CornerFillShape? tooThick = CornerFillGeometry.Compute(P(0, 0), P(0, -1), P(-1, 0), 300, chamfer: false, shell: 5000);
            CornerFillShape? chamfer = CornerFillGeometry.Compute(P(0, 0), P(1, 0), P(0, 1), 400, chamfer: true, shell: 100);

            Assert.True(shape!.Hollow);
            double inner = 300 - Math.Sqrt((400 * 400) - (300 * 300));
            Assert.Equal(inner, shape.InnerDistance, 6);
            Assert.All(shape.InnerEdge!, p => Assert.Equal(400, p.DistanceTo(P(-300, -300)), 6));
            Assert.Equal(shape.Edge.Count + shape.InnerEdge!.Count, shape.Region().Count);    // vùng hatch = vỏ
            Assert.False(tooThick!.Hollow);
            Assert.True(chamfer!.Hollow);
            double h = 400 * Math.Cos(Math.PI / 4);
            Assert.Equal(400 * (h - 100) / h, chamfer.InnerDistance, 6);
        }

        [Fact]
        public void Hollow_Tee_Fill_Keeps_Faces_Up_To_The_Shell()
        {
            Wall host = Line("h", 0, 0, 6000, 0, 200);
            Wall stem = Line("s", 3000, -3000, 3000, 0, 100);
            stem.SetFill(atStart: false, left: true, new CornerFill(atStart: false, left: true, 1000, chamfer: false) { Hollow = true, Shell = 200 });
            Join(host, stem);

            WallShape shape = WallGeometry.Compute(stem);
            double inner = 1000 - Math.Sqrt((1200 * 1200) - (1000 * 1000));

            // Mặt trái thân phụ: đoạn từ góc (2950, −100) xuống tới vỏ (2950, −100 − inner); mép trong của vỏ được vẽ.
            Assert.Contains(shape.LeftEdgePieces, p => p.Points.Any(q => q.DistanceTo(P(2950, -100)) < 1e-6) && p.Points.Any(q => q.DistanceTo(P(2950, -100 - inner)) < 1e-6));
            Assert.Contains(shape.LeftEdgePieces, p => p.Points.First().DistanceTo(P(2950, -100 - inner)) < 1e-6 && p.Points.Last().DistanceTo(P(2950 - inner, -100)) < 1e-6);

            // Tường chủ chỉ hở mặt dưới đoạn vỏ chạm vào (không hở đoạn bao phần rỗng).
            Assert.Contains(host.Joins.Gaps, g => g.Line == LineKind.Right && Math.Abs(g.From - 1950) < 1e-6 && Math.Abs(g.To - (2950 - inner)) < 1e-6);
            Assert.DoesNotContain(host.Joins.Gaps, g => g.Line == LineKind.Right && g.From < 2950 - inner - 1 && g.To > 2950 - inner + 1);
        }

        [Fact]
        public void Fill_Follows_End_On_Reverse_And_Round_Trips()
        {
            Wall stem = Line("s", 0, 0, 0, 3000, 100);
            stem.SetFill(atStart: false, left: true, new CornerFill(atStart: false, left: true, 250, chamfer: true));

            Wall copy = WallStorage.Serializer.Unwrap(WallStorage.Serializer.Wrap(stem));
            Assert.Equal(250, copy.FillAt(atStart: false, left: true)!.Radius, 6);
            Assert.True(copy.FillAt(false, true)!.Chamfer);
            Assert.DoesNotContain("cornerFills", JsonCodec.Serialize(Line("x", 0, 0, 1000, 0, 100)));

            WallTransform.ReversePath(stem);
            Assert.NotNull(stem.FillAt(atStart: true, left: true));
            WallMerge.Reverse(stem);                                   // đảo giữ hình: đầu về chỗ cũ, mặt trái ↔ phải
            Assert.NotNull(stem.FillAt(atStart: false, left: false));

            stem.SetFill(false, false, null);
            Assert.Null(stem.CornerFills);
        }
    }
}
