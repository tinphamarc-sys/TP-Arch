using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Sections;
using Xunit;
using static TPArch.Core.Tests.Sections.SectionCeilingsTests;

namespace TPArch.Core.Tests.Sections
{
    public class SectionCeilingEditsTests
    {
        private const double T = 10;

        private static string Fill(string shape, double width, double x) =>
            SectionCeilings.Fill(SectionCeilings.Template(shape), shape, T, width, x) is SectionCeiling ceiling ? Text(ceiling.Spans) : "—";

        private static readonly List<SectionType> Types = SectionCeilingKinds.Shapes.Select(s => SectionType.Ceiling(s, T, SectionCeilings.Template(s))).ToList();

        [Theory]
        [InlineData(SectionCeilingKinds.Flat, 2765, 900, "2765^0")]
        [InlineData(SectionCeilingKinds.Step, 2765, 900, "600^0~150/60 1565^100~150/60 600^0")]
        [InlineData(SectionCeilingKinds.Step, 1500, 900, "400^0~150/60 700^100~150/60 400^0")]     // phòng hẹp: rìa thu lại
        [InlineData(SectionCeilingKinds.Step, 500, 100, "160^0~150/60 180^100~150/60 160^0")]       // rất hẹp: chia ba
        [InlineData(SectionCeilingKinds.Step, 120, 60, "—")]
        [InlineData(SectionCeilingKinds.Curtain, 2765, 900, "200^150 2565^0")]                      // con trỏ gần tường nào thì khe ở tường đó
        [InlineData(SectionCeilingKinds.Curtain, 2765, 1900, "2565^0 200^150")]
        [InlineData(SectionCeilingKinds.Led, 2765, 1000, "925^0~150/60 150^200~150/60 1690^0")]     // khe nằm giữa con trỏ
        [InlineData(SectionCeilingKinds.Led, 2765, 60, "150^200~150/60 2615^0")]                    // sát tường: khe dính tường, chỉ còn một máng
        [InlineData(SectionCeilingKinds.Led, 2765, 2750, "2615^0~150/60 150^200")]
        [InlineData(SectionCeilingKinds.Led, 180, 90, "—")]
        public void OneClick_GivesTheUsualShape(string shape, double width, double x, string expected)
        {
            Assert.Equal(expected, Fill(shape, width, x));
        }

        [Fact]
        public void Shapes_AreAddedToTheCeilingThatIsThere()
        {
            SectionCeiling room = SectionCeilings.Fill(SectionCeilings.Template(SectionCeilingKinds.Flat), SectionCeilingKinds.Flat, T, 4000, 0)!;
            SectionCeiling one = Add(room, SectionCeilingKinds.Curtain, 100)!;
            Assert.Equal("200^150 3800^0", Text(one.Spans));
            Assert.Null(Add(one, SectionCeilingKinds.Curtain, 100)); // đầu này đã có khe rèm
            SectionCeiling two = Add(one, SectionCeilingKinds.Step, 100)!; // đang chỉ vào khe: giật cấp cho phần trần bên cạnh
            Assert.Equal("200^150 600^0~150/60 2600^100~150/60 600^0", Text(two.Spans));
            SectionCeiling three = Add(two, SectionCeilingKinds.Led, 2100)!;
            Assert.Equal("200^150 600^0~150/60 1225^100~150/60 150^300~150/60 1225^100~150/60 600^0", Text(three.Spans));
            SectionCeiling four = Add(two, SectionCeilingKinds.Step, 2100)!; // bấm trong cấp cao: cấp lồng
            Assert.Equal("200^150 600^0~150/60 600^100~150/60 1400^200~150/60 600^100~150/60 600^0", Text(four.Spans));
            Assert.All(new[] { one, two, three, four }, c => Assert.False(CrossesItself(SectionCeilings.Outline(c, T))));
            Assert.Equal("4000^0", Text(room.Spans)); // trần cũ không bị sửa tại chỗ

            static SectionCeiling? Add(SectionCeiling on, string shape, double x) => SectionCeilings.With(on, SectionCeilings.Template(shape), shape, T, x);
        }

