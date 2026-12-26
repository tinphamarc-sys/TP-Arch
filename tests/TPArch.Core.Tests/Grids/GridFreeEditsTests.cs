using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Sửa trục tự do (AGENTS mục 29, 37): dời dọc theo chính nó, vượt qua trục bên cạnh, trục cố định nhận mọi nét, trục mới đúng nét chép.</summary>
    public class GridFreeEditsTests
    {
        private static string Id(GridSystem system, string name) => GridTestData.Id(system, name);

        private static LaidOutAxis Laid(GridSystem system, string name) => GridLayout.Compute(system).Axis(Id(system, name))!;

        private static double X(GridSystem system, string name) => Laid(system, name).Curve.Start.X;

        /// <summary>Người dùng dời các nét này (dx, dy) — như MOVE của AutoCAD.</summary>
        private static GridTableResult Shift(GridSystem system, params (string Name, double Dx, double Dy)[] moves) =>
            GridLineEdits.Place(system, moves.ToDictionary(m => Id(system, m.Name), m => GridAxisLine.Through(Laid(system, m.Name).Curve, p => p + new Vector2(m.Dx, m.Dy))!));

        [Fact]
        public void Moving_The_First_Axis_Keeps_The_Crossing_Axes_Reaching_It()
        {
            // Trục 1 và trục A cùng gắn một điểm; trục 1 sang chỗ mới thì các trục A–D vẫn tự dài tới nó.
            GridSystem moved = GridAxisEdits.MoveBody(GridTestData.Rectangle(), "v:1", new Vector2(-600, 0), null, 0, chain: false).System;
            Assert.Equal(-600, X(moved, "1"), 6);
            Assert.Equal(3600, X(moved, "2"), 6);
            Assert.Equal(-600 - 1500, Laid(moved, "A").Curve.Start.X, 6);
            Assert.Equal((4 * 3600) + 1500, Laid(moved, "A").Curve.End.X, 6);
            Assert.Equal(-1500, Laid(moved, "1").Curve.Start.Y, 6);
        }

        [Fact]
        public void Both_Ends_Can_Move_Further_Than_The_Axis_Is_Long()
        {
            GridSystem system = GridTestData.Rectangle();
            Curve2 old = Laid(system, "2").Curve;
            Vector2 up = new Vector2(0, 50000);
            GridTableResult set = GridAxisEdits.SetEnds(system, Id(system, "2"), old.Start + up, old.End + up);
            Assert.True(set.Ok);
            Curve2 now = Laid(set.System, "2").Curve;
            Assert.Equal(old.Start.Y + 50000, now.Start.Y, 6);
            Assert.Equal(old.End.Y + 50000, now.End.Y, 6);

            GridTableResult one = GridAxisEdits.SetEnds(system, Id(system, "2"), null, old.End + new Vector2(300, 700));
            Assert.Equal(old.End.Y + 700, Laid(one.System, "2").Curve.End.Y, 6); // lấy hình chiếu
            Assert.False(one.System.FindAxis(Id(system, "2"))!.StartManual);
            Assert.False(GridAxisEdits.SetEnds(system, "không có", old.Start, old.End).Ok);
        }

        [Fact]
        public void A_Fixed_Axis_Takes_Any_New_Line_Or_Arc()
        {
            GridSystem system = GridSingleAxis.Add(GridTestData.Rectangle(), new Vector2(1000, -900), new Vector2(1000, 8000)).System;
            GridAxisDef fixedAxis = system.Axes.Last();
            Assert.True(GridAxisEdits.IsFixed(fixedAxis));

            GridSystem turned = GridAxisEdits.SetCurve(system, fixedAxis.Id, Curve2.Line(new Vector2(500, 0), new Vector2(7000, 6000))).System;
            Curve2 line = GridLayout.Compute(turned).Axis(fixedAxis.Id)!.Curve;
            Assert.Equal(500, line.Start.X, 6);
            Assert.Equal(6000, line.End.Y, 6);

            GridSystem bent = GridAxisEdits.SetCurve(turned, fixedAxis.Id, Curve2.Arc(new Vector2(3000, 3000), 2000, 0.2, 1.1)).System;
            Curve2 arc = GridLayout.Compute(bent).Axis(fixedAxis.Id)!.Curve;
            Assert.True(arc.IsArc);
            Assert.Equal(2000, arc.Radius, 6);
            Assert.Equal(1.1, arc.Sweep, 6);

            Assert.False(GridAxisEdits.SetCurve(system, Id(system, "2"), line).Ok); // trục trong nhóm đi theo nhóm
        }

        [Fact]
        public void A_New_Axis_Can_Be_Exactly_The_Copied_Line()
        {
            GridSystem system = GridTestData.Rectangle();
            GridAxisDef like = system.FindAxis(Id(system, "3"))!;
            like.Bubble = GridAxisDef.BubbleEnd;
            GridTableResult added = GridAxisEdits.AddCurve(system, Curve2.Line(new Vector2(20000, 100), new Vector2(20000, 5000)), null, like);
            GridAxisDef axis = added.System.FindAxis(added.NewRowId)!;
            Assert.Equal("6", axis.Name);
            Assert.Equal(GridAxisDef.BubbleEnd, axis.Bubble);
            Assert.Equal(100, GridLayout.Compute(added.System).Axis(axis.Id)!.Curve.Start.Y, 6);

            GridTableResult level = GridAxisEdits.AddCurve(added.System, Curve2.Line(new Vector2(0, 12000), new Vector2(9000, 12000)));
            Assert.Equal("E", level.System.FindAxis(level.NewRowId)!.Name);
            GridTableResult typed = GridAxisEdits.AddCurve(added.System, Curve2.Line(new Vector2(0, 12000), new Vector2(9000, 12000)), "K1");
            Assert.Equal("K1", typed.System.FindAxis(typed.NewRowId)!.Name);
        }

        [Theory]
        [InlineData("2", 9000, "1 3 2 4 5")] // qua khỏi trục 3
        [InlineData("2", 20000, "1 3 4 5 2")] // ra ngoài trục cuối
        [InlineData("2", -2500, "2 1 3 4 5")] // ra trước trục đầu
        [InlineData("1", 5000, "2 1 3 4 5")] // trục đầu qua trục 2
        [InlineData("5", 100, "1 5 2 3 4")] // trục cuối về đầu
        [InlineData("3", 7000, "1 2 3 4 5")] // chưa vượt trục nào
        public void An_Axis_Can_Jump_Over_Its_Neighbours(string name, double x, string order)
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult done = Shift(system, (name, x - X(system, name), 0));
            Assert.True(done.Ok, string.Join("; ", done.Errors));
            foreach (string other in new[] { "1", "2", "3", "4", "5" })
            {
                Assert.Equal(other == name ? x : X(system, other), X(done.System, other), 6); // các trục khác đứng yên
            }

            Assert.Equal(order.Split(' '), done.System.AxesOf("v").Select(a => a.Name));
            Assert.All(done.System.FindGroup("v")!.Spacings, s => Assert.True(s > 0));
            double left = new[] { "1", "2", "3", "4", "5" }.Min(n => X(done.System, n)), right = new[] { "1", "2", "3", "4", "5" }.Max(n => X(done.System, n));
            Assert.Equal(left - 1500, Laid(done.System, "A").Curve.Start.X, 6); // trục ngang vẫn dài tới trục ngoài cùng
            Assert.Equal(right + 1500, Laid(done.System, "A").Curve.End.X, 6);
            Assert.Equal(X(system, "1"), new Vector2(0, 0).X, 6); // lưới gốc không đổi
        }

        [Fact]
        public void Landing_On_Another_Axis_Is_Reported()
        {
            GridSystem system = GridTestData.Rectangle();
            GridTableResult done = Shift(system, ("2", 2 * 3600, 0));
            Assert.False(done.Ok);
            Assert.Contains("trục 4", Assert.Single(done.Errors));
        }

        [Fact]
        public void The_First_Axis_Of_A_Wing_Hanging_On_A_Node_Can_Move_Too()
        {
            // Trục 6 (đầu nhóm cánh, gắn nút D-5) trước đây không dời được vì nhóm gắn nút.
            GridSystem system = GridTestData.LWing();
            LaidOutAxis six = Laid(system, "6");
            Vector2 n = new Vector2(six.CarrierDirection.Y, -six.CarrierDirection.X); // xếp phải
            GridTableResult done = Shift(system, ("6", n.X * 900, n.Y * 900));
            Assert.True(done.Ok, string.Join("; ", done.Errors));
            Assert.Equal(0, (Laid(done.System, "6").CarrierPoint - six.CarrierPoint).Dot(n) - 900, 6);
            Assert.Equal(0, (Laid(done.System, "7").CarrierPoint - Laid(system, "7").CarrierPoint).Dot(n), 6);
            Assert.Equal(0, (Laid(done.System, "8").CarrierPoint - Laid(system, "8").CarrierPoint).Dot(n), 6);
        }
    }
}
