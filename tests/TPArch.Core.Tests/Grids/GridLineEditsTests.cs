using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Lưới đi theo nét: quạt, cung, trục phụ, trục xoay quanh nút, nét lệch phương, lấy lại trục đã xóa.</summary>
    public class GridLineEditsTests
    {
        private const double Deg = GridTestData.Deg;

        private static string Id(GridSystem system, string name) => GridTestData.Id(system, name);

        private static LaidOutAxis Laid(GridSystem system, string name) => GridLayout.Compute(system).Axis(Id(system, name))!;

        private static GridTableResult Put(GridSystem system, string name, Curve2 line) => GridLineEdits.Place(system, new Dictionary<string, Curve2> { [Id(system, name)] = line });

        private static void AssertAt(GridSystem system, string name, Curve2 line) => Assert.True(GridAxisLine.Same(line, Laid(system, name).Curve, 1e-4), name);

        private static Curve2 Turned(Curve2 line, Vector2 about, double degrees) => GridAxisLine.Through(line, new PlanarMap(about, about, degrees * Deg).Apply)!;

        [Fact]
        public void Keeps_Tells_Which_Edits_The_Group_Can_Follow()
        {
            GridSystem fan = GridTestData.Fan();
            LaidOutAxis two = Laid(fan, "2"), ray = Laid(fan, "10"), arc = Laid(fan, "F");
            Assert.True(GridLineEdits.Keeps(fan, two, GridAxisLine.Through(two.Curve, p => p + new Vector2(500, 900))!));
            Assert.False(GridLineEdits.Keeps(fan, two, Turned(two.Curve, two.Curve.Start, 5)));
            Assert.True(GridLineEdits.Keeps(fan, ray, Turned(ray.Curve, ray.CarrierPoint, 12))); // quạt: còn đi ra từ tâm
            Assert.False(GridLineEdits.Keeps(fan, ray, GridAxisLine.Through(ray.Curve, p => p + new Vector2(300, 0))!));
            Assert.True(GridLineEdits.Keeps(fan, arc, Curve2.Arc(arc.Curve.Center, 7300, arc.Curve.StartAngle, arc.Curve.Sweep)));
            Assert.False(GridLineEdits.Keeps(fan, arc, GridAxisLine.Through(arc.Curve, p => p + new Vector2(0, 40))!));
            Assert.False(GridLineEdits.Keeps(fan, arc, two.Curve));
        }

        [Fact]
        public void Straightened_Takes_The_Two_Ends_Onto_The_Axis_Direction()
        {
            GridSystem fan = GridTestData.Fan();
            Curve2 line = GridLineEdits.Straightened(Laid(fan, "2"), new Vector2(3600, -1500), new Vector2(4000, 10500))!;
            Assert.Equal(3800, line.Start.X, 6);
            Assert.Equal(3800, line.End.X, 6);
            Assert.Equal(-1500, line.Start.Y, 6);
            Assert.Equal(10500, line.End.Y, 6);

            Curve2 arc = Laid(fan, "F").Curve;
            Vector2 a = arc.Center + (Angles.Direction(arc.StartAngle) * 8100), b = arc.Center + (Angles.Direction(arc.EndAngle) * 8300);
            Curve2 mean = GridLineEdits.Straightened(Laid(fan, "F"), a, b)!;
            Assert.Equal(8200, mean.Radius, 6);
            Assert.Equal(arc.Sweep, mean.Sweep, 6);
            Assert.True(GridAxisLine.Same(mean, GridLineEdits.Straightened(Laid(fan, "F"), b, a)!, 1e-6)); // hai đầu ghi ngược chiều
            Assert.Null(GridLineEdits.Straightened(Laid(fan, "2"), a, a));
        }

        [Fact]
        public void A_Ray_Turned_About_The_Centre_Changes_Only_Its_Own_Angle()
        {
            GridSystem fan = GridTestData.Fan();
            LaidOutAxis ray = Laid(fan, "10");
            GridTableResult done = Put(fan, "10", Turned(ray.Curve, ray.CarrierPoint, 10));
            Assert.True(done.Ok, string.Join("; ", done.Errors));
            Assert.Equal(new[] { 40.0, 20, 30 }, done.System.FindGroup("fan")!.Steps.Select(s => Math.Round(s / Deg, 6)));

            GridTableResult over = Put(fan, "10", Turned(ray.Curve, ray.CarrierPoint, 45)); // qua khỏi trục 11
            Assert.Equal(new[] { "9", "11", "10", "12" }, over.System.AxesOf("fan").Select(a => a.Name));
            AssertAt(over.System, "11", Laid(fan, "11").Curve);
            AssertAt(over.System, "12", Laid(fan, "12").Curve);

            GridTableResult first = Put(fan, "9", Turned(Laid(fan, "9").Curve, ray.CarrierPoint, -15)); // trục đầu nhóm: cả nhóm không quay theo
            AssertAt(first.System, "12", Laid(fan, "12").Curve);
            Assert.Equal(45, first.System.FindGroup("fan")!.Steps[0] / Deg, 6);
        }

        [Fact]
        public void An_Arc_Of_A_Group_Takes_A_New_Radius_And_New_Ends()
        {
            GridSystem fan = GridTestData.Fan();
            Curve2 old = Laid(fan, "F").Curve, now = Curve2.Arc(old.Center, 7250, old.StartAngle + (5 * Deg), old.Sweep - (12 * Deg));
            GridTableResult done = Put(fan, "F", now);
            Assert.True(done.Ok, string.Join("; ", done.Errors));
            Assert.Equal(new[] { 6000.0, 7250, 10000 }, done.System.FindGroup("arcs")!.Radii);
            AssertAt(done.System, "F", now);
        }

        [Fact]
        public void A_Sub_Axis_Keeps_Following_Until_It_Is_Turned_Away()
        {
            GridSystem system = GridAxisEdits.AddOffset(GridTestData.Rectangle(), "v:2", 1200).System;
            string sub = system.Axes.Last().Name;
            Curve2 line = Laid(system, sub).Curve;
            GridTableResult moved = Put(system, sub, GridAxisLine.Through(line, p => p + new Vector2(350, 90))!);
            GridAxisDef def = moved.System.FindAxis(Id(moved.System, sub))!;
            Assert.Equal("v:2", def.Ref); // vẫn là trục phụ của trục 2
            Assert.Equal(1550, Math.Abs(def.Offset), 6);
            AssertAt(moved.System, sub, GridAxisLine.Through(line, p => p + new Vector2(350, 90))!);

            Curve2 away = Turned(line, line.Start, 20);
            GridTableResult turned = Put(system, sub, away);
            Assert.True(GridAxisEdits.IsFixed(turned.System.FindAxis(Id(turned.System, sub))!)); // xoay lệch → trục cố định đúng nét
            AssertAt(turned.System, sub, away);
        }

        [Fact]
        public void The_Axis_And_Its_Sub_Axis_Can_Move_Together()
        {
            GridSystem system = GridAxisEdits.AddOffset(GridTestData.Rectangle(), "v:2", 1200).System;
            string sub = system.Axes.Last().Name;
            Func<Vector2, Vector2> map = p => p + new Vector2(500, 0);
            GridTableResult done = GridLineEdits.Place(system, new Dictionary<string, Curve2>
            {
                [Id(system, sub)] = GridAxisLine.Through(Laid(system, sub).Curve, map)!,
                ["v:2"] = GridAxisLine.Through(Laid(system, "2").Curve, map)!,
            });
            AssertAt(done.System, sub, GridAxisLine.Through(Laid(system, sub).Curve, map)!);
            Assert.Equal(1200, Math.Abs(done.System.FindAxis(Id(system, sub))!.Offset), 6); // khoảng tới trục gốc không cộng hai lần
        }

        [Fact]
        public void An_Axis_Through_A_Node_Turns_About_It_Or_Becomes_Free()
        {
            GridSystem system = GridTestData.Rectangle();
            system.Axes.Add(new GridAxisDef { Id = "piv", Name = "P", Pivot = GridAnchor.AtNode("h:B", "v:2"), Angle = 37 * Deg });
            Curve2 line = Laid(system, "P").Curve;
            Curve2 turned = Turned(line, Laid(system, "P").CarrierPoint, 8);
            GridTableResult done = Put(system, "P", turned);
            Assert.Equal(45, done.System.FindAxis("piv")!.Angle / Deg, 6);
            AssertAt(done.System, "P", turned);

            Curve2 aside = GridAxisLine.Through(line, p => p + new Vector2(0, 700))!;
            GridTableResult off = Put(system, "P", aside);
            Assert.Null(off.System.FindAxis("piv")!.Pivot);
            AssertAt(off.System, "P", aside);
        }

        [Fact]
        public void A_Fixed_Line_Dragged_By_One_End_Is_Exactly_The_New_Line()
        {
            GridSystem system = GridSingleAxis.Add(GridTestData.Rectangle(), new Vector2(16000, 0), new Vector2(16000, 7000)).System;
            string name = system.Axes.Last().Name;
            Curve2 skew = Curve2.Line(new Vector2(16000, 0), new Vector2(17500, 8200));
            AssertAt(Put(system, name, skew).System, name, skew);
        }

        [Fact]
        public void Copy_Of_A_Gone_Axis_Is_Refused_And_A_Free_Typed_Name_Is_Used()
        {
            GridSystem system = GridTestData.Rectangle();
            Curve2 line = GridAxisLine.Through(Laid(system, "2").Curve, p => p + new Vector2(1000, 0))!;
            Assert.False(GridLineEdits.Copy(system, "không có", line).Ok);
            GridTableResult typed = GridLineEdits.Copy(system, "v:2", line, "K");
            Assert.Equal("K", typed.System.FindAxis(typed.NewRowId)!.Name);
            GridTableResult taken = GridLineEdits.Copy(system, "v:2", line, "3"); // đã có trục 3 → tự đặt tên
            Assert.Equal("2a", taken.System.FindAxis(taken.NewRowId)!.Name);
        }

        [Fact]
        public void A_Restored_Ray_And_Arc_Come_Back_To_Their_Place()
        {
            GridSystem fan = GridTestData.Fan();
            foreach (string name in new[] { "10", "F", "2", "A" })
            {
                string id = Id(fan, name);
                Curve2 line = Laid(fan, name).Curve;
                GridSystem erased = GridAxisEdits.Remove(fan, id).System;
                GridTableResult exact = GridLineEdits.Restore(erased, fan, erased, new Dictionary<string, Curve2> { [id] = line });
                Assert.True(GridLineEdits.SameData(fan, exact.System), name);

                GridTableResult later = GridLineEdits.Restore(erased, fan, null, new Dictionary<string, Curve2> { [id] = line }); // lưới đã đổi từ lúc xóa
                Assert.True(later.Ok, name + ": " + string.Join("; ", later.Errors));
                AssertAt(later.System, name, line);
                Assert.Equal(name, later.System.FindAxis(id)!.Name);
            }
        }

        [Fact]
        public void A_Restored_Axis_Whose_Name_Is_Taken_Gets_A_New_One()
        {
            GridSystem system = GridTestData.Rectangle();
            Curve2 line = Laid(system, "3").Curve;
            GridSystem erased = GridAxisEdits.Remove(system, "v:3").System;
            GridSystem renamed = GridAxisEdits.Rename(erased, "v:4", "3", false).System;
            GridTableResult back = GridLineEdits.Restore(renamed, system, erased, new Dictionary<string, Curve2> { ["v:3"] = line });
            Assert.True(back.Ok, string.Join("; ", back.Errors));
            Assert.NotEqual("3", back.System.FindAxis("v:3")!.Name);
            Assert.Equal(back.System.Axes.Count, back.System.Axes.Select(a => a.Name).Distinct().Count());
        }
    }
}
