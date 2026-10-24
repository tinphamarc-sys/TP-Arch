using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Grids;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Lưới mẫu cho test lưới v2 (spec grid-v2 "Bộ test hình mẫu").</summary>
    internal static class GridTestData
    {
        public const double Deg = Math.PI / 180;

        /// <summary>Nhóm song song: trục hướng <paramref name="angleDeg"/>, xếp phải / trái, tên lần lượt.</summary>
        public static GridGroup Parallel(GridSystem system, string id, GridAnchor anchor, double angleDeg, string side, double[] spacings, params string[] names)
        {
            var group = new GridGroup
            {
                Id = id,
                KindText = GridGroup.ParallelKind,
                Anchor = anchor,
                Angle = angleDeg * Deg,
                Side = side,
                Spacings = spacings.ToList(),
            };
            system.Groups.Add(group);
            AddAxes(system, id, names);
            return group;
        }

        public static GridGroup Radial(GridSystem system, string id, GridAnchor anchor, double startDeg, double[] stepsDeg, params string[] names)
        {
            var group = new GridGroup
            {
                Id = id,
                KindText = GridGroup.RadialKind,
                Anchor = anchor,
                StartAngle = startDeg * Deg,
                Steps = stepsDeg.Select(s => s * Deg).ToList(),
            };
            system.Groups.Add(group);
            AddAxes(system, id, names);
            return group;
        }

        public static GridGroup Concentric(GridSystem system, string id, string centerGroup, double[] radii, params string[] names)
        {
            var group = new GridGroup { Id = id, KindText = GridGroup.ConcentricKind, Center = centerGroup, Radii = radii.ToList() };
            system.Groups.Add(group);
            AddAxes(system, id, names);
            return group;
        }

        /// <summary>Nhà phố: trục dọc 1–5 (4 × 3600) xếp phải, trục ngang A–D (3 × 3000) xếp lên, gắn gốc (0, 0).</summary>
        public static GridSystem Rectangle()
        {
            var system = new GridSystem { Overhang = 1500 };
            Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 3600.0, 3600, 3600, 3600 }, "1", "2", "3", "4", "5");
            Parallel(system, "h", GridAnchor.AtPoint(0, 0), 0, GridGroup.LeftSide, new[] { 3000.0, 3000, 3000 }, "A", "B", "C", "D");
            return system;
        }

        /// <summary>Chữ L: nhà phố + cánh xoay 30° gắn tại nút D-5 (trục 6–8 cách 4200, trục E cách 3600).</summary>
        public static GridSystem LWing()
        {
            GridSystem system = Rectangle();
            GridAnchor node = GridAnchor.AtNode(Id(system, "D"), Id(system, "5"));
            Parallel(system, "wv", node, 120, GridGroup.RightSide, new[] { 4200.0, 4200 }, "6", "7", "8");
            Parallel(system, "wh", GridAnchor.AtNode(Id(system, "D"), Id(system, "5")), 30, GridGroup.LeftSide, new[] { 3600.0 }, "D'", "E");
            return system;
        }

        /// <summary>Quạt 90° (trục 9–12 bước 30°) + 3 cung R6000 / 8000 / 10000 (E–G), tâm tại nút A-1 của nhà phố.</summary>
        public static GridSystem Fan()
        {
            GridSystem system = Rectangle();
            Radial(system, "fan", GridAnchor.AtNode(Id(system, "A"), Id(system, "1")), 180, new[] { 30.0, 30, 30 }, "9", "10", "11", "12");
            Concentric(system, "arcs", "fan", new[] { 6000.0, 8000, 10000 }, "E", "F", "G");
            return system;
        }

        public static string Id(GridSystem system, string name) => system.Axes.Single(a => a.Name == name).Id;

        private static void AddAxes(GridSystem system, string groupId, IEnumerable<string> names)
        {
            foreach (string name in names)
            {
                system.Axes.Add(new GridAxisDef { Id = groupId + ":" + name, Name = name, Group = groupId });
            }
        }
    }
}
