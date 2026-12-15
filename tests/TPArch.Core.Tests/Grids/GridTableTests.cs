using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Bảng lưới v2 — dòng chữ ↔ nhóm / trục lẻ (spec grid-v2 mục Giao diện 1, G2).</summary>
    public class GridTableTests
    {
        private static GridTableRow RowOf(GridSystem system, string axisName) =>
            GridTable.Rows(system).Single(r => r.AxisIds.Contains(GridTestData.Id(system, axisName)));

        private static Vector2 Node(GridSystem system, string a, string b) =>
            GridLayout.Compute(system).Node(new GridNodeRef(GridTestData.Id(system, a), GridTestData.Id(system, b)))!.Point;

        [Fact]
        public void Rows_Describe_Groups_And_Free_Axes()
        {
            GridSystem system = GridTestData.LWing();
            system.Axes.Add(new GridAxisDef { Name = "2a", Ref = GridTestData.Id(system, "2"), Offset = -1200 });

            List<GridTableRow> rows = GridTable.Rows(system);

            Assert.Equal(5, rows.Count);
            Assert.Equal("Dọc 1–5", rows[0].Title);
            Assert.Equal("1..", rows[0].NamesText);
            Assert.Equal("4x3600", rows[0].ValuesText);
            Assert.Equal("90", rows[0].AngleText);
            Assert.True(rows[0].StacksRight);
            Assert.Equal("gốc", rows[0].AnchorText);
            Assert.Equal("Ngang A–D", rows[1].Title);
            Assert.Equal("Song song 120° 6–8 tại D-5", rows[2].Title);
            Assert.Equal("D' E", rows[3].NamesText);
            Assert.Equal(GridRowKind.OffsetAxis, rows[4].Kind);
            Assert.Equal("1200", rows[4].ValuesText); // trục dọc xếp phải: +1200 = về phía trục 3
            Assert.Equal("Trục 2a · cách 2 + 1200", rows[4].Title);
        }

        [Fact]
        public void Unchanged_Row_Keeps_Exact_Numbers()
        {
            GridSystem system = GridTestData.Rectangle();
            system.Groups[0].Angle = Math.PI / 2 + 1e-10; // không làm tròn lại khi chữ không đổi

            GridTableResult result = GridTable.Apply(system, RowOf(system, "1"));

            Assert.True(result.Ok);
            Assert.Equal(Math.PI / 2 + 1e-10, result.System.Groups[0].Angle, 15);
            Assert.Equal(system.Axes.Select(a => a.Id), result.System.Axes.Select(a => a.Id));
        }

        [Fact]
        public void More_Spacings_Add_Axes_Keeping_Ids_And_Names_Continue()
        {
            GridSystem system = GridTestData.Rectangle();
            List<string> ids = system.AxesOf("v").Select(a => a.Id).ToList();
            GridTableRow row = RowOf(system, "1");
            row.ValuesText = "4x3600 4500";

            GridTableResult result = GridTable.Apply(system, row);

            Assert.True(result.Ok);
            List<GridAxisDef> axes = result.System.AxesOf("v").ToList();
            Assert.Equal(6, axes.Count);
            Assert.Equal(ids, axes.Take(5).Select(a => a.Id));
            Assert.Equal("6", axes[5].Name);
            Assert.Equal(new[] { 3600.0, 3600, 3600, 3600, 4500 }, result.System.FindGroup("v")!.Spacings);
            Assert.Equal(6, result.System.Axes.IndexOf(axes[5]) + 1); // trục mới nằm ngay sau trục cuối của nhóm
            Assert.Same(system.Groups[0], system.FindGroup("v")); // lưới gốc không đổi
            Assert.Equal(5, system.AxesOf("v").Count);
        }

        [Fact]
        public void Editing_Main_Block_Moves_Attached_Wing()
        {
            GridSystem system = GridTestData.LWing();
            GridTableRow row = RowOf(system, "1");
            row.ValuesText = "4x4000";

            GridSystem edited = GridTable.Apply(system, row).System;

            Vector2 d5 = Node(edited, "D", "5");
            Assert.Equal(16000, d5.X, 6);
            LaidOutAxis wing = GridLayout.Compute(edited).Axis(GridTestData.Id(edited, "6"))!;
            Assert.True(wing.Curve.DistanceTo(d5) < 1e-6); // cánh vẫn đi qua nút D-5 mới
        }

        [Fact]
        public void Fewer_Axes_Freezes_What_Was_Attached_To_Removed_Axis()
        {
            GridSystem system = GridTestData.LWing();
            Vector2 before = Node(system, "D", "5");
            GridTableRow row = RowOf(system, "1");
            row.ValuesText = "3x3600";

            GridTableResult result = GridTable.Apply(system, row);

            Assert.True(result.Ok);
            Assert.Equal(4, result.System.AxesOf("v").Count);
            Assert.Null(result.System.Axes.FirstOrDefault(a => a.Name == "5"));
            Assert.NotEmpty(result.Messages);
            GridGroup wing = result.System.FindGroup("wv")!;
            Assert.NotNull(wing.Anchor!.Point);
            Assert.Equal(before.X, wing.Anchor.Point![0], 6);
            Assert.Equal(before.Y, wing.Anchor.Point[1], 6);
        }

        [Fact]
        public void Anchor_Text_Attaches_To_Node_Axis_Offset_Or_Point()
        {
            GridSystem system = GridTestData.Rectangle();

            Assert.True(GridTable.TryParseAnchor(system, "d-5", false, out GridAnchor? node, out _, out _));
            Assert.Equal(new[] { GridTestData.Id(system, "D"), GridTestData.Id(system, "5") }, node!.Node);

            Assert.True(GridTable.TryParseAnchor(system, "2 + 1200", false, out GridAnchor? ahead, out _, out _));
            Assert.Equal(GridTestData.Id(system, "2"), ahead!.Axis);
            Assert.Equal(-1200, ahead.Offset, 9); // trục dọc xếp phải: về phía trục 3 = bên phải = âm
            Assert.Equal("2 + 1200", GridTable.FormatAnchor(system, ahead));

            Assert.True(GridTable.TryParseAnchor(system, "B - 600", false, out GridAnchor? back, out _, out _));
            Assert.Equal(-600, back!.Offset, 9); // trục ngang xếp trái: lùi về phía A = bên phải = âm
            Assert.Equal("B - 600", GridTable.FormatAnchor(system, back));

            Assert.True(GridTable.TryParseAnchor(system, "1200, -300", false, out GridAnchor? point, out _, out _));
            Assert.Equal(new[] { 1200.0, -300 }, point!.Point);
            Assert.True(GridTable.TryParseAnchor(system, "", false, out GridAnchor? origin, out _, out _));
            Assert.Equal("gốc", GridTable.FormatAnchor(system, origin));

            Assert.False(GridTable.TryParseAnchor(system, "Z-9", false, out _, out _, out string error));
            Assert.Contains("Z-9", error);
            Assert.False(GridTable.TryParseAnchor(system, "quạt", true, out _, out _, out _)); // chưa có nhóm quạt
        }

        [Fact]
        public void Moving_Group_Anchor_To_Node_Builds_Wing()
        {
            GridSystem system = GridTable.AddParallel(GridTestData.Rectangle()).System;
            GridTableRow wing = GridTable.Rows(system)[2];
            Assert.Equal("D-5", wing.AnchorText); // cánh mặc định gắn nút góc khối chính
            Assert.Equal("120", wing.AngleText); // xoay 30° so với trục dọc
            Assert.Equal("6..", wing.NamesText);

            wing.AnchorText = "C-4";
            wing.AngleText = "75";
            GridTableResult result = GridTable.Apply(system, wing);

            Assert.True(result.Ok);
            LaidOutAxis first = GridLayout.Compute(result.System).Axis(wing.AxisIds[0])!;
            Assert.True(first.Curve.DistanceTo(Node(result.System, "C", "4")) < 1e-6);
            Assert.Equal(75, Angles.ToDegrees(first.Curve.TangentAt(0).Angle), 6);
        }

        [Fact]
        public void Bad_Text_Or_Cycle_Leaves_Grid_Unchanged()
        {
            GridSystem system = GridTestData.LWing();
            GridTableRow row = RowOf(system, "1");
            row.ValuesText = "3x abc";
            GridTableResult bad = GridTable.Apply(system, row);
            Assert.False(bad.Ok);
            Assert.Same(system, bad.System);

            // Khối chính gắn vào nút của cánh (cánh lại gắn vào khối chính) → vòng lặp.
            GridTableRow main = RowOf(system, "1");
            main.AnchorText = "E-7";
            GridTableResult cycle = GridTable.Apply(system, main);
            Assert.False(cycle.Ok);
            Assert.Contains(cycle.Errors, e => e.Contains("Vòng lặp"));
            Assert.Same(system, cycle.System);

            GridTableRow self = RowOf(system, "6");
            self.AnchorText = "E-7";
            Assert.False(GridTable.Apply(system, self).Ok); // gắn vào chính trục của nhóm
        }

        [Fact]
        public void Add_Rows_Continue_Names_And_Attach_To_Corner()
        {
            GridSystem system = GridTable.AddParallel(new GridSystem()).System;
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, system.Axes.Select(a => a.Name));

            system = GridTable.AddParallel(system).System;
            Assert.Equal(new[] { "A", "B", "C", "D" }, system.Axes.Skip(5).Select(a => a.Name));
            Assert.Equal(20, GridLayout.Compute(system).Nodes.Count);

            GridTableResult fan = GridTable.AddRadial(system);
            Assert.True(fan.Ok);
            Assert.Equal("Quạt 6–9 tại D-5", GridTable.Row(fan.System, fan.NewRowId)!.Title);

            GridTableResult arcs = GridTable.AddConcentric(fan.System);
            Assert.True(arcs.Ok);
            GridTableRow arcRow = GridTable.Row(arcs.System, arcs.NewRowId)!;
            Assert.Equal("quạt 6", arcRow.AnchorText);
            Assert.Equal("E..", arcRow.NamesText);
            Assert.Equal("R6000 R8000", arcRow.ValuesText);

            GridTableResult sub = GridTable.AddOffsetAxis(arcs.System, GridTestData.Id(arcs.System, "2"));
            GridAxisDef twoA = sub.System.FindAxis(sub.NewRowId)!;
            Assert.Equal("2a", twoA.Name);
            LaidOutAxis laid = GridLayout.Compute(sub.System).Axis(twoA.Id)!;
            Assert.Equal(4800, laid.Curve.Start.X, 6); // giữa trục 2 (3600) và 3 (7200)

            GridTableResult pivot = GridTable.AddPivotAxis(sub.System);
            Assert.True(pivot.Ok);
            Assert.Equal(GridRowKind.PivotAxis, GridTable.Row(pivot.System, pivot.NewRowId)!.Kind);
        }

        [Fact]
        public void Offset_Axis_Follows_Its_Reference()
        {
            GridSystem system = GridTable.AddOffsetAxis(GridTestData.Rectangle(), GridTestData.Id(GridTestData.Rectangle(), "2")).System;
            GridTableRow twoA = GridTable.Rows(system).Single(r => r.Kind == GridRowKind.OffsetAxis);
            twoA.ValuesText = "900";
            system = GridTable.Apply(system, twoA).System;

            GridTableRow main = RowOf(system, "1");
            main.ValuesText = "4000 3x3600";
            system = GridTable.Apply(system, main).System;

            LaidOutAxis laid = GridLayout.Compute(system).Axis(twoA.Id)!;
            Assert.Equal(4900, laid.Curve.Start.X, 6); // trục 2 dời sang 4000 → 2a theo sau 900
        }

        [Fact]
        public void Concentric_Radii_And_Range()
        {
            GridSystem system = GridTable.AddConcentric(GridTestData.Rectangle()).System;
            GridTableRow arc = GridTable.Rows(system).Last();
            Assert.Equal("D-5", arc.AnchorText);
            Assert.Equal("0..90", arc.AngleText);

            arc.ValuesText = "R5000 2x1500";
            arc.AngleText = "90..180";
            GridTableResult result = GridTable.Apply(system, arc);

            Assert.True(result.Ok);
            GridGroup group = result.System.FindGroup(arc.Id)!;
            Assert.Equal(new[] { 5000.0, 6500, 8000 }, group.Radii);
            Assert.Equal(Math.PI / 2, group.A0!.Value, 9);
            Assert.Equal(3, result.System.AxesOf(arc.Id).Count);

            Assert.True(GridTable.TryParseRadii("R6000 R8000", out List<double> radii, out _));
            Assert.Equal(new[] { 6000.0, 8000 }, radii);
            Assert.False(GridTable.TryParseRadii("", out _, out _));
        }

        [Fact]
        public void Remove_Group_Freezes_Attached_Rows()
        {
            GridSystem system = GridTestData.LWing();
            GridTableResult result = GridTable.Remove(system, "v");

            Assert.Null(result.System.FindGroup("v"));
            Assert.NotNull(result.System.FindGroup("wv")!.Anchor!.Point);
            Assert.NotEmpty(result.Messages);
            Assert.Equal(5, system.AxesOf("v").Count); // lưới gốc không đổi
            Assert.Empty(GridLayout.Compute(result.System).Errors);
        }

        [Fact]
        public void Names_Parse_And_Format()
        {
            Assert.Equal(new[] { "6", "7", "8" }, GridTable.ParseNames("6..", 3));
            Assert.Equal(new[] { "H", "J", "K" }, GridTable.ParseNames("H", 3)); // bỏ I
            Assert.Equal(new[] { "A", "B'", "C'" }, GridTable.ParseNames("A B'", 3));
            Assert.Equal(new[] { "x", "y" }, GridTable.ParseNames(string.Empty, 2, new[] { "x", "y", "z" }));
            Assert.Equal("1..", GridTable.FormatNames(new[] { "1", "2", "3" }));
            Assert.Equal("A C", GridTable.FormatNames(new[] { "A", "C" }));
            Assert.Equal("5", GridTable.FormatNames(new[] { "5" }));
        }

        [Fact]
        public void Summary_Counts_And_Frame()
        {
            Assert.Equal("Chưa có trục.", GridTable.Summary(new GridSystem()));
            Assert.Equal("2 nhóm, 9 trục — tổng 14400 × 9000", GridTable.Summary(GridTestData.Rectangle()));
        }

        [Fact]
        public void CardSummary_Counts_Groups_And_Name_Ranges()
        {
            Assert.Equal("Chưa có trục", GridTable.CardSummary(new GridSystem()));
            Assert.Equal("5 × 4 trục · 1–5, A–D", GridTable.CardSummary(GridTestData.Rectangle()));
            Assert.Equal("4 nhóm · 14 trục", GridTable.CardSummary(GridTestData.LWing()));

            GridSystem withFree = GridTestData.Rectangle();
            withFree.Axes.Add(new GridAxisDef { Name = "2a", Ref = GridTestData.Id(withFree, "2"), Offset = -1200 });
            Assert.Equal("5 × 4 × 1 trục · 1–5, A–D, 2a", GridTable.CardSummary(withFree));
        }
    }
}
