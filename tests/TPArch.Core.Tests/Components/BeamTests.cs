using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    public class BeamTests
    {
        private static BeamType T220x400 => ComponentFixtures.Beams()[1];

        [Fact]
        public void Defaults_Are_Valid_With_Fixed_Ids()
        {
            List<BeamType> types = BeamRules.Defaults();

            Assert.Empty(BeamRules.Validate(types));
            Assert.Equal(types.Select(t => t.Id), BeamRules.Defaults().Select(t => t.Id));
            // Quy chuẩn 07/11: tiết diện thông dụng nhà ở, bước 50 mm.
            Assert.Equal(new[] { "DM200x300", "DM200x400", "DM250x400", "DM250x500", "DM300x600" }, types.Select(t => t.Code));
        }

        [Fact]
        public void NextCode_And_Validate()
        {
            List<BeamType> types = ComponentFixtures.Beams();

            Assert.Equal("DM220x400-2", BeamRules.NextCode(types, 220, 400));
            Assert.Equal("DM250x500", BeamRules.NextCode(types, 250, 500));

            types[0].Code = "dm220x400";
            types[2].Depth = 0;
            IReadOnlyList<string> errors = BeamRules.Validate(types);
            Assert.Contains(errors, e => e.Contains("trùng"));
            Assert.Contains(errors, e => e.Contains("> 0"));
        }

        [Fact]
        public void Create_Sets_Axis_And_Section()
        {
            Beam beam = BeamRules.Create(T220x400, new Vector2(0, 0), new Vector2(0, 3000), 0, "1/A-B");

            Assert.Equal(3000, beam.Length, 6);
            Assert.Equal(Math.PI / 2, beam.Angle, 9);
            Assert.Equal(0, beam.End.X, 6);
            Assert.Equal(3000, beam.End.Y, 6);
            Assert.Equal(220, beam.Width);
            Assert.Equal(400, beam.Depth);
            Assert.Throws<ArgumentException>(() => BeamRules.Create(T220x400, Vector2.Zero, Vector2.Zero, 0, string.Empty));
        }

        [Fact]
        public void Corners_Use_Offset_To_Left()
        {
            Beam beam = BeamRules.Create(T220x400, new Vector2(0, 0), new Vector2(1000, 0), 110, string.Empty);

            List<Vector2> c = BeamRules.Corners(beam);
            Assert.Equal(0, c.Min(p => p.Y), 6);
            Assert.Equal(220, c.Max(p => p.Y), 6);
        }

        [Fact]
        public void ApplyLevel_And_ApplyTo()
        {
            Beam beam = BeamRules.Create(T220x400, Vector2.Zero, new Vector2(1000, 0), 0, string.Empty);
            BeamRules.ApplyLevel(beam, "L1", 3600);
            Assert.Equal(3600, beam.TopElevation);
            Assert.Equal(3200, beam.BottomElevation);

            Assert.True(BeamRules.ApplyTo(ComponentFixtures.Beams()[3], beam));
            Assert.Equal(300, beam.Width);
            Assert.Equal(1000, beam.Length, 6);

            beam.TopByLevel = false;
            BeamRules.ApplyLevel(beam, "L2", 7200);
            Assert.Equal(3600, beam.TopElevation);
        }

        [Fact]
        public void T_Junction_Trims_Branch_And_Opens_Main()
        {
            Beam main = BeamRules.Create(T220x400, new Vector2(-2000, 0), new Vector2(2000, 0), 0, string.Empty);
            Beam branch = BeamRules.Create(T220x400, new Vector2(0, 0), new Vector2(0, 3000), 0, string.Empty);

            List<Segment2> branchEdges = BeamRules.VisibleEdges(branch, new[] { (IReadOnlyList<Vector2>)BeamRules.Corners(main) });
            // Hai mép dọc bắt đầu từ mép dầm chính (y = 110), nắp đầu bị che, nắp cuối còn.
            Assert.Equal(3, branchEdges.Count);
            Assert.All(branchEdges, s => Assert.True(Math.Min(s.Start.Y, s.End.Y) >= 109));

            List<Segment2> mainEdges = BeamRules.VisibleEdges(main, new[] { (IReadOnlyList<Vector2>)BeamRules.Corners(branch) });
            // Mép trên (y = 110) bị cắt hở đúng bề rộng dầm nhánh → 2 đoạn; mép dưới nguyên; 2 nắp → 5 nét.
            Assert.Equal(5, mainEdges.Count);
            double topLength = mainEdges.Where(s => Math.Abs(s.Start.Y - 110) < 1 && Math.Abs(s.End.Y - 110) < 1).Sum(s => s.Length);
            Assert.InRange(topLength, 4000 - 222, 4000 - 219); // hở = bề rộng dầm nhánh (± sai số trim)
        }

        [Fact]
        public void Continuous_Beams_Have_No_Joint_Line()
        {
            Beam a = BeamRules.Create(T220x400, new Vector2(0, 0), new Vector2(3600, 0), 0, string.Empty);
            Beam b = BeamRules.Create(T220x400, new Vector2(3600, 0), new Vector2(7200, 0), 0, string.Empty);

            List<Segment2> edges = BeamRules.VisibleEdges(a, new[] { (IReadOnlyList<Vector2>)BeamRules.Corners(b) });

            // Không còn nắp cuối (x = 3600) của dầm a.
            Assert.DoesNotContain(edges, s => Math.Abs(s.Start.X - 3600) < 1 && Math.Abs(s.End.X - 3600) < 1);
        }

        [Fact]
        public void Column_Hides_Beam_And_Reduces_Clear_Length()
        {
            Beam beam = BeamRules.Create(T220x400, new Vector2(0, 0), new Vector2(3600, 0), 0, string.Empty);
            var columns = new[] { new Vector2(0, 0), new Vector2(3600, 0) }
                .Select(p => (IReadOnlyList<Vector2>)BeamRules.ColumnOutline(ColumnRules.Create(ComponentFixtures.Columns()[2], p, 0, string.Empty)))
                .ToList();

            double clear = BeamRules.ClearLength(beam, columns);
            Assert.Equal(3600 - 300, clear, 3);
            Assert.Equal(0.22 * 0.4 * 3.3, BeamRules.ConcreteVolume(beam, clear), 9);
            Assert.Equal((0.8 + 0.22) * 3.3, BeamRules.FormworkArea(beam, clear), 9);

            List<Segment2> edges = BeamRules.VisibleEdges(beam, columns);
            Assert.Equal(2, edges.Count); // chỉ còn 2 mép dài giữa hai cột, nắp nằm trong cột
            Assert.All(edges, s => Assert.InRange(s.Length, 3298, 3300.001));
        }

        [Fact]
        public void VisibleParts_Untouched_When_No_Overlap()
        {
            var segment = new Segment2(new Vector2(0, 0), new Vector2(1000, 0));
            var far = new List<Vector2> { new Vector2(0, 500), new Vector2(100, 500), new Vector2(100, 600), new Vector2(0, 600) };

            List<Segment2> parts = BeamRules.VisibleParts(segment, new[] { (IReadOnlyList<Vector2>)far });

            Assert.Single(parts);
            Assert.Equal(1000, parts[0].Length, 6);
        }

        [Fact]
        public void GridSpans_Named_Per_Bay()
        {
            List<GridSpan> spans = BeamRules.GridSpans(AxisGrid.Default()); // 4 trục dọc × 3 trục ngang

            // Trục dọc: 4 × 2 nhịp; trục ngang: 3 × 3 nhịp.
            Assert.Equal(17, spans.Count);
            GridSpan b12 = spans.Single(s => s.Name == "B/1-2");
            Assert.Equal(0, b12.Start.X, 6);
            Assert.Equal(3600, b12.End.X, 6);
            Assert.Equal(4500, b12.Start.Y, 6);
            Assert.Contains(spans, s => s.Name == "3/A-B");

            List<GridSpan> inside = BeamRules.InWindow(spans, new Vector2(-10, -10), new Vector2(3610, 4510));
            Assert.Equal(4, inside.Count);
        }

        [Fact]
        public void SpansInArea_Takes_Bays_Through_Room_Not_Neighbour_Corners()
        {
            List<GridSpan> spans = BeamRules.GridSpans(AxisGrid.Default()); // trục dọc x = 0, 3600…; trục ngang y = 0, 4500…

            // Phòng lòng 115…3485 × 115…4385 (tường 230 tim trùng trục): 4 nhịp quanh ô A-B / 1-2; nhịp ô bên cạnh chỉ chạm góc → không.
            var room = new List<Vector2> { new Vector2(115, 115), new Vector2(3485, 115), new Vector2(3485, 4385), new Vector2(115, 4385) };
            List<GridSpan> picked = BeamRules.SpansInArea(spans, room, 230);
            Assert.Equal(new[] { "1/A-B", "2/A-B", "A/1-2", "B/1-2" }, picked.Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal));

            // Phòng rộng qua trục 2 (trục giữa phòng như ảnh người dùng 24/11): trục 2 có dầm chạy qua phòng.
            var wide = new List<Vector2> { new Vector2(115, 115), new Vector2(5000, 115), new Vector2(5000, 4385), new Vector2(115, 4385) };
            Assert.Contains(BeamRules.SpansInArea(spans, wide, 230), s => s.Name == "2/A-B");
            Assert.Empty(BeamRules.SpansInArea(spans, new List<Vector2>(), 230));
        }

        [Fact]
        public void MarkBetween_Uses_Shared_Axis()
        {
            Assert.Equal("A/1-2", BeamRules.MarkBetween("1-A", "2-A"));
            Assert.Equal("1/A-B", BeamRules.MarkBetween("1-A", "1-B"));
            Assert.Equal(string.Empty, BeamRules.MarkBetween("1-A", "2-B"));
            Assert.Equal(string.Empty, BeamRules.MarkBetween("1-A", string.Empty));
        }

        [Fact]
        public void Exists_Ignores_Direction()
        {
            var axes = new[] { (new Vector2(0, 0), new Vector2(3600, 0)) };

            Assert.True(BeamRules.Exists(axes, new Vector2(3600, 0), new Vector2(0, 0)));
            Assert.False(BeamRules.Exists(axes, new Vector2(0, 0), new Vector2(3000, 0)));
        }

        [Fact]
        public void Beam_Round_Trips_Through_Envelope()
        {
            Beam beam = BeamRules.Create(T220x400, new Vector2(1, 2), new Vector2(1, 5002), -110, "1/A-B");

            Beam back = BeamStorage.Serializer.Unwrap(BeamStorage.Serializer.Wrap(beam));

            Assert.Equal("1/A-B", back.Mark);
            Assert.Equal(-110, back.Offset);
            Assert.Equal(5000, back.Length, 6);
            Assert.True(BeamStorage.IsBeam(BeamStorage.Serializer.Wrap(beam)));
        }
    }
}
