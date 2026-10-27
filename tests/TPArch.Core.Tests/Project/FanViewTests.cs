using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Tests.Grids;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mặt cắt / trích đoạn qua lưới quạt + cung, dim trục theo nhóm xiên trong trích đoạn (G4).</summary>
    public class FanViewTests
    {
        /// <summary>Mẫu "Quạt 90°" tâm (0, 0): trục 1–7 bước 15° từ 0°, cung A–C R6000 / 9000 / 12000.</summary>
        private static PlacedGrid Fan() => new PlacedGrid(GridTemplates.Find("fan")!.Build(), 0, 0, 0);

        [Fact]
        public void Section_Line_Crosses_Arcs_And_Rays()
        {
            // Đường cắt ngang y = 3000 từ x = −1000 → 15000: cắt các cung một lần mỗi cung + vài tia.
            List<AxisCrossing> crossings = SectionRules.AxisCrossings(Fan(), new Vector2(-1000, 3000), new Vector2(15000, 3000));

            foreach ((string name, double radius) in new[] { ("A", 6000.0), ("B", 9000.0), ("C", 12000.0) })
            {
                AxisCrossing c = Assert.Single(crossings, x => x.Name == name);
                Assert.Equal(Math.Sqrt((radius * radius) - (3000 * 3000)) + 1000, c.Station, 3);
            }

            Assert.Contains(crossings, c => c.Name == "2"); // tia 15° qua y = 3000 tại x ≈ 11196
            Assert.Equal(crossings.OrderBy(c => c.Station).Select(c => c.Name), crossings.Select(c => c.Name));

            // Mặt đứng (kéo dài trục): cung thành cả đường tròn → cắt hai lần.
            List<AxisCrossing> extended = SectionRules.AxisCrossings(Fan(), new Vector2(-20000, 3000), new Vector2(20000, 3000), extendAxes: true);
            Assert.Equal(2, extended.Count(c => c.Name == "A"));
        }

        [Fact]
        public void Detail_Clips_Arcs_Into_Pieces()
        {
            // Vùng 4000 × 4000 tâm (6000, 3000) — cung A (R6000) đi qua.
            List<ClippedAxis> axes = DetailRules.ClipAxes(Fan(), new Vector2(6000, 3000), 0, 4000, 4000);
            ClippedAxis arc = Assert.Single(axes, a => a.Name == "A");
            Assert.NotNull(arc.Arc);
            Assert.Equal(6000, arc.Arc!.Radius, 6);
            Assert.True(arc.Arc.Start.X >= -2000 - 1e-6 && arc.Arc.Start.X <= 2000 + 1e-6);
            Assert.True(Math.Abs(arc.Arc.PointAt(0.5).X) <= 2000 && Math.Abs(arc.Arc.PointAt(0.5).Y) <= 2000);

            var view = new DetailView { CenterX = 6000, CenterY = 3000, Width = 4000, Height = 4000, PlanScale = 100, DetailScale = 50, Name = "TĐ1" };
            DetailLayout layout = DetailRules.Layout(view, axes, 250, 300, "TL 1:50");
            Assert.Single(layout.Arcs, a => Math.Abs(a.Radius - 12000) < 1e-6); // phóng 2 lần
            Assert.Contains(layout.Bubbles, b => b.Name == "A");
        }

        [Fact]
        public void Detail_Dims_Oblique_Group_Perpendicular()
        {
            // Lưới xoay 30° cả khối + trục lẻ → nhóm trục xiên so với vùng trích (vùng không xoay).
            GridSystem system = GridTestData.Rectangle();
            foreach (GridGroup g in system.Groups)
            {
                g.Angle += Angles.ToRadians(30);
            }

            var placed = new PlacedGrid(system, 0, 0, 0);
            List<ClippedAxis> axes = DetailRules.ClipAxes(placed, new Vector2(4000, 6000), 0, 9000, 6000);
            var view = new DetailView { CenterX = 4000, CenterY = 6000, Width = 9000, Height = 6000, PlanScale = 100, DetailScale = 100, Name = "TĐ2" };
            DetailLayout layout = DetailRules.Layout(view, axes, 250, 300, "TL 1:100");

            List<DimLine> oblique = layout.Dims.Where(d => d.TextRotation.HasValue).ToList();
            Assert.NotEmpty(oblique);
            Assert.Contains(oblique, d => d.Text == "3600");
            Vector2 axisDirection = Angles.Direction(Angles.ToRadians(120)); // trục dọc xoay 30°
            Assert.All(oblique.Where(d => d.Text == "3600"), d => Assert.Equal(0, (d.B - d.A).Normalized().Dot(axisDirection), 6));
        }
    }
}