        [Fact]
        public void Features_AreNamed_AndRemovedOneByOne()
        {
            SectionCeiling ceiling = Of(new[] { 200d, 150 }, new[] { 600d, 0, 150, 60 }, new[] { 1225d, 100, 150, 60 }, new[] { 150d, 300, 150, 60 }, new[] { 1225d, 100, 150, 60 }, new[] { 600d });
            Assert.True(SectionCeilings.Has(ceiling, SectionCeilingKinds.Curtain) && SectionCeilings.Has(ceiling, SectionCeilingKinds.Step) && SectionCeilings.Has(ceiling, SectionCeilingKinds.Led));
            Assert.False(SectionCeilings.Has(ceiling, SectionCeilingKinds.Flat));
            Assert.Equal(SectionCeilingKinds.Step, SectionCeilings.ShapeOf(ceiling));
            Assert.Equal("200^150 600^0~150/60 2600^100~150/60 600^0", Text(SectionCeilings.Without(ceiling, SectionCeilingKinds.Led).Spans));
            Assert.Equal("800^0~150/60 1225^100~150/60 150^300~150/60 1225^100~150/60 600^0", Text(SectionCeilings.Without(ceiling, SectionCeilingKinds.Curtain).Spans));
            Assert.Equal("4000^0", Text(SectionCeilings.Without(ceiling, SectionCeilingKinds.Flat).Spans));
            foreach (string shape in SectionCeilingKinds.Shapes)
            {
                Assert.Equal(shape, SectionCeilings.ShapeOf(SectionCeilings.Template(shape)));
            }
        }

        [Theory]
        [InlineData("span.0", 700, "700^0~150/60 1465^100~150/60 600^0")]    // khoảng rộng nhất nhường
        [InlineData("span.1", 1465, "650^0~150/60 1465^100~150/60 650^0")]   // chính khoảng rộng nhất đổi: hai bên chia đều
        [InlineData("span.2", 500, "600^0~150/60 1665^100~150/60 500^0")]
        [InlineData("span.0", 0, "2165^100~150/60 600^0")]                   // 0 = bỏ khoảng đó
        [InlineData("span.0", 9000, "2115^0~150/60 50^100~150/60 600^0")]    // quá tay: chừa lại một chút, không báo lỗi
        [InlineData("step.0", 150, "600^0~150/60 1565^150~150/60 600^0")]
        [InlineData("step.1", 60, "600^0~150/20 1565^60~150/20 600^0")]      // bậc thấp: gờ tự hạ để còn khe sáng
        [InlineData("step.0", 0, "2765^0")]
        [InlineData("cove", 200, "600^0~200/60 1565^100~200/60 600^0")]
        [InlineData("cove", 0, "600^0 1565^100 600^0")]
        [InlineData("lip", 40, "600^0~150/40 1565^100~150/40 600^0")]
        [InlineData("lip", 0, "600^0~150/0 1565^100~150/0 600^0")]
        [InlineData("lip", 85, "600^0~150/85 1565^100~150/85 600^0")] // khe sáng còn 5: số gõ tay vẫn giữ
        [InlineData("lip", 500, "600^0~150/60 1565^100~150/60 600^0")]
        public void TypingANumber_ChangesThatNumber(string key, double value, string expected)
        {
            SectionCeiling ceiling = Of(new[] { 600d, 0, 150, 60 }, new[] { 1565d, 100, 150, 60 }, new[] { 600d });
            SectionCeilings.Set(ceiling, T, key, value);
            Assert.Equal(expected, Text(ceiling.Spans));
        }

        [Fact]
        public void TypingTheSlotWidth_KeepsItsMiddle_AndDistancesMoveTheSlot()
        {
            SectionCeiling Led() => Of(new[] { 1300d, 0, 150, 60 }, new[] { 150d, 200, 150, 60 }, new[] { 1300d });
            SectionCeiling ceiling = Led();
            Assert.True(SectionCeilings.Set(ceiling, T, "span.1", 250));
            Assert.Equal("1250^0~150/60 250^200~150/60 1250^0", Text(ceiling.Spans));
            ceiling = Led();
            Assert.True(SectionCeilings.Set(ceiling, T, "span.0", 1000));
            Assert.Equal("1000^0~150/60 150^200~150/60 1600^0", Text(ceiling.Spans)); // khe giữ nguyên rộng, dời chỗ
        }

