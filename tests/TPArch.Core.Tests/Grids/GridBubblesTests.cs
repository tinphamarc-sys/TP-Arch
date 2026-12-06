using System;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridBubblesTests
    {
        private static string Id(GridSystem s, string name) => GridTestData.Id(s, name);

        private static LaidOutAxis Laid(GridSystem s, string name) =>
            GridLayout.Compute(s, new GridLayoutOptions { BubbleRadius = 400 }).Axis(Id(s, name))!;

        [Fact]
        public void Side_Toggle_Hides_Every_Parallel_End_On_That_Side()
        {
            GridSystem system = GridTestData.Rectangle(); // trục 1–5 dọc: đầu đầu dưới (y = −1500), đầu cuối trên (y = 10500)
            GridTableResult result = GridBubbles.SetSide(system, Id(system, "2"), true, false);

            Assert.True(result.Ok);
            foreach (string name in new[] { "1", "2", "3", "4", "5" })
            {
                LaidOutAxis axis = Laid(result.System, name);
                Assert.Single(axis.Bubbles);
                Assert.True(axis.Bubbles[0].Y < 0); // còn bóng dưới
                Assert.Null(axis.Definition.Bubble); // không thành bóng riêng
            }

            Assert.Equal(2, Laid(result.System, "A").Bubbles.Count); // trục ngang không đổi
            Assert.Single(result.System.BubbleSides!);

            GridSystem back = GridBubbles.SetSide(result.System, Id(system, "4"), true, true).System;
            Assert.Equal(2, Laid(back, "1").Bubbles.Count);
            Assert.Single(back.BubbleSides!); // thay luật cũ, không chồng thêm
        }

        [Fact]
        public void Side_Rule_Applies_To_Axis_Added_Later_And_Survives_Clone()
        {
            GridSystem system = GridBubbles.SetSide(GridTestData.Rectangle(), Id(GridTestData.Rectangle(), "1"), false, false).System; // tắt bóng dưới
            GridTableResult added = GridAxisEdits.AddOffset(system, Id(system, "2"), 1200, "2a");

            Assert.True(added.Ok);
            LaidOutAxis sub = Laid(added.System, "2a");
            Assert.Single(sub.Bubbles);
            Assert.True(sub.Bubbles[0].Y > 10500);
            Assert.Single(added.System.Clone().BubbleSides!);
        }

        [Fact]
        public void Own_Axis_Keeps_Its_Bubbles_And_Toggles_Alone()
        {
            GridSystem system = GridTestData.Rectangle();
            GridSystem own = GridBubbles.SetOwn(system, Id(system, "3"), true).System;
            Assert.Equal(GridAxisDef.BubbleBoth, own.FindAxis(Id(system, "3"))!.Bubble);

            GridSystem side = GridBubbles.SetSide(own, Id(own, "2"), true, false).System;
            Assert.Equal(2, Laid(side, "3").Bubbles.Count); // bóng riêng không theo phía
            Assert.Single(Laid(side, "2").Bubbles);

            GridSystem alone = GridBubbles.SetSide(side, Id(side, "3"), false, false).System;
            Assert.Equal(GridAxisDef.BubbleEnd, alone.FindAxis(Id(side, "3"))!.Bubble);
            Assert.Single(Laid(alone, "1").Bubbles); // trục khác giữ bóng dưới
            Assert.True(Laid(alone, "1").Bubbles[0].Y < 0);

            GridSystem shared = GridBubbles.SetOwn(alone, Id(alone, "3"), false).System;
            Assert.Null(shared.FindAxis(Id(alone, "3"))!.Bubble);
            Assert.Single(Laid(shared, "3").Bubbles); // về theo phía: trên đã tắt
            Assert.True(Laid(shared, "3").Bubbles[0].Y < 0);
        }

        [Fact]
        public void Radial_Group_Toggles_By_Group_And_End()
        {
            GridSystem system = GridTestData.Fan(); // quạt 9–12: mặc định chỉ đầu ngoài
            Assert.Single(Laid(system, "10").Bubbles);

            GridSystem both = GridBubbles.SetSide(system, Id(system, "10"), false, true).System;
            foreach (string name in new[] { "9", "10", "11", "12" })
            {
                Assert.Equal(2, Laid(both, name).Bubbles.Count);
            }

            Assert.Equal(2, Laid(both, "1").Bubbles.Count); // nhà phố không đổi
            Assert.Equal(2, Laid(both, "A").Bubbles.Count);
        }

        [Fact]
        public void Concentric_Arcs_Share_A_Side()
        {
            GridSystem system = GridTestData.Fan();
            GridSystem hidden = GridBubbles.SetSide(system, Id(system, "F"), true, false).System;
            foreach (string name in new[] { "E", "F", "G" })
            {
                Assert.Single(Laid(hidden, name).Bubbles);
            }
        }

        [Fact]
        public void State_And_Labels_Follow_Screen_Direction()
        {
            GridSystem system = GridBubbles.SetSide(GridTestData.Rectangle(), Id(GridTestData.Rectangle(), "1"), true, false).System;
            GridBubbleState state = GridBubbles.State(system, Id(system, "1"))!;

            Assert.True(state.Start);
            Assert.False(state.End);
            Assert.False(state.Own);
            Assert.Equal(("Dưới", "Trên"), GridBubbles.SideLabels(state));
            Assert.Equal(("Phải", "Trái"), GridBubbles.SideLabels(state, Math.PI / 2));
            Assert.Equal("Trái", GridBubbles.SideLabel(new Vector2(-1, 0.2)));
            Assert.False(GridAxisEdits.Info(system, Id(system, "1"))!.Bubbles!.End);
        }

        [Fact]
        public void Rotated_Placement_Keeps_Side_Rule()
        {
            GridSystem system = GridBubbles.SetSide(GridTestData.Rectangle(), Id(GridTestData.Rectangle(), "1"), true, false).System;
            var placed = new PlacedGrid(system, 5000, 2000, 0.6);
            GridLayoutResult world = placed.Layout(400);

            Assert.Single(world.Axis(Id(system, "3"))!.Bubbles);
            Assert.Equal(2, world.Axis(Id(system, "B"))!.Bubbles.Count);
            Assert.Equal(Math.PI / 2, system.BubbleSides![0].Direction, 9); // dữ liệu cục bộ không đổi (xoay chỉ ở bản thế giới)
        }

        [Fact]
        public void Copy_Bubbles_Takes_Both_Ends_And_Sides()
        {
            GridSystem from = GridBubbles.SetSide(GridTestData.Rectangle(), Id(GridTestData.Rectangle(), "1"), true, false).System;
            from.BubbleBothEnds = false;
            var to = new GridSystem();
            to.CopyBubbles(from);

            Assert.False(to.BubbleBothEnds);
            Assert.Single(to.BubbleSides!);
            Assert.NotSame(from.BubbleSides![0], to.BubbleSides![0]);
            Assert.Equal(GridAxisDef.BubbleNone, GridBubbles.Mode(false, false));
            Assert.Equal(GridAxisDef.BubbleStart, GridBubbles.Mode(true, false));
        }

        [Fact]
        public void Missing_Axis_Is_An_Error()
        {
            GridSystem system = GridTestData.Rectangle();
            Assert.False(GridBubbles.SetSide(system, "x", true, false).Ok);
            Assert.False(GridBubbles.SetOwn(system, "x", true).Ok);
            Assert.Null(GridBubbles.State(system, "x"));
        }
    }
}
