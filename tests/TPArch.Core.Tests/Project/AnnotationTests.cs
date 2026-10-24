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
    /// <summary>Dim tự động + tag (R6b, spec docs/specs/project/annotations.md).</summary>
    public class AnnotationTests
    {
        private const double Text = 250;

        /// <summary>Lưới 1–2 (x 0 / 6000) × A–B (y 0 / 4000), gốc 0.</summary>
        private static AxisGrid Grid()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 6000.0 }, GridNames.Numbers(2));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4000.0 }, GridNames.Letters(2));
            return grid;
        }

        /// <summary>Tường kín theo tim lưới, dày 200 (tim), cửa đi 900 ở giữa cạnh dưới.</summary>
        private static Wall Box()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0), new WallVertex(6000, 4000), new WallVertex(0, 4000) };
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

        [Fact]
        public void Bottom_Side_Has_Detail_Axis_And_Overall_Chains_Outside_The_Grid()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.Bottom);

            Assert.Equal(3, chains.Count);
            DimChain detail = chains.Single(c => c.Layer == 1);
            Assert.Equal(new[] { -100.0, 2550, 3450, 6100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 6000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());
            Assert.Equal(new[] { -100.0, 6100 }, chains.Single(c => c.Layer == 3).Stations.Select(v => Math.Round(v, 6)).ToArray());

            (Vector2 gmin, _) = ViewRules.GridBounds(Grid(), 300);
            Assert.True(detail.Horizontal);
            Assert.Equal(gmin.Y - 500, detail.Line, 6);
            Assert.Equal(gmin.Y - 1250, chains.Single(c => c.Layer == 2).Line, 6);
            Assert.Equal(gmin.Y - 2000, chains.Single(c => c.Layer == 3).Line, 6);
            Assert.Equal(1, detail.Toward);
        }

        [Fact]
        public void Left_Side_Is_Vertical_And_Has_No_Openings()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.Left);

            DimChain detail = chains.Single(c => c.Layer == 1);
            Assert.False(detail.Horizontal);
            Assert.Equal(new[] { -100.0, 4100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 4000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());
            Assert.Equal(12, AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.All).Count);
        }

        [Fact]
        public void Without_Walls_Only_Axis_And_Overall_Axis_Chains()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), new List<SectionSolid>(), 300, Text, DimSides.Bottom);

            Assert.Equal(new[] { 2, 3 }, chains.Select(c => c.Layer).OrderBy(l => l).ToArray());
        }

        [Fact]
        public void Wall_Tag_Sits_In_Longest_Free_Stretch_And_Door_Tag_Opposite_Swing()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Height = 2100;
            door.Swing = OpeningSwing.Right;
            wall.Openings.Add(door);

            TagPlacement tag = AnnotationRules.WallTag(wall, "T220", Text)!;
            Assert.Equal(3725, tag.At.X, 6);
            Assert.Equal(450, tag.At.Y, 6);
            Assert.True(tag.Boxed);

            TagPlacement doorTag = Assert.Single(AnnotationRules.DoorTags(wall, o => "D1", Text));
            Assert.Equal(1000, doorTag.At.X, 6);
            Assert.Equal(450, doorTag.At.Y, 6);

            door.Swing = OpeningSwing.Left;
            Assert.Equal(-450, AnnotationRules.DoorTags(wall, o => "D1", Text)[0].At.Y, 6);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(180, 0)]
        [InlineData(90, 90)]
        [InlineData(270, 90)]
        [InlineData(-45, -45)]
        public void Text_Angle_Is_Readable(double degrees, double expected)
        {
            Assert.Equal(expected, AnnotationRules.Readable(degrees * Math.PI / 180) * 180 / Math.PI, 6);
        }
    }
}
