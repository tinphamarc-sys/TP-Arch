using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Dim tự động theo nhóm (dim xiên) + đoạn thò theo nhóm — G2b.</summary>
    public class GroupDimTests
    {
        private const double Space = 700;

        private static AxisGrid Grid()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 6000.0 }, GridNames.Numbers(2));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4000.0 }, GridNames.Letters(2));
            return grid;
        }

        private static Wall Box(double turn = 0)
        {
            Wall wall = Wall.CreateNew();
            var points = new[] { new Vector2(0, 0), new Vector2(6000, 0), new Vector2(6000, 4000), new Vector2(0, 4000) };
            wall.Path = points.Select(p => Rotate(p, turn)).Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.Closed = true;
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            WallOpening door = WallOpening.CreateNew();
            door.Station = 3000;
            door.Width = 900;
            door.Height = 2100;
            wall.Openings.Add(door);
            return wall;
        }

        private static Vector2 Rotate(Vector2 p, double a) =>
            new Vector2((p.X * Math.Cos(a)) - (p.Y * Math.Sin(a)), (p.X * Math.Sin(a)) + (p.Y * Math.Cos(a)));

        /// <summary>Lưới 1–2 × A–B xoay cả khối <paramref name="turn"/> + một trục lẻ (→ không còn dạng v1).</summary>
        private static GridSystem Tilted(double turn)
        {
            GridSystem system = GridMigration.FromAxisGrid(Grid());
            foreach (GridGroup group in system.Groups)
            {
                group.Angle += turn;
            }

            system.Axes.Add(new GridAxisDef { Name = "X", Pivot = GridAnchor.AtPoint(0, 0), Angle = Math.PI / 4 });
            return system;
        }

        [Fact]
        public void Rectangular_Grid_Matches_Old_Chains_And_Names_Groups()
        {
            GridSystem system = GridMigration.FromAxisGrid(Grid());
            List<DimChain> old = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Space, DimSides.All);
            List<DimChain> chains = AnnotationRules.DimChains(system, SectionSolids.FromWall(Box()), Space, DimSides.All);

            Assert.Equal(old.Count, chains.Count);
            for (int i = 0; i < old.Count; i++)
            {
                Assert.Equal(old[i].Side, chains[i].Side);
                Assert.Equal(old[i].Line, chains[i].Line, 9);
                Assert.Equal(old[i].Stations, chains[i].Stations);
                Assert.Equal(0, chains[i].FrameAngle);
                Assert.Equal(chains[i].Horizontal ? GridMigration.VerticalGroupId : GridMigration.HorizontalGroupId, chains[i].GroupId);
            }

            DimSideValues sides = AnnotationRules.RequiredOverhangs(Grid(), old, Space);
            GridOverhangNeeds needs = AnnotationRules.RequiredAxisOverhangs(system, chains, Space);
            Assert.Equal(sides.Bottom!.Value, needs.For(GridMigration.VerticalGroupId).Start!.Value, 6);
            Assert.Equal(sides.Top!.Value, needs.For(GridMigration.VerticalGroupId).End!.Value, 6);
            Assert.Equal(sides.Left!.Value, needs.For(GridMigration.HorizontalGroupId).Start!.Value, 6);
            Assert.Equal(sides.Right!.Value, needs.For(GridMigration.HorizontalGroupId).End!.Value, 6);
        }

        [Fact]
        public void Tilted_Block_Dims_In_Its_Own_Frame_Like_The_Square_One()
        {
            double turn = Angles.ToRadians(30);
            List<DimChain> square = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Space, DimSides.BottomLeft);
            List<DimChain> tilted = AnnotationRules.DimChains(Tilted(turn), SectionSolids.FromWall(Box(turn)), Space, DimSides.BottomLeft);

            Assert.Equal(square.Count, tilted.Count);
            foreach (DimChain chain in tilted)
            {
                DimChain match = square.Single(c => c.Side == chain.Side && c.Layer == chain.Layer);
                Assert.Equal(match.Line, chain.Line, 6);
                List<double> expected = chain.Side == DimSides.Bottom ? match.Stations : match.Stations.Select(v => -v).OrderBy(v => v).ToList();
                Assert.Equal(expected.Count, chain.Stations.Count);
                for (int i = 0; i < expected.Count; i++)
                {
                    Assert.Equal(expected[i], chain.Stations[i], 6);
                }

                // Đường dim vuông góc với trục của nhóm (dim xiên).
                Vector2 along = chain.Local(1, 0) - chain.Local(0, 0);
                Vector2 axis = Rotate(new Vector2(chain.Side == DimSides.Bottom ? 0 : 1, chain.Side == DimSides.Bottom ? 1 : 0), turn);
                Assert.Equal(0, along.Dot(axis), 9);
            }

            Assert.Contains(tilted, c => Math.Abs(c.FrameAngle - turn) < 1e-9);
        }

        [Fact]
        public void Wing_Gets_Its_Own_Oblique_Chains_And_Overhangs()
        {
            GridSystem system = LWing();
            List<DimChain> chains = AnnotationRules.DimChains(system, new List<SectionSolid>(), Space, DimSides.All);

            DimChain wing = chains.Single(c => c.GroupId == "wv" && c.Layer == 2 && c.Stations.Count == 3 && c.Side == DimSides.Bottom);
            Assert.Equal(Angles.ToRadians(30), wing.FrameAngle, 9);
            Assert.Equal(4200, wing.Stations[1] - wing.Stations[0], 6);
            Assert.Contains(chains, c => c.GroupId == "v" && c.FrameAngle == 0 && c.Side == DimSides.Bottom);

            GridOverhangNeeds needs = AnnotationRules.RequiredAxisOverhangs(system, chains, Space);
            Assert.True(needs.For("wv").Start > 0);
            GridSystem? fitted = needs.Apply(system);
            Assert.NotNull(fitted);
            GridAxisDef six = fitted!.Axes.Single(a => a.Name == "6");
            Assert.Equal(Math.Ceiling(needs.For("wv").Start!.Value / 50) * 50, six.StartOverhang!.Value, 9);
            Assert.False(needs.Short(fitted, AnnotationRules.Merge));
            Assert.True(needs.Short(system, AnnotationRules.Merge) || needs.For("wv").Start <= system.Overhang);
            Assert.Null(needs.Apply(fitted)); // đã khít → không đổi
        }

        [Fact]
        public void Bottom_Reserve_Uses_Lowest_End_Of_Tilted_Chain()
        {
            var chain = new DimChain { Side = DimSides.Bottom, Horizontal = true, Line = -1000, FrameAngle = Math.PI / 6 };
            chain.Stations.Add(0);
            chain.Stations.Add(4000);
            // Đầu (4000, −1000) xoay 30° → y = 4000·sin30 − 1000·cos30 ≈ 1134; đầu (0, −1000) → y ≈ −866 (thấp hơn).
            Assert.Equal(866.0254 + 100, AnnotationRules.BottomReserve(new[] { chain }, 0, 200), 3);
        }

        [Fact]
        public void Fan_Gets_Angular_Steps_Total_And_Radius_Chain()
        {
            GridSystem system = TPArch.Core.Tests.Grids.GridTestData.Fan(); // quạt 9–12 bước 30° tại A-1 + cung E–G R6000 / 8000 / 10000
            List<FanDim> dims = AnnotationRules.FanDims(system, Space);

            List<FanDim> steps = dims.Where(d => d.Angular && d.Layer == 1).ToList();
            Assert.Equal(3, steps.Count);
            Assert.All(steps, d => Assert.Equal(30, d.Value, 6));
            FanDim total = Assert.Single(dims, d => d.Angular && d.Layer == 2);
            Assert.Equal(90, total.Value, 6);
            Assert.Equal(10000 + (1.5 * Space), steps[0].A.DistanceTo(steps[0].Center), 6); // ngoài cung ngoài cùng
            Assert.Equal(steps[0].At.DistanceTo(steps[0].Center), steps[0].A.DistanceTo(steps[0].Center), 6);

            List<FanDim> radii = dims.Where(d => !d.Angular).ToList();
            Assert.Equal(new[] { 6000.0, 2000, 2000 }, radii.Select(d => Math.Round(d.Value, 6)));
            Assert.Equal(0, radii[0].A.DistanceTo(radii[0].Center), 6); // từ tâm

            var needs = new GridOverhangNeeds();
            AnnotationRules.RequiredFanOverhangs(system, dims, Space, needs);
            Assert.Equal((2.5 * Space) + (0.5 * Space), needs.For("fan").End!.Value, 6); // tới dim tổng + 0,5 dimspace
            Assert.Equal(2 * Space, needs.For("arcs").Start!.Value, 6);
            GridSystem fitted = needs.Apply(system)!;
            Assert.Equal(Math.Ceiling(3 * Space / 50) * 50, fitted.Axes.First(a => a.Name == "10").EndOverhang!.Value, 9);
        }

        /// <summary>Nhà phố 1–5 × A–D + cánh xoay 30° gắn tại D-5 (như GridTestData.LWing).</summary>
        private static GridSystem LWing()
        {
            var system = new GridSystem { Overhang = 1500 };
            AddParallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 3600.0, 3600, 3600, 3600 }, "1", "2", "3", "4", "5");
            AddParallel(system, "h", GridAnchor.AtPoint(0, 0), 0, GridGroup.LeftSide, new[] { 3000.0, 3000, 3000 }, "A", "B", "C", "D");
            string d = system.Axes.Single(a => a.Name == "D").Id, five = system.Axes.Single(a => a.Name == "5").Id;
            AddParallel(system, "wv", GridAnchor.AtNode(d, five), 120, GridGroup.RightSide, new[] { 4200.0, 4200 }, "6", "7", "8");
            AddParallel(system, "wh", GridAnchor.AtNode(d, five), 30, GridGroup.LeftSide, new[] { 3600.0 }, "D'", "E");
            return system;
        }

        private static void AddParallel(GridSystem system, string id, GridAnchor anchor, double degrees, string side, double[] spacings, params string[] names)
        {
            system.Groups.Add(new GridGroup { Id = id, KindText = GridGroup.ParallelKind, Anchor = anchor, Angle = Angles.ToRadians(degrees), Side = side, Spacings = spacings.ToList() });
            foreach (string name in names)
            {
                system.Axes.Add(new GridAxisDef { Name = name, Group = id });
            }
        }
    }
}
