using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridEndAlignmentTests
    {
        private static string Id(GridSystem s, string name) => GridTestData.Id(s, name);

        private static LaidOutAxis Laid(GridSystem s, string name) => GridLayout.Compute(s).Axis(Id(s, name))!;

        [Fact]
        public void Dragging_Locked_End_Moves_All_Aligned_Parallel_Ends()
        {
            GridSystem system = GridTestData.Rectangle(); // trục 1–5 dọc, đầu cuối cùng ở y = 10500
            GridTableResult result = GridEndAlignment.MoveEnd(system, Id(system, "2"), true, new Vector2(3650, 12000));

            Assert.True(result.Ok);
            foreach (string name in new[] { "1", "2", "3", "4", "5" })
            {
                Assert.Equal(12000, Laid(result.System, name).Curve.End.Y, 6);
                Assert.Equal(-1500, Laid(result.System, name).Curve.Start.Y, 6); // đầu kia giữ
            }

            Assert.Equal(-1500, Laid(result.System, "A").Curve.Start.X, 6); // nhóm vuông góc không đổi
            Assert.Equal(15900, Laid(result.System, "A").Curve.End.X, 6);
        }

        [Fact]
        public void Free_End_Is_Neither_Dragged_Along_Nor_Drags_Others()
        {
            GridSystem system = GridEndAlignment.SetFree(GridTestData.Rectangle(), Id(GridTestData.Rectangle(), "3"), true, true).System;
            GridSystem moved = GridEndAlignment.MoveEnd(system, Id(system, "2"), true, new Vector2(3600, 12000)).System;

            Assert.Equal(12000, Laid(moved, "1").Curve.End.Y, 6);
            Assert.Equal(10500, Laid(moved, "3").Curve.End.Y, 6); // bỏ khóa → đứng yên

            GridSystem alone = GridEndAlignment.MoveEnd(moved, Id(moved, "3"), true, new Vector2(7200, 9000)).System;
            Assert.Equal(9000, Laid(alone, "3").Curve.End.Y, 6);
            Assert.Equal(12000, Laid(alone, "2").Curve.End.Y, 6); // kéo đầu bỏ khóa = kéo riêng
            Assert.True(GridAxisEdits.Info(alone, Id(alone, "3"))!.EndFree);
            Assert.False(GridAxisEdits.Info(alone, Id(alone, "3"))!.StartFree);
        }

        [Fact]
        public void Only_Currently_Aligned_Ends_Follow()
        {
            GridSystem system = GridTestData.Rectangle();
            string four = Id(system, "4");
            GridSystem lifted = GridEndAlignment.SetFree(system, four, true, true).System;
            lifted = GridEndAlignment.MoveEnd(lifted, four, true, new Vector2(10800, 11000)).System; // kéo riêng trục 4
            lifted = GridEndAlignment.SetFree(lifted, four, true, false).System; // khóa lại — nhưng không còn thẳng hàng

            GridSystem moved = GridEndAlignment.MoveEnd(lifted, Id(lifted, "1"), true, new Vector2(0, 13000)).System;
            Assert.Equal(13000, Laid(moved, "5").Curve.End.Y, 6);
            Assert.Equal(11000, Laid(moved, "4").Curve.End.Y, 6);
        }

        [Fact]
        public void Guide_Spans_Aligned_Ends_And_Disappears_When_Free()
        {
            GridSystem system = GridTestData.Rectangle();
            GridLayoutResult layout = GridLayout.Compute(system);

            Segment2 guide = GridEndAlignment.Guide(layout, Id(system, "2"), true)!.Value;
            double[] xs = { guide.Start.X, guide.End.X };
            Assert.Equal(0, xs.Min(), 6);
            Assert.Equal(14400, xs.Max(), 6);
            Assert.Equal(10500, guide.Start.Y, 6);
            Assert.Equal(10500, guide.End.Y, 6);
            Assert.Equal(2, GridEndAlignment.Guides(layout, Id(system, "2")).Count);

            GridSystem free = GridEndAlignment.SetFree(system, Id(system, "2"), true, true).System;
            Assert.Null(GridEndAlignment.Guide(GridLayout.Compute(free), Id(free, "2"), true));
            Assert.Single(GridEndAlignment.Guides(GridLayout.Compute(free), Id(free, "2")));
        }

        [Fact]
        public void Concentric_Arc_Ends_On_Same_Ray_Follow()
        {
            GridSystem system = GridTestData.Fan(); // cung E / F / G tâm A-1: đầu theo đoạn thò → góc khác nhau
            Vector2 center = Laid(system, "E").Curve.Center;
            Vector2 Ray(double r, double degrees) => center + (Angles.Direction(Angles.ToRadians(degrees)) * r);

            // Đặt hai đầu cuối của E và F lên cùng một tia (G để nguyên → không thẳng hàng).
            GridSystem set = GridAxisEdits.MoveEnd(system, Id(system, "E"), true, Ray(6000, 275)).System;
            set = GridAxisEdits.MoveEnd(set, Id(set, "F"), true, Ray(8000, 275)).System;
            double gBefore = Laid(set, "G").Curve.EndAngle;

            GridSystem moved = GridEndAlignment.MoveEnd(set, Id(set, "E"), true, Ray(7000, 280)).System;
            Assert.Equal(Angles.Normalize(Angles.ToRadians(280)), Angles.Normalize(Laid(moved, "E").Curve.EndAngle), 6);
            Assert.Equal(Angles.Normalize(Angles.ToRadians(280)), Angles.Normalize(Laid(moved, "F").Curve.EndAngle), 6);
            Assert.Equal(gBefore, Laid(moved, "G").Curve.EndAngle, 6);
        }

        [Fact]
        public void Free_Flags_Survive_Clone_And_Default_Locked()
        {
            GridSystem system = GridTestData.Rectangle();
            Assert.False(system.FindAxis(Id(system, "1"))!.IsFree(false));

            GridSystem free = GridEndAlignment.SetFree(system, Id(system, "1"), false, true).System.Clone();
            Assert.True(free.FindAxis(Id(free, "1"))!.StartFree);
            Assert.False(free.FindAxis(Id(free, "1"))!.EndFree);
            Assert.False(GridEndAlignment.SetFree(system, "khong-co", false, true).Ok);
        }

        [Fact]
        public void V2_Grid_Envelope_Migrates_Without_Anchor_Pose()
        {
            var old = new PlacedGrid(GridTestData.Rectangle(), 500, 600, 0) { Scale = 50 };
            var envelope = new TPArch.Core.Persistence.DataEnvelope(PlacedGridStorage.DataType, 2, TPArch.Core.Persistence.JsonCodec.Serialize(old));

            PlacedGrid back = PlacedGridStorage.Serializer.Unwrap(envelope);
            Assert.Null(back.AnchorPose); // neo bản cũ ở gốc toạ độ
            Assert.Equal(500, back.OriginX, 6);
            Assert.Equal(50, back.Scale, 6);
            Assert.Equal(PlacedGridStorage.CurrentVersion, PlacedGridStorage.Serializer.Wrap(back).SchemaVersion);
        }

        [Fact]
        public void First_Node_Is_Axis_1_A_And_Anchor_Pose_Round_Trips()
        {
            var placed = new PlacedGrid(GridTestData.Rectangle(), 1000, 2000, Math.PI / 2)
            {
                AnchorPose = new List<double> { 1000, 2000, Math.PI / 2 },
            };

            Vector2 node = placed.FirstNode();
            Assert.Equal(1000, node.X, 6);
            Assert.Equal(2000, node.Y, 6);
            Assert.Equal(node, GroupBlockOrigin.Of(placed));

            PlacedGrid back = PlacedGridStorage.Serializer.Unwrap(PlacedGridStorage.Serializer.Wrap(placed));
            Assert.Equal(new[] { 1000, 2000, Math.PI / 2 }, back.AnchorPose!);
            Assert.Null(placed.With(placed.System).AnchorPose); // chỉ neo mang tư thế
        }
    }
}
