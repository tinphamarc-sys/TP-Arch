using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Phạm vi chuẩn hóa xref (02/12): vật nằm TRỌN ngoài khung / đa giác bị xóa, vắt qua ranh giữ.</summary>
    public class XrefScopeTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        [Fact]
        public void Things_Fully_Outside_The_Window_Go_Things_Inside_Or_Across_Stay()
        {
            List<Vector2> scope = XrefScope.Rectangle(P(10000, 8000), P(0, 0)); // góc bấm ngược chiều vẫn được

            Assert.Equal(4, scope.Count);
            Assert.True(XrefScope.Outside(P(20000, 0), P(21000, 500), scope));      // tường rác bên phải
            Assert.True(XrefScope.Outside(P(-3000, -3000), P(-100, -100), scope)); // góc dưới trái
            Assert.False(XrefScope.Outside(P(1000, 1000), P(2000, 1200), scope));  // trong
            Assert.False(XrefScope.Outside(P(9000, 500), P(12000, 700), scope));   // vắt qua ranh
            Assert.False(XrefScope.Outside(P(-500, -500), P(20000, 20000), scope)); // bao trùm cả khung (khung tên lớn) → giữ
        }

        [Fact]
        public void Polygon_Scope_Keeps_What_Touches_It_And_Drops_The_Notch_Outside()
        {
            // Đa giác chữ L: góc trên phải (6000..10000 × 5000..8000) nằm ngoài.
            var scope = new List<Vector2> { P(0, 0), P(10000, 0), P(10000, 5000), P(6000, 5000), P(6000, 8000), P(0, 8000) };

            Assert.True(XrefScope.Outside(P(7000, 6000), P(9000, 7000), scope));
            Assert.False(XrefScope.Outside(P(5000, 6000), P(7000, 7000), scope)); // cắt cạnh x = 6000
            Assert.False(XrefScope.Outside(P(2000, 2000), P(3000, 3000), scope));
        }

        [Fact]
        public void No_Usable_Scope_Deletes_Nothing()
        {
            Assert.Empty(XrefScope.Rectangle(P(0, 0), P(0, 5000)));
            Assert.False(XrefScope.Outside(P(100, 100), P(200, 200), new List<Vector2>()));
            Assert.False(XrefScope.Outside(P(100, 100), P(200, 200), new List<Vector2> { P(0, 0), P(10, 0) }));
        }
    }
}
