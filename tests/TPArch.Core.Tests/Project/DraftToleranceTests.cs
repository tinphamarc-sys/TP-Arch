using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Sai số bản vẽ 4 mm (spec deploy-precision P1, người dùng chốt 16/12): nét / mốc dim lệch ≤ 4 mm là một.</summary>
    public class DraftToleranceTests
    {
        private static Segment2 H(double x0, double x1, double y) => new Segment2(new Vector2(x0, y), new Vector2(x1, y));

        [Fact]
        public void Section_Merge_Joins_Parallel_Lines_Within_4mm_On_Longest_Row()
        {
            List<Segment2> merged = SectionCutter.Merge(new[] { H(0, 1000, 100), H(500, 1500, 103), H(0, 1000, 300) });

            Assert.Equal(2, merged.Count);
            Segment2 joined = merged.Single(s => s.Start.Y < 200);
            Assert.Equal(100, joined.Start.Y, 6); // hàng của đoạn dài nhất (đoạn đầu, 1000 = 1000 → đoạn gặp trước)
            Assert.Equal(0, joined.Start.X, 6);
            Assert.Equal(1500, joined.End.X, 6);
        }

        [Fact]
        public void Section_Merge_Keeps_Lines_5mm_Apart_And_Gaps()
        {
            // Khe LED 5 mm, tấm 9 mm: chi tiết thật → vẫn hai nét; hở 10 mm trên cùng hàng → hai đoạn.
            Assert.Equal(2, SectionCutter.Merge(new[] { H(0, 1000, 100), H(0, 1000, 105) }).Count);
            Assert.Equal(2, SectionCutter.Merge(new[] { H(0, 1000, 100), H(1010, 2000, 100) }).Count);
        }

        [Fact]
        public void Section_Merge_Does_Not_Chain_Rows()
        {
            // 0 / 3 / 6 / 9 mm: không nối dây chuyền thành một nét — mỗi cụm tính từ hàng đầu cụm.
            List<Segment2> merged = SectionCutter.Merge(new[] { H(0, 100, 0), H(0, 100, 3), H(0, 100, 6), H(0, 100, 9) });

            Assert.Equal(2, merged.Count);
        }

        [Fact]
        public void Duplicate_Line_3mm_Off_Polyline_Edge_Is_Removed()
        {
            var view = new RoomViewDrawing();
            var block = new DeployPolyline { Closed = true, Kind = DeployStroke.Cut };
            block.Points.AddRange(new[] { new Vector2(0, 0), new Vector2(200, 0), new Vector2(200, 2800), new Vector2(0, 2800) });
            block.Bulges.AddRange(new[] { 0.0, 0, 0, 0 });
            view.Polylines.Add(block);
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(203, 0), new Vector2(202.5, 2800)), DeployStroke.Visible, new DeploySource(SolidKinds.Wall, "w2"))); // mép tường bên lệch 3 mm
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(209, 0), new Vector2(209, 2800)), DeployStroke.Visible, new DeploySource(SolidKinds.Wall, "w3"))); // 9 mm: nét thật

            RoomDeployRules.RemoveDuplicateLines(view);

            Assert.Single(view.Lines);
            Assert.Equal(209, view.Lines[0].Line.Start.X, 6);
        }

        [Fact]
        public void Collinear_Pieces_Of_One_Component_Within_4mm_Become_One_Line()
        {
            var view = new RoomViewDrawing();
            var source = new DeploySource(SolidKinds.Wall, "w1");
            view.Lines.Add(new DeployLine(H(0, 1000, 2700), DeployStroke.Visible, source));
            view.Lines.Add(new DeployLine(H(1003, 2000, 2702.5), DeployStroke.Visible, source)); // nối tiếp, lệch 2,5 mm, hở 3 mm

            RoomDeployRules.RemoveDuplicateLines(view);

            DeployLine line = Assert.Single(view.Lines);
            Assert.Equal(0, line.Line.Start.X, 6);
            Assert.Equal(2000, line.Line.End.X, 1);
        }

        [Fact]
        public void Perpendicular_Short_Line_Is_Not_Swallowed()
        {
            var view = new RoomViewDrawing();
            var source = new DeploySource(SolidKinds.Wall, "w1");
            view.Lines.Add(new DeployLine(H(0, 1000, 0), DeployStroke.Visible, source));
            view.Lines.Add(new DeployLine(new Segment2(new Vector2(500, -3), new Vector2(500, 3)), DeployStroke.Thin, source));

            RoomDeployRules.RemoveDuplicateLines(view);

            Assert.Equal(2, view.Lines.Count);
        }

        [Fact]
        public void Dim_Stations_Within_4mm_Are_One()
        {
            // Mặt tường 2175 / 2178 (bắt điểm lệch 3 mm) → một mốc: không ra dim "3".
            List<List<double>> rows = RoomDeployRules.DimRows(new[] { 0.0, 2175, 2178, 2400 }, new[] { 0.0, 2400 }, new double[0]);

            Assert.Equal(new[] { 0.0, 2175, 2400 }, rows[0]);
            Assert.Equal(new[] { 0.0, 2175, 2180, 2400 }, RoomDeployRules.DimRows(new[] { 0.0, 2175, 2180, 2400 }, new[] { 0.0, 2400 }, new double[0])[0]);
        }
    }
}
