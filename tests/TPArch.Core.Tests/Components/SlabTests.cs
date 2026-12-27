using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    public class SlabTests
    {
        private static Segment2 S(double x1, double y1, double x2, double y2) => new Segment2(new Vector2(x1, y1), new Vector2(x2, y2));

        /// <summary>Hai phòng 4000 × 3000 và 3000 × 3000 (tim tường), có một tường cụt thò vào phòng trái.</summary>
        private static List<Segment2> TwoRooms() => new List<Segment2>
        {
            S(0, 0, 7000, 0),
            S(7000, 0, 7000, 3000),
            S(7000, 3000, 0, 3000),
            S(0, 3000, 0, 0),
            S(4000, 0, 4000, 3000),
            S(1000, 3000, 1000, 2000), // tường cụt
        };

        [Fact]
        public void Finds_Smallest_Room_Around_Point()
        {
            List<Vector2>? left = RegionFinder.Find(TwoRooms(), new Vector2(2000, 1000));
            List<Vector2>? right = RegionFinder.Find(TwoRooms(), new Vector2(5000, 1500));

            Assert.NotNull(left);
            Assert.Equal(4, left!.Count); // tường cụt bị bỏ, đỉnh thẳng hàng bị gộp
            Assert.Equal(12e6, Polyline2.SignedArea(left), 3);
            Assert.NotNull(right);
            Assert.Equal(9e6, Polyline2.SignedArea(right!), 3);
        }

        [Fact]
        public void Outside_Or_Open_Region_Returns_Null()
        {
            Assert.Null(RegionFinder.Find(TwoRooms(), new Vector2(-500, 1000)));

            var open = new List<Segment2> { S(0, 0, 4000, 0), S(4000, 0, 4000, 3000), S(4000, 3000, 0, 3000) };
            Assert.Null(RegionFinder.Find(open, new Vector2(2000, 1000)));
        }

        [Fact]
        public void Extend_Closes_Walls_Drawn_By_Face()
        {
            // Tim tường ngăn dừng cách tim tường bao 110 (vẽ theo mép trong).
            var lines = new List<Segment2>
            {
                S(0, 0, 4000, 0), S(4000, 0, 4000, 3000), S(4000, 3000, 0, 3000), S(0, 3000, 0, 0),
                S(2000, 110, 2000, 2890),
            };

            List<Vector2>? without = RegionFinder.Find(lines, new Vector2(1000, 1500));
            List<Vector2>? with = RegionFinder.Find(lines, new Vector2(1000, 1500), extend: 220);

            Assert.Equal(12e6, Polyline2.SignedArea(without!), 3); // tường ngăn không chạm → cả phòng
            Assert.Equal(6e6, Polyline2.SignedArea(with!), 3);
        }

        [Theory]
        [InlineData("S1 · S120 · +3.600", null, "S1 · S150 · +3.600", "S1 · S150 · +3.600")] // sàn cũ, chưa biết chữ tool ghi
        [InlineData("S1 · S120 · +3.600", "S1 · S120 · +3.600", "S1 · S150 · +3.600", "S1 · S150 · +3.600")]
        [InlineData("SÀN WC", "S1 · S120 · +3.600", "S1 · S150 · +3.600", "SÀN WC")] // người dùng tự gõ
        public void Label_Typed_By_The_User_Stays(string shown, string? written, string wanted, string expected) =>
            Assert.Equal(expected, SlabRules.NextLabel(shown, written, wanted));

        [Theory]
        [InlineData(250, 0, 125, 125)] // sàn cũ: cỡ của tầng
        [InlineData(250, 250, 125, 125)] // chưa ai phóng: theo tỷ lệ tầng
        [InlineData(375, 250, 250, 375)] // phóng 1,5 lần
        [InlineData(375, 250, 125, 187.5)] // rồi đổi tỷ lệ tầng: vẫn to gấp 1,5
        public void Label_Size_Keeps_The_Users_Scale(double shown, double written, double wanted, double expected) =>
            Assert.Equal(expected, SlabRules.NextLabelHeight(shown, written, wanted), 6);

        [Fact]
        public void Whole_Slab_Moved_And_Turned_Is_Recognised()
        {
            Slab from = SlabRules.Create(new SlabType(), new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) }, new Vector2(1000, 1000), "S1");
            Slab to = from.Clone();
            Vector2 Move(Vector2 p) => ColumnRules.Rotate(p, Math.PI / 6) + new Vector2(500, -200);
            to.Boundary = from.Points.Select(Move).Select(p => new SlabVertex(p.X, p.Y)).ToList();
            to.Label = Move(from.Label);

            Assert.Equal(Math.PI / 6, SlabRules.RigidTurn(from, to)!.Value, 9);
            Assert.Equal(0, SlabRules.RigidTurn(from, from.Clone())!.Value, 9);
        }

        [Fact]
        public void Slab_With_Another_Shape_Or_Label_Place_Is_Not_A_Move()
        {
            Slab from = SlabRules.Create(new SlabType(), new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) }, new Vector2(1000, 1000), "S1");
            Slab stretched = from.Clone();
            stretched.Boundary[1] = new SlabVertex(5000, 0);
            Slab label = from.Clone();
            label.Label = new Vector2(1500, 1000);
            Slab fewer = from.Clone();
            fewer.Boundary.RemoveAt(3);

            Assert.Null(SlabRules.RigidTurn(from, stretched));
            Assert.Null(SlabRules.RigidTurn(from, label));
            Assert.Null(SlabRules.RigidTurn(from, fewer));
        }

        [Fact]
        public void Slab_Before_This_Version_Writes_No_New_Fields()
        {
            string json = TPArch.Core.Persistence.JsonCodec.Serialize(new Slab());

            Assert.DoesNotContain("labelText", json);
            Assert.DoesNotContain("labelHeight", json);
        }

        [Fact]
        public void Defaults_Codes_And_Validate()
        {
            List<SlabType> types = SlabRules.Defaults();

            Assert.Empty(SlabRules.Validate(types));
            Assert.Contains(types, t => t.Code == "S120" && t.Thickness == 120);
            Assert.Equal("S120-2", SlabRules.NextCode(types, 120));
            types[0].Thickness = 0;
            Assert.NotEmpty(SlabRules.Validate(types));
        }

        [Fact]
        public void Create_Normalizes_Orientation_And_Quantities()
        {
            var clockwise = new List<Vector2> { new Vector2(0, 0), new Vector2(0, 3000), new Vector2(4000, 3000), new Vector2(4000, 0) };

            Slab slab = SlabRules.Create(SlabRules.Defaults()[1], clockwise, new Vector2(9999, 9999), "S1");
            SlabRules.ApplyLevel(slab, "L1", 3600);

            Assert.True(Polyline2.SignedArea(slab.Points) > 0);
            Assert.Equal(12, SlabRules.Area(slab), 9);
            Assert.Equal(14, SlabRules.Perimeter(slab), 9);
            Assert.Equal(12 * 0.12, SlabRules.ConcreteVolume(slab), 9);
            Assert.Equal(2000, slab.LabelX, 6); // nhãn ngoài biên → trọng tâm
            Assert.Equal(1500, slab.LabelY, 6);
            Assert.Equal("S1 · S120 · +3.600", SlabRules.LabelText(slab, "S120"));
            Assert.Throws<ArgumentException>(() => SlabRules.Create(SlabRules.Defaults()[1], new[] { Vector2.Zero, new Vector2(1, 0) }, Vector2.Zero, string.Empty));
        }

        [Fact]
        public void NextMark_And_Covers()
        {
            Assert.Equal("S1", SlabRules.NextMark(Array.Empty<string>()));
            Assert.Equal("S4", SlabRules.NextMark(new[] { "S1", "S3", "X9", string.Empty }));

            Slab slab = SlabRules.Create(SlabRules.Defaults()[1],
                new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) }, new Vector2(500, 500), "S1");
            Assert.True(SlabRules.Covers(slab, new Vector2(10, 10)));
            Assert.False(SlabRules.Covers(slab, new Vector2(1010, 10)));
        }

        [Fact]
        public void ApplyTo_Changes_Thickness_Only()
        {
            Slab slab = SlabRules.Create(SlabRules.Defaults()[1],
                new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000) }, new Vector2(600, 300), "S1");

            Assert.True(SlabRules.ApplyTo(SlabRules.Defaults()[2], slab));
            Assert.Equal(150, slab.Thickness);
            Assert.Equal(3, slab.Boundary.Count);
            Assert.Equal(600, slab.LabelX);
        }
    
        [Fact]
        public void Area_And_Perimeter_Of_Curved_Boundary_Use_True_Arc()
        {
            // Biên sàn theo tường cong (đã chia dây cung): hình quạt 90° bán kính 5 m → πR²/4, chu vi 2R + πR/2 (G5b).
            var boundary = new List<Vector2> { Vector2.Zero };
            boundary.AddRange(ArcFit.Densify(new Vector2(5000, 0), new Vector2(0, 5000), Math.Tan(Math.PI / 8)));
            Slab slab = SlabRules.Create(SlabRules.Defaults()[1], boundary, new Vector2(1000, 1000), "S1");

            Assert.Equal(Math.PI * 25 / 4, SlabRules.Area(slab), 6);
            Assert.Equal(10 + (Math.PI * 5 / 2), SlabRules.Perimeter(slab), 6);
        }
    }
}
