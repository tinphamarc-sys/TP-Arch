using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Dim tạm khi đang vẽ tường (29/10): dim tới tường bên cạnh, dời đoạn đang vẽ theo số gõ.</summary>
    public class WallDrawDimsTests
    {
        private static Wall Line(double x0, double y0, double x1, double y1, double thickness = 200, string justification = WallJustification.Center) =>
            new WallTemplate { Thickness = thickness, Justification = justification, Finishes = new WallFinishes { Left = WallFinish.None(), Right = WallFinish.None(), Top = WallFinish.None(), Bottom = WallFinish.None() } }
                .CreateWall(new[] { P(x0, y0), P(x1, y1) }, false, NewSettings());

        private static WallVertex V(double x, double y) => new WallVertex(x, y);

        [Fact]
        public void Compute_Gives_Clear_Distance_To_Nearest_Parallel_Wall_Each_Side_Nearest_First()
        {
            // Đang vẽ đoạn dọc x = 2000 từ trên xuống; tường dọc hai bên ở x = 0 (thông thủy 1800) và x = 5000 (2800); tường ngang ở đầu đoạn bỏ qua.
            Wall tentative = Line(2000, 6000, 2000, 1000);
            var others = new List<Wall> { Line(5000, 0, 5000, 6000), Line(0, 0, 0, 6000), Line(0, 6000, 6000, 6000) };

            List<TempDim> dims = WallDrawDims.Compute(tentative, others);

            Assert.Equal(2, dims.Count);
            Assert.Equal(1800, dims[0].Value, 6);
            Assert.Equal(2800, dims[1].Value, 6);
            Assert.Equal(1900, dims[0].From.X, 6); // từ mặt lõi đoạn đang vẽ
        }

        [Fact]
        public void Compute_Is_Empty_For_Arc_Or_Bent_Tentative()
        {
            Wall bent = new WallTemplate { Thickness = 200 }.CreateWall(new[] { P(0, 0), P(3000, 0), P(3000, 3000) }, false, NewSettings());
            Assert.Empty(WallDrawDims.Compute(bent, new List<Wall> { Line(0, 1000, 3000, 1000) }));
        }

        [Fact]
        public void ShiftStart_Slides_Along_Previous_Segment_Or_Moves_First_Point()
        {
            var first = new List<WallVertex> { V(2000, 6000) };
            Vector2 moved = WallDrawDims.ShiftStart(first, new Vector2(-300, 0));
            Assert.Equal(1700, moved.X, 6);
            Assert.Equal(6000, moved.Y, 6);

            // Đoạn trước nằm ngang (0,6000) → (2000,6000), đoạn đang vẽ dọc: dời ngang 300 = trượt dọc đoạn trước, giữ y.
            var path = new List<WallVertex> { V(0, 6000), V(2000, 6000) };
            Vector2 slid = WallDrawDims.ShiftStart(path, new Vector2(300, 0));
            Assert.Equal(2300, slid.X, 6);
            Assert.Equal(6000, slid.Y, 6);

            // Đoạn trước xiên 45°: dời ngang 300 → trượt dọc đoạn trước, điểm mới vẫn nằm trên đường đoạn trước.
            var diagonal = new List<WallVertex> { V(0, 0), V(1000, 1000) };
            Vector2 onLine = WallDrawDims.ShiftStart(diagonal, new Vector2(300, 0));
            Assert.Equal(onLine.X, onLine.Y, 6);
            Assert.Equal(1300, onLine.X, 6);
        }
    }
}
