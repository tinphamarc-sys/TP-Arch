using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>G6: cấu kiện đã gắn lưới đi theo khi sửa lưới (giữ độ lệch), mất trục → bỏ gắn, dời tay → gắn lại / bỏ gắn.</summary>
    public class GridFollowTests
    {
        private static ColumnType C300 => ColumnRules.Defaults()[0];

        private static BeamType D220 => BeamRules.Defaults()[1];

        private static GridFollowContext Context(GridSystem before, GridSystem after, double x = 0, double y = 0, double angle = 0) =>
            new GridFollowContext(new[] { new PlacedGrid(before, x, y, angle) }, after);

        /// <summary>Lưới nhà phố, khoảng trục 1–2 đổi 3600 → 4200 (trục 2…5 dịch +600 theo X).</summary>
        private static GridSystem Wider(GridSystem source)
        {
            GridSystem after = source.Clone();
            after.FindGroup("v")!.Spacings[0] = 4200;
            return after;
        }

        private static Column ColumnAt(PlacedGrid placed, string nodeName, Vector2 shift)
        {
            GridNode node = ColumnRules.GridNodes(placed).Single(n => n.Name == nodeName);
            Column column = ColumnRules.Create(C300, node.Point + shift, node.Angle, "C1");
            ColumnRules.Attach(column, node);
            return column;
        }

        [Fact]
        public void Column_Follows_Node_And_Keeps_Eccentricity()
        {
            GridSystem before = GridTestData.Rectangle();
            Column column = ColumnAt(new PlacedGrid(before, 0, 0, 0), "2-B", new Vector2(100, -50)); // cột biên lệch tâm
            Assert.Equal(GridFollowAction.Move, GridFollow.Column(column, Context(before, Wider(before)), out _));
            Assert.Equal(4200 + 100, column.Center.X, 6);
            Assert.Equal(3000 - 50, column.Center.Y, 6);
            Assert.NotNull(column.Host);
        }

        [Fact]
        public void Column_On_Unchanged_Node_Does_Not_Move()
        {
            GridSystem before = GridTestData.Rectangle();
            Column column = ColumnAt(new PlacedGrid(before, 0, 0, 0), "1-B", Vector2.Zero);
            Assert.Equal(GridFollowAction.None, GridFollow.Column(column, Context(before, Wider(before)), out _));
        }

        [Fact]
        public void Column_Follows_On_Rotated_Placement_And_Turns_With_Fan()
        {
            GridSystem before = GridTestData.Fan();
            var placed = new PlacedGrid(before, 1000, 500, 30 * GridTestData.Deg);
            GridNode node = ColumnRules.GridNodes(placed).First(n => n.AxisU == GridTestData.Id(before, "F") && n.AxisV == GridTestData.Id(before, "10"));
            Column column = ColumnRules.Create(C300, node.Point, node.Angle, "C1");
            ColumnRules.Attach(column, node);

            GridSystem after = before.Clone();
            after.FindGroup("fan")!.Steps[0] = 40 * GridTestData.Deg; // trục 10 xoay thêm 10°
            Assert.Equal(GridFollowAction.Move, GridFollow.Column(column, Context(before, after, 1000, 500, 30 * GridTestData.Deg), out _));

            GridNode moved = ColumnRules.GridNodes(new PlacedGrid(after, 1000, 500, 30 * GridTestData.Deg))
                .First(n => n.AxisU == GridTestData.Id(before, "F") && n.AxisV == GridTestData.Id(before, "10"));
            Assert.True(column.Center.DistanceTo(moved.Point) < 1e-6);
            Assert.Equal(Math.Cos(moved.Angle), Math.Cos(column.Rotation), 6); // vẫn hướng tâm
            Assert.Equal(Math.Sin(moved.Angle), Math.Sin(column.Rotation), 6);
        }

        [Fact]
        public void Column_Loses_Host_When_Axis_Is_Deleted()
        {
            GridSystem before = GridTestData.Rectangle();
            Column column = ColumnAt(new PlacedGrid(before, 0, 0, 0), "2-B", Vector2.Zero);
            Vector2 center = column.Center;
            GridTableResult removed = GridAxisEdits.Remove(before, GridTestData.Id(before, "2"));
            Assert.True(removed.Ok);

            Assert.Equal(GridFollowAction.Detach, GridFollow.Column(column, Context(before, removed.System), out string reason));
            Assert.Null(column.Host);
            Assert.Equal(center, column.Center); // giữ nguyên chỗ
            Assert.Contains("không còn", reason);
        }

        [Fact]
        public void Column_Moved_By_Hand_Is_Reattached_Or_Detached()
        {
            GridSystem before = GridTestData.Rectangle();
            Column near = ColumnAt(new PlacedGrid(before, 0, 0, 0), "2-B", Vector2.Zero);
            near.Center += new Vector2(150, 0); // MOVE nhẹ bằng AutoCAD: vẫn sát nút 2-B → gắn lại, đi theo
            Assert.Equal(GridFollowAction.Move, GridFollow.Column(near, Context(before, Wider(before)), out _));
            Assert.Equal(4200 + 150, near.Center.X, 6);

            Column far = ColumnAt(new PlacedGrid(before, 0, 0, 0), "2-B", Vector2.Zero);
            far.Center += new Vector2(1800, 0); // dời ra giữa nhịp → bỏ gắn
            Assert.Equal(GridFollowAction.Detach, GridFollow.Column(far, Context(before, Wider(before)), out _));
            Assert.Equal(3600 + 1800, far.Center.X, 6);
        }

        [Fact]
        public void Beam_Follows_Span_And_Mark_Follows_Rename()
        {
            GridSystem before = GridTestData.Rectangle();
            GridSpan span = BeamRules.GridSpans(new PlacedGrid(before, 0, 0, 0)).Single(s => s.Name == "B/1-2");
            Beam beam = BeamRules.Create(D220, span.Start, span.End, 110, span.Name);
            BeamRules.Attach(beam, span);

            GridSystem after = GridAxisEdits.Rename(Wider(before), GridTestData.Id(before, "2"), "9", false).System;
            Assert.Equal(GridFollowAction.Move, GridFollow.Beam(beam, Context(before, after), out _));
            Assert.Equal(4200, beam.Length, 6);
            Assert.Equal(110, beam.Offset); // giữ lệch tim
            Assert.Equal("B/1-9", beam.Mark);
        }

        [Fact]
        public void Curved_Beam_Follows_Radius_Change()
        {
            GridSystem before = GridTestData.Fan();
            GridSpan span = BeamRules.GridSpans(new PlacedGrid(before, 0, 0, 0)).First(s => Math.Abs(s.Bulge) > 1e-9);
            Beam beam = BeamRules.Create(D220, span.Start, span.End, 0, span.Name, span.Bulge);
            BeamRules.Attach(beam, span);
            double length = BeamRules.AxisLength(beam);

            GridSystem after = before.Clone();
            GridGroup arcs = after.FindGroup("arcs")!;
            for (int i = 0; i < arcs.Radii.Count; i++)
            {
                arcs.Radii[i] *= 1.5;
            }

            Assert.Equal(GridFollowAction.Move, GridFollow.Beam(beam, Context(before, after), out _));
            Assert.True(beam.IsCurved);
            Assert.Equal(length * 1.5, BeamRules.AxisLength(beam), 3);
        }

        [Fact]
        public void Wall_Follows_Span_And_Keeps_Door_Near_Its_End()
        {
            GridSystem before = GridTestData.Rectangle();
            GridLayoutResult layout = new PlacedGrid(before, 0, 0, 0).Layout();
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { new Vector2(0, 3000), new Vector2(3600, 3000) }, false, new ProjectSettings());
            wall.Host = GridHosts.Match(layout.Spans, new Vector2(0, 3000), new Vector2(3600, 3000), 0, 1);
            Assert.NotNull(wall.Host);

            WallOpening door = WallOpening.CreateNew();
            door.Width = 900;
            door.Height = 2200;
            door.Station = 3600 - 700; // gần đầu cuối
            wall.Openings.Add(door);

            Assert.Equal(GridFollowAction.Move, GridFollow.Wall(wall, Context(before, Wider(before)), out _));
            Assert.Equal(4200, wall.Path[1].X, 6);
            Assert.Equal(4200 - 700, door.Station, 6); // giữ khoảng cách tới đầu gần
            Assert.Empty(WallValidator.Validate(wall));
        }

        [Fact]
        public void Components_The_User_Moved_Together_With_The_Axis_Are_Not_Moved_Twice()
        {
            // Quét chọn trục 2 cùng cột / dầm / tường trên nó rồi MOVE / STRETCH 600: cấu kiện đã ở đúng chỗ của lưới mới.
            GridSystem before = GridTestData.Rectangle(), after = Wider(before);
            var placed = new PlacedGrid(before, 0, 0, 0);
            Column column = ColumnAt(placed, "2-B", new Vector2(100, 0));
            column.Center += new Vector2(600, 0);
            Assert.Equal(GridFollowAction.None, GridFollow.Column(column, Context(before, after), out _));
            Assert.Equal(4300, column.Center.X, 6);
            Assert.NotNull(column.Host);

            GridSpan span = BeamRules.GridSpans(placed).Single(s => s.Name == "B/1-2");
            Beam beam = BeamRules.Create(D220, span.Start, new Vector2(4200, span.End.Y), 0, span.Name);
            BeamRules.Attach(beam, span);
            Assert.Equal(GridFollowAction.None, GridFollow.Beam(beam, Context(before, after), out _));
            Assert.Equal(4200, beam.Length, 6);
            Assert.NotNull(beam.Host);

            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { new Vector2(0, 3000), new Vector2(4200, 3000) }, false, new ProjectSettings());
            wall.Host = GridHosts.Match(placed.Layout().Spans, new Vector2(0, 3000), new Vector2(3600, 3000), 0, 1);
            Assert.Equal(GridFollowAction.None, GridFollow.Wall(wall, Context(before, after), out _));
            Assert.Equal(4200, wall.Path[1].X, 6);
            Assert.NotNull(wall.Host);
        }

        [Fact]
        public void Components_On_An_Own_Grid_Ignore_The_Shared_Grid()
        {
            // Lưới riêng (V4-1) không theo lưới chung → cột gắn nó đứng yên khi lưới chung đổi.
            GridSystem own = GridTestData.Rectangle();
            var placed = new PlacedGrid(own, 0, 0, 0) { Own = true };
            Column column = ColumnAt(placed, "2-B", Vector2.Zero);
            Assert.Equal(GridFollowAction.None, GridFollow.Column(column, new GridFollowContext(new[] { placed }, Wider(own)), out _));
            Assert.Equal(3600, column.Center.X, 6);
            Assert.NotNull(column.Host);
        }

        [Fact]
        public void Unattached_Components_Never_Move()
        {
            GridSystem before = GridTestData.Rectangle();
            Column column = ColumnRules.Create(C300, new Vector2(3600, 3000), 0, "C1");
            Assert.Equal(GridFollowAction.None, GridFollow.Column(column, Context(before, Wider(before)), out _));
            Assert.Equal(3600, column.Center.X);
        }

        [Fact]
        public void Follow_Flag_Defaults_On_For_Old_Grids()
        {
            Assert.True(new GridSystem().FollowComponents);
            string json = JsonCodec.Serialize(GridTestData.Rectangle()).Replace("\"follow\":true,", string.Empty).Replace(",\"follow\":true", string.Empty);
            Assert.DoesNotContain("follow", json);
            Assert.True(JsonCodec.Deserialize<GridSystem>(json).FollowComponents);
            GridSystem off = GridTestData.Rectangle();
            off.FollowComponents = false;
            Assert.False(off.Clone().FollowComponents);
        }
    
        [Fact]
        public void Summary_Lists_Moved_Kinds_And_Detached()
        {
            Assert.Equal("12 cột, 6 tường (2 bỏ gắn)", GridFollow.Summary(new[] { ("cột", 12, 1), ("dầm", 0, 1), ("tường", 6, 0) }));
            Assert.Equal(string.Empty, GridFollow.Summary(new[] { ("cột", 0, 0) }));
        }
    }
}