        [Fact]
        public void Template_ChangesBothRimsTogether_AndKeepsItsOpenSpan()
        {
            SectionCeiling step = SectionCeilings.Template(SectionCeilingKinds.Step);
            Assert.True(SectionCeilings.IsTemplate(step));
            Assert.True(SectionCeilings.Set(step, T, "span.0", 450));
            Assert.True(SectionCeilings.Set(step, T, "step.0", 120));
            Assert.False(SectionCeilings.Set(step, T, "span.1", 450)); // phần còn lại của phòng: không gõ được
            Assert.False(SectionCeilings.Set(step, T, "span.0", 0));
            Assert.Equal("450^0~150/60 0^120~150/60 450^0", Text(step.Spans));
            Assert.Equal("450^0~150/60 1865^120~150/60 450^0", Text(SectionCeilings.Fill(step, SectionCeilingKinds.Step, T, 2765, 0)!.Spans));

            Assert.True(SectionCeilings.Turn(step)); // giữa thấp: hai rìa cao cùng một số
            Assert.True(SectionCeilings.Set(step, T, "step.0", 150));
            Assert.Equal("450^150~150/60 0^0~150/60 450^150", Text(step.Spans));
        }

        [Fact]
        public void Coves_TurnOffAndOn_ButNeverInACurtainSlot()
        {
            SectionCeiling ceiling = Of(new[] { 200d, 150 }, new[] { 600d, 0, 150, 60 }, new[] { 1565d, 100, 150, 60 }, new[] { 600d });
            Assert.True(SectionCeilings.HasCove(ceiling));
            SectionCeilings.SetCoves(ceiling, T, 0, 0);
            Assert.Equal("200^150 600^0 1565^100 600^0", Text(ceiling.Spans));
            Assert.True(SectionCeilings.CanCove(ceiling));
            SectionCeilings.SetCoves(ceiling, T, 120, 50);
            Assert.Equal("200^150 600^0~120/50 1565^100~120/50 600^0", Text(ceiling.Spans));
            Assert.False(SectionCeilings.CanCove(SectionCeilings.Template(SectionCeilingKinds.Curtain)));
            Assert.False(SectionCeilings.CanCove(SectionCeilings.Template(SectionCeilingKinds.Flat)));
        }

        [Fact]
        public void Mirror_AndTurn()
        {
            SectionCeiling ceiling = Of(new[] { 200d, 150 }, new[] { 500d, 0, 150, 60 }, new[] { 1565d, 100, 120, 40 }, new[] { 600d });
            ceiling.Over = new List<SectionCeilingOver> { new SectionCeilingOver(0, 1000, 300), new SectionCeilingOver(1200, 2865, 300) };
            SectionCeilings.Mirror(ceiling);
            Assert.Equal("600^0~120/40 1565^100~150/60 500^0 200^150", Text(ceiling.Spans));
            Assert.Equal(new[] { (0d, 1665d), (1865d, 2865d) }, ceiling.Over!.Select(o => (o.From, o.To)));

            Assert.True(SectionCeilings.Turn(ceiling)); // giữa cao → giữa thấp; khe rèm vẫn lõm lên 150
            Assert.Equal("600^100~120/40 1565^0~150/60 500^100 200^250", Text(ceiling.Spans));
            Assert.False(SectionCeilings.Turn(SectionCeilings.Template(SectionCeilingKinds.Curtain)));
        }

        private static (SectionPart Part, List<Vector2> Outline) Drawn(params double[][] spans)
        {
            var part = new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = T, Height = 3200, Ceiling = Of(spans) };
            SectionPartEdits.Retype(part, null);
            return (part, SectionCeilings.Outline(part.Ceiling, T).Select(p => p + new Vector2(1120, 3200)).ToList());
        }

        private static (SectionPart Part, List<Vector2> Outline) Change((SectionPart Part, List<Vector2> Outline) from, SectionPartPatch patch)
        {
            SectionPart next = from.Part.Clone();
            SectionPartEdits.Apply(next, patch, Types);
            return (next, SectionPartEdits.Outline(from.Part, next, from.Outline) ?? from.Outline);
        }

