using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Trục = Polyline (người dùng 27/11): đọc hình nét trục → dời / hai đầu / hình sửa tay; lưới lấy theo hai đầu.</summary>
    public class GridAxisPolylineTests
    {
        private static List<BulgePoint> Line(double x0, double y0, double x1, double y1) =>
            new List<BulgePoint> { new BulgePoint(new Vector2(x0, y0), 0), new BulgePoint(new Vector2(x1, y1), 0) };

        private static readonly List<BulgePoint> Drawn = Line(3600, -1500, 3600, 10500);

        private static LaidOutAxis Laid(GridSystem s, string name) => GridLayout.Compute(s).Axis(GridTestData.Id(s, name))!;

        [Fact]
        public void Same_Shape_Is_No_Change_And_Pack_Round_Trips()
        {
            AxisShapeReading reading = GridAxisPolyline.Read(Drawn, false, GridAxisPolyline.Unpack(GridAxisPolyline.Pack(Drawn)), false);
            Assert.Equal(AxisShapeChange.None, reading.Change);
            Assert.False(reading.HandShaped);
        }

        [Fact]
        public void Describe_Parses_Back()
        {
            List<BulgePoint> back = GridAxisPolyline.Parse(GridAxisPolyline.Describe(Drawn, false), out bool closed);
            Assert.False(closed);
            Assert.Equal(AxisShapeChange.None, GridAxisPolyline.Read(Drawn, false, back, false).Change);
            Assert.Empty(GridAxisPolyline.Parse("xyz", out _));
        }

        [Fact]
        public void Move_And_Rotate_Is_Rigid_Move()
        {
            AxisShapeReading moved = GridAxisPolyline.Read(Drawn, false, Line(4600, -1000, 4600, 11000), false);
            Assert.Equal(AxisShapeChange.Moved, moved.Change);
            Assert.Equal(new Vector2(4600, 0).X, moved.Moved!(new Vector2(3600, -500)).X, 6);

            AxisShapeReading turned = GridAxisPolyline.Read(Drawn, false, Line(3600, -1500, 15600, -1500), false);
            Assert.Equal(AxisShapeChange.Moved, turned.Change);
        }

        [Fact]
        public void Stretching_One_End_Reads_Ends_Not_Hand()
        {
            AxisShapeReading reading = GridAxisPolyline.Read(Drawn, false, Line(3600, -1500, 3600, 12000), false);
            Assert.Equal(AxisShapeChange.Ends, reading.Change);
            Assert.False(reading.HandShaped);
            Assert.Equal(12000, reading.End.Y, 6);
        }

        [Fact]
        public void Skewed_Or_Bent_Polyline_Is_Hand_Shaped()
        {
            Assert.True(GridAxisPolyline.Read(Drawn, false, Line(3600, -1500, 3900, 10500), false).HandShaped);

            var bent = new List<BulgePoint>
            {
                new BulgePoint(new Vector2(3600, -1500), 0),
                new BulgePoint(new Vector2(3600, 5000), 0),
                new BulgePoint(new Vector2(4200, 10500), 0),
            };
            AxisShapeReading reading = GridAxisPolyline.Read(Drawn, false, bent, false);
            Assert.Equal(AxisShapeChange.Ends, reading.Change);
            Assert.True(reading.HandShaped);
            Assert.Equal(4200, reading.End.X, 6);
        }

        [Fact]
        public void Reversed_Polyline_Swaps_Ends()
        {
            AxisShapeReading reading = GridAxisPolyline.Read(Drawn, false, Line(3600, 11000, 3600, -1500), false);
            Assert.Equal(AxisShapeChange.Ends, reading.Change);
            Assert.Equal(-1500, reading.Start.Y, 6);
            Assert.Equal(11000, reading.End.Y, 6);
        }

        [Fact]
        public void Edited_Full_Circle_Keeps_Shape_Only()
        {
            List<BulgePoint> circle = GridAxisPolyline.Of(Curve2.Arc(Vector2.Zero, 3000, 0, 2 * Math.PI), out bool closed);
            var edited = new List<BulgePoint>(circle) { new BulgePoint(new Vector2(0, -3500), 0) };
            AxisShapeReading reading = GridAxisPolyline.Read(circle, closed, edited, true);
            Assert.Equal(AxisShapeChange.Shape, reading.Change);
            Assert.True(reading.HandShaped);
        }

        [Fact]
        public void Sync_Ends_Extend_Overhang_Without_Moving_Axis()
        {
            GridSystem system = GridTestData.Rectangle();
            var placed = new PlacedGrid(system.Clone(), 0, 0, 0);
            var o = new AxisObservation(GridTestData.Id(system, "2")) { Ends = (new Vector2(3600, -3000), new Vector2(3600, 10500)) };

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.Empty(result.Errors);
            Assert.Equal(-3000, Laid(result.System, "2").Curve.Start.Y, 6);
            Assert.Equal(3600, Laid(result.System, "2").Curve.Start.X, 6);
            Assert.Equal(-1500, Laid(result.System, "3").Curve.Start.Y, 6); // trục khác không đổi
        }

        [Fact]
        public void Sync_Skewed_Ends_Move_Body_To_Average_And_Keep_Lengths()
        {
            GridSystem system = GridTestData.Rectangle();
            var placed = new PlacedGrid(system.Clone(), 0, 0, 0);
            var o = new AxisObservation(GridTestData.Id(system, "2")) { Ends = (new Vector2(3600, -1500), new Vector2(4000, 10500)), HandShaped = true };

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o });
            Assert.Empty(result.Errors);
            Assert.Equal(3800, Laid(result.System, "2").Curve.Start.X, 6);
            Assert.Equal(-1500, Laid(result.System, "2").Curve.Start.Y, 6);
            Assert.Equal(10500, Laid(result.System, "2").Curve.End.Y, 6);
        }

        [Fact]
        public void Hand_Shape_Follows_Tool_Move_Rigidly_Or_By_Midpoint()
        {
            Assert.Null(GridAxisPolyline.Follow(Drawn, Drawn));

            (Vector2 pivot, double turn, Vector2 shift) = GridAxisPolyline.Follow(Drawn, Line(4600, -1500, 4600, 10500))!.Value;
            Assert.Equal(0, turn, 9);
            Assert.Equal(1000, shift.X, 6);

            (_, double turned, _) = GridAxisPolyline.Follow(Drawn, Line(0, 0, -12000, 0))!.Value;
            Assert.Equal(Math.PI / 2, Math.Abs(turned), 6);

            (Vector2 mid, double none, Vector2 slide) = GridAxisPolyline.Follow(Drawn, Line(3600, -3000, 3600, 10500))!.Value; // đầu thò đổi → dời theo điểm giữa
            Assert.Equal(0, none, 9);
            Assert.Equal(-750, slide.Y, 6);
            Assert.Equal(4500, mid.Y, 6);
        }

        [Fact]
        public void Refused_Edit_Is_Reported_Per_Axis()
        {
            GridSystem system = GridTestData.Rectangle();
            var placed = new PlacedGrid(system.Clone(), 0, 0, 0);
            string first = GridTestData.Id(system, "1");
            var o = new AxisObservation(first) { Moved = p => new Vector2(p.X + 500, p.Y), Mirrored = true };

            GridAxisSyncResult result = GridAxisSync.Apply(system, placed, new[] { o, new AxisObservation(GridTestData.Id(system, "3")) });
            Assert.Contains(first, result.Refused);
            Assert.DoesNotContain(GridTestData.Id(system, "3"), result.Refused);
        }
    }
}
