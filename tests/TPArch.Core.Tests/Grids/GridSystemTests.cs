using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Tests.Settings;
using Xunit;
using static TPArch.Core.Tests.Grids.GridTestData;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Dữ liệu lưới v2, lưu / migration, sửa giữ quan hệ gắn (spec grid-v2 mục Dữ liệu).</summary>
    public class GridSystemTests
    {
        [Fact]
        public void Storage_Round_Trips_Groups_Anchors_And_Axes()
        {
            GridSystem original = LWing();
            original.Axes.Add(new GridAxisDef { Id = "2a", Name = "2a", Ref = "v:2", Offset = -1200, Bubble = GridAxisDef.BubbleStart });
            DataEnvelope envelope = PlacedGridStorage.Serializer.Wrap(new PlacedGrid(original, 0, 0, 0));
            GridSystem copy = PlacedGridStorage.Serializer.Unwrap(envelope).System;

            Assert.Equal(PlacedGridStorage.CurrentVersion, envelope.SchemaVersion); // v3 (26/11): neo tại nút 1-A; v4 (06/12): lưới riêng
            Assert.Equal("tpa.grid", envelope.Type);
            Assert.Equal(original.Groups.Count, copy.Groups.Count);
            Assert.Equal(original.Axes.Select(a => a.Id), copy.Axes.Select(a => a.Id));
            Assert.Equal(new[] { "h:D", "v:5" }, copy.FindGroup("wv")!.Anchor!.Node);
            Assert.Equal(-1200, copy.FindAxis("2a")!.Offset);
            Assert.Equal(GridAxisDef.BubbleStart, copy.FindAxis("2a")!.Bubble);
            Assert.True(GridLayout.Compute(copy).Axis("wv:7")!.Curve.Start.IsEqualTo(GridLayout.Compute(original).Axis("wv:7")!.Curve.Start, 1e-9));
        }

        [Fact]
        public void V1_Envelope_Migrates_To_Two_Parallel_Groups()
        {
            var v1 = new AxisGrid
            {
                OriginX = 500,
                OriginY = 0,
                Vertical = GridSpacing.ToAxes(new[] { 3600.0, 3600 }, GridNames.Numbers(3)),
                Horizontal = GridSpacing.ToAxes(new[] { 4500.0 }, GridNames.Letters(2)),
                Overhang = 1200,
                BubbleBothEnds = false,
            };
            DataEnvelope oldEnvelope = GridStorage.Serializer.Wrap(v1); // v1 như bản vẽ cũ

            PlacedGrid placed = PlacedGridStorage.Serializer.Unwrap(oldEnvelope);
            GridSystem migrated = placed.System;

            Assert.Equal(1, oldEnvelope.SchemaVersion);
            Assert.Equal(500, placed.OriginX, 6); // chỗ đặt giữ ở block, lưới về gốc 0
            Assert.Equal(new[] { 0.0, 0.0 }, migrated.Groups[0].Anchor!.Point);
            Assert.Equal(new[] { GridMigration.VerticalGroupId, GridMigration.HorizontalGroupId }, migrated.Groups.Select(g => g.Id));
            Assert.Equal(new[] { "1", "2", "3", "A", "B" }, migrated.Axes.Select(a => a.Name));
            Assert.Equal(new[] { 3600.0, 3600 }, migrated.Groups[0].Spacings);
            Assert.Equal(1200, migrated.Overhang);
            Assert.False(migrated.BubbleBothEnds);
            Assert.Empty(migrated.Validate());
        }

        [Fact]
        public void V1_Json_Sample_Migrates()
        {
            // JSON mẫu đúng như tpa.grid v1 đã phát hành.
            const string json = "{\"originX\":0,\"originY\":0,\"vertical\":[{\"name\":\"1\",\"spacing\":0},{\"name\":\"2\",\"spacing\":3000}],"
                + "\"horizontal\":[{\"name\":\"A\",\"spacing\":0}],\"overhang\":1500,\"bubbleBothEnds\":true,\"angle\":0}";
            GridSystem migrated = PlacedGridStorage.Serializer.Unwrap(new DataEnvelope("tpa.grid", 1, json)).System;

            Assert.Equal(3, migrated.Axes.Count);
            Assert.Empty(migrated.Groups[1].Spacings);
            Assert.Equal(3, GridLayout.Compute(migrated).Axes.Count);
        }

        [Fact]
        public void Validate_Reports_Count_Mismatch_Missing_Anchor_And_Bad_Refs()
        {
            var system = new GridSystem();
            Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 3600.0 }, "1", "2", "3");
            system.Groups.Add(new GridGroup { Id = "r", KindText = GridGroup.RadialKind });
            system.Axes.Add(new GridAxisDef { Id = "x", Name = "X", Ref = "khong-co" });
            system.Axes.Add(new GridAxisDef { Id = "y", Name = "Y", Pivot = GridAnchor.AtNode("v:1", "v:1") });

            IReadOnlyList<string> errors = system.Validate();

            Assert.Contains(errors, e => e.Contains("3 trục cần 2 khoảng cách"));
            Assert.Contains(errors, e => e.Contains("Nhóm quạt: thiếu điểm gắn"));
            Assert.Contains(errors, e => e.Contains("Trục \"X\": trục gốc không tồn tại"));
            Assert.Contains(errors, e => e.Contains("hai trục khác nhau"));
        }

        [Fact]
        public void Validate_Sample_Grids_Are_Clean()
        {
            Assert.Empty(Rectangle().Validate());
            Assert.Empty(LWing().Validate());
            Assert.Empty(Fan().Validate());
        }

        [Fact]
        public void Node_Ref_Ignores_Order()
        {
            var a = new GridNodeRef("x", "y");
            var b = new GridNodeRef("y", "x");

            Assert.Equal(a, b);
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
            Assert.Equal("x", b.Other("y"));
        }

        [Fact]
        public void Anchor_Same_As_Compares_Node_Without_Order()
        {
            Assert.True(GridAnchor.AtNode("a", "b").SameAs(GridAnchor.AtNode("b", "a")));
            Assert.False(GridAnchor.AtPoint(0, 0).SameAs(GridAnchor.AtPoint(0, 1)));
            Assert.True(GridAnchor.OnAxis("a", 100).SameAs(GridAnchor.OnAxis("a", 100)));
        }

        // ---------------------------------------------------------------- xóa trục giữ quan hệ

        [Fact]
        public void Remove_Middle_Axis_Merges_Spacings_And_Keeps_Others_In_Place()
        {
            GridSystem system = Rectangle();
            GridEditResult edit = GridEditor.RemoveAxis(system, "v:3");

            Assert.Equal(new[] { 3600.0, 7200, 3600 }, edit.System.FindGroup("v")!.Spacings);
            Assert.Equal(14400, GridLayout.Compute(edit.System).Axis("v:5")!.Curve.Start.X, 6);
            Assert.NotNull(system.FindAxis("v:3")); // bản gốc không đổi
        }

        [Fact]
        public void Remove_First_Axis_Moves_Anchor_To_Next_Axis()
        {
            GridEditResult edit = GridEditor.RemoveAxis(Rectangle(), "v:1");
            GridLayoutResult layout = GridLayout.Compute(edit.System);

            Assert.Equal(3, edit.System.FindGroup("v")!.Spacings.Count);
            Assert.Equal(3600, layout.Axis("v:2")!.Curve.Start.X, 6);
            Assert.Equal(14400, layout.Axis("v:5")!.Curve.Start.X, 6);
            Assert.Equal(9000, layout.Axis("v:2")!.Core!.Length, 6); // vẫn kéo dài tới trục ngang cùng khối
            Assert.Equal(10800, layout.Axis("h:A")!.Core!.Length, 6);
        }

        [Fact]
        public void Remove_Anchor_Axis_Freezes_Dependent_Wing_In_Place()
        {
            GridSystem system = LWing();
            system.Axes.Add(new GridAxisDef { Id = "5a", Name = "5a", Ref = "v:5", Offset = -800 });
            GridLayoutResult before = GridLayout.Compute(system);

            GridEditResult edit = GridEditor.RemoveAxis(system, "v:5");
            GridLayoutResult after = GridLayout.Compute(edit.System);

            Assert.Empty(after.Errors);
            Assert.NotNull(edit.System.FindGroup("wv")!.Anchor!.Point);
            foreach (string id in new[] { "wv:6", "wv:8", "wh:E", "5a" })
            {
                Assert.True(after.Axis(id)!.Curve.Start.IsEqualTo(before.Axis(id)!.Curve.Start, 1e-6), id);
            }

            Assert.Equal(3, edit.Messages.Count); // hai nhóm cánh + trục 5a
        }

        [Fact]
        public void Remove_Last_Axis_Of_Fan_Unlinks_Arcs_But_Keeps_Center()
        {
            var system = new GridSystem();
            Radial(system, "fan", GridAnchor.AtPoint(1000, 2000), 0, new double[0], "1");
            Concentric(system, "arcs", "fan", new[] { 5000.0 }, "A");
            GridEditResult edit = GridEditor.RemoveAxis(system, "fan:1");

            GridGroup arcs = edit.System.FindGroup("arcs")!;
            Assert.Null(arcs.Center);
            Assert.Equal(new[] { 1000.0, 2000 }, arcs.Anchor!.Point);
            Assert.Null(edit.System.FindGroup("fan"));
        }

        // ---------------------------------------------------------------- sai số trong standards

        [Fact]
        public void Repo_Standards_Contain_Grid_Tolerances()
        {
            GridTolerances grid = TestStandards.Load().Grid;

            Assert.Equal(1, grid.NodeMerge);
            Assert.Equal(0.01, grid.ParallelDegrees);
            Assert.Equal(100, grid.LintNodeTooClose);
        }

        [Fact]
        public void Missing_Grid_Section_Uses_Defaults()
        {
            ProjectSettings settings = StandardsParser.Parse(name => name == StandardsParser.ProjectDefaultsFile ? "{\"drawingScale\":100}" : null);

            Assert.Equal(2, settings.Grid.ChordSagitta);
            Assert.Equal(50, settings.Grid.LintNearCoincident);
        }
    }
}
