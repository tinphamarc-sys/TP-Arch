using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionHolesTests
    {
        private static SectionPart Window(double height = 1400) => new SectionPart
        {
            Kind = SectionHoleKinds.Opening,
            Width = 1200,
            Height = height,
            Hole = new SectionHole
            {
                Sill = 900, Symbol = DoorSymbol.Window, LintelTop = 100, LintelBottom = 100,
                Bed = new SectionBed { Core0 = 15, Core1 = 215, Coat = 20, Below = 900, Above = 1300 },
            },
        };

        private static (double, double, double, double) Box(IReadOnlyList<Vector2> points) =>
            (Math.Round(points.Min(p => p.X), 3), Math.Round(points.Max(p => p.X), 3), Math.Round(points.Min(p => p.Y), 3), Math.Round(points.Max(p => p.Y), 3));

        private static SectionBit Bit(IEnumerable<SectionBit> bits, string key) => bits.Single(b => b.Key == key);

        [Fact]
        public void Storage_KeepsTheHole_AndOtherKindsCarryNothing()
        {
            SectionPart part = Window();
            part.Hole!.SetOff(SectionHoles.Body, true);
            part.Hole.Bed!.Coats = new List<SectionStrip> { new SectionStrip { X = 15, From = 1400, To = 1500, Thickness = -15 } };
            part.Hole.Bed.Wall = new SectionPart { Code = "T220" };
            SectionPart copy = SectionPartStorage.Serializer.Unwrap(SectionPartStorage.Serializer.Wrap(part));
            Assert.Equal(JsonCodec.Serialize(part), JsonCodec.Serialize(copy));
            Assert.True(copy.Hole!.IsOff(SectionHoles.Body));
            Assert.Equal("T220", copy.Hole.Bed!.Wall!.Code);

            Assert.DoesNotContain("hole", JsonCodec.Serialize(new SectionPart()));
            Assert.NotNull(JsonCodec.Deserialize<SectionPart>("{\"kind\":\"niche\"}").Hole);
            Assert.Null(JsonCodec.Deserialize<SectionPart>("{\"kind\":\"wall\",\"hole\":{\"sill\":900}}").Hole);
        }

        [Fact]
        public void Window_HasWrapsAndBothLintels_OutsideTheFinishedSize()
        {
            List<SectionBit> bits = SectionHoles.Bits(Window(), SectionShapes.Rect(-15, 220, 900, 2300));
            Assert.Equal((0, 200, 2300, 2320), Box(Bit(bits, SectionHoles.WrapTop).Points));
            Assert.Equal((0, 200, 880, 900), Box(Bit(bits, SectionHoles.WrapBottom).Points));
            Assert.Equal((0, 200, 2320, 2420), Box(Bit(bits, SectionHoles.LintelTop).Points));
            Assert.Equal((0, 200, 780, 880), Box(Bit(bits, SectionHoles.LintelBottom).Points));
            Assert.Equal(ConstructionMaterials.Concrete, Bit(bits, SectionHoles.LintelTop).MaterialId);
            Assert.Equal(DeployLayers.Beam, Bit(bits, SectionHoles.LintelTop).Role);
            Assert.DoesNotContain(bits, b => b.Key == SectionHoles.Body); // khung, kính là một khối riêng
        }

        [Fact]
        public void Door_HasNoSillWrap_ElevationOnlyTheOutline()
        {
            SectionPart door = Window(2200);
            door.Hole!.Symbol = DoorSymbol.Door1;
            door.Hole.Bed!.Below = 0;
            List<Vector2> outline = SectionShapes.Rect(-15, 220, 0, 2200);
            List<SectionBit> bits = SectionHoles.Bits(door, outline);
            Assert.DoesNotContain(bits, b => b.Key == SectionHoles.WrapBottom || b.Key == SectionHoles.LintelBottom); // không có bậu

            door.Hole.Symbol = DoorSymbol.Hole;
            Assert.All(SectionHoles.Bits(door, outline), b => Assert.True(b.Key == SectionHoles.WrapTop || b.Key == SectionHoles.LintelTop, b.Key));
            door.View = DrawViews.Elevation;
            Assert.Empty(SectionHoles.Bits(door, outline));
        }

        /// <summary>Không đủ chỗ dưới dầm thì bỏ lanh tô, chỗ khoét chỉ còn ô + vữa bọc.</summary>
        [Theory]
        [InlineData(1300, 20, 100)]
        [InlineData(120, 20, 100)]
        [InlineData(100, 20, 0)]
        [InlineData(12, 12, 0)]
        [InlineData(0, 0, 0)]
        public void LintelNeedsRoomAbove(double above, double wrap, double lintel)
        {
            SectionPart part = Window();
            part.Hole!.Bed!.Above = above;
            SectionHoleCut cut = SectionHoles.CutOf(part, 1400);
            Assert.Equal((wrap, lintel), (cut.WrapAbove, cut.LintelAbove));
            Assert.Equal(1400 + wrap + lintel, cut.High);
        }

        [Fact]
        public void Niche_HasLintelsAsDeepAsItself_AndNoWraps()
        {
            var part = new SectionPart
            {
                Kind = SectionHoleKinds.Niche, Height = 600,
                Hole = new SectionHole { Depth = 100, LintelTop = 100, Bed = new SectionBed { Core0 = 15, Core1 = 100, Below = 900, Above = 2100 } },
            };
            var outline = new List<Vector2> { new Vector2(215, 900), new Vector2(115, 900), new Vector2(115, 1500), new Vector2(215, 1500) }; // miệng ở mặt phải
            SectionBit bit = Assert.Single(SectionHoles.Bits(part, outline));
            Assert.Equal(SectionHoles.LintelTop, bit.Key);
            Assert.Equal((115, 200, 1500, 1600), Box(bit.Points));
        }

        /// <summary>Dời, xoay, lật cả cụm thì nét tính lại trùng đúng nét đã dời theo — tool không phải sửa gì.</summary>
        [Fact]
        public void Bits_FollowTheOutline_HoweverItIsTurned()
        {
            List<Vector2> outline = SectionShapes.Rect(-15, 220, 900, 2300);
            List<SectionBit> before = SectionHoles.Bits(Window(), outline);
            foreach (Func<Vector2, Vector2> move in new Func<Vector2, Vector2>[]
            {
                p => new Vector2(p.X + 1234.5, p.Y - 77), p => new Vector2(-p.X, p.Y), p => new Vector2((p.X * 0.6) - (p.Y * 0.8), (p.X * 0.8) + (p.Y * 0.6)),
            })
            {
                List<SectionBit> after = SectionHoles.Bits(Window(), outline.Select(move).ToList());
                Assert.Equal(before.Count, after.Count);
                Assert.All(before, b => Assert.True(SectionShapes.Same(b.Points.Select(move).ToList(), Bit(after, b.Key).Points, 1e-6), b.Key));
            }
        }

        [Fact]
        public void ScaledAsAWhole_EverythingGrowsTogether()
        {
            SectionPart part = Window();
            List<Vector2> outline = SectionShapes.Rect(-15, 220, 900, 2300), big = outline.Select(p => p * 1.7).ToList();
            List<SectionBit> before = SectionHoles.Bits(part, outline);
            SectionHoles.Rescale(part, 1.7);
            List<SectionBit> after = SectionHoles.Bits(part, big);
            Assert.All(before, b => Assert.True(SectionShapes.Same(b.Points.Select(p => p * 1.7).ToList(), Bit(after, b.Key).Points, 1e-6), b.Key));
        }

        [Fact]
        public void Flip_PutsTheMouthOnTheOtherSide_WithoutMoving()
        {
            List<Vector2> outline = SectionShapes.Rect(0, 100, 900, 1500), flipped = SectionHoles.Flip(outline);
            Assert.Equal(new[] { outline[1], outline[0], outline[3], outline[2] }, flipped);
            Assert.Equal(new Vector2(-1, 0), SectionFrame.Of(flipped)!.X);
            Assert.Equal(outline, SectionHoles.Flip(flipped));
        }

        [Fact]
        public void Body_CanBeSwitchedOffAndOn()
        {
            var hole = new SectionHole { Symbol = DoorSymbol.Window };
            Assert.True(SectionHoles.HasBody(hole));
            hole.SetOff(SectionHoles.Body, true);
            Assert.False(SectionHoles.HasBody(hole));
            hole.SetOff(SectionHoles.Body, false);
            Assert.True(SectionHoles.HasBody(hole));
            Assert.Null(hole.Off);
            Assert.False(SectionHoles.HasBody(new SectionHole { Symbol = DoorSymbol.Hole }));
        }

        /// <summary>Hình rê có đủ mọi nét sẽ vẽ, trừ thứ người dùng đã tắt.</summary>
        [Fact]
        public void Sketch_ShowsTheBodyToo_ButNothingTheUserSwitchedOff()
        {
            SectionPart part = Window();
            List<Vector2> outline = SectionShapes.Rect(-15, 220, 900, 2300);
            List<SectionBit> all = SectionHoles.Sketch(part, outline);
            Assert.Equal((70, 130, 900, 2300), Box(all.Where(b => b.Key == SectionHoles.Body).SelectMany(b => b.Points).ToList())); // khung 60 giữa LÕI tường, không phải giữa mặt trát
            Assert.Contains(all, b => b.Key == SectionHoles.Body && !b.Closed); // kính
            part.Hole!.SetOff(SectionHoles.Body, true);
            part.Hole.SetOff(SectionHoles.LintelTop, true);
            Assert.Equal(new[] { SectionHoles.WrapBottom, SectionHoles.WrapTop, SectionHoles.LintelBottom }, SectionHoles.Sketch(part, outline).Select(b => b.Key));
        }

        /// <summary>Nét mất khỏi bản vẽ = người dùng đã xóa: nhớ là tắt. Cửa vẽ trước 25/12 còn khung rời thì vẫn có thân.</summary>
        [Fact]
        public void MarkMissing_RemembersWhatTheUserErased()
        {
            List<Vector2> outline = SectionShapes.Rect(-15, 220, 900, 2300);
            string[] all = { SectionHoles.WrapBottom, SectionHoles.WrapTop, SectionHoles.LintelBottom, SectionHoles.LintelTop, SectionHoles.LintelBottom + SectionHoles.HatchSuffix, SectionHoles.LintelTop + SectionHoles.HatchSuffix };
            SectionPart whole = Window(), erased = Window(), old = Window(), fewer = Window();
            SectionHoles.MarkMissing(whole, outline, all.Concat(new[] { SectionHoles.Body }).ToList());
            Assert.Null(whole.Hole!.Off);
            SectionHoles.MarkMissing(erased, outline, all);
            Assert.Equal(new[] { SectionHoles.Body }, erased.Hole!.Off);
            SectionHoles.MarkMissing(old, outline, all.Concat(new[] { "frame", "glass" }).ToList());
            Assert.Null(old.Hole!.Off);
            SectionHoles.MarkMissing(fewer, outline, new[] { SectionHoles.Body, SectionHoles.WrapTop, SectionHoles.LintelTop, SectionHoles.WrapBottom });
            Assert.Equal(new[] { SectionHoles.LintelBottom, SectionHoles.LintelTop + SectionHoles.HatchSuffix }, fewer.Hole!.Off);
        }

        [Fact]
        public void Lintels_ComeFromTheDrawingSettings()
        {
            Assert.Equal((100, 100), SectionHoles.DefaultLintels(null, window: true));
            Assert.Equal((150, 0), SectionHoles.DefaultLintels(new LintelSettings { Height = 150 }, window: false));
            Assert.Equal((0, 0), SectionHoles.DefaultLintels(new LintelSettings { Enabled = false }, window: true));
        }
    }
}
