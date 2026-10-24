using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;
using static TPArch.Core.Tests.Grids.GridTestData;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Gợi ý gộp nét CAD / trục lẻ thành nhóm (spec grid-v2 mục Hình học 9, Giao diện 5).</summary>
    public class GridSuggestTests
    {
        /// <summary>Nét CAD của nhà phố 4 × 3 nhịp, vẽ tay hơi lệch (0,02°, lệch vị trí 1 mm).</summary>
        private static List<Curve2> SketchRectangle()
        {
            var curves = new List<Curve2>();
            for (int i = 0; i < 4; i++)
            {
                double x = (i * 3600) + (i == 2 ? 1 : 0);
                double skew = i == 1 ? Math.Tan(0.02 * Deg) * 12000 : 0;
                curves.Add(Curve2.Line(new Vector2(x, -1500), new Vector2(x + skew, 10500)));
            }

            for (int j = 0; j < 3; j++)
            {
                curves.Add(Curve2.Line(new Vector2(12300, j * 4500), new Vector2(-1500, j * 4500))); // vẽ ngược chiều
            }

            return curves;
        }

        [Fact]
        public void Sketch_Lines_Become_Two_Parallel_Groups_With_Rounded_Spacings()
        {
            List<GridSuggestion> suggestions = GridSuggest.Suggest(SketchRectangle());

            Assert.Equal(2, suggestions.Count);
            GridSuggestion vertical = suggestions.Single(s => s.NearVertical);
            Assert.Equal(new[] { 0, 1, 2, 3 }, vertical.Indices);
            Assert.Equal(new[] { 3600.0, 3600, 3600 }, vertical.Spacings);
            Assert.Equal(GridGroup.RightSide, vertical.Side);
            GridSuggestion horizontal = suggestions.Single(s => !s.NearVertical);
            Assert.Equal(new[] { 4500.0, 4500 }, horizontal.Spacings);
            Assert.Contains("3x3600", vertical.Description);
        }

        [Fact]
        public void To_System_Names_And_Crosses_Groups()
        {
            List<Curve2> curves = SketchRectangle();
            GridSystem system = GridSuggest.ToSystem(curves, GridSuggest.Suggest(curves));
            GridLayoutResult layout = GridLayout.Compute(system);

            Assert.Empty(system.Validate());
            Assert.Equal(new[] { "1", "2", "3", "4", "A", "B", "C" }, system.Axes.Select(a => a.Name));
            Assert.Equal(12, layout.Nodes.Count);
            Assert.Contains(layout.Nodes, n => n.Name == "B-2" && n.Point.IsEqualTo(new Vector2(3600, 4500), 1e-6));
        }

        [Fact]
        public void Same_Direction_Wings_That_Do_Not_Overlap_Become_Separate_Groups()
        {
            var curves = new List<Curve2>
            {
                Curve2.Line(new Vector2(0, 0), new Vector2(0, 6000)),
                Curve2.Line(new Vector2(3000, 0), new Vector2(3000, 6000)),
                Curve2.Line(new Vector2(0, 20000), new Vector2(0, 26000)), // cánh thứ hai, cùng phương, không chồng theo phương trục
                Curve2.Line(new Vector2(4000, 20000), new Vector2(4000, 26000)),
            };
            List<GridSuggestion> suggestions = GridSuggest.Suggest(curves);

            Assert.Equal(2, suggestions.Count);
            Assert.Contains(suggestions, s => s.Spacings.SequenceEqual(new[] { 3000.0 }));
            Assert.Contains(suggestions, s => s.Spacings.SequenceEqual(new[] { 4000.0 }));
        }

        [Fact]
        public void Near_Duplicate_Line_Is_Left_As_Free_Axis()
        {
            var curves = new List<Curve2>
            {
                Curve2.Line(new Vector2(0, 0), new Vector2(0, 6000)),
                Curve2.Line(new Vector2(2, 0), new Vector2(2, 6000)),
                Curve2.Line(new Vector2(3000, 0), new Vector2(3000, 6000)),
            };
            List<GridSuggestion> suggestions = GridSuggest.Suggest(curves);
            GridSystem system = GridSuggest.ToSystem(curves, suggestions);

            Assert.Equal(new[] { 0, 2 }, suggestions.Single().Indices);
            Assert.Contains(system.Axes, a => a.Name == "X1" && a.Line != null);
        }

        [Fact]
        public void Fan_Lines_And_Arcs_Become_Radial_And_Linked_Concentric()
        {
            var center = new Vector2(1000, 1000);
            var curves = new List<Curve2>();
            foreach (double deg in new[] { 0.0, 30.02, 60, 90 })
            {
                Vector2 u = Angles.Direction(deg * Deg);
                curves.Add(Curve2.Line(center + (u * 4500), center + (u * 11500)));
            }

            curves.Add(Curve2.Arc(center + new Vector2(1, 0), 6000, -0.1, (Math.PI / 2) + 0.2));
            curves.Add(Curve2.Arc(center, 8001, -0.1, (Math.PI / 2) + 0.2));

            List<GridSuggestion> suggestions = GridSuggest.Suggest(curves);
            GridSuggestion fan = suggestions.Single(s => s.Kind == GridGroupKind.Radial);
            GridSuggestion arcs = suggestions.Single(s => s.Kind == GridGroupKind.Concentric);

            Assert.Equal(new[] { 0, 1, 2, 3 }, fan.Indices);
            Assert.All(fan.Steps, st => Assert.Equal(30 * Deg, st, 9)); // 30,02° làm tròn về 30°
            Assert.Equal(new[] { 6000.0, 8000 }, arcs.Radii);

            GridSystem system = GridSuggest.ToSystem(curves, suggestions);
            Assert.Equal(system.Groups.Single(g => g.Kind == GridGroupKind.Radial).Id, system.Groups.Single(g => g.Kind == GridGroupKind.Concentric).Center);
            Assert.Equal(8, GridLayout.Compute(system).Nodes.Count);
        }

        [Fact]
        public void Suggest_Never_Changes_Input_And_Needs_Two_Lines()
        {
            var single = new List<Curve2> { Curve2.Line(Vector2.Zero, new Vector2(0, 5000)) };

            Assert.Empty(GridSuggest.Suggest(single));
            Assert.Single(GridSuggest.ToSystem(single, new GridSuggestion[0]).Axes);
        }
    }
}