        [Fact]
        public void PanelEdits_MoveOnlyWhatTheyName()
        {
            (SectionPart Part, List<Vector2> Outline) flat = Drawn(new[] { 2765d });
            Assert.Equal(SectionCeilingKinds.Flat, flat.Part.TypeId);

            // Bấm "Giật cấp" → có; bấm lần nữa → bỏ; đầu trần, mặt thấp đứng yên.
            (SectionPart Part, List<Vector2> Outline) step = Change(flat, new SectionPartPatch { TypeId = SectionCeilingKinds.Step });
            Assert.Equal("600^0~150/60 1565^100~150/60 600^0", Text(SectionCeilings.Read(step.Outline)!.Value.Spans));
            Assert.Equal((1120, 3885, 3200), (step.Outline.Min(p => p.X), step.Outline.Max(p => p.X), step.Outline.Min(p => p.Y)));
            Assert.Equal(SectionCeilingKinds.Step, step.Part.TypeId);
            Assert.Equal("2765^0", Text(SectionCeilings.Read(Change(step, new SectionPartPatch { TypeId = SectionCeilingKinds.Step }).Outline)!.Value.Spans));

            // Khe rèm: đầu trái trước, bấm nữa là bỏ.
            (SectionPart Part, List<Vector2> Outline) curtain = Change(flat, new SectionPartPatch { TypeId = SectionCeilingKinds.Curtain });
            Assert.Equal("200^150 2565^0", Text(SectionCeilings.Read(curtain.Outline)!.Value.Spans));
            Assert.Equal("2565^0 200^150", Text(SectionCeilings.Read(Change(curtain, new SectionPartPatch { Flip = true }).Outline)!.Value.Spans));

            // Gõ cao trần: cả tấm dời theo.
            List<Vector2> lower = Change(step, new SectionPartPatch { Height = 3000 }).Outline;
            Assert.Equal(3000, lower.Min(p => p.Y), 6);
            Assert.Equal(3110, lower.Max(p => p.Y), 6);

            // Dày tấm: mặt dưới đứng yên.
            (SectionPart Part, List<Vector2> Outline) thick = Change(step, new SectionPartPatch { Width = 13 });
            Assert.Equal(3200, thick.Outline.Min(p => p.Y), 6);
            Assert.Equal(13, SectionCeilings.Read(thick.Outline)!.Value.Thickness, 6);

            // Bỏ rìa thấp: mặt trần cao không nhúc nhích.
            (SectionPart Part, List<Vector2> Outline) all = Change(Change(step, new SectionPartPatch { CeilingKey = "span.0", CeilingValue = 0 }), new SectionPartPatch { CeilingKey = "span.1", CeilingValue = 0 });
            Assert.Equal(3300, all.Outline.Min(p => p.Y), 6);
            Assert.Equal("2765^0", Text(SectionCeilings.Read(all.Outline)!.Value.Spans));
        }

        [Fact]
        public void PanelEdits_ToggleCovesAndFrame_AndLeaveFreeShapesAlone()
        {
            (SectionPart Part, List<Vector2> Outline) step = Drawn(new[] { 600d, 0, 150, 60 }, new[] { 1565d, 100, 150, 60 }, new[] { 600d });
            (SectionPart Part, List<Vector2> Outline) plain = Change(step, new SectionPartPatch { Cove = false });
            Assert.Equal("600^0 1565^100 600^0", Text(SectionCeilings.Read(plain.Outline)!.Value.Spans));
            Assert.Equal("600^0~150/60 1565^100~150/60 600^0", Text(SectionCeilings.Read(Change(plain, new SectionPartPatch { Cove = true }).Outline)!.Value.Spans));

            SectionPart hidden = Change(step, new SectionPartPatch { Frame = false }).Part;
            Assert.True(hidden.Ceiling!.IsOff("frame") && hidden.Ceiling.IsOff("hanger.3") && !hidden.Ceiling.IsOff("led.1"));
            Assert.Empty(hidden.MaterialId);

            List<Vector2> free = step.Outline.ToList();
            free.Insert(1, new Vector2(1300, 3150));
            SectionPart next = step.Part.Clone();
            SectionPartEdits.Apply(next, new SectionPartPatch { CeilingKey = "span.0", CeilingValue = 700 }, Types);
            Assert.Null(SectionPartEdits.Outline(step.Part, next, free));
        }

        [Fact]
        public void View_OnlyChangesTheStroke()
        {
            (SectionPart Part, List<Vector2> Outline) flat = Drawn(new[] { 2765d });
            SectionPart seen = Change(flat, new SectionPartPatch { View = DrawViews.Elevation }).Part;
            Assert.False(seen.IsCut);
            Assert.Empty(seen.MaterialId);
            Assert.True(Change((seen, flat.Outline), new SectionPartPatch { View = DrawViews.Section }).Part.IsCut);
        }

