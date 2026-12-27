using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Tường vùng tự do (spec xref-normalize câu 12): hình = đường bao nét gốc.</summary>
    public class WallFreeTests
    {
        // Tường mặt tiền vát như file thật: mặt trong thẳng y = 300, mặt ngoài xiên y = 0 → 200, dài 6000.
        private static readonly List<Vector2> Tapered = new List<Vector2> { P(0, 0), P(6000, 200), P(6000, 300), P(0, 300) };

        private static Wall Free(IReadOnlyList<Vector2> outline)
        {
            Wall wall = Straight(1000, 100, WallJustification.Center);
            WallFree.Apply(wall, outline);
            return wall;
        }

        [Fact]
        public void Axis_Runs_Along_The_Long_Side_With_The_Mean_Width_As_Thickness()
        {
            Wall wall = Free(Tapered);

            Assert.True(wall.IsFree);
            Assert.True(wall.NoJoin);
            Assert.Equal(2, wall.Path.Count);
            double length = new Vector2(wall.Path[0].X, wall.Path[0].Y).DistanceTo(new Vector2(wall.Path[1].X, wall.Path[1].Y));
            Assert.InRange(length, 5990, 6010);
            Assert.Equal(6000 * 200 / length, wall.Thickness, 0); // diện tích 1 200 000 ÷ dài
        }

        [Fact]
        public void Shape_Is_Exactly_The_Outline_With_Two_Faces_And_Two_End_Caps()
        {
            WallShape shape = WallGeometry.Compute(Free(Tapered));

            IReadOnlyList<Vector2> region = Assert.Single(shape.HatchRegions)[0];
            Assert.Equal(1200000, Math.Abs(Polyline2.SignedArea(region)), 0);
            Assert.Equal(1200000, shape.PlanArea, 0);
            Assert.Equal(2, shape.EndCaps.Count);
            Assert.All(shape.EndCaps, c => Assert.Equal(0, c.Vector.X, 6)); // hai cạnh đứng ở x = 0 và x = 6000
            // Mặt trái (phía trên) = mặt trong thẳng, mặt phải = mặt xiên — cả hai đi theo chiều trục.
            Assert.All(shape.LeftEdge, p => Assert.Equal(300, p.Y, 6));
            Assert.True(shape.RightEdge[0].X < shape.RightEdge[shape.RightEdge.Count - 1].X);
            Assert.True(shape.LeftEdge[0].X < shape.LeftEdge[shape.LeftEdge.Count - 1].X);
        }

        [Theory]
        [InlineData(1970, 1)] // cửa sát đầu tường: bên kia cửa không còn thân tường
        [InlineData(3000, 2)]
        public void Plaster_Beyond_A_Door_Stays_Only_Where_There_Is_Wall_Body(double end, int pieces)
        {
            Wall wall = Straight(3000, 80, WallJustification.Center);
            wall.Finishes = new WallFinishes { Left = new WallFinish(FinishType.Inner, 15, true, 0), Right = new WallFinish(FinishType.Outer, 15, true, 0), Top = WallFinish.None(), Bottom = WallFinish.None() };
            wall.Openings.Add(new WallOpening { Id = "d", Width = 900, Height = 2200, Station = 1505 }); // lỗ thô 1040 → 1970
            WallFree.Reshape(wall, new[] { P(0, -40), P(end, -40), P(end, 40), P(0, 40) });

            WallShape shape = WallGeometry.Compute(wall);

            Assert.Equal(pieces, shape.HatchRegions.Count);
            Assert.Equal(pieces, shape.LeftFinishShell.Count);
            Assert.Equal(1055, shape.LeftFinishShell.Min(r => r[0].Max(p => p.X)), 3);
        }

        [Fact]
        public void Clean_Removes_The_One_Millimetre_Teeth_Left_By_The_Strip_Cut()
        {
            var toothed = new List<Vector2> { P(0, 0), P(6000, 200), P(6000, 300), P(3050, 300), P(3050, 299), P(2950, 299), P(2950, 300), P(0, 300) };

            List<Vector2> clean = WallFree.Clean(toothed);

            Assert.Equal(4, clean.Count);
            Assert.True(Polyline2.SignedArea(clean) > 0);
        }

        [Fact]
        public void Move_Rotate_And_Copy_Carry_The_Outline()
        {
            Wall wall = Free(Tapered);
            WallTransform.Apply(wall, p => p + new Vector2(1000, 500), mirrored: false);
            Assert.Equal(1000, WallFree.Points(wall).Min(p => p.X), 6);
            Assert.Equal(500, WallFree.Points(wall).Min(p => p.Y), 6);

            Wall copy = WallEdits.Copy(wall, new Vector2(0, 2000));
            Assert.Equal(2500, WallFree.Points(copy).Min(p => p.Y), 6);
            Assert.NotEqual(wall.Id, copy.Id);

            TempDimRules.Translate(copy, new Vector2(10, 0));
            Assert.Equal(1010, WallFree.Points(copy).Min(p => p.X), 6);
        }

        [Fact]
        public void Outline_Survives_Storage_And_Old_Walls_Stay_Ordinary()
        {
            Wall wall = Free(Tapered);
            Wall back = WallStorage.Clone(wall);
            Assert.True(back.IsFree);
            Assert.Equal(4, back.Outline!.Count);

            Wall plain = WallStorage.Clone(Straight(3000, 200, WallJustification.Center));
            Assert.False(plain.IsFree);
            Assert.Null(plain.Outline);
            Assert.DoesNotContain("outline", JsonCodec.Serialize(plain), StringComparison.Ordinal);
        }

        [Fact]
        public void Quantities_Use_The_Real_Area_And_Section_Cuts_The_Real_Thickness()
        {
            Wall wall = Free(Tapered);
            wall.Thickness = 999; // đổi kiểu trên mini panel không được làm sai khối lượng

            WallQuantities quantities = WallQuantities.Compute(wall);
            Assert.Equal(1200000.0, quantities.Thickness * quantities.Length, 0);

            SectionSolid solid = Assert.Single(SectionSolids.FromWall(wall));
            Assert.Equal(1200000, Math.Abs(Polyline2.SignedArea(solid.Footprint)), 0);
        }

        [Fact]
        public void Path_Edits_Are_Refused_With_A_Clear_Message()
        {
            Wall wall = Free(Tapered);
            Wall other = Straight(3000, 200, WallJustification.Center);

            Assert.Equal(WallFree.NotEditable, WallSplit.AtPoints(wall, P(3000, 150), null).Error);
            Assert.Equal(WallFree.NotEditable, WallEdits.Offset(wall, 500, P(0, 1000)).Error);
            Assert.Equal(WallFree.NotEditable, WallEdits.Extend(wall, P(0, 150), new[] { other }).Error);
            Assert.Equal(WallFree.NotEditable, WallMerge.Merge(wall, other).Error);
            Assert.Equal(WallFree.NotEditable, WallCorner.Fillet(wall, 0, 0).Error);
        }
    }
}
