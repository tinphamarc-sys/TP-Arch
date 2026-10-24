using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Grids;
using Xunit;
using static TPArch.Core.Tests.Grids.GridTestData;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Kiểm tra lưới (spec grid-v2 mục Giao diện 6).</summary>
    public class GridLintTests
    {
        private static List<GridIssue> Check(GridSystem system) => GridLint.Check(system, GridLayout.Compute(system));

        [Fact]
        public void Sample_Grids_Have_No_Issues()
        {
            Assert.Empty(Check(Rectangle()));
            Assert.Empty(Check(LWing()));
            Assert.Empty(Check(Fan()));
        }

        [Fact]
        public void Duplicate_And_Missing_Names_Are_Reported()
        {
            GridSystem system = Rectangle();
            system.Axes.Single(a => a.Id == "v:2").Name = "1";
            system.Axes.Single(a => a.Id == "h:B").Name = " ";
            List<GridIssue> issues = Check(system);

            GridIssue duplicate = issues.Single(i => i.Kind == GridIssueKind.DuplicateName);
            Assert.True(duplicate.IsError);
            Assert.Equal(new[] { "v:1", "v:2" }, duplicate.AxisIds);
            Assert.Single(issues, i => i.Kind == GridIssueKind.Unnamed);
        }

        [Fact]
        public void Slightly_Skewed_Axis_Is_Near_Parallel()
        {
            GridSystem system = Rectangle();
            system.Axes.Add(new GridAxisDef { Id = "x", Name = "X1", Pivot = GridAnchor.AtNode("h:A", "v:5"), Angle = 90.5 * Deg });
            List<GridIssue> issues = Check(system);

            GridIssue issue = Assert.Single(issues, i => i.Kind == GridIssueKind.NearParallel && i.AxisIds.Contains("x") && i.AxisIds.Contains("v:5"));
            Assert.False(issue.IsError);
            Assert.NotNull(issue.Location);
        }

        [Fact]
        public void Axis_Too_Close_To_Another_Is_Near_Coincident()
        {
            GridSystem system = Rectangle();
            system.Axes.Add(new GridAxisDef { Id = "2a", Name = "2a", Ref = "v:2", Offset = -30 });

            Assert.Contains(Check(system), i => i.Kind == GridIssueKind.NearCoincident && i.Message.Contains("30 mm"));
        }

        [Fact]
        public void Nodes_Too_Close_Are_Reported()
        {
            GridSystem system = Rectangle();
            system.Axes.Add(new GridAxisDef { Id = "2a", Name = "2a", Ref = "v:2", Offset = -80 });

            Assert.Contains(Check(system), i => i.Kind == GridIssueKind.NodesTooClose);
        }

        [Fact]
        public void Broken_Anchor_Is_An_Error()
        {
            GridSystem system = Rectangle();
            Parallel(system, "w", GridAnchor.AtNode("v:1", "v:2"), 30, GridGroup.LeftSide, new[] { 3000.0 }, "X", "Y");

            Assert.Contains(Check(system), i => i.Kind == GridIssueKind.BrokenAnchor && i.IsError);
        }

        [Fact]
        public void Near_Equal_Concentric_Arcs_Are_Near_Coincident()
        {
            GridSystem system = Fan();
            system.Groups.Single(g => g.Id == "arcs").Radii[1] = 6020;

            Assert.Contains(Check(system), i => i.Kind == GridIssueKind.NearCoincident && i.AxisIds.Contains("arcs:E") && i.AxisIds.Contains("arcs:F"));
        }
    }
}