        /// <summary>Nút Lật, nút Xoay chỉ hiện khi bấm vào có tác dụng.</summary>
        [Fact]
        public void FlipAndTurn_AreOffered_OnlyWhenTheyChangeSomething()
        {
            SectionCeiling Room(string shape) => SectionCeilings.Fill(SectionCeilings.Template(shape), shape, T, 2765, 900)!;
            Assert.False(SectionCeilings.CanMirror(null) || SectionCeilings.CanMirror(Room(SectionCeilingKinds.Flat)) || SectionCeilings.CanMirror(Room(SectionCeilingKinds.Step)));
            Assert.True(SectionCeilings.CanMirror(Room(SectionCeilingKinds.Curtain)) && SectionCeilings.CanMirror(Room(SectionCeilingKinds.Led)));
            Assert.False(SectionCeilings.CanMirror(SectionCeilings.Template(SectionCeilingKinds.Curtain))); // mẫu: khe theo con trỏ

            Assert.False(SectionCeilings.CanTurn(null) || SectionCeilings.CanTurn(Room(SectionCeilingKinds.Flat)) || SectionCeilings.CanTurn(Room(SectionCeilingKinds.Curtain)) || SectionCeilings.CanTurn(Room(SectionCeilingKinds.Led)));
            foreach (SectionCeiling step in new[] { Room(SectionCeilingKinds.Step), SectionCeilings.Template(SectionCeilingKinds.Step) })
            {
                string was = Text(step.Spans);
                Assert.True(SectionCeilings.CanTurn(step));
                Assert.Equal(was, Text(step.Spans)); // hỏi thôi, chưa đổi
                Assert.False(SectionCeilings.IsMiddleLow(step));
                SectionCeilings.Turn(step);
                Assert.True(SectionCeilings.IsMiddleLow(step));
            }
        }

        [Fact]
        public void Names_FollowWhatIsBeingDrawn()
        {
            string Drawing(string shape) => SectionPartNames.Of(new SectionPart { Kind = SectionCeilingKinds.Ceiling, TypeId = shape, Ceiling = SectionCeilings.Template(shape) });
            Assert.Equal(new[] { "Trần phẳng", "Trần giật cấp", "Khe rèm", "Khe LED" }, SectionCeilingKinds.Shapes.Select(Drawing));
            Assert.Equal("Trần", SectionPartNames.Of(new SectionPart { Kind = SectionCeilingKinds.Ceiling, TypeId = SectionCeilingKinds.Step, Ceiling = Of(new[] { 2765d }) }));
            Assert.Equal("khe LED", SectionPartNames.InText("Khe LED"));
        }

        [Fact]
        public void Setup_RemembersTheNumbersOfEachShape_InBothViews()
        {
            SectionSetup setup = SectionSetup.Start(null, SectionCeilingKinds.Ceiling, DrawViews.Section, Types, SectionCeilingKinds.Step, 25);
            Assert.True(setup.Part.IsCut && setup.Part.IsCeiling);
            Assert.Equal(SectionCeilingKinds.Step, setup.Part.TypeId);
            Assert.Equal(25, setup.Part.Scale);
            setup.Apply(new SectionPartPatch { CeilingKey = "span.0", CeilingValue = 450 }, Types);
            setup.Apply(new SectionPartPatch { Frame = false }, Types);
            setup.Apply(new SectionPartPatch { Height = 2800 }, Types);
            Assert.Equal(2800, setup.FixedHeight);
            Assert.Equal("450^0~150/60 0^100~150/60 450^0", Text(setup.Part.Ceiling!.Spans));

            // Số vừa gõ được cất vào "kiểu" (bên gọi nhớ trên máy) → lần sau, kể cả ở mặt đứng, ra đúng số đó.
            List<SectionType> kept = Types.Select(t => t.Id == SectionCeilingKinds.Step ? SectionType.Ceiling(t.Id, setup.Part.Width, SectionCeilings.Copy(setup.Part.Ceiling)) : t).ToList();
            SectionSetup again = SectionSetup.Start(setup, SectionCeilingKinds.Ceiling, DrawViews.Elevation, kept, SectionCeilingKinds.Step, 25);
            Assert.True(again.Part.IsCut); // mặt đứng cũng cắt qua trần
            Assert.Equal("450^0~150/60 0^100~150/60 450^0", Text(again.Part.Ceiling!.Spans));
            Assert.True(again.Part.Ceiling.IsOff("hanger.1"));
            Assert.Equal(2800, again.FixedHeight);

            again.Apply(new SectionPartPatch { TypeId = SectionCeilingKinds.Led }, kept);
            Assert.Equal("0^0~150/60 150^200~150/60 0^0", Text(again.Part.Ceiling.Spans));
            Assert.True(again.Part.Ceiling.IsOff("hanger.1")); // tắt khung là của người dùng, không của hình
            again.Apply(new SectionPartPatch { Touch = true }, kept);
            Assert.Equal(0, again.FixedHeight);
        }
    }
}
