using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    /// <summary>Cột từ hình kín của mặt bằng đối tác (chuẩn hóa xref X4).</summary>
    public class XrefColumnsTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        [Fact]
        public void Partner_Rectangle_Becomes_A_Column_With_Faces_On_The_Wall_Grid()
        {
            // File mẫu: cột 220 × 300 vẽ lệch phần lẻ (…,253 thay …,24) — mặt cột về lưới …,24 / …,749 như tường, tiết diện số nguyên.
            var outline = new List<Vector2> { P(110249.253, 114699.7), P(110469.25, 114699.7), P(110469.25, 114999.749), P(110249.253, 114999.749) };

            TracedColumn column = XrefColumns.FromOutline(outline, (0.24, 0.749))!;

            Assert.Equal(ColumnShape.Rectangle, column.Shape);
            Assert.Equal(220, column.Width, 6);
            Assert.Equal(300, column.Depth, 6);
            Assert.Equal(0, column.Rotation, 9);
            Assert.Equal(110249.24, column.Center.X - 110, 6);
            Assert.Equal(114699.749, column.Center.Y - 150, 6);
        }

        [Fact]
        public void Rotated_Rectangle_Keeps_Its_Angle_And_Collinear_Vertices_Are_Ignored()
        {
            double a = 30 * Math.PI / 180;
            Vector2 ux = P(Math.Cos(a), Math.Sin(a)), uy = ux.PerpendicularLeft();
            Vector2 c = P(5000, 3000);
            var outline = new List<Vector2> { c - (ux * 150) - (uy * 100), c - (uy * 100), c + (ux * 150) - (uy * 100), c + (ux * 150) + (uy * 100), c - (ux * 150) + (uy * 100) };

            TracedColumn column = XrefColumns.FromOutline(outline)!;

            Assert.Equal(300, column.Width, 6);
            Assert.Equal(200, column.Depth, 6);
            Assert.Equal(a, column.Rotation, 6);
            Assert.True(column.Center.IsEqualTo(c, 1e-6));
        }

        [Fact]
        public void Non_Rectangles_And_Odd_Sizes_Are_Not_Columns()
        {
            Assert.Null(XrefColumns.FromOutline(new List<Vector2> { P(0, 0), P(300, 0), P(300, 200), P(150, 300), P(0, 200) })); // ngũ giác
            Assert.Null(XrefColumns.FromOutline(new List<Vector2> { P(0, 0), P(50, 0), P(50, 50), P(0, 50) }));                     // quá nhỏ
            Assert.Null(XrefColumns.FromOutline(new List<Vector2> { P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000) }));             // phòng
        }

        [Fact]
        public void Circle_Becomes_A_Round_Column()
        {
            TracedColumn column = XrefColumns.FromCircle(P(1000, 1000), 149.8)!;

            Assert.Equal(ColumnShape.Round, column.Shape);
            Assert.Equal(300, column.Width, 6);
        }

        [Fact]
        public void Type_Is_Reused_Even_When_Turned_And_Created_Once_Otherwise()
        {
            List<ColumnType> types = ColumnRules.Defaults();
            int before = types.Count;
            TracedColumn c200x300 = XrefColumns.FromOutline(new List<Vector2> { P(0, 0), P(200, 0), P(200, 300), P(0, 300) })!;
            TracedColumn c300x200 = XrefColumns.FromOutline(new List<Vector2> { P(0, 0), P(300, 0), P(300, 200), P(0, 200) })!;
            TracedColumn c220 = XrefColumns.FromOutline(new List<Vector2> { P(0, 0), P(220, 0), P(220, 220), P(0, 220) })!;

            ColumnType t1 = XrefColumns.TypeFor(types, c200x300, out bool created1, out bool turn1);
            ColumnType t2 = XrefColumns.TypeFor(types, c300x200, out bool created2, out bool turn2);
            ColumnType t3 = XrefColumns.TypeFor(types, c220, out bool created3, out _);
            ColumnType t4 = XrefColumns.TypeFor(types, c220, out bool created4, out _);

            Assert.False(created1);
            Assert.False(turn1);
            Assert.Same(t1, t2);
            Assert.False(created2);
            Assert.True(turn2);
            Assert.True(created3);
            Assert.Equal("C220", t3.Code);
            Assert.Same(t3, t4);
            Assert.False(created4);
            Assert.Equal(before + 1, types.Count);
        }

        [Fact]
        public void Hatch_Inside_A_Column_Outline_Is_Recognised()
        {
            var outline = new List<Vector2> { P(0, 0), P(220, 0), P(220, 300), P(0, 300) };

            Assert.True(XrefColumns.Inside(new[] { P(0.5, 0), P(220, 0.3), P(219, 299), P(0, 300) }, outline));
            Assert.False(XrefColumns.Inside(new[] { P(0, 0), P(400, 0), P(400, 300) }, outline));
        }
    }
}
