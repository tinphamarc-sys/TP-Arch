using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Trục từ nét + bóng trục đối tác khi chuẩn hóa xref (X4) — dữ liệu thật file ABC_MB_T1_XREF.</summary>
    public class XrefGridTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        /// <summary>Nét trục layer "…A.GRID": 5 trục dọc (trục 4 lệch phần lẻ …,142), trục B ngang, trục A XIÊN.</summary>
        private static List<Curve2> SampleAxes() => new List<Curve2>
        {
            Curve2.Line(P(110249.24, 106744.53), P(110249.24, 116755.596)),
            Curve2.Line(P(115249.24, 106744.53), P(115249.24, 116755.596)),
            Curve2.Line(P(119299.24, 106744.53), P(119299.24, 116755.596)),
            Curve2.Line(P(122899.142, 106744.53), P(122899.142, 116755.596)),
            Curve2.Line(P(127149.24, 106744.53), P(127149.24, 116755.596)),
            Curve2.Line(P(130393.301, 114999.749), P(108627.662, 114999.749)),
            Curve2.Line(P(108627.662, 107690.187), P(130393.301, 108112.688)),
        };

        /// <summary>Bóng trục DPG_KI HIEU TRUC (tâm khung bao + chữ).</summary>
        private static List<(Vector2, string)> SampleBubbles() => new List<(Vector2, string)>
        {
            (P(110249, 117101), "1"), (P(115249, 117101), "2"), (P(119299, 117101), "3"), (P(122899, 117101), "4"), (P(127149, 117101), "5"),
            (P(108284, 115000), "B"), (P(130716, 115000), "B"), (P(108364, 107720), "A"), (P(130669, 108113), "A"),
        };

        [Fact]
        public void Partner_Axes_Snap_To_The_Wall_Grid_And_Take_Their_Bubble_Names()
        {
            List<Curve2> curves = XrefGrid.Snap(SampleAxes(), (0.24, 0.749));
            Assert.Equal(122899.24, curves[3].Start.X, 6); // khoảng 3599,902 → 3600
            Assert.Equal(108112.688, curves[6].End.Y, 6);   // trục xiên giữ nguyên

            PlacedGrid placed = GridCurves.Import(curves, null, out _)!;
            XrefGrid.ReachLoneAxes(placed.System);
            int named = XrefGrid.ApplyNames(placed, SampleBubbles());

            Assert.Equal(7, named);
            Assert.Equal(new[] { "1", "2", "3", "4", "5", "A", "B" }, placed.System.Axes.Select(a => a.Name).OrderBy(n => n));
            GridLayoutResult layout = GridLayout.Compute(placed.System);
            LaidOutAxis axis4 = layout.Axes.Single(a => a.Name == "4");
            Assert.Equal(122899.24, placed.ToWorld(axis4.Curve.Start).X, 6);
            // Trục 1–5 kéo tới trục A xiên và B một mình (trước: dài mặc định 6000, bóng nằm giữa nhà).
            foreach (LaidOutAxis axis in layout.Axes.Where(a => a.Name.Length == 1 && char.IsDigit(a.Name[0])))
            {
                Assert.True(System.Math.Max(placed.ToWorld(axis.Curve.Start).Y, placed.ToWorld(axis.Curve.End).Y) > 114999.749, axis.Name);
                Assert.True(System.Math.Min(placed.ToWorld(axis.Curve.Start).Y, placed.ToWorld(axis.Curve.End).Y) < 107721, axis.Name);
            }
            string? dump = System.Environment.GetEnvironmentVariable("TPA_GRID_DUMP");
            if (!string.IsNullOrEmpty(dump))
            {
                System.IO.File.WriteAllLines(dump!, layout.Axes.Select(x => x.Name + " " + placed.ToWorld(x.Curve.Start) + " -> " + placed.ToWorld(x.Curve.End)
                    + " core " + (x.Core is null ? "-" : placed.ToWorld(x.Core.Start) + " -> " + placed.ToWorld(x.Core.End))));
            }
        }

        [Fact]
        public void Shared_Grid_Comes_From_The_First_Xref_Only()
        {
            PlacedGrid placed = GridCurves.Import(SampleAxes(), null, out _)!;

            Assert.NotNull(XrefGrid.SharedAfter(ProjectModel.DefaultGrid(), placed.System, out string note));
            Assert.Contains("lưới chung", note);
            Assert.Null(XrefGrid.SharedAfter(placed.System, placed.System.Clone(), out _));
            Assert.Null(XrefGrid.SharedAfter(placed.System, ProjectModel.DefaultGrid(), out _));
        }
    }
}
