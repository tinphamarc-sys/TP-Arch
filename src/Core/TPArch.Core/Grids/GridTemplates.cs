using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Một mẫu lưới nhanh trong bảng lưới v2.</summary>
    public sealed class GridTemplate
    {
        internal GridTemplate(string id, string name, string description, Func<GridSystem> build, bool personal = false)
        {
            Id = id;
            Name = name;
            Description = description;
            _build = build;
            IsPersonal = personal;
        }

        private readonly Func<GridSystem> _build;

        public string Id { get; }

        public string Name { get; }

        public string Description { get; }

        /// <summary>Mẫu cá nhân (G7 — người dùng lưu, xóa được); false = mẫu có sẵn.</summary>
        public bool IsPersonal { get; }

        /// <summary>Lưới mới (mã mới mỗi lần gọi).</summary>
        public GridSystem Build() => _build();

        public override string ToString() => Name;
    }

    /// <summary>
    /// Mẫu nhanh của bảng lưới v2 (spec grid-v2 mục Giao diện 2): chữ nhật, bình hành, chữ L cánh xoay, chữ V, quạt 90°, tròn, chữ nhật + góc bo cung.
    /// Mẫu cá nhân (G7): <see cref="PersonalGridLibrary"/> (%AppData%\TPArch\Grids\grid-templates.json).
    /// </summary>
    public static class GridTemplates
    {
        private const double Deg = Math.PI / 180;

        public static IReadOnlyList<GridTemplate> All { get; } = new[]
        {
            new GridTemplate("rectangle", "Chữ nhật", "Dọc 1..: 4x3600 · Ngang A..: 3x3000", Rectangle),
            new GridTemplate("parallelogram", "Bình hành 75°", "Dọc 1.. nghiêng 75°: 3x6000 · Ngang A..: 2x7200", Parallelogram),
            new GridTemplate("l-wing", "Chữ L cánh xoay 30°", "Chữ nhật + cánh 6.. xoay 30° tại D-5: 2x4200 · E..: 3600", LWing),
            new GridTemplate("v-shape", "Chữ V", "Hai cánh xoay ±30° chung trục A, gắn tại nút 1-A", VShape),
            new GridTemplate("fan", "Quạt 90°", "Quạt 1..: 6x15° · Cung A..: R6000 R9000 R12000", Fan),
            new GridTemplate("circle", "Tròn", "Quạt 1..: 11x30° · Cung tròn A..: R5000 R8000", Circle),
            new GridTemplate("rounded", "Chữ nhật + góc bo cung", "Dọc 1..: 4x3600 · Ngang A..: 3x3600 · cung E tâm nút C-4 R3600 bo góc 5-D", Rounded),
        };

        public static GridTemplate? Find(string? id) => All.FirstOrDefault(t => t.Id == id);

        private static GridSystem Rectangle()
        {
            var system = new GridSystem();
            Parallel(system, GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, Many(3600, 4), "1");
            Parallel(system, GridAnchor.AtPoint(0, 0), 0, GridGroup.LeftSide, Many(3000, 3), "A");
            return system;
        }

        private static GridSystem Parallelogram()
        {
            var system = new GridSystem();
            Parallel(system, GridAnchor.AtPoint(0, 0), 75, GridGroup.RightSide, Many(6000, 3), "1");
            Parallel(system, GridAnchor.AtPoint(0, 0), 0, GridGroup.LeftSide, Many(7200, 2), "A");
            return system;
        }

        private static GridSystem LWing()
        {
            GridSystem system = Rectangle();
            GridAnchor node = GridAnchor.AtNode(Axis(system, "D"), Axis(system, "5"));
            Parallel(system, node, 120, GridGroup.RightSide, Many(4200, 2), "6");
            Parallel(system, GridAnchor.AtNode(Axis(system, "D"), Axis(system, "5")), 30, GridGroup.LeftSide, Many(3600, 1), "D'", "E");
            return system;
        }

        private static GridSystem VShape()
        {
            var system = new GridSystem();
            // Cánh phải: trục dọc 1..4 nghiêng 60°, trục ngang A..C nghiêng −30°.
            Parallel(system, GridAnchor.AtPoint(0, 0), 60, GridGroup.RightSide, Many(3600, 3), "1");
            Parallel(system, GridAnchor.AtPoint(0, 0), -30, GridGroup.LeftSide, Many(4200, 2), "A");
            // Cánh trái: đối xứng qua phương đứng, gắn tại nút 1-A (đỉnh chữ V).
            GridAnchor apex = GridAnchor.AtNode(Axis(system, "A"), Axis(system, "1"));
            Parallel(system, apex, 120, GridGroup.LeftSide, Many(3600, 3), "5");
            Parallel(system, GridAnchor.AtNode(Axis(system, "A"), Axis(system, "1")), 210, GridGroup.RightSide, Many(4200, 2), "A'", "D", "E");
            return system;
        }

        private static GridSystem Fan()
        {
            var system = new GridSystem();
            GridGroup fan = Radial(system, GridAnchor.AtPoint(0, 0), 0, Many(15, 6), "1");
            Concentric(system, fan.Id, null, new List<double> { 6000, 9000, 12000 }, "A");
            return system;
        }

        private static GridSystem Circle()
        {
            var system = new GridSystem();
            GridGroup fan = Radial(system, GridAnchor.AtPoint(0, 0), 90, Many(30, 11), "1");
            GridGroup ring = Concentric(system, fan.Id, null, new List<double> { 5000, 8000 }, "A");
            ring.A0 = 0;
            ring.A1 = 2 * Math.PI;
            return system;
        }

        private static GridSystem Rounded()
        {
            var system = new GridSystem();
            Parallel(system, GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, Many(3600, 4), "1");
            Parallel(system, GridAnchor.AtPoint(0, 0), 0, GridGroup.LeftSide, Many(3600, 3), "A");
            // Góc trên phải bo cung: tâm tại nút C-4, quét 0..90° — cung E tiếp tuyến trục 5 và trục D.
            GridGroup arc = Concentric(system, null, GridAnchor.AtNode(Axis(system, "C"), Axis(system, "4")), new List<double> { 3600 }, "E");
            arc.A0 = 0;
            arc.A1 = Math.PI / 2;
            return system;
        }

        private static GridGroup Parallel(GridSystem system, GridAnchor anchor, double angleDeg, string side, List<double> spacings, params string[] names)
        {
            var group = new GridGroup { KindText = GridGroup.ParallelKind, Anchor = anchor, Angle = angleDeg * Deg, Side = side, Spacings = spacings };
            return Add(system, group, spacings.Count + 1, names);
        }

        private static GridGroup Radial(GridSystem system, GridAnchor anchor, double startDeg, List<double> stepsDeg, params string[] names)
        {
            var group = new GridGroup
            {
                KindText = GridGroup.RadialKind, Anchor = anchor, StartAngle = startDeg * Deg, Steps = stepsDeg.Select(s => s * Deg).ToList(),
            };
            return Add(system, group, stepsDeg.Count + 1, names);
        }

        private static GridGroup Concentric(GridSystem system, string? center, GridAnchor? anchor, List<double> radii, params string[] names)
        {
            var group = new GridGroup { KindText = GridGroup.ConcentricKind, Center = center, Anchor = anchor, Radii = radii };
            return Add(system, group, radii.Count, names);
        }

        private static GridGroup Add(GridSystem system, GridGroup group, int count, string[] names)
        {
            system.Groups.Add(group);
            foreach (string name in GridTable.ParseNames(string.Join(" ", names), count))
            {
                system.Axes.Add(new GridAxisDef { Name = name, Group = group.Id });
            }

            return group;
        }

        private static List<double> Many(double value, int count) => Enumerable.Repeat(value, count).ToList();

        private static string Axis(GridSystem system, string name) => system.Axes.First(a => a.Name == name).Id;
    }
}
