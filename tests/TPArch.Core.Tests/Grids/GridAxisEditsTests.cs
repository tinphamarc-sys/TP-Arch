using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Sửa một trục trên bản vẽ: mini panel, grip, vẽ trục mới tương đối (G3).</summary>
    public class GridAxisEditsTests
    {
        private static string Id(GridSystem s, string name) => GridTestData.Id(s, name);

        private static LaidOutAxis Laid(GridSystem s, string name) => GridLayout.Compute(s).Axis(Id(s, name))!;

        [Fact]
        public void Info_Shows_Gap_To_Previous_Axis()
        {
            GridSystem system = GridTestData.Rectangle();
            GridAxisInfo three = GridAxisEdits.Info(system, Id(system, "3"))!;
            Assert.Equal("Khoảng tới trục 2 (mm)", three.GapLabel);
            Assert.Equal(3600, three.Gap);
            Assert.Equal("Dọc 1–5", three.Title);
            Assert.Null(GridAxisEdits.Info(system, Id(system, "1"))!.Gap); // trục đầu nhóm

            GridSystem fan = GridTestData.Fan();
            Assert.Equal(30, GridAxisEdits.Info(fan, Id(fan, "10"))!.Gap!.Value, 6);
            Assert.Equal(8000, GridAxisEdits.Info(fan, Id(fan, "F"))!.Gap);
            Assert.Null(GridAxisEdits.Info(system, "không-có"));
        }

        [Fact]
        public void Set_Gap_Moves_This_And_Following_Axes()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult result = GridAxisEdits.SetGap(system, Id(system, "3"), 4000);

            Assert.True(result.Ok);
            Assert.Equal(7600, Laid(result.System, "3").Curve.Start.X, 6);
            Assert.Equal(11200, Laid(result.System, "4").Curve.Start.X, 6);
            Assert.False(GridAxisEdits.SetGap(system, Id(system, "3"), 0).Ok);
            Assert.False(GridAxisEdits.SetGap(system, Id(system, "1"), 100).Ok);
        }

        [Fact]
        public void Rename_Checks_Duplicates_And_Can_Renumber_Following()
        {
            GridSystem system = GridTestData.Rectangle();
            Assert.False(GridAxisEdits.Rename(system, Id(system, "2"), "a", false).Ok); // trùng A (không phân biệt hoa thường)

            GridTableResult renumbered = GridAxisEdits.Rename(system, Id(system, "2"), "11", true);
            Assert.True(renumbered.Ok);
            Assert.Equal(new[] { "1", "11", "12", "13", "14" }, renumbered.System.AxesOf("v").Select(a => a.Name));

            GridTableResult single = GridAxisEdits.Rename(system, Id(system, "2"), "2'", false);
            Assert.Equal(new[] { "1", "2'", "3", "4", "5" }, single.System.AxesOf("v").Select(a => a.Name));
        }

        [Fact]
        public void Descending_Reverses_Only_Names_And_Keeps_Positions()
        {
            GridSystem system = GridTestData.Rectangle();
            Assert.False(GridAxisEdits.Info(system, Id(system, "C"))!.Descending);
            var before = GridLayout.Compute(system);

            GridTableResult letters = GridAxisEdits.SetDescending(system, Id(system, "C"), true);
            Assert.True(letters.Ok);
            Assert.Equal(new[] { "D", "C", "B", "A" }, letters.System.AxesOf("h").Select(a => a.Name));
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, letters.System.AxesOf("v").Select(a => a.Name)); // nhóm khác giữ nguyên
            Assert.True(GridAxisEdits.Info(letters.System, Id(system, "A"))!.Descending);
            var after = GridLayout.Compute(letters.System);
            foreach (GridAxisDef axis in system.Axes)
            {
                Assert.Equal(before.Axis(axis.Id)!.Curve.Start.X, after.Axis(axis.Id)!.Curve.Start.X, 6); // chỉ đổi chữ trong bóng, không dời trục
                Assert.Equal(before.Axis(axis.Id)!.Curve.Start.Y, after.Axis(axis.Id)!.Curve.Start.Y, 6);
            }

            GridTableResult back = GridAxisEdits.SetDescending(letters.System, Id(system, "A"), false);
            Assert.Equal(new[] { "A", "B", "C", "D" }, back.System.AxesOf("h").Select(a => a.Name));
            Assert.Equal(system.AxesOf("h").Select(a => a.Id), back.System.AxesOf("h").Select(a => a.Id));

            GridTableResult same = GridAxisEdits.SetDescending(system, Id(system, "2"), false); // đã tăng dần → không đổi
            Assert.True(same.Ok);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, same.System.AxesOf("v").Select(a => a.Name));
        }

        [Fact]
        public void Descending_Numbers_Compare_By_Value_And_Sub_Axes_Follow_Their_Axis()
        {
            GridSystem system = GridAxisEdits.Rename(GridTestData.Rectangle(), Id(GridTestData.Rectangle(), "1"), "9", true).System; // 9 … 13
            Assert.False(GridAxisEdits.IsDescending(system, Id(system, "13"))); // 9 < 13 theo số, không theo chữ
            GridTableResult sub = GridAxisEdits.AddOffset(system, Id(system, "11"), -1200); // "10a" giữa 10 và 11, gắn trục 11
            Assert.Equal("10a", sub.System.FindAxis(sub.NewRowId)!.Name);

            GridTableResult reversed = GridAxisEdits.SetDescending(sub.System, Id(system, "9"), true);
            Assert.True(reversed.Ok);
            Assert.Equal(new[] { "13", "12", "11", "10", "9" }, reversed.System.AxesOf("v").Select(a => a.Name));
            Assert.Equal("12a", reversed.System.FindAxis(sub.NewRowId)!.Name); // trục 10 (nay 12) mang theo trục phụ
            Assert.Null(GridAxisEdits.IsDescending(sub.System, sub.NewRowId)); // trục lẻ: không có ô Giảm dần
            Assert.False(GridAxisEdits.SetDescending(sub.System, sub.NewRowId!, true).Ok);
        }

        [Fact]
        public void Body_Grip_Changes_Spacing_And_First_Axis_Moves_Group()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult moved = GridAxisEdits.MoveBody(system, Id(system, "3"), new Vector2(8000, 4321));
            Assert.Equal(4400, moved.System.FindGroup("v")!.Spacings[1], 6);
            Assert.Equal(11600, Laid(moved.System, "4").Curve.Start.X, 6); // trục sau dịch theo

            Assert.False(GridAxisEdits.MoveBody(system, Id(system, "3"), new Vector2(3000, 0)).Ok); // vượt qua trục trước
            Assert.Equal(4410, GridAxisEdits.MoveBody(system, Id(system, "3"), new Vector2(8013, 0), null, 10).System.FindGroup("v")!.Spacings[1], 6);

            GridTableResult group = GridAxisEdits.MoveBody(system, Id(system, "1"), new Vector2(-500, 2000));
            Assert.Equal(-500, Laid(group.System, "1").Curve.Start.X, 6);
            Assert.Equal(3100, Laid(group.System, "2").Curve.Start.X, 6);

            GridSystem wing = GridTestData.LWing();
            Assert.False(GridAxisEdits.MoveBody(wing, Id(wing, "6"), new Vector2(0, 0)).Ok); // trục đầu gắn nút
        }

        [Fact]
        public void End_Grip_Sets_Manual_End_And_Auto_Restores()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult longer = GridAxisEdits.MoveEnd(system, Id(system, "2"), true, new Vector2(3650, 12000));

            LaidOutAxis two = Laid(longer.System, "2");
            Assert.Equal(12000, two.Curve.End.Y, 6);
            Assert.Equal(-1500, two.Curve.Start.Y, 6); // đầu kia vẫn tự động
            Assert.True(GridAxisEdits.Info(longer.System, Id(system, "2"))!.ManualEnds);

            GridSystem back = GridAxisEdits.AutoEnds(longer.System, Id(system, "2")).System;
            Assert.Equal(10500, Laid(back, "2").Curve.End.Y, 6);
        }

        [Fact]
        public void Offset_Axis_Named_By_Lower_Neighbour_And_Follows()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult ahead = GridAxisEdits.AddOffset(system, Id(system, "2"), 1200);
            GridTableResult behind = GridAxisEdits.AddOffset(system, Id(system, "3"), -1200);

            Assert.Equal("2a", ahead.System.FindAxis(ahead.NewRowId)!.Name);
            Assert.Equal("2a", behind.System.FindAxis(behind.NewRowId)!.Name); // giữa 2 và 3 → "2a"
            Assert.Equal(6000, GridLayout.Compute(behind.System).Axis(behind.NewRowId!)!.Curve.Start.X, 6);
            Assert.False(GridAxisEdits.AddOffset(system, Id(system, "2"), 0).Ok);

            // Kéo grip thân trục phụ → đổi khoảng cách tới trục gốc.
            GridSystem dragged = GridAxisEdits.MoveBody(ahead.System, ahead.NewRowId!, new Vector2(4100, 0)).System;
            Assert.Equal(500, GridAxisEdits.Info(dragged, ahead.NewRowId)!.Gap!.Value, 6);
            Assert.Equal(500, GridAxisEdits.SignedDistance(dragged, GridLayout.Compute(dragged), Id(system, "2"), new Vector2(4100, 99)), 6);
        }

        [Fact]
        public void Line_From_Node_Is_Relative_Else_Fixed()
        {
            GridSystem system = GridTestData.Rectangle();
            GridLayoutResult layout = GridLayout.Compute(system);
            GridAnchor? node = GridAxisEdits.SnapNode(layout, new Vector2(3650, 3020), 200, out Vector2 at);
            Assert.NotNull(node);
            Assert.Equal(0, new Vector2(3600, 3000).DistanceTo(at), 6);
            Assert.Null(GridAxisEdits.SnapNode(layout, new Vector2(1800, 1500), 200, out _));

            GridTableResult relative = GridAxisEdits.AddLine(system, at, at + new Vector2(1000, 1000), node);
            GridAxisDef diagonal = relative.System.FindAxis(relative.NewRowId)!;
            Assert.NotNull(diagonal.Pivot);
            Assert.Equal(Math.PI / 4, diagonal.Angle, 9);

            // Sửa khoảng trục 2 → trục chéo đi theo nút B-2.
            GridSystem wider = GridAxisEdits.SetGap(relative.System, Id(system, "2"), 4000).System;
            Assert.True(GridLayout.Compute(wider).Axis(diagonal.Id)!.Curve.DistanceTo(new Vector2(4000, 3000)) < 1e-6);

            GridTableResult fixedLine = GridAxisEdits.AddLine(system, new Vector2(0, 0), new Vector2(500, 7000), null);
            Assert.NotNull(fixedLine.System.FindAxis(fixedLine.NewRowId)!.Line);

            GridTableResult perpendicular = GridAxisEdits.AddPerpendicular(system, Id(system, "A"), node!, at);
            Assert.Equal(Math.PI / 2, perpendicular.System.FindAxis(perpendicular.NewRowId)!.Angle, 9);
        }

        [Fact]
        public void Arc_Through_Three_Points()
        {
            Curve2 arc = GridAxisEdits.ArcThrough(new Vector2(1000, 0), new Vector2(0, 1000), new Vector2(-1000, 0))!;
            Assert.Equal(1000, arc.Radius, 6);
            Assert.Equal(0, arc.Center.Length, 6);
            Assert.Equal(Math.PI, arc.Sweep, 6);
            Assert.True(arc.PointAt(0.5).Y > 999);

            Curve2 clockwise = GridAxisEdits.ArcThrough(new Vector2(-1000, 0), new Vector2(0, 1000), new Vector2(1000, 0))!;
            Assert.True(clockwise.PointAt(0.5).Y > 999); // vẫn qua điểm giữa
            Assert.Null(GridAxisEdits.ArcThrough(new Vector2(0, 0), new Vector2(1, 1), new Vector2(2, 2)));

            GridSystem system = GridTestData.Rectangle();
            GridTableResult added = GridAxisEdits.AddArc(system, new Vector2(14400, 0), new Vector2(16000, 4500), new Vector2(14400, 9000));
            Assert.True(added.Ok);
            Assert.Equal("E", added.System.FindAxis(added.NewRowId)!.Name);
        }

        [Fact]
        public void Chain_Applies_All_Or_Nothing()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult both = GridAxisEdits.Chain(system, new Func<GridSystem, GridTableResult>[]
            {
                s => GridAxisEdits.SetGap(s, Id(system, "2"), 4000),
                s => GridAxisEdits.SetGap(s, Id(system, "3"), 3000),
            });
            Assert.True(both.Ok);
            Assert.Equal(7000, Laid(both.System, "3").Curve.Start.X, 6);

            GridTableResult failed = GridAxisEdits.Chain(system, new Func<GridSystem, GridTableResult>[]
            {
                s => GridAxisEdits.SetGap(s, Id(system, "2"), 4000),
                s => GridAxisEdits.SetGap(s, Id(system, "3"), -1),
            });
            Assert.False(failed.Ok);
            Assert.Same(system, failed.System);
        }

        [Fact]
        public void Remove_And_Bubble_And_Nearest()
        {
            GridSystem system = GridTestData.LWing();
            GridTableResult removed = GridAxisEdits.Remove(system, Id(system, "5"));
            Assert.True(removed.Ok);
            Assert.NotEmpty(removed.Messages); // cánh gắn nút D-5 đứng yên

            GridSystem bubble = GridAxisEdits.SetBubble(system, Id(system, "2"), GridAxisDef.BubbleEnd).System;
            Assert.Equal(GridAxisDef.BubbleEnd, bubble.FindAxis(Id(system, "2"))!.Bubble);
            Assert.Null(GridAxisEdits.SetBubble(bubble, Id(system, "2"), "").System.FindAxis(Id(system, "2"))!.Bubble);
            Assert.False(GridAxisEdits.SetBubble(system, Id(system, "2"), "xyz").Ok);

            GridLayoutResult layout = GridLayout.Compute(system);
            Assert.Equal(Id(system, "2"), GridAxisEdits.NearestAxis(layout, new Vector2(3650, 1500), 100));
            Assert.Null(GridAxisEdits.NearestAxis(layout, new Vector2(1800, 1500), 100));
        }
    
        [Fact]
        public void Loose_Cad_Axes_Can_Be_Merged_Keeping_Ids_Names_And_Ends()
        {
            var system = new GridSystem();
            for (int i = 0; i < 3; i++)
            {
                double x = 1000 + (i * 3600.002);
                system.Axes.Add(new GridAxisDef { Name = "X" + (i + 1), Line = new List<double> { x, 0, x, 8000 } });
            }

            system.Axes.Add(new GridAxisDef { Name = "Y1", Ref = null, Pivot = GridAnchor.AtPoint(0, 0), Angle = 0.3 }); // tương đối: không gộp
            List<GridMergeSuggestion> suggestions = GridTable.MergeSuggestions(system);
            GridMergeSuggestion parallel = Assert.Single(suggestions);
            Assert.Equal(3, parallel.AxisIds.Count);
            Assert.Contains("3600", parallel.Description);

            GridTableResult merged = GridTable.Merge(system, parallel);
            Assert.True(merged.Ok);
            GridGroup group = Assert.Single(merged.System.Groups);
            Assert.Equal(new[] { 3600.0, 3600 }, group.Spacings);
            Assert.Equal(new[] { "X1", "X2", "X3" }, merged.System.AxesOf(group.Id).Select(a => a.Name));
            Assert.Equal(parallel.AxisIds, merged.System.AxesOf(group.Id).Select(a => a.Id));
            LaidOutAxis first = GridLayout.Compute(merged.System).Axes.First(a => a.Name == "X1");
            Assert.Equal(0, Math.Min(first.Curve.Start.Y, first.Curve.End.Y), 6); // hai đầu đúng chỗ nét cũ
            Assert.Equal(8000, Math.Max(first.Curve.Start.Y, first.Curve.End.Y), 6);
            Assert.Empty(GridTable.MergeSuggestions(merged.System));
            Assert.False(GridTable.Merge(merged.System, parallel).Ok); // trục đã vào nhóm
        }
}
}
